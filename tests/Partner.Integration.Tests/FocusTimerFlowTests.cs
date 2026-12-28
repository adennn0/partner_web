using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Domain.Focus;
using Partner.Infrastructure.Focus;
using Partner.Infrastructure.Persistence;
using Xunit;

namespace Partner.Integration.Tests;

public sealed class FocusTimerFlowTests
{
    [PostgresFact]
    public async Task CompletionRetriesDoNotApplyAnotherEvent()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        var room = new FocusRoom(user.Id, "Quiet room", "Reading", "en", 4);
        var session = new FocusRoomSession(room.Id);
        var participant = new FocusRoomParticipant(session.Id, user.Id);
        db.Users.Add(user);
        db.FocusRooms.Add(room);
        db.FocusRoomSessions.Add(session);
        db.FocusRoomParticipants.Add(participant);
        await db.SaveChangesAsync();

        var service = new EfFocusTimerService(db);
        var start = await service.ApplyAsync(user.Id, room.Id, FocusTimerEventType.Started, Guid.NewGuid(), default);
        Assert.True(start.EventApplied);
        var command = Guid.NewGuid();
        var completed = await service.ApplyAsync(user.Id, room.Id, FocusTimerEventType.Completed, command, default);
        var retry = await service.ApplyAsync(user.Id, room.Id, FocusTimerEventType.Completed, command, default);
        Assert.True(completed.IsCompleted);
        Assert.True(completed.EventApplied);
        Assert.False(retry.EventApplied);
        Assert.Equal(1, await db.FocusTimerEvents.CountAsync(x => x.ParticipantId == participant.Id && x.Type == FocusTimerEventType.Completed));
        await transaction.RollbackAsync();
    }
}
