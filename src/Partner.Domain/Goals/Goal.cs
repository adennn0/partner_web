namespace Partner.Domain.Goals;

public sealed class Goal
{
    private Goal() { }

    public Goal(string ownerId, string title, string? description, string? categoryId, DateOnly? targetDate, string timezone)
    {
        if (string.IsNullOrWhiteSpace(ownerId)) throw new ArgumentException("An owner is required.", nameof(ownerId));
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 160) throw new ArgumentException("Title must contain 1–160 characters.", nameof(title));
        if (string.IsNullOrWhiteSpace(timezone) || timezone.Length > 100) throw new ArgumentException("A valid timezone is required.", nameof(timezone));
        if (description?.Length > 2000) throw new ArgumentException("Description cannot exceed 2,000 characters.", nameof(description));

        Id = Guid.CreateVersion7();
        OwnerId = ownerId;
        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        CategoryId = categoryId;
        TargetDate = targetDate;
        Timezone = timezone;
        Status = GoalStatus.Active;
        Visibility = GoalVisibility.Private;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }
    public string OwnerId { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string? CategoryId { get; private set; }
    public DateOnly? TargetDate { get; private set; }
    public string Timezone { get; private set; } = "UTC";
    public GoalStatus Status { get; private set; }
    public GoalVisibility Visibility { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void UpdateDetails(string title, string? description, DateOnly? targetDate)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 160) throw new ArgumentException("Title must contain 1–160 characters.", nameof(title));
        if (description?.Length > 2000) throw new ArgumentException("Description cannot exceed 2,000 characters.", nameof(description));
        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        TargetDate = targetDate;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void UpdateCategory(string? categoryId)
    {
        if (categoryId is not null && !GoalCategories.Contains(categoryId))
            throw new ArgumentException("Choose an available category.");
        CategoryId = categoryId;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Archive()
    {
        Status = GoalStatus.Archived;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

public enum GoalStatus { Active, Paused, Completed, Archived }
public enum GoalVisibility { Private, Connections, Public }
