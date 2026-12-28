using Microsoft.EntityFrameworkCore;
using Partner.Application.Accounts;
using Partner.Domain.Accounts;
using Partner.Domain.Goals;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Accounts;

public sealed class EfGoalReminderService(PartnerDbContext db) : IGoalReminderService
{
    public async Task<GoalReminderView> GetAsync(string userId, string? defaultTimezone, CancellationToken ct)
    {
        var preference = await db.GoalReminderPreferences.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if (preference is null)
        {
            var zone = !string.IsNullOrWhiteSpace(defaultTimezone) && TimeZoneInfo.TryFindSystemTimeZoneById(defaultTimezone, out _)
                ? defaultTimezone : "UTC";
            return new(false, 1, new(18, 0), new(22, 0), new(8, 0), zone, false);
        }
        return await ViewAsync(preference, ct);
    }

    public async Task<GoalReminderView> UpdateAsync(string userId, UpdateGoalReminderCommand command, CancellationToken ct)
    {
        var preference = await db.GoalReminderPreferences.SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if (preference is null)
        {
            preference = new GoalReminderPreference(userId, command.Enabled, command.IntervalDays, command.ReminderTime,
                command.QuietStart, command.QuietEnd, command.Timezone);
            db.GoalReminderPreferences.Add(preference);
        }
        else preference.Update(command.Enabled, command.IntervalDays, command.ReminderTime,
            command.QuietStart, command.QuietEnd, command.Timezone);
        await db.SaveChangesAsync(ct);
        return await ViewAsync(preference, ct);
    }

    public async Task<GoalReminderView> DismissAsync(string userId, CancellationToken ct)
    {
        var preference = await db.GoalReminderPreferences.SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if (preference is null) return await GetAsync(userId, null, ct);
        var now = DateTimeOffset.UtcNow;
        if (preference.IsDue(now))
        {
            preference.Dismiss(now);
            await db.SaveChangesAsync(ct);
        }
        return await ViewAsync(preference, ct);
    }

    private async Task<GoalReminderView> ViewAsync(GoalReminderPreference preference, CancellationToken ct)
    {
        var due = preference.IsDue(DateTimeOffset.UtcNow) &&
            await db.Goals.AnyAsync(x => x.OwnerId == preference.UserId && x.Status == GoalStatus.Active, ct);
        return new(preference.Enabled, preference.IntervalDays, preference.ReminderTime,
            preference.QuietStart, preference.QuietEnd, preference.Timezone, due);
    }
}
