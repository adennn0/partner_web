using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Api.Accounts;
using Partner.Domain.Accounts;
using Partner.Domain.Activities;
using Partner.Domain.Challenges;
using Partner.Domain.Focus;
using Partner.Domain.Goals;
using Partner.Infrastructure.Persistence;
using Xunit;

namespace Partner.Integration.Tests;

public sealed class AccountDeletionTests
{
    [PostgresFact]
    public async Task Delete_anonymizes_account_removes_private_data_and_preserves_shared_history()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();

        var account = new IdentityUser
        {
            Id = Guid.NewGuid().ToString(), UserName = $"delete-{Guid.NewGuid():N}@partner.test",
            Email = $"delete-{Guid.NewGuid():N}@partner.test", EmailConfirmed = true,
            PasswordHash = "test-password-hash", SecurityStamp = Guid.NewGuid().ToString()
        };
        var peer = new IdentityUser
        {
            Id = Guid.NewGuid().ToString(), UserName = $"peer-{Guid.NewGuid():N}@partner.test",
            Email = $"peer-{Guid.NewGuid():N}@partner.test", PasswordHash = "peer-password-hash"
        };
        db.Users.AddRange(account, peer);
        await db.SaveChangesAsync();

        var profile = new UserProfile(account.Id, "UTC");
        profile.Update("Private display name", "Private bio", ["en"], "UTC", discoverable: true);
        var goal = new Goal(account.Id, "Private goal", null, "learning", null, "UTC");
        var metric = new GoalMetric(goal.Id, MetricType.Count, "pages", 20);
        var goalProgress = new GoalProgressEntry(metric.Id, account.Id, 3, DateTimeOffset.UtcNow, null);

        var room = new FocusRoom(account.Id, "Shared room", "Quiet work", "en", 4);
        var session = new FocusRoomSession(room.Id);
        var ownerParticipant = new FocusRoomParticipant(session.Id, account.Id);
        var peerParticipant = new FocusRoomParticipant(session.Id, peer.Id);
        var roomMessage = FocusRoomMessage.Chat(session.Id, account.Id, "Shared room message");
        var report = new FocusRoomReport(room.Id, session.Id, peer.Id, null, account.Id,
            FocusRoomReportReason.Disruption, "Moderation evidence");

        var request = new WorkRequest(account.Id, peer.Id, "Private request note");
        request.Accept(peer.Id);
        var connection = new Connection(account.Id, peer.Id, request.Id);
        var conversation = new DirectConversation(connection.Id);
        var outgoingMessage = new DirectMessage(conversation.Id, account.Id, "Archived message from deleted member");
        var peerMessage = new DirectMessage(conversation.Id, peer.Id, "Archived reply");

        var now = DateTimeOffset.UtcNow;
        var ownedActivity = new Activity(account.Id, "Shared run", null, "fitness.running", ActivityFormat.InPerson,
            now.AddDays(2), now.AddDays(2).AddHours(1), "UTC", "Ankara", "Çankaya", "Private meeting details",
            ActivityJoinPolicy.Open, 4);
        var ownerActivityParticipation = new ActivityParticipation(ownedActivity.Id, account.Id, ActivityParticipationStatus.Accepted);
        var peerActivityParticipation = new ActivityParticipation(ownedActivity.Id, peer.Id, ActivityParticipationStatus.Accepted);
        var challenge = new Challenge(account.Id, "Shared challenge", null, goal.Id, 10, "pages",
            ChallengeType.Group, now.AddDays(1), now.AddDays(8), "UTC", allowLateJoin: true,
            ChallengeVisibility.ParticipantsOnly, "learning", capacity: 5);
        var ownerChallengeParticipant = new ChallengeParticipant(challenge.Id, account.Id, accepted: true);
        var peerChallengeParticipant = new ChallengeParticipant(challenge.Id, peer.Id, accepted: true);
        var ownerChallengeProgress = new ChallengeProgress(challenge.Id, account.Id, 2, "Personal note", "owner-progress");
        var peerChallengeProgress = new ChallengeProgress(challenge.Id, peer.Id, 4, null, "peer-progress");

