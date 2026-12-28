using Microsoft.EntityFrameworkCore;
using Partner.Application.Focus;
using Partner.Domain.Accounts;
using Partner.Domain.Focus;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Focus;

public sealed class EfFocusRoomSafetyService(PartnerDbContext db) : IFocusRoomSafetyService
{
    public async Task<Guid> ReportAsync(string userId, Guid roomId, CreateFocusRoomReportCommand command, CancellationToken cancellationToken)
    {
        var activeAfter = DateTimeOffset.UtcNow.AddSeconds(-90);
        var sessionId = await (from session in db.FocusRoomSessions.AsNoTracking()
            join participant in db.FocusRoomParticipants.AsNoTracking() on session.Id equals participant.SessionId
            where session.RoomId == roomId && session.EndedAt == null && participant.UserId == userId && participant.LeftAt == null && participant.LastSeenAt >= activeAfter
            select session.Id).SingleOrDefaultAsync(cancellationToken);
        if (sessionId == Guid.Empty) throw new KeyNotFoundException("An active room membership is required to report.");
        if (!Enum.IsDefined(command.Reason)) throw new ArgumentException("Choose a supported report reason.", nameof(command));

        if (command.TargetMessageId is long messageId)
        {
            var message = await db.FocusRoomMessages.AsNoTracking().SingleOrDefaultAsync(x => x.Id == messageId && x.SessionId == sessionId, cancellationToken)
                ?? throw new KeyNotFoundException("The reported message was not found in this room.");
            if (message.SenderId == userId || (message.Kind == FocusRoomMessageKind.Emote && message.RecipientId != userId))
                throw new ArgumentException("You can only report a message visible to you that was sent by someone else.");
            if (await db.FocusRoomReports.AnyAsync(x => x.ReporterId == userId && x.TargetMessageId == messageId, cancellationToken))
                throw new ArgumentException("You have already reported this message.");
        }
        else if (!string.IsNullOrWhiteSpace(command.TargetUserId))
        {
            if (command.TargetUserId == userId) throw new ArgumentException("You cannot report yourself.");
            var targetIsParticipant = await db.FocusRoomParticipants.AnyAsync(x => x.SessionId == sessionId && x.UserId == command.TargetUserId, cancellationToken);
            if (!targetIsParticipant) throw new KeyNotFoundException("The reported participant was not in this room.");
            if (await db.FocusRoomReports.AnyAsync(x => x.ReporterId == userId && x.SessionId == sessionId && x.TargetUserId == command.TargetUserId, cancellationToken))
                throw new ArgumentException("You have already reported this participant in this room.");
        }

        var report = new FocusRoomReport(roomId, sessionId, userId, command.TargetMessageId, command.TargetUserId, command.Reason, command.Details);
        db.FocusRoomReports.Add(report);
        await db.SaveChangesAsync(cancellationToken);
        return report.Id;
    }

    public async Task<IReadOnlyList<FocusRoomReportView>> ListReportsForOwnerAsync(string ownerId, Guid roomId, CancellationToken cancellationToken)
    {
        var room = await db.FocusRooms.AsNoTracking().SingleOrDefaultAsync(x => x.Id == roomId && x.OwnerId == ownerId, cancellationToken)
            ?? throw new KeyNotFoundException("Only the room owner can view its reports.");
        var reports = await db.FocusRoomReports.AsNoTracking().Where(x => x.RoomId == room.Id)
            .OrderBy(x => x.Status).ThenByDescending(x => x.CreatedAt).ToListAsync(cancellationToken);
        var messageIds = reports.Where(x => x.TargetMessageId.HasValue).Select(x => x.TargetMessageId!.Value).ToArray();
        var messages = await db.FocusRoomMessages.AsNoTracking().Where(x => messageIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
        var userIds = reports.Select(x => x.ReporterId)
            .Concat(reports.Where(x => x.TargetUserId is not null).Select(x => x.TargetUserId!))
            .Concat(messages.Values.Select(x => x.SenderId)).Distinct().ToArray();
        var profiles = await db.UserProfiles.AsNoTracking().Where(x => userIds.Contains(x.UserId))
            .ToDictionaryAsync(x => x.UserId, x => x.DisplayName, cancellationToken);

        return reports.Select(report =>
        {
            messages.TryGetValue(report.TargetMessageId ?? 0, out var message);
            var targetId = report.TargetUserId ?? message?.SenderId;
            return new FocusRoomReportView(report.Id, roomId, profiles.GetValueOrDefault(report.ReporterId) ?? "Room participant",
                targetId is null ? null : profiles.GetValueOrDefault(targetId) ?? "Room participant", message?.Content,
                report.Reason, report.Details, report.Status, report.CreatedAt);
        }).ToList();
    }

    public async Task<ReviewFocusRoomReportResult> ReviewReportAsync(string ownerId, Guid roomId, Guid reportId, ReviewFocusRoomReportCommand command, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(command.Decision)) throw new ArgumentException("Choose a supported moderation action.", nameof(command));
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.FocusRooms.FromSqlInterpolated($"SELECT * FROM partner.focus_rooms WHERE \"Id\" = {roomId} AND \"OwnerId\" = {ownerId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new KeyNotFoundException("Only the room owner can review reports.");
        var report = await db.FocusRoomReports.FromSqlInterpolated($"SELECT * FROM partner.focus_room_reports WHERE \"Id\" = {reportId} AND \"RoomId\" = {roomId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken) ?? throw new KeyNotFoundException("The report was not found.");
        if (report.Status != FocusRoomReportStatus.Pending) throw new ArgumentException("This report has already been reviewed.");

        string? removedUserId = null;
        if (command.Decision == FocusRoomReportDecision.RemoveParticipant)
        {
            removedUserId = report.TargetUserId;
            if (removedUserId is null && report.TargetMessageId is long messageId)
                removedUserId = await db.FocusRoomMessages.Where(x => x.Id == messageId).Select(x => x.SenderId).SingleOrDefaultAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(removedUserId) || removedUserId == ownerId)
                throw new ArgumentException("The room owner cannot be removed through a report action.");
            var participant = await db.FocusRoomParticipants.Where(x => x.SessionId == report.SessionId && x.UserId == removedUserId)
                .OrderByDescending(x => x.JoinedAt).FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("The reported participant is not part of this room session.");
            if (participant.LeftAt is null)
                await CompleteTimerAsync(participant.Id, cancellationToken);
            participant.RemoveByOwner(ownerId);
        }

        report.Review(ownerId, command.Decision);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ReviewFocusRoomReportResult(report.SessionId, removedUserId);
    }

    private async Task CompleteTimerAsync(Guid participantId, CancellationToken cancellationToken)
    {
        var events = await db.FocusTimerEvents.AsNoTracking().Where(x => x.ParticipantId == participantId)
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        var snapshot = FocusTimerReplay.Calculate(events, DateTimeOffset.UtcNow);
        if (snapshot.IsRunning || snapshot.IsPaused)
            db.FocusTimerEvents.Add(new FocusTimerEvent(participantId, Guid.CreateVersion7(), FocusTimerEventType.Completed));
    }
}
