namespace Partner.Domain.Focus;

public sealed class FocusTimerEvent
{
    private FocusTimerEvent() { }

    public FocusTimerEvent(Guid participantId, Guid commandId, FocusTimerEventType type)
    {
        if (participantId == Guid.Empty) throw new ArgumentException("A participant is required.", nameof(participantId));
        if (commandId == Guid.Empty) throw new ArgumentException("A command id is required for idempotency.", nameof(commandId));
        Id = Guid.CreateVersion7();
        ParticipantId = participantId;
        CommandId = commandId;
        Type = type;
        OccurredAt = DateTimeOffset.UtcNow;
        PayloadVersion = 1;
    }

    public Guid Id { get; private set; }
    public Guid ParticipantId { get; private set; }
    public Guid CommandId { get; private set; }
    public FocusTimerEventType Type { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public int PayloadVersion { get; private set; }
}

public enum FocusTimerEventType { Started, Paused, Resumed, Completed }
