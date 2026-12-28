using Partner.Domain.Focus;

namespace Partner.Application.Focus;

public sealed record CreateFocusRoomReportCommand(long? TargetMessageId, string? TargetUserId, FocusRoomReportReason Reason, string? Details);
public sealed record ReviewFocusRoomReportCommand(FocusRoomReportDecision Decision);
public sealed record FocusRoomReportView(Guid Id, Guid RoomId, string ReporterName, string? TargetName, string? MessageContent, FocusRoomReportReason Reason, string? Details, FocusRoomReportStatus Status, DateTimeOffset CreatedAt);
public sealed record ReviewFocusRoomReportResult(Guid SessionId, string? RemovedUserId);

public interface IFocusRoomSafetyService
{
    Task<Guid> ReportAsync(string userId, Guid roomId, CreateFocusRoomReportCommand command, CancellationToken cancellationToken);
    Task<IReadOnlyList<FocusRoomReportView>> ListReportsForOwnerAsync(string ownerId, Guid roomId, CancellationToken cancellationToken);
    Task<ReviewFocusRoomReportResult> ReviewReportAsync(string ownerId, Guid roomId, Guid reportId, ReviewFocusRoomReportCommand command, CancellationToken cancellationToken);
}
