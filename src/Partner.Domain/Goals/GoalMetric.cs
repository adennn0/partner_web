namespace Partner.Domain.Goals;

public sealed class GoalMetric
{
    private GoalMetric() { }

    public GoalMetric(Guid goalId, MetricType type, string unit, decimal? targetValue = null)
    {
        if (goalId == Guid.Empty) throw new ArgumentException("A goal is required.", nameof(goalId));
        if (string.IsNullOrWhiteSpace(unit) || unit.Trim().Length > 32) throw new ArgumentException("A unit code is required.", nameof(unit));
        if (targetValue is <= 0) throw new ArgumentOutOfRangeException(nameof(targetValue), "A target must be greater than zero.");
        if (!Enum.IsDefined(type)) throw new ArgumentException("Choose a valid measure type.", nameof(type));
        if (type == MetricType.Milestone && targetValue is not null and not 1)
            throw new ArgumentException("A milestone target must be one.", nameof(targetValue));
        if (type == MetricType.Level && targetValue is not null && decimal.Truncate(targetValue.Value) != targetValue.Value)
            throw new ArgumentException("A level target must be a whole number.", nameof(targetValue));
        Id = Guid.CreateVersion7();
        GoalId = goalId;
        Type = type;
        Unit = unit.Trim();
        TargetValue = type == MetricType.Milestone ? 1 : targetValue;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid GoalId { get; private set; }
    public MetricType Type { get; private set; }
    public string Unit { get; private set; } = string.Empty;
    public decimal? TargetValue { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public void ValidateProgress(decimal value)
    {
        if (value <= 0 || Type == MetricType.Milestone && value != 1)
            throw new ArgumentException("Enter a positive value, or one for a milestone.", nameof(value));
        if (Type == MetricType.Level && decimal.Truncate(value) != value)
            throw new ArgumentException("A level must be a whole number.", nameof(value));
    }
}

public enum MetricType { Duration, Count, Distance, Level, Milestone, Frequency }
