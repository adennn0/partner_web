namespace Partner.Domain.Accounts;

public sealed class GoalReminderPreference
{
    private GoalReminderPreference() { }
    public GoalReminderPreference(string userId, bool enabled, int intervalDays, TimeOnly reminderTime,
        TimeOnly quietStart, TimeOnly quietEnd, string timezone)
    {
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A user is required.");
        UserId = userId;
        Update(enabled, intervalDays, reminderTime, quietStart, quietEnd, timezone);
    }
    public string UserId { get; private set; } = string.Empty;
    public bool Enabled { get; private set; }
    public int IntervalDays { get; private set; }
    public TimeOnly ReminderTime { get; private set; }
    public TimeOnly QuietStart { get; private set; }
    public TimeOnly QuietEnd { get; private set; }
    public string Timezone { get; private set; } = "UTC";
    public DateTimeOffset? LastDismissedAt { get; private set; }

    public void Update(bool enabled, int intervalDays, TimeOnly reminderTime, TimeOnly quietStart, TimeOnly quietEnd, string timezone)
    {
        if (intervalDays is not (1 or 7)) throw new ArgumentException("Choose daily or weekly reminders.");
        if (quietStart == quietEnd) throw new ArgumentException("Quiet hours must have different start and end times.");
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(timezone, out _)) throw new ArgumentException("Choose a valid timezone.");
        if (enabled && IsQuiet(reminderTime, quietStart, quietEnd))
            throw new ArgumentException("Choose a reminder time outside quiet hours.");
        Enabled = enabled; IntervalDays = intervalDays; ReminderTime = reminderTime;
        QuietStart = quietStart; QuietEnd = quietEnd; Timezone = timezone;
    }

    public bool IsDue(DateTimeOffset now)
    {
        if (!Enabled || !TimeZoneInfo.TryFindSystemTimeZoneById(Timezone, out var zone)) return false;
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var time = TimeOnly.FromDateTime(local.DateTime);
        if (time < ReminderTime || IsQuiet(time, QuietStart, QuietEnd)) return false;
        if (LastDismissedAt is not { } last) return true;
        var lastDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(last, zone).DateTime);
        return DateOnly.FromDateTime(local.DateTime).DayNumber - lastDay.DayNumber >= IntervalDays;
    }

    public void Dismiss(DateTimeOffset now) => LastDismissedAt = now.ToUniversalTime();

    public static bool IsQuiet(TimeOnly time, TimeOnly start, TimeOnly end) =>
        start < end ? time >= start && time < end : time >= start || time < end;
}
