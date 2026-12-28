namespace Partner.Domain.Accounts;

public sealed class UserProfile
{
    private UserProfile() { }

    public UserProfile(string userId, string timezone)
    {
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A user is required.", nameof(userId));
        UserId = userId;
        Timezone = NormalizeRequired(timezone, 100, nameof(timezone));
        Languages = [];
        Discoverable = false;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public string UserId { get; private set; } = string.Empty;
    public string? DisplayName { get; private set; }
    public string? Bio { get; private set; }
    public string[] Languages { get; private set; } = [];
    public string Timezone { get; private set; } = "UTC";
    public bool Discoverable { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Update(string? displayName, string? bio, IEnumerable<string>? languages, string timezone, bool discoverable)
    {
        if (displayName?.Trim().Length > 50) throw new ArgumentException("Display name cannot exceed 50 characters.", nameof(displayName));
        if (bio?.Length > 280) throw new ArgumentException("Bio cannot exceed 280 characters.", nameof(bio));
        var normalizedLanguages = (languages ?? []).Select(x => NormalizeRequired(x, 12, nameof(languages)).ToLowerInvariant()).Distinct().ToArray();
        if (normalizedLanguages.Length > 5) throw new ArgumentException("At most five languages can be listed.", nameof(languages));

        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
        Bio = string.IsNullOrWhiteSpace(bio) ? null : bio.Trim();
        Languages = normalizedLanguages;
        Timezone = NormalizeRequired(timezone, 100, nameof(timezone));
        Discoverable = discoverable;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static string NormalizeRequired(string? value, int maxLength, string parameterName)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength)
            throw new ArgumentException($"Value must contain 1–{maxLength} characters.", parameterName);
        return normalized;
    }
}

public sealed class MatchPreference
{
    private MatchPreference() { }
    public MatchPreference(string userId)
    {
        UserId = string.IsNullOrWhiteSpace(userId) ? throw new ArgumentException("A user is required.", nameof(userId)) : userId;
        Languages = [];
        Categories = [];
        WorkMode = MatchWorkMode.Any;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
    public string UserId { get; private set; } = string.Empty;
    public string[] Languages { get; private set; } = [];
    public string[] Categories { get; private set; } = [];
    public MatchWorkMode WorkMode { get; private set; }
    public bool ShareCategories { get; private set; }
    public MatchLevel Level { get; private set; }
    public DesiredLevel DesiredLevel { get; private set; }
    public int AvailabilityDays { get; private set; }
    public int AvailabilityStartHour { get; private set; } = 9;
    public int AvailabilityEndHour { get; private set; } = 17;
    public DateTimeOffset UpdatedAt { get; private set; }
    public void Update(IEnumerable<string>? languages, IEnumerable<string>? categories, MatchWorkMode workMode)
    {
        Languages = Normalize(languages, 5, 12);
        Categories = Normalize(categories, 12, 48);
        if (!Enum.IsDefined(workMode)) throw new ArgumentOutOfRangeException(nameof(workMode));
        WorkMode = workMode;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
    public void UpdateMatchingDetails(MatchLevel level, DesiredLevel desired, WeeklyAvailability availability, bool shareCategories = false)
    {
        if (!Enum.IsDefined(level) || !Enum.IsDefined(desired) || !availability.IsValid)
            throw new ArgumentException("Invalid matching preferences.");
        ShareCategories = shareCategories;
        Level = level;
        DesiredLevel = desired;
        AvailabilityDays = availability.Days;
        AvailabilityStartHour = availability.StartHour;
        AvailabilityEndHour = availability.EndHour;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
    private static string[] Normalize(IEnumerable<string>? values, int limit, int maxLength)
    {
        var result = (values ?? []).Select(x => x?.Trim().ToLowerInvariant() ?? string.Empty).Where(x => x.Length > 0).Distinct().ToArray();
        if (result.Length > limit || result.Any(x => x.Length > maxLength)) throw new ArgumentException("Preference list contains too many or too-long values.");
        return result;
    }
}

public enum MatchWorkMode { Any, Quiet, LightChat }

public enum MatchLevel { Unspecified, Beginner, Intermediate, Advanced }
public enum DesiredLevel { Any, Peer, MoreExperienced, LessExperienced }

public sealed record WeeklyAvailability(int Days, int StartHour, int EndHour)
{
    public bool IsValid => Days is >= 0 and <= 127 && StartHour is >= 0 and < 24 &&
        EndHour is > 0 and <= 24 && StartHour < EndHour;

    public static bool Overlaps(WeeklyAvailability first, string firstZone,
        WeeklyAvailability second, string secondZone, DateTimeOffset from)
    {
        if (!first.IsValid || !second.IsValid || first.Days == 0 || second.Days == 0) return false;
        try
        {
            var a = TimeZoneInfo.FindSystemTimeZoneById(firstZone);
            var b = TimeZoneInfo.FindSystemTimeZoneById(secondZone);
            // Sample the middle of each UTC hour across the next week.
            var start = new DateTimeOffset(from.UtcDateTime.Date, TimeSpan.Zero).AddHours(from.UtcDateTime.Hour);
            for (var i = 0; i < 672; i++)
            {
                var instant = start.AddMinutes(i * 15 + 7);
                if (instant < from) instant = instant.AddDays(7);
                if (Contains(first, TimeZoneInfo.ConvertTime(instant, a)) &&
                    Contains(second, TimeZoneInfo.ConvertTime(instant, b))) return true;
            }
        }
        catch (TimeZoneNotFoundException) { }
        catch (InvalidTimeZoneException) { }
        return false;
    }

    private static bool Contains(WeeklyAvailability window, DateTimeOffset local) =>
        (window.Days & (1 << (((int)local.DayOfWeek + 6) % 7))) != 0 &&
        local.Hour >= window.StartHour && local.Hour < window.EndHour;
}
