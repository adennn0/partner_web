namespace Partner.Domain.Goals;

public sealed class GoalStreakPlan
{
    private GoalStreakPlan() { }
    public GoalStreakPlan(Guid goalId, bool enabled, int daysMask, bool weeklyFlex, DateOnly startsOn)
    {
        if (goalId == Guid.Empty) throw new ArgumentException("A goal is required.");
        GoalId = goalId;
        Update(enabled, daysMask, weeklyFlex, startsOn);
    }
    public Guid GoalId { get; private set; }
    public bool Enabled { get; private set; }
    public int DaysMask { get; private set; }
    public bool WeeklyFlex { get; private set; }
    public DateOnly StartsOn { get; private set; }
    public void Update(bool enabled, int daysMask, bool weeklyFlex, DateOnly startsOn)
    {
        if (daysMask is < 1 or > 127) throw new ArgumentException("Choose at least one planned day.");
        if (Enabled != enabled || DaysMask != daysMask || WeeklyFlex != weeklyFlex)
            StartsOn = startsOn;
        Enabled = enabled;
        DaysMask = daysMask;
        WeeklyFlex = weeklyFlex;
    }
}

public static class GoalStreakCalculator
{
    public static int Current(DateOnly start, DateOnly today, int daysMask, bool weeklyFlex, IReadOnlySet<DateOnly> activity)
    {
        if (start > today) return 0;
        var count = 0;
        var usedFlex = false;
        for (var day = start; day <= today; day = day.AddDays(1))
        {
            if (day.DayOfWeek == DayOfWeek.Monday) usedFlex = false;
            if ((daysMask & (1 << (int)day.DayOfWeek)) == 0) continue;
            if (activity.Contains(day)) { count++; continue; }
            if (day == today) continue;
            if (weeklyFlex && !usedFlex) { usedFlex = true; continue; }
            count = 0;
        }
        return count;
    }
}
