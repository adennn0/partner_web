using Partner.Domain.Accounts;

namespace Partner.Application.Accounts;

public sealed record UpdateGoalReminderCommand(bool Enabled, int IntervalDays, TimeOnly ReminderTime,
    TimeOnly QuietStart, TimeOnly QuietEnd, string Timezone);
public sealed record GoalReminderView(bool Enabled, int IntervalDays, TimeOnly ReminderTime,
    TimeOnly QuietStart, TimeOnly QuietEnd, string Timezone, bool Due);
public interface IGoalReminderService
{
    Task<GoalReminderView> GetAsync(string userId, string? defaultTimezone, CancellationToken ct);
    Task<GoalReminderView> UpdateAsync(string userId, UpdateGoalReminderCommand command, CancellationToken ct);
    Task<GoalReminderView> DismissAsync(string userId, CancellationToken ct);
}
