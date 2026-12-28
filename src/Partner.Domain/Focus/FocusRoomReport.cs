namespace Partner.Domain.Focus;

public sealed class FocusRoomReport
{
    private FocusRoomReport() { }

    public FocusRoomReport(Guid roomId, Guid sessionId, string reporterId, long? targetMessageId, string? targetUserId, FocusRoomReportReason reason, string? details)
    {
        if (roomId == Guid.Empty || sessionId == Guid.Empty) throw new ArgumentException("A room and session are required.");
        if (string.IsNullOrWhiteSpace(reporterId)) throw new ArgumentException("A reporter is required.", nameof(reporterId));
        if ((targetMessageId is null) == string.IsNullOrWhiteSpace(targetUserId)) throw new ArgumentException("Report either a message or a participant.");
        if (targetMessageId is <= 0) throw new ArgumentOutOfRangeException(nameof(targetMessageId));
        if (targetUserId == reporterId) throw new ArgumentException("You cannot report yourself.", nameof(targetUserId));
        var normalized = details?.Trim();
        if (normalized?.Length > 500) throw new ArgumentException("Report details cannot exceed 500 characters.", nameof(details));
        Id = Guid.CreateVersion7();
        RoomId = roomId;
        SessionId = sessionId;
        ReporterId = reporterId;
        TargetMessageId = targetMessageId;
        TargetUserId = string.IsNullOrWhiteSpace(targetUserId) ? null : targetUserId;
        Reason = reason;
        Details = string.IsNullOrWhiteSpace(normalized) ? null : normalized;
        Status = FocusRoomReportStatus.Pending;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid RoomId { get; private set; }
    public Guid SessionId { get; private set; }
    public string ReporterId { get; private set; } = string.Empty;
    public long? TargetMessageId { get; private set; }
    public string? TargetUserId { get; private set; }
    public FocusRoomReportReason Reason { get; private set; }
    public string? Details { get; private set; }
    public FocusRoomReportStatus Status { get; private set; }
    public string? ReviewedById { get; private set; }
    public FocusRoomReportDecision? Decision { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }

    public void Review(string reviewerId, FocusRoomReportDecision decision)
    {
        if (Status != FocusRoomReportStatus.Pending) throw new InvalidOperationException("This report has already been reviewed.");
        if (string.IsNullOrWhiteSpace(reviewerId)) throw new ArgumentException("A reviewer is required.", nameof(reviewerId));
        ReviewedById = reviewerId;
        Decision = decision;
        Status = decision == FocusRoomReportDecision.Dismiss ? FocusRoomReportStatus.Dismissed : FocusRoomReportStatus.ActionTaken;
        ReviewedAt = DateTimeOffset.UtcNow;
    }
}

public enum FocusRoomReportReason { Harassment, HateOrAbuse, SexualContent, Spam, Disruption, Other }
public enum FocusRoomReportStatus { Pending, Dismissed, ActionTaken }
public enum FocusRoomReportDecision { Dismiss, RemoveParticipant }
