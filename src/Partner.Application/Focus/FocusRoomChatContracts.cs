using Partner.Domain.Focus;

namespace Partner.Application.Focus;

public sealed record FocusRoomParticipantView(string UserId, string? DisplayName);
public sealed record FocusRoomMessageView(long Id, string SenderId, string SenderName, string? RecipientId, string? RecipientName, FocusRoomMessageKind Kind, string Content, DateTimeOffset CreatedAt);
public sealed record SendFocusRoomMessageCommand(string Content);
public sealed record SendFocusRoomEmoteCommand(string RecipientId, string EmoteKey);
public sealed record FocusRoomMuteView(DateTimeOffset? MutedAt);

public interface IFocusRoomChatService
{
    Task<Guid> GetActiveSessionIdAsync(string userId, Guid roomId, CancellationToken cancellationToken);
    Task<IReadOnlyList<FocusRoomParticipantView>> ListParticipantsAsync(string userId, Guid roomId, CancellationToken cancellationToken);
    Task<IReadOnlyList<FocusRoomMessageView>> ListMessagesAsync(string userId, Guid roomId, long? afterId, long? beforeId, int take, CancellationToken cancellationToken);
    Task<FocusRoomMuteView> GetMuteAsync(string userId, Guid roomId, CancellationToken cancellationToken);
    Task<FocusRoomMuteView> SetMuteAsync(string userId, Guid roomId, bool muted, CancellationToken cancellationToken);
    Task<FocusRoomMessageView> SendMessageAsync(string userId, Guid roomId, SendFocusRoomMessageCommand command, CancellationToken cancellationToken);
    Task<FocusRoomMessageView> SendEmoteAsync(string userId, Guid roomId, SendFocusRoomEmoteCommand command, CancellationToken cancellationToken);
}
