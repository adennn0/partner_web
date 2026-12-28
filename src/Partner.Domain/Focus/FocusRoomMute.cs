namespace Partner.Domain.Focus;

public sealed class FocusRoomMute
{
    private FocusRoomMute() { }

    public FocusRoomMute(string userId, Guid roomId)
    {
        UserId = userId;
        RoomId = roomId;
        MutedAt = DateTimeOffset.UtcNow;
    }

    public string UserId { get; private set; } = string.Empty;
    public Guid RoomId { get; private set; }
    public DateTimeOffset MutedAt { get; private set; }
}