        db.UserProfiles.Add(profile);
        db.Goals.Add(goal);
        db.GoalMetrics.Add(metric);
        db.GoalProgressEntries.Add(goalProgress);
        db.FocusRooms.Add(room);
        db.FocusRoomSessions.Add(session);
        db.FocusRoomParticipants.AddRange(ownerParticipant, peerParticipant);
        db.FocusRoomMessages.Add(roomMessage);
        db.FocusRoomReports.Add(report);
        db.WorkRequests.Add(request);
        db.Connections.Add(connection);
        db.DirectConversations.Add(conversation);
        db.DirectMessages.AddRange(outgoingMessage, peerMessage);
        db.Challenges.Add(challenge);
        db.Activities.Add(ownedActivity);
        db.ActivityParticipations.AddRange(ownerActivityParticipation, peerActivityParticipation);
        db.ChallengeParticipants.AddRange(ownerChallengeParticipant, peerChallengeParticipant);
        db.ChallengeProgress.AddRange(ownerChallengeProgress, peerChallengeProgress);
        db.UserClaims.Add(new IdentityUserClaim<string> { UserId = account.Id, ClaimType = "test", ClaimValue = "private" });
        await db.SaveChangesAsync();

        await new AccountDeletionService(db).DeleteAsync(account, default);
        db.ChangeTracker.Clear();

        var deleted = await db.Users.AsNoTracking().SingleAsync(x => x.Id == account.Id);
        Assert.Null(deleted.Email);
        Assert.Null(deleted.PasswordHash);
        Assert.Null(deleted.PhoneNumber);
        Assert.Equal(AccountDeletionService.DeletedSecurityStamp, deleted.SecurityStamp);
        Assert.Equal(DateTimeOffset.MaxValue, deleted.LockoutEnd);
        Assert.True(await new AccountDeletionService(db).IsDeletedAsync(account.Id, default));
        Assert.False(await db.UserProfiles.AnyAsync(x => x.UserId == account.Id));
        Assert.False(await db.Goals.AnyAsync(x => x.OwnerId == account.Id));
        Assert.False(await db.GoalProgressEntries.AnyAsync(x => x.UserId == account.Id));
        Assert.False(await db.UserClaims.AnyAsync(x => x.UserId == account.Id));

        var retainedRoom = await db.FocusRooms.SingleAsync(x => x.Id == room.Id);
        Assert.Equal(FocusRoomStatus.Closed, retainedRoom.Status);
        Assert.NotNull((await db.FocusRoomSessions.SingleAsync(x => x.Id == session.Id)).EndedAt);
        Assert.NotNull((await db.FocusRoomParticipants.SingleAsync(x => x.Id == ownerParticipant.Id)).LeftAt);
        Assert.Null((await db.FocusRoomParticipants.SingleAsync(x => x.Id == peerParticipant.Id)).LeftAt);
        Assert.True(await db.FocusRoomMessages.AnyAsync(x => x.Id == roomMessage.Id));
        Assert.True(await db.FocusRoomReports.AnyAsync(x => x.Id == report.Id));

        Assert.Equal(ConnectionStatus.Ended, (await db.Connections.SingleAsync(x => x.Id == connection.Id)).Status);
        Assert.NotNull((await db.DirectConversations.SingleAsync(x => x.Id == conversation.Id)).ClosedAt);
        Assert.Equal(2, await db.DirectMessages.CountAsync(x => x.ConversationId == conversation.Id));

        var retainedChallenge = await db.Challenges.SingleAsync(x => x.Id == challenge.Id);
        Assert.Equal(peer.Id, retainedChallenge.CreatedBy);
        Assert.Equal(ChallengeParticipantStatus.Left,
            (await db.ChallengeParticipants.SingleAsync(x => x.Id == ownerChallengeParticipant.Id)).Status);
        Assert.Equal(ChallengeParticipantStatus.Accepted,
            (await db.ChallengeParticipants.SingleAsync(x => x.Id == peerChallengeParticipant.Id)).Status);
        Assert.False(await db.ChallengeProgress.AnyAsync(x => x.UserId == account.Id));
        Assert.True(await db.ChallengeProgress.AnyAsync(x => x.UserId == peer.Id));
        var retainedActivity = await db.Activities.SingleAsync(x => x.Id == ownedActivity.Id);
        Assert.Equal(ActivityStatus.Cancelled, retainedActivity.Status);
        Assert.Null(retainedActivity.PrivateJoinDetails);
        Assert.Equal(ActivityParticipationStatus.Withdrawn,
            (await db.ActivityParticipations.SingleAsync(x => x.Id == ownerActivityParticipation.Id)).Status);
        Assert.Equal(ActivityParticipationStatus.Accepted,
            (await db.ActivityParticipations.SingleAsync(x => x.Id == peerActivityParticipation.Id)).Status);

        await transaction.RollbackAsync();
    }
}
