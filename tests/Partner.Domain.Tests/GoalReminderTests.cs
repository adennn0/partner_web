using Partner.Domain.Accounts;
using Xunit;

namespace Partner.Domain.Tests;

public sealed class GoalReminderTests
{
    [Fact]
    public void QuietHoursCanCrossMidnight()
    {
        Assert.True(GoalReminderPreference.IsQuiet(new(23, 0), new(22, 0), new(8, 0)));
        Assert.True(GoalReminderPreference.IsQuiet(new(7, 0), new(22, 0), new(8, 0)));
        Assert.False(GoalReminderPreference.IsQuiet(new(8, 0), new(22, 0), new(8, 0)));
    }

    [Fact]
    public void ReminderRespectsScheduleAndDismissal()
    {
        var preference = new GoalReminderPreference("user", true, 7, new(18, 0), new(22, 0), new(8, 0), "UTC");
        var day = new DateTimeOffset(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);
        Assert.False(preference.IsDue(day.AddMinutes(-1)));
        Assert.True(preference.IsDue(day));
        Assert.False(preference.IsDue(day.AddHours(4)));
        preference.Dismiss(day);
        Assert.False(preference.IsDue(day.AddDays(6)));
        Assert.True(preference.IsDue(day.AddDays(7)));
    }

    [Fact]
    public void RejectsReminderDuringQuietHours() =>
        Assert.Throws<ArgumentException>(() => new GoalReminderPreference("user", true, 1, new(23, 0), new(22, 0), new(8, 0), "UTC"));
}
