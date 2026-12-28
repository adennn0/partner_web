using System.Text.Json;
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

public sealed class AccountDataExportTests
{
    [PostgresFact]
    public async Task Export_includes_personal_module_data_and_omits_other_account_identifiers()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();

        var owner = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"export-{Guid.NewGuid():N}@partner.test", Email = "owner@partner.test" };
        var peer = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"peer-{Guid.NewGuid():N}@partner.test", Email = "peer@partner.test" };
        db.Users.AddRange(owner, peer);
        await db.SaveChangesAsync();

        var profile = new UserProfile(owner.Id, "UTC");
        profile.Update("Export user", "My profile", ["en"], "UTC", discoverable: true);
        var matchPreferences = new MatchPreference(owner.Id);
        matchPreferences.Update(["en"], ["fitness"], MatchWorkMode.Quiet);
        matchPreferences.UpdateMatchingDetails(MatchLevel.Beginner, DesiredLevel.Peer, new(31, 9, 17), shareCategories: true);
        var goal = new Goal(owner.Id, "Export goal", "Description", "fitness", null, "UTC");
        var metric = new GoalMetric(goal.Id, MetricType.Count, "pages", 20);
        var task = new GoalTask(goal.Id, "Read a chapter");
        task.Complete(DateTimeOffset.UtcNow);
        var streak = new GoalStreakPlan(goal.Id, enabled: true, daysMask: 31, weeklyFlex: true, DateOnly.FromDateTime(DateTime.UtcNow));
        var progress = new GoalProgressEntry(metric.Id, owner.Id, 2, DateTimeOffset.UtcNow, "two pages");

        var room = new FocusRoom(owner.Id, "Export room", "Quiet study", "en", 4);
        var roomSession = new FocusRoomSession(room.Id);
        var roomParticipant = new FocusRoomParticipant(roomSession.Id, owner.Id);
        var roomMessage = FocusRoomMessage.Chat(roomSession.Id, owner.Id, "My room message");
        var timerEvent = new FocusTimerEvent(roomParticipant.Id, Guid.NewGuid(), FocusTimerEventType.Started);

        var request = new WorkRequest(owner.Id, peer.Id, "Let's work together");
        request.Accept(peer.Id);
        var connection = new Connection(owner.Id, peer.Id, request.Id);
        var conversation = new DirectConversation(connection.Id);
        var outgoing = new DirectMessage(conversation.Id, owner.Id, "My message");
        var incoming = new DirectMessage(conversation.Id, peer.Id, "Peer message");

        var challenge = new Challenge(owner.Id, "Export challenge", "Group goal", goal.Id, 10, "pages",
            ChallengeType.Group, DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(8), "UTC",
            allowLateJoin: true, ChallengeVisibility.ParticipantsOnly, "learning", capacity: 4);
        var challengeParticipant = new ChallengeParticipant(challenge.Id, owner.Id, accepted: true);
        var challengeProgress = new ChallengeProgress(challenge.Id, owner.Id, 3, "Progress note", "export-test");
        var challengeAward = new ChallengeAward(challengeParticipant.Id, DateTimeOffset.UtcNow);
        var activityStart = DateTimeOffset.UtcNow.AddDays(2);
        var activity = new Activity(peer.Id, "Shared run", null, "fitness.running", ActivityFormat.InPerson,
            activityStart, activityStart.AddHours(1), "UTC", "Ankara", "Çankaya", "Private meeting details",
            ActivityJoinPolicy.Open, 3);
        var activityParticipation = new ActivityParticipation(activity.Id, owner.Id, ActivityParticipationStatus.Accepted);

        db.UserProfiles.Add(profile);
        db.MatchPreferences.Add(matchPreferences);
        db.Goals.Add(goal);
        db.GoalMetrics.Add(metric);
        db.GoalTasks.Add(task);
        db.GoalStreakPlans.Add(streak);
        db.GoalProgressEntries.Add(progress);
        db.FocusRooms.Add(room);
        db.FocusRoomSessions.Add(roomSession);
        db.FocusRoomParticipants.Add(roomParticipant);
        db.FocusRoomMessages.Add(roomMessage);
        db.FocusTimerEvents.Add(timerEvent);
        db.WorkRequests.Add(request);
        db.Connections.Add(connection);
        db.DirectConversations.Add(conversation);
        db.DirectMessages.AddRange(outgoing, incoming);
        db.Challenges.Add(challenge);
        db.ChallengeParticipants.Add(challengeParticipant);
        db.ChallengeProgress.Add(challengeProgress);
        db.ChallengeAwards.Add(challengeAward);
        db.Activities.Add(activity);
        db.ActivityParticipations.Add(activityParticipation);
        await db.SaveChangesAsync();

        var bytes = await new AccountDataExportService(db).CreateAsync(owner.Id, owner.Email, emailConfirmed: true, default);
        using var document = JsonDocument.Parse(bytes);
        var root = document.RootElement;

        Assert.Equal(4, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("owner@partner.test", root.GetProperty("account").GetProperty("email").GetString());
        Assert.Equal("en", root.GetProperty("matchPreferences").GetProperty("languages")[0].GetString());
        Assert.Equal("Read a chapter", root.GetProperty("goals")[0].GetProperty("tasks")[0].GetProperty("title").GetString());
        Assert.True(root.GetProperty("goals")[0].GetProperty("streakPlan").GetProperty("enabled").GetBoolean());
        Assert.Equal("My room message", root.GetProperty("authoredRoomMessages")[0].GetProperty("content").GetString());
        Assert.Equal(1, root.GetProperty("focusTimerEvents").GetArrayLength());
        Assert.Equal("outgoing", root.GetProperty("connectionRequests")[0].GetProperty("direction").GetString());
        Assert.Equal(2, root.GetProperty("directMessages").GetArrayLength());
        Assert.Equal("other", root.GetProperty("directMessages")[1].GetProperty("sender").GetString());
        Assert.Equal("Export challenge", root.GetProperty("challenges")[0].GetProperty("title").GetString());
        Assert.Equal(1, root.GetProperty("challengeProgress").GetArrayLength());
        Assert.Equal(1, root.GetProperty("challengeAwards").GetArrayLength());
        Assert.Equal("Shared run", root.GetProperty("activities")[0].GetProperty("title").GetString());
        Assert.Equal("Private meeting details", root.GetProperty("activities")[0].GetProperty("privateJoinDetails").GetString());
        Assert.False(root.GetProperty("activities")[0].TryGetProperty("OwnerId", out _));

        var serialized = document.RootElement.GetRawText();
        Assert.DoesNotContain(peer.Id, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain("peer@partner.test", serialized, StringComparison.Ordinal);
        Assert.DoesNotContain("senderUserId", serialized, StringComparison.Ordinal);

        await transaction.RollbackAsync();
    }
}
