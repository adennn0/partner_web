using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Domain.Focus;
using Partner.Infrastructure.Focus;
using Partner.Infrastructure.Persistence;
using Xunit;

namespace Partner.Integration.Tests;

public sealed class FocusHistoryTests
{
    [PostgresFact]
    public async Task HistoryFromZeroReturnsEarliestPageInOrder()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        var room = new FocusRoom(user.Id, "History", "Reading", "en", 4);
        var session = new FocusRoomSession(room.Id);
        db.Users.Add(user);
        db.FocusRooms.Add(room);
        db.FocusRoomSessions.Add(session);
        db.FocusRoomParticipants.Add(new FocusRoomParticipant(session.Id, user.Id));
        await db.SaveChangesAsync();
        db.FocusRoomMessages.AddRange(Enumerable.Range(1, 55)
            .Select(i => FocusRoomMessage.Chat(session.Id, user.Id, $"Message {i}")));
        await db.SaveChangesAsync();
        var service = new EfFocusRoomChatService(db);
        var first = await service.ListMessagesAsync(user.Id, room.Id, 0, null, 50, default);
        var next = await service.ListMessagesAsync(user.Id, room.Id, first[^1].Id, null, 50, default);
        Assert.Equal(50, first.Count);
        Assert.Equal(5, next.Count);
        Assert.True(first[^1].Id < next[0].Id);
        Assert.Equal(first.Select(x => x.Id).Order(), first.Select(x => x.Id));
        await transaction.RollbackAsync();
    }
}
