using Partner.Domain.Goals;
using Xunit;

namespace Partner.Domain.Tests;

public sealed class GoalStreakTests
{
    private static DateOnly Day(int day) => new(2026, 12, day);
    private const int Weekdays = (1 << 1) | (1 << 2) | (1 << 3) | (1 << 4) | (1 << 5);

    [Fact]
    public void RestDaysAndUnfinishedTodayDoNotBreakStreak()
    {
        var activity = new HashSet<DateOnly> { Day(18) };
        Assert.Equal(1, GoalStreakCalculator.Current(Day(18), Day(21), Weekdays, false, activity));
    }

    [Fact]
    public void WeeklyFlexAllowsOneMissButNotTwo()
    {
        var activity = new HashSet<DateOnly> { Day(14), Day(16) };
        Assert.Equal(2, GoalStreakCalculator.Current(Day(14), Day(17), Weekdays, true, activity));
        Assert.Equal(0, GoalStreakCalculator.Current(Day(14), Day(18), Weekdays, true, activity));
    }

    [Fact]
    public void FlexRenewsOnMonday()
    {
        var activity = new HashSet<DateOnly> { Day(17), Day(21), Day(23) };
        Assert.Equal(3, GoalStreakCalculator.Current(Day(17), Day(24), Weekdays, true, activity));
    }
}
