using System.Data;
using Microsoft.EntityFrameworkCore;
using Partner.Application.Focus;
using Partner.Domain.Focus;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Focus;

public sealed class EfFocusRoomService(PartnerDbContext db) : IFocusRoomService
{
    public async Task<IReadOnlyList<FocusRoomSummary>> ListOpenAsync(string userId, CancellationToken cancellationToken)
    {
        var activeAfter = DateTimeOffset.UtcNow.AddSeconds(-90);
        var rooms = await db.FocusRooms.AsNoTracking().Where(x => x.Status == FocusRoomStatus.Open)
            .OrderByDescending(x => x.CreatedAt).ToListAsync(cancellationToken);
        var roomIds = rooms.Select(x => x.Id).ToArray();
        var sessions = await db.FocusRoomSessions.AsNoTracking().Where(x => roomIds.Contains(x.RoomId) && x.EndedAt == null).ToListAsync(cancellationToken);
        var sessionIds = sessions.Select(x => x.Id).ToArray();
        var participants = await db.FocusRoomParticipants.AsNoTracking().Where(x => sessionIds.Contains(x.SessionId) && x.LeftAt == null && x.LastSeenAt >= activeAfter).ToListAsync(cancellationToken);
        return rooms.Select(room =>
        {
            var session = sessions.Single(x => x.RoomId == room.Id);
            var joined = participants.Any(x => x.SessionId == session.Id && x.UserId == userId);
            var count = participants.Count(x => x.SessionId == session.Id);
            return ToSummary(room, session, count, joined, room.OwnerId == userId);
        }).ToList();
    }

    public async Task<FocusRoomSummary> CreateAsync(string userId, CreateFocusRoomCommand command, CancellationToken cancellationToken)
    {
        var room = new FocusRoom(userId, command.Title, command.Purpose, command.Language, command.Capacity);
        var session = new FocusRoomSession(room.Id);
        db.FocusRooms.Add(room);
        db.FocusRoomSessions.Add(session);
        db.FocusRoomParticipants.Add(new FocusRoomParticipant(session.Id, userId));
        await db.SaveChangesAsync(cancellationToken);
        return ToSummary(room, session, 1, true, true);
    }

    public async Task<FocusRoomSummary> JoinAsync(string userId, Guid roomId, CancellationToken cancellationToken)
    {
        var activeAfter = DateTimeOffset.UtcNow.AddSeconds(-90);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var room = await db.FocusRooms.FromSqlInterpolated($"SELECT * FROM partner.focus_rooms WHERE \"Id\" = {roomId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new KeyNotFoundException("Room was not found.");
        if (room.Status != FocusRoomStatus.Open) throw new KeyNotFoundException("Room is not open.");
        var session = await db.FocusRoomSessions.SingleOrDefaultAsync(x => x.RoomId == roomId && x.EndedAt == null, cancellationToken)
            ?? throw new KeyNotFoundException("Room session is not active.");
        if (await db.FocusRoomParticipants.AnyAsync(x => x.SessionId == session.Id && x.UserId == userId && x.RemovedAt != null, cancellationToken))
            throw new ArgumentException("The room owner removed you from this session.");
        var existing = await db.FocusRoomParticipants.SingleOrDefaultAsync(x => x.SessionId == session.Id && x.UserId == userId && x.LeftAt == null, cancellationToken);
        if (existing is null || existing.LastSeenAt < activeAfter)
        {
            var count = await db.FocusRoomParticipants.CountAsync(x => x.SessionId == session.Id && x.LeftAt == null && x.LastSeenAt >= activeAfter, cancellationToken);
            if (count >= room.Capacity) throw new ArgumentException("Room is full.");
            if (existing is null)
            {
                existing = new FocusRoomParticipant(session.Id, userId);
                db.FocusRoomParticipants.Add(existing);
            }
        }
        existing.Heartbeat();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var participantCount = await db.FocusRoomParticipants.CountAsync(x => x.SessionId == session.Id && x.LeftAt == null && x.LastSeenAt >= DateTimeOffset.UtcNow.AddSeconds(-90), cancellationToken);
        return ToSummary(room, session, participantCount, true, room.OwnerId == userId);
    }

    public async Task HeartbeatAsync(string userId, Guid roomId, CancellationToken cancellationToken)
    {
        var activeAfter = DateTimeOffset.UtcNow.AddSeconds(-90);
        var participant = await db.FocusRoomParticipants.SingleOrDefaultAsync(x => x.UserId == userId && x.LeftAt == null && x.LastSeenAt >= activeAfter &&
            db.FocusRoomSessions.Any(session => session.Id == x.SessionId && session.RoomId == roomId && session.EndedAt == null), cancellationToken)
            ?? throw new KeyNotFoundException("Active room membership was not found.");
        participant.Heartbeat();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task LeaveAsync(string userId, Guid roomId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        _ = await db.FocusRooms.FromSqlInterpolated($"SELECT * FROM partner.focus_rooms WHERE \"Id\" = {roomId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new KeyNotFoundException("Room was not found.");
        var participant = await db.FocusRoomParticipants.SingleOrDefaultAsync(x => x.UserId == userId && x.LeftAt == null &&
            db.FocusRoomSessions.Any(session => session.Id == x.SessionId && session.RoomId == roomId), cancellationToken)
            ?? throw new KeyNotFoundException("Active room membership was not found.");
        await CompleteTimerAsync(participant, cancellationToken);
        participant.Leave();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task CloseAsync(string userId, Guid roomId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var room = await db.FocusRooms.FromSqlInterpolated($"SELECT * FROM partner.focus_rooms WHERE \"Id\" = {roomId} AND \"OwnerId\" = {userId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Room was not found.");
        room.Close();
        var session = await db.FocusRoomSessions.SingleOrDefaultAsync(x => x.RoomId == roomId && x.EndedAt == null, cancellationToken);
        if (session is not null)
        {
            session.Complete();
            var participants = await db.FocusRoomParticipants.Where(x => x.SessionId == session.Id && x.LeftAt == null).ToListAsync(cancellationToken);
            foreach (var participant in participants)
            {
                await CompleteTimerAsync(participant, cancellationToken);
                participant.Leave();
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static FocusRoomSummary ToSummary(FocusRoom room, FocusRoomSession session, int count, bool joined, bool createdByMe) =>
        new(room.Id, session.Id, room.Title, room.Purpose, room.Language, room.Capacity, count, joined, createdByMe, room.CreatedAt);

    private async Task CompleteTimerAsync(FocusRoomParticipant participant, CancellationToken cancellationToken)
    {
        var events = await db.FocusTimerEvents.AsNoTracking().Where(x => x.ParticipantId == participant.Id)
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        var snapshot = FocusTimerReplay.Calculate(events, DateTimeOffset.UtcNow);
        if (snapshot.IsRunning || snapshot.IsPaused)
            db.FocusTimerEvents.Add(new FocusTimerEvent(participant.Id, Guid.CreateVersion7(), FocusTimerEventType.Completed));
    }
}
