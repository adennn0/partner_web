using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Application.Challenges;
using Partner.Domain.Challenges;
using Partner.Infrastructure.Challenges;
using Partner.Infrastructure.Persistence;
using Xunit;

namespace Partner.Integration.Tests;

public sealed class ChallengeFlowTests
{
    [PostgresFact]
    public async Task ActiveInvitationsRespectLateJoinPolicyInPendingAndPastLists()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var owner = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        var closedInvitee = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        var lateInvitee = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        db.Users.AddRange(owner, closedInvitee, lateInvitee);
        var now = DateTimeOffset.UtcNow;
        var closed = new Challenge(owner.Id, "Started challenge", null, null, 10, "pages",
            ChallengeType.Private, now.AddHours(-1), now.AddHours(1), "UTC", false,
            ChallengeVisibility.ParticipantsOnly, capacity: 2);
        var lateJoinAllowed = new Challenge(owner.Id, "Late join challenge", null, null, 10, "pages",
            ChallengeType.Private, now.AddHours(-1), now.AddHours(1), "UTC", true,
            ChallengeVisibility.ParticipantsOnly, capacity: 2);
        db.Challenges.AddRange(closed, lateJoinAllowed);
        foreach (var challenge in new[] { closed, lateJoinAllowed })
        {
            var creator = new ChallengeParticipant(challenge.Id, owner.Id, true);
            creator.SetParticipationWindow(challenge.StartsAt, challenge.EndsAt);
            db.ChallengeParticipants.Add(creator);
        }
        db.ChallengeParticipants.AddRange(
            new ChallengeParticipant(closed.Id, closedInvitee.Id),
            new ChallengeParticipant(lateJoinAllowed.Id, lateInvitee.Id));
        await db.SaveChangesAsync();

        var service = new EfChallengeService(db, null!);
        var pending = await service.ListAsync(lateInvitee.Id, 0, 50,
            new ChallengeListFilter("pending", null, null, null, null, null, null), default);
        var past = await service.ListAsync(closedInvitee.Id, 0, 50,
            new ChallengeListFilter("past", null, null, null, null, null, null), default);

        Assert.Collection(pending, item => Assert.Equal(lateJoinAllowed.Id, item.Id));
        Assert.Collection(past, item =>
        {
            Assert.Equal(closed.Id, item.Id);
            Assert.Equal(ChallengeParticipantStatus.Invited, item.MyStatus);
            Assert.Equal(ChallengeStatus.Active, item.Status);
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DecideInvitationAsync(closedInvitee.Id, closed.Id, true, default));
        var accepted = await service.DecideInvitationAsync(lateInvitee.Id, lateJoinAllowed.Id, true, default);
        Assert.Equal(ChallengeParticipantStatus.Accepted, accepted.MyStatus);
        await transaction.RollbackAsync();
    }

    [PostgresFact]
    public async Task CancellationStopsNewProgressAndInvitationsButAllowsReplay()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var owner = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        var guest = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        db.Users.AddRange(owner, guest);
        var now = DateTimeOffset.UtcNow;
        var challenge = new Challenge(owner.Id, "Reading", null, null, 10, "pages",
            ChallengeType.Private, now.AddHours(-1), now.AddHours(1), "UTC", true,
            ChallengeVisibility.ParticipantsOnly, capacity: 2);
        var creator = new ChallengeParticipant(challenge.Id, owner.Id, true);
        creator.SetParticipationWindow(challenge.StartsAt, challenge.EndsAt);
        db.Challenges.Add(challenge);
        db.ChallengeParticipants.AddRange(creator, new ChallengeParticipant(challenge.Id, guest.Id));
        await db.SaveChangesAsync();
        var service = new EfChallengeService(db, null!);
        var first = await service.RecordProgressAsync(owner.Id, challenge.Id, new(5, null, "first"), default);
        await service.CancelAsync(owner.Id, challenge.Id, default);
        var replay = await service.RecordProgressAsync(owner.Id, challenge.Id, new(5, null, "first"), default);
        Assert.Equal(first.Id, replay.Id);
        Assert.False(replay.Recorded);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RecordProgressAsync(owner.Id, challenge.Id, new(5, null, "second"), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DecideInvitationAsync(guest.Id, challenge.Id, true, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.LeaveAsync(owner.Id, challenge.Id, default));
        await transaction.RollbackAsync();
    }

    [PostgresFact]
    public async Task RepeatedProgressDoesNotDuplicateAchievement()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        db.Users.Add(user);
        var now = DateTimeOffset.UtcNow;
        var challenge = new Challenge(user.Id, "Read together", null, null, 10, "pages",
            ChallengeType.Private, now.AddHours(-1), now.AddHours(1), "UTC", true,
            ChallengeVisibility.ParticipantsOnly, capacity: 2);
        var participant = new ChallengeParticipant(challenge.Id, user.Id, true);
        participant.SetParticipationWindow(challenge.StartsAt, challenge.EndsAt);
        db.Challenges.Add(challenge);
        db.ChallengeParticipants.Add(participant);
        await db.SaveChangesAsync();

        // Progress recording does not use the user manager.
        var service = new EfChallengeService(db, null!);
        var first = await service.RecordProgressAsync(user.Id, challenge.Id, new ChallengeProgressCommand(5, null, "first"), default);
        var duplicate = await service.RecordProgressAsync(user.Id, challenge.Id, new ChallengeProgressCommand(5, null, "first"), default);
        Assert.True(first.Recorded);
        Assert.False(duplicate.Recorded);
        Assert.Equal(first.Id, duplicate.Id);
        Assert.False(await db.ChallengeAwards.AnyAsync(x => x.ParticipantId == participant.Id));
        await service.RecordProgressAsync(user.Id, challenge.Id, new ChallengeProgressCommand(5, null, "second"), default);
        Assert.Equal(1, await db.ChallengeAwards.CountAsync(x => x.ParticipantId == participant.Id));
        Assert.Equal(10, await db.ChallengeProgress.Where(x => x.ChallengeId == challenge.Id).SumAsync(x => x.Value));
        var achievements = await service.ListAchievementsAsync(user.Id, 0, default);
        var award = Assert.Single(achievements.Items);
        Assert.Equal(challenge.Id, award.ChallengeId);
        Assert.Equal(10, award.TargetValue);
        Assert.Empty((await service.ListAchievementsAsync(Guid.NewGuid().ToString(), 0, default)).Items);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.ListAchievementsAsync(user.Id, -1, default));
        await transaction.RollbackAsync();
    }
}
