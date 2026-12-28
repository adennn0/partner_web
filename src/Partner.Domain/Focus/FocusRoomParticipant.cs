namespace Partner.Domain.Focus;

public sealed class FocusRoomParticipant
{
    private FocusRoomParticipant() { }
    public FocusRoomParticipant(Guid sessionId, string userId)
    {
        if (sessionId == Guid.Empty) throw new ArgumentException("A session is required.", nameof(sessionId));
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A user is required.", nameof(userId));
        Id = Guid.CreateVersion7();
        SessionId = sessionId;
        UserId = userId;
        JoinedAt = DateTimeOffset.UtcNow;
        LastSeenAt = JoinedAt;
    }
    public Guid Id { get; private set; }
    public Guid SessionId { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public DateTimeOffset JoinedAt { get; private set; }
    public DateTimeOffset LastSeenAt { get; private set; }
    public DateTimeOffset? LeftAt { get; private set; }
    public DateTimeOffset? RemovedAt { get; private set; }
    public string? RemovedByUserId { get; private set; }
    public bool IsActive => LeftAt is null;
    public void Heartbeat() { if (LeftAt is null) LastSeenAt = DateTimeOffset.UtcNow; }
    public void Leave() => LeftAt ??= DateTimeOffset.UtcNow;
    public void RemoveByOwner(string ownerId)
    {
        if (string.IsNullOrWhiteSpace(ownerId)) throw new ArgumentException("An owner is required.", nameof(ownerId));
        RemovedByUserId = ownerId;
        RemovedAt = DateTimeOffset.UtcNow;
        LeftAt ??= RemovedAt;
    }
}
