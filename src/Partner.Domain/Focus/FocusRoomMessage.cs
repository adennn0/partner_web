namespace Partner.Domain.Focus;

public sealed class FocusRoomMessage
{
    private FocusRoomMessage() { }

    private FocusRoomMessage(Guid sessionId, string senderId, string? recipientId, FocusRoomMessageKind kind, string content)
    {
        if (sessionId == Guid.Empty) throw new ArgumentException("A room session is required.", nameof(sessionId));
        if (string.IsNullOrWhiteSpace(senderId)) throw new ArgumentException("A sender is required.", nameof(senderId));
        if (recipientId is not null && string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient must be valid.", nameof(recipientId));
        if (recipientId == senderId) throw new ArgumentException("A participant cannot send an emote to themselves.", nameof(recipientId));
        if (string.IsNullOrWhiteSpace(content) || content.Length > 1000) throw new ArgumentException("Message content must contain 1–1000 characters.", nameof(content));
        Id = 0;
        SessionId = sessionId;
        SenderId = senderId;
        RecipientId = recipientId;
        Kind = kind;
        Content = content.Trim();
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public long Id { get; private set; }
    public Guid SessionId { get; private set; }
    public string SenderId { get; private set; } = string.Empty;
    public string? RecipientId { get; private set; }
    public FocusRoomMessageKind Kind { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    public static FocusRoomMessage Chat(Guid sessionId, string senderId, string content) =>
        new(sessionId, senderId, null, FocusRoomMessageKind.Chat, content);

    public static FocusRoomMessage Emote(Guid sessionId, string senderId, string recipientId, string emoteKey) =>
        new(sessionId, senderId, recipientId, FocusRoomMessageKind.Emote, emoteKey);
}

public enum FocusRoomMessageKind { Chat, Emote }
