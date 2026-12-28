namespace Partner.Application.Focus;

public sealed record CreateFocusRoomCommand(string Title, string Purpose, string Language, int Capacity);
public sealed record FocusRoomSummary(Guid Id, Guid SessionId, string Title, string Purpose, string Language, int Capacity, int ParticipantCount, bool JoinedByMe, bool CreatedByMe, DateTimeOffset CreatedAt);

public interface IFocusRoomService
{
    Task<IReadOnlyList<FocusRoomSummary>> ListOpenAsync(string userId, CancellationToken cancellationToken);
    Task<FocusRoomSummary> CreateAsync(string userId, CreateFocusRoomCommand command, CancellationToken cancellationToken);
    Task<FocusRoomSummary> JoinAsync(string userId, Guid roomId, CancellationToken cancellationToken);
    Task HeartbeatAsync(string userId, Guid roomId, CancellationToken cancellationToken);
    Task LeaveAsync(string userId, Guid roomId, CancellationToken cancellationToken);
    Task CloseAsync(string userId, Guid roomId, CancellationToken cancellationToken);
}
