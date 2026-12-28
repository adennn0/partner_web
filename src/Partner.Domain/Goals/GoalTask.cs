namespace Partner.Domain.Goals;

public sealed class GoalTask
{
    private GoalTask() { }
    public GoalTask(Guid goalId, string title)
    {
        if (goalId == Guid.Empty) throw new ArgumentException("A goal is required.", nameof(goalId));
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 160)
            throw new ArgumentException("Title must contain 1–160 characters.", nameof(title));
        Id = Guid.CreateVersion7();
        GoalId = goalId;
        Title = title.Trim();
        CreatedAt = DateTimeOffset.UtcNow;
    }
    public Guid Id { get; private set; }
    public Guid GoalId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public void Complete(DateTimeOffset now) => CompletedAt ??= now.ToUniversalTime();
}
