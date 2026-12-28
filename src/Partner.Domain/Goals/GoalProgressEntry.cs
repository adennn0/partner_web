namespace Partner.Domain.Goals;

public sealed class GoalProgressEntry
{
    private GoalProgressEntry() { }

    public GoalProgressEntry(Guid goalMetricId, string userId, decimal value, DateTimeOffset occurredAt, string? note)
    {
        if (goalMetricId == Guid.Empty) throw new ArgumentException("A metric is required.", nameof(goalMetricId));
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A user is required.", nameof(userId));
        if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value), "Progress must be greater than zero.");
        if (note?.Length > 500) throw new ArgumentException("Note cannot exceed 500 characters.", nameof(note));
        Id = Guid.CreateVersion7();
        GoalMetricId = goalMetricId;
        UserId = userId;
        Value = value;
        OccurredAt = occurredAt;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid GoalMetricId { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public decimal Value { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public string? Note { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
