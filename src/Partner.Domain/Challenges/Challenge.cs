namespace Partner.Domain.Challenges;

public sealed class Challenge
{
    private Challenge() { }

    public Challenge(string createdBy, string title, string? description, Guid? goalId, decimal targetValue, string metricUnit,
        ChallengeType type, DateTimeOffset startsAt, DateTimeOffset endsAt, string timezone,
        bool allowLateJoin, ChallengeVisibility visibility, string? category = null, int capacity = 10)
    {
        if (string.IsNullOrWhiteSpace(createdBy)) throw new ArgumentException("A creator is required.", nameof(createdBy));
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 120) throw new ArgumentException("Title must contain 1–120 characters.", nameof(title));
        if (description?.Length > 800) throw new ArgumentException("Description cannot exceed 800 characters.", nameof(description));
        if (targetValue <= 0) throw new ArgumentOutOfRangeException(nameof(targetValue), "Challenge target must be greater than zero.");
        if (string.IsNullOrWhiteSpace(metricUnit) || metricUnit.Trim().Length > 32) throw new ArgumentException("Metric unit must contain 1–32 characters.", nameof(metricUnit));
        if (endsAt <= startsAt) throw new ArgumentException("Challenge end must be after its start.", nameof(endsAt));
        if (string.IsNullOrWhiteSpace(timezone) || timezone.Length > 100) throw new ArgumentException("A timezone is required.", nameof(timezone));
        if (capacity is < 2 or > 100 || type == ChallengeType.Private && capacity != 2) throw new ArgumentException("Choose a valid participant capacity.", nameof(capacity));

        Id = Guid.CreateVersion7(); CreatedBy = createdBy; Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(); GoalId = goalId;
        TargetValue = targetValue; MetricUnit = metricUnit.Trim();
        Type = type; StartsAt = startsAt.ToUniversalTime(); EndsAt = endsAt.ToUniversalTime(); Timezone = timezone.Trim();
        AllowLateJoin = allowLateJoin; Visibility = visibility; Status = ChallengeStatus.Scheduled;
        Capacity = capacity;
        Category = category is "fitness" or "learning" or "language" or "creative" or "career" or "wellbeing" or "social" ? category : "other";
        CreatedAt = DateTimeOffset.UtcNow; UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }
    public string CreatedBy { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public Guid? GoalId { get; private set; }
    public string Category { get; private set; } = "other";
    public int Capacity { get; private set; } = 10;
    public decimal TargetValue { get; private set; }
    public string MetricUnit { get; private set; } = string.Empty;
    public ChallengeType Type { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public string Timezone { get; private set; } = "UTC";
    public bool AllowLateJoin { get; private set; }
    public ChallengeVisibility Visibility { get; private set; }
    public ChallengeStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public ChallengeStatus StatusAt(DateTimeOffset now) =>
        Status is ChallengeStatus.Cancelled or ChallengeStatus.Completed ? Status :
        now < StartsAt ? ChallengeStatus.Scheduled : now < EndsAt ? ChallengeStatus.Active : ChallengeStatus.Completed;

    public void Cancel(DateTimeOffset now)
    {
        if (StatusAt(now) == ChallengeStatus.Cancelled) return;
        if (StatusAt(now) == ChallengeStatus.Completed) throw new InvalidOperationException("This challenge has ended.");
        Status = ChallengeStatus.Cancelled; UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void UpdateDetails(string title, string? description, int capacity)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 120 || description?.Length > 800)
            throw new ArgumentException("Enter a title of up to 120 characters and a description of up to 800.");
        if (capacity is < 2 or > 100 || Type == ChallengeType.Private && capacity != 2)
            throw new ArgumentException("Choose a valid capacity.");
        Title = title.Trim(); Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Capacity = capacity; UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void TransferOwnership(string newOwnerId)
    {
        if (string.IsNullOrWhiteSpace(newOwnerId)) throw new ArgumentException("A new owner is required.", nameof(newOwnerId));
        if (CreatedBy == newOwnerId) return;
        CreatedBy = newOwnerId;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void RefreshLifecycle(DateTimeOffset now)
    {
        if (Status is ChallengeStatus.Cancelled or ChallengeStatus.Completed) return;
        Status = StatusAt(now);
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

public enum ChallengeType { Private, Group }
public enum ChallengeVisibility { ParticipantsOnly, Connections }
public enum ChallengeStatus { Scheduled, Active, Completed, Cancelled }
