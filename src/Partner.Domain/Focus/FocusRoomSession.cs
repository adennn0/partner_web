namespace Partner.Domain.Focus;

public sealed class FocusRoomSession
{
    private FocusRoomSession() { }
    public FocusRoomSession(Guid roomId)
    {
        if (roomId == Guid.Empty) throw new ArgumentException("A room is required.", nameof(roomId));
        Id = Guid.CreateVersion7();
        RoomId = roomId;
        StartedAt = DateTimeOffset.UtcNow;
    }
    public Guid Id { get; private set; }
    public Guid RoomId { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? EndedAt { get; private set; }
    public bool IsLive => EndedAt is null;
    public void Complete() => EndedAt ??= DateTimeOffset.UtcNow;
}
