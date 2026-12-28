using Microsoft.EntityFrameworkCore;
using Partner.Application.Focus;
using Partner.Domain.Focus;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Focus;

public sealed class EfFocusTimerService(PartnerDbContext db) : IFocusTimerService
{
    private static readonly TimeSpan PresenceLease = TimeSpan.FromSeconds(90);

    public async Task<FocusTimerSnapshot> GetAsync(string userId, Guid roomId, CancellationToken cancellationToken)
    {
        var activeAfter = DateTimeOffset.UtcNow - PresenceLease;
        var participantId = await ActiveParticipantIdAsync(userId, roomId, activeAfter, cancellationToken);
        if (participantId == Guid.Empty) throw new KeyNotFoundException("Active room membership was not found.");
        var events = await db.FocusTimerEvents.AsNoTracking().Where(x => x.ParticipantId == participantId)
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        return FocusTimerReplay.Calculate(events, DateTimeOffset.UtcNow);
    }

    public async Task<FocusTimerSnapshot> ApplyAsync(string userId, Guid roomId, FocusTimerEventType action, Guid commandId, CancellationToken cancellationToken)
    {
        if (commandId == Guid.Empty) throw new ArgumentException("A command id is required.", nameof(commandId));
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        var room = await db.FocusRooms.FromSqlInterpolated($"SELECT * FROM partner.focus_rooms WHERE \"Id\" = {roomId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new KeyNotFoundException("Room was not found.");
        if (room.Status != FocusRoomStatus.Open) throw new KeyNotFoundException("Room is not open.");
        var activeAfter = DateTimeOffset.UtcNow - PresenceLease;
        var participantId = await ActiveParticipantIdAsync(userId, roomId, activeAfter, cancellationToken);
        if (participantId == Guid.Empty) throw new KeyNotFoundException("Active room membership was not found.");
        var participant = await db.FocusRoomParticipants.FromSqlInterpolated($"SELECT * FROM partner.focus_room_participants WHERE \"Id\" = {participantId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new KeyNotFoundException("Active room membership was not found.");
        if (!participant.IsActive || participant.LastSeenAt < DateTimeOffset.UtcNow - PresenceLease)
            throw new KeyNotFoundException("Active room membership was not found.");

        var events = await db.FocusTimerEvents.Where(x => x.ParticipantId == participantId)
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        var previous = events.SingleOrDefault(x => x.CommandId == commandId);
        if (previous is not null)
        {
            if (previous.Type != action) throw new ArgumentException("An idempotency key cannot be reused for a different timer action.");
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            return FocusTimerReplay.Calculate(events, DateTimeOffset.UtcNow);
        }

        ValidateTransition(events, action);
        var timerEvent = new FocusTimerEvent(participantId, commandId, action);
        db.FocusTimerEvents.Add(timerEvent);
        participant.Heartbeat();
        await db.SaveChangesAsync(cancellationToken);
        events.Add(timerEvent);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return FocusTimerReplay.Calculate(events, DateTimeOffset.UtcNow) with { EventApplied = true };
    }

    private async Task<Guid> ActiveParticipantIdAsync(string userId, Guid roomId, DateTimeOffset activeAfter, CancellationToken cancellationToken) =>
        await db.FocusRoomParticipants.AsNoTracking()
            .Where(x => x.UserId == userId && x.LeftAt == null && x.LastSeenAt >= activeAfter &&
                db.FocusRooms.Any(room => room.Id == roomId && room.Status == FocusRoomStatus.Open) &&
                db.FocusRoomSessions.Any(session => session.Id == x.SessionId && session.RoomId == roomId && session.EndedAt == null))
            .Select(x => x.Id).SingleOrDefaultAsync(cancellationToken);

    private static void ValidateTransition(IReadOnlyList<FocusTimerEvent> events, FocusTimerEventType action)
    {
        var current = FocusTimerReplay.Calculate(events, DateTimeOffset.UtcNow);
        var allowed = action switch
        {
            FocusTimerEventType.Started => !current.IsRunning && !current.IsPaused,
            FocusTimerEventType.Paused => current.IsRunning,
            FocusTimerEventType.Resumed => current.IsPaused,
            FocusTimerEventType.Completed => current.IsRunning || current.IsPaused,
            _ => false
        };
        if (!allowed) throw new ArgumentException("That timer action is not valid in the current state.");
    }

}
