namespace Partner.Domain.Focus;

public sealed class FocusRoomMessageOutbox
{
    private FocusRoomMessageOutbox() { }

    public FocusRoomMessageOutbox(Guid sessionId, long messageId)
    {
        if (sessionId == Guid.Empty) throw new ArgumentException("A room session is required.", nameof(sessionId));
        if (messageId <= 0) throw new ArgumentOutOfRangeException(nameof(messageId));
        SessionId = sessionId;
        MessageId = messageId;
        QueuedAt = DateTimeOffset.UtcNow;
        NextAttemptAt = QueuedAt;
    }

    public long Id { get; private set; }
    public Guid SessionId { get; private set; }
    public long MessageId { get; private set; }
    public DateTimeOffset QueuedAt { get; private set; }
    public DateTimeOffset NextAttemptAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public int Attempts { get; private set; }
    public string? LastError { get; private set; }

    public void MarkPublished()
    {
        PublishedAt = DateTimeOffset.UtcNow;
        LastError = null;
    }

    public void MarkFailed(string error)
    {
        Attempts++;
        var delaySeconds = Math.Min(60, Math.Pow(2, Math.Min(Attempts, 6)));
        NextAttemptAt = DateTimeOffset.UtcNow.AddSeconds(delaySeconds);
        LastError = string.IsNullOrWhiteSpace(error) ? "Realtime publish failed." : error[..Math.Min(error.Length, 400)];
    }
}
