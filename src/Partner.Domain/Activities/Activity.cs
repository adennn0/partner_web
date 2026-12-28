using Partner.Domain.Goals;

namespace Partner.Domain.Activities;

public sealed class Activity
{
    private Activity() { }

    public Activity(string ownerId, string title, string? description, string categoryId,
        ActivityFormat format, DateTimeOffset startsAt, DateTimeOffset endsAt, string timezone,
        string? city, string? area, string? privateJoinDetails, ActivityJoinPolicy joinPolicy, int capacity)
    {
        Validate(ownerId, title, description, categoryId, format, startsAt, endsAt, timezone,
            city, area, privateJoinDetails, joinPolicy, capacity);
        Id = Guid.CreateVersion7();
        OwnerId = ownerId;
        Title = title.Trim();
        Description = Clean(description);
        CategoryId = categoryId;
        Format = format;
        StartsAt = startsAt.ToUniversalTime();
        EndsAt = endsAt.ToUniversalTime();
        Timezone = timezone.Trim();
        City = Clean(city);
        Area = Clean(area);
        PrivateJoinDetails = Clean(privateJoinDetails);
        JoinPolicy = joinPolicy;
        Capacity = capacity;
        Status = ActivityStatus.Scheduled;
        CreatedAt = UpdatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public string OwnerId { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string CategoryId { get; private set; } = string.Empty;
    public ActivityFormat Format { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public string Timezone { get; private set; } = "UTC";
    public string? City { get; private set; }
    public string? Area { get; private set; }
    public string? PrivateJoinDetails { get; private set; }
    public ActivityJoinPolicy JoinPolicy { get; private set; }
    public int Capacity { get; private set; }
    public ActivityStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Update(string title, string? description, string categoryId, ActivityFormat format,
        DateTimeOffset startsAt, DateTimeOffset endsAt, string timezone, string? city, string? area,
        string? privateJoinDetails, ActivityJoinPolicy joinPolicy, int capacity, int activeParticipants)
    {
        if (Status != ActivityStatus.Scheduled || StartsAt <= DateTimeOffset.UtcNow)
            throw new InvalidOperationException("An activity can only be edited before it starts.");
        Validate(OwnerId, title, description, categoryId, format, startsAt, endsAt, timezone,
            city, area, privateJoinDetails, joinPolicy, capacity);
        if (capacity < activeParticipants) throw new ArgumentException("Capacity cannot be lower than the current participant count.");
        Title = title.Trim(); Description = Clean(description); CategoryId = categoryId; Format = format;
        StartsAt = startsAt.ToUniversalTime(); EndsAt = endsAt.ToUniversalTime(); Timezone = timezone.Trim();
        City = Clean(city); Area = Clean(area); PrivateJoinDetails = Clean(privateJoinDetails);
        JoinPolicy = joinPolicy; Capacity = capacity; UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status == ActivityStatus.Cancelled) return;
        if (StatusAt(now) == ActivityStatus.Completed) throw new InvalidOperationException("This activity has ended.");
        Status = ActivityStatus.Cancelled;
        PrivateJoinDetails = null;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void ClearPrivateJoinDetails()
    {
        PrivateJoinDetails = null;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public ActivityStatus StatusAt(DateTimeOffset now) => Status == ActivityStatus.Cancelled
        ? ActivityStatus.Cancelled
        : now >= EndsAt ? ActivityStatus.Completed : ActivityStatus.Scheduled;

    private static void Validate(string ownerId, string title, string? description, string categoryId,
        ActivityFormat format, DateTimeOffset startsAt, DateTimeOffset endsAt, string timezone,
        string? city, string? area, string? privateJoinDetails, ActivityJoinPolicy joinPolicy, int capacity)
    {
        if (string.IsNullOrWhiteSpace(ownerId)) throw new ArgumentException("An activity owner is required.", nameof(ownerId));
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 120) throw new ArgumentException("Title must contain 1–120 characters.", nameof(title));
        if (description?.Length > 1000) throw new ArgumentException("Description cannot exceed 1,000 characters.", nameof(description));
        if (!GoalCategories.Contains(categoryId)) throw new ArgumentException("Choose an available category.", nameof(categoryId));
        if (!Enum.IsDefined(format) || !Enum.IsDefined(joinPolicy)) throw new ArgumentException("Choose a valid activity format and join policy.");
        if (startsAt <= DateTimeOffset.UtcNow || endsAt <= startsAt || endsAt - startsAt > TimeSpan.FromDays(7))
            throw new ArgumentException("Choose a future start and an end within seven days of the start.");
        if (string.IsNullOrWhiteSpace(timezone) || timezone.Length > 100) throw new ArgumentException("A valid timezone is required.", nameof(timezone));
        try { _ = TimeZoneInfo.FindSystemTimeZoneById(timezone); }
        catch (TimeZoneNotFoundException) { throw new ArgumentException("Choose a supported timezone.", nameof(timezone)); }
        catch (InvalidTimeZoneException) { throw new ArgumentException("Choose a supported timezone.", nameof(timezone)); }
        if (city?.Length > 100 || area?.Length > 100 || privateJoinDetails?.Length > 1000)
            throw new ArgumentException("Location or meeting details are too long.");
        if (format == ActivityFormat.InPerson && string.IsNullOrWhiteSpace(city))
            throw new ArgumentException("Choose a city for an in-person activity.");
        if (format == ActivityFormat.Online && (!string.IsNullOrWhiteSpace(city) || !string.IsNullOrWhiteSpace(area)))
            throw new ArgumentException("Online activities do not use a city or area.");
        if (capacity is < 2 or > 100) throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be between 2 and 100, including the host.");
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public enum ActivityFormat { Online, InPerson }
public enum ActivityJoinPolicy { Open, Approval }
public enum ActivityStatus { Scheduled, Cancelled, Completed }
