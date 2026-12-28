using Microsoft.EntityFrameworkCore;
using Partner.Application.Goals;
using Partner.Domain.Goals;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Goals;

public sealed class EfGoalService(PartnerDbContext db) : IGoalService
{
    public async Task<GoalCategorySuggestionView> SuggestCategoryAsync(string ownerId, SuggestGoalCategoryCommand command, CancellationToken ct)
    {
        var suggestion = new GoalCategorySuggestion(ownerId, command.Label, command.ParentId);
        var normalized = suggestion.Label.ToLowerInvariant();
        var existing = await db.GoalCategorySuggestions.AsNoTracking().FirstOrDefaultAsync(x =>
            x.UserId == ownerId && x.ParentId == suggestion.ParentId &&
            x.Status == CategorySuggestionStatus.Pending && x.Label.ToLower() == normalized, ct);
        if (existing is not null) return SuggestionView(existing);
        db.GoalCategorySuggestions.Add(suggestion);
        await db.SaveChangesAsync(ct);
        return SuggestionView(suggestion);
    }

    public async Task<GoalCategorySuggestionPage> ListCategorySuggestionsAsync(string ownerId, int offset, CancellationToken ct)
    {
        if (offset < 0 || offset > 1_000_000) throw new ArgumentOutOfRangeException(nameof(offset));
        var rows = await db.GoalCategorySuggestions.AsNoTracking().Where(x => x.UserId == ownerId)
            .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Skip(offset).Take(21).ToListAsync(ct);
        return new(rows.Take(20).Select(SuggestionView).ToArray(), rows.Count > 20);
    }

    public async Task<GoalCategorySuggestionView> WithdrawCategorySuggestionAsync(string ownerId, Guid id, CancellationToken ct)
    {
        var suggestion = await db.GoalCategorySuggestions.SingleOrDefaultAsync(x => x.Id == id && x.UserId == ownerId, ct)
            ?? throw new KeyNotFoundException("Suggestion was not found.");
        suggestion.Withdraw();
        await db.SaveChangesAsync(ct);
        return SuggestionView(suggestion);
    }

    private static GoalCategorySuggestionView SuggestionView(GoalCategorySuggestion item) =>
        new(item.Id, item.Label, item.ParentId, item.Status, item.CreatedAt, item.ReviewedAt,
            GoalCategories.All.SingleOrDefault(x => x.Id == item.PublishedCategoryId), item.ReviewNote);

    public async Task<GoalStreakView> GetStreakAsync(string ownerId, Guid goalId, CancellationToken ct)
    {
        var goal = await db.Goals.AsNoTracking().SingleOrDefaultAsync(x => x.Id == goalId && x.OwnerId == ownerId, ct)
            ?? throw new KeyNotFoundException("Goal was not found.");
        var plan = await db.GoalStreakPlans.AsNoTracking().SingleOrDefaultAsync(x => x.GoalId == goalId, ct);
        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(goal.Timezone, out var found) ? found : TimeZoneInfo.Utc;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        if (plan is null) return new GoalStreakView(false, [1, 2, 3, 4, 5], true, null, 0);
        var days = Enumerable.Range(0, 7).Where(day => (plan.DaysMask & (1 << day)) != 0).ToArray();
        if (!plan.Enabled) return new GoalStreakView(false, days, plan.WeeklyFlex, plan.StartsOn, 0);
        var earliest = new DateTimeOffset(plan.StartsOn.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).AddDays(-2);
        var progressDates = await (from metric in db.GoalMetrics.AsNoTracking()
                                   join entry in db.GoalProgressEntries.AsNoTracking() on metric.Id equals entry.GoalMetricId
                                   where metric.GoalId == goalId && entry.UserId == ownerId && entry.OccurredAt >= earliest
                                   select entry.OccurredAt).ToListAsync(ct);
        var taskDates = await db.GoalTasks.AsNoTracking().Where(x => x.GoalId == goalId && x.CompletedAt >= earliest)
            .Select(x => x.CompletedAt!.Value).ToListAsync(ct);
        var activity = progressDates.Concat(taskDates)
            .Select(x => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(x, zone).DateTime)).ToHashSet();
        return new GoalStreakView(true, days, plan.WeeklyFlex, plan.StartsOn,
            GoalStreakCalculator.Current(plan.StartsOn, today, plan.DaysMask, plan.WeeklyFlex, activity));
    }

    public async Task<GoalStreakView> UpdateStreakAsync(string ownerId, Guid goalId, UpdateGoalStreakCommand command, CancellationToken ct)
    {
        var goal = await db.Goals.SingleOrDefaultAsync(x => x.Id == goalId && x.OwnerId == ownerId && x.Status == GoalStatus.Active, ct)
            ?? throw new KeyNotFoundException("Goal was not found.");
        if (command.Days is null || command.Days.Length == 0 || command.Days.Any(x => x < 0 || x > 6))
            throw new ArgumentException("Choose at least one valid planned day.");
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(goal.Timezone, out var zone))
            throw new ArgumentException("The goal timezone is not recognized.");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        var mask = command.Days.Distinct().Sum(day => 1 << day);
        var plan = await db.GoalStreakPlans.SingleOrDefaultAsync(x => x.GoalId == goalId, ct);
        if (plan is null) db.GoalStreakPlans.Add(new GoalStreakPlan(goalId, command.Enabled, mask, command.WeeklyFlex, today));
        else plan.Update(command.Enabled, mask, command.WeeklyFlex, today);
        await db.SaveChangesAsync(ct);
        return await GetStreakAsync(ownerId, goalId, ct);
    }

    public async Task<GoalDashboard> GetDashboardAsync(string ownerId, CancellationToken ct)
    {
        var activeGoals = db.Goals.AsNoTracking().Where(x => x.OwnerId == ownerId && x.Status == GoalStatus.Active);
        var count = await activeGoals.CountAsync(ct);
        var next = await (from goal in activeGoals
                          join task in db.GoalTasks.AsNoTracking() on goal.Id equals task.GoalId
                          where task.CompletedAt == null
                          orderby goal.UpdatedAt descending, task.CreatedAt
                          select new DashboardNextStep(goal.Id, goal.Title, task.Id, task.Title))
            .FirstOrDefaultAsync(ct);
        var recent = await (from goal in activeGoals
                            join metric in db.GoalMetrics.AsNoTracking() on goal.Id equals metric.GoalId
                            join entry in db.GoalProgressEntries.AsNoTracking() on metric.Id equals entry.GoalMetricId
                            where entry.UserId == ownerId
                            orderby entry.OccurredAt descending
                            select new DashboardProgress(goal.Id, goal.Title, entry.Value, metric.Unit, entry.OccurredAt))
            .Take(5).ToListAsync(ct);
        return new GoalDashboard(count, next, recent);
    }

    public async Task<IReadOnlyList<GoalTaskView>> ListTasksAsync(string ownerId, Guid goalId, CancellationToken ct)
    {
        await RequireGoalAsync(ownerId, goalId, ct);
        return await db.GoalTasks.AsNoTracking().Where(x => x.GoalId == goalId)
            .OrderBy(x => x.CompletedAt != null).ThenBy(x => x.CreatedAt)
            .Select(x => new GoalTaskView(x.Id, x.Title, x.CreatedAt, x.CompletedAt)).ToListAsync(ct);
    }

    public async Task<GoalTaskView> CreateTaskAsync(string ownerId, Guid goalId, CreateGoalTaskCommand command, CancellationToken ct)
    {
        await RequireGoalAsync(ownerId, goalId, ct);
        var task = new GoalTask(goalId, command.Title);
        db.GoalTasks.Add(task);
        await db.SaveChangesAsync(ct);
        return new GoalTaskView(task.Id, task.Title, task.CreatedAt, task.CompletedAt);
    }

    public async Task<GoalTaskView> CompleteTaskAsync(string ownerId, Guid goalId, Guid taskId, CancellationToken ct)
    {
        await RequireGoalAsync(ownerId, goalId, ct);
        var task = await db.GoalTasks.SingleOrDefaultAsync(x => x.Id == taskId && x.GoalId == goalId, ct)
            ?? throw new KeyNotFoundException("Goal task was not found.");
        task.Complete(DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(ct);
        return new GoalTaskView(task.Id, task.Title, task.CreatedAt, task.CompletedAt);
    }

    private async Task RequireGoalAsync(string ownerId, Guid goalId, CancellationToken ct)
    {
        if (!await db.Goals.AnyAsync(x => x.Id == goalId && x.OwnerId == ownerId && x.Status != GoalStatus.Archived, ct))
            throw new KeyNotFoundException("Goal was not found.");
    }

    public async Task<GoalSummary> CreateAsync(string ownerId, CreateGoalCommand command, CancellationToken cancellationToken)
    {
        if (command.CategoryId is not null && !GoalCategories.Contains(command.CategoryId))
            throw new ArgumentException("Choose an available category.");
        var goal = new Goal(ownerId, command.Title, command.Description, command.CategoryId, command.TargetDate, command.Timezone);
        db.Goals.Add(goal);
        if (command.MetricType is not null)
        {
            var unit = command.Unit?.Trim();
            if (string.IsNullOrWhiteSpace(unit)) throw new ArgumentException("A unit is required when adding a metric.");
            db.GoalMetrics.Add(new GoalMetric(goal.Id, command.MetricType.Value, unit, command.TargetValue));
        }
        await db.SaveChangesAsync(cancellationToken);
        return ToSummary(goal);
    }

    public async Task<IReadOnlyList<GoalSummary>> ListAsync(string ownerId, CancellationToken cancellationToken) =>
        await db.Goals.AsNoTracking().Where(x => x.OwnerId == ownerId && x.Status != GoalStatus.Archived).OrderByDescending(x => x.UpdatedAt)
            .Select(x => new GoalSummary(x.Id, x.Title, x.Description, x.CategoryId, x.TargetDate, x.Timezone, x.Status, x.Visibility, x.CreatedAt))
            .ToListAsync(cancellationToken);

    public async Task<GoalDetails> GetAsync(string ownerId, Guid goalId, CancellationToken cancellationToken)
    {
        var goal = await db.Goals.AsNoTracking().SingleOrDefaultAsync(x => x.Id == goalId && x.OwnerId == ownerId, cancellationToken)
            ?? throw new KeyNotFoundException("Goal was not found.");
        var metrics = await db.GoalMetrics.AsNoTracking().Where(x => x.GoalId == goalId)
            .Select(x => new { x.Id, x.Type, x.Unit, x.TargetValue, x.CreatedAt })
            .ToListAsync(cancellationToken);
        var metricIds = metrics.Select(m => m.Id).ToArray();
        var totals = await db.GoalProgressEntries.AsNoTracking().Where(x => metricIds.Contains(x.GoalMetricId))
            .GroupBy(x => x.GoalMetricId).Select(group => new { MetricId = group.Key, Total = group.Sum(entry => entry.Value) })
            .ToDictionaryAsync(x => x.MetricId, x => x.Total, cancellationToken);
        var levelIds = metrics.Where(x => x.Type == MetricType.Level).Select(x => x.Id).ToArray();
        var levels = await db.GoalProgressEntries.AsNoTracking().Where(x => levelIds.Contains(x.GoalMetricId))
            .GroupBy(x => x.GoalMetricId)
            .Select(group => new { MetricId = group.Key, Value = group.OrderByDescending(x => x.OccurredAt)
                .ThenByDescending(x => x.Id).Select(x => x.Value).First() })
            .ToDictionaryAsync(x => x.MetricId, x => x.Value, cancellationToken);
        var progress = await db.GoalProgressEntries.AsNoTracking()
            .Where(x => metricIds.Contains(x.GoalMetricId))
            .OrderByDescending(x => x.OccurredAt).Take(50)
            .Select(x => new ProgressSummary(x.Id, x.GoalMetricId, x.Value, x.OccurredAt, x.Note))
            .ToListAsync(cancellationToken);
        var summaries = metrics.Select(x => new GoalMetricSummary(x.Id, x.Type, x.Unit, x.TargetValue,
            x.Type == MetricType.Level ? levels.GetValueOrDefault(x.Id) :
            x.Type == MetricType.Milestone ? (totals.ContainsKey(x.Id) ? 1 : 0) : totals.GetValueOrDefault(x.Id), x.CreatedAt)).ToList();
        return new GoalDetails(ToSummary(goal), summaries, progress);
    }

    public async Task<GoalSummary> UpdateAsync(string ownerId, Guid goalId, UpdateGoalCommand command, CancellationToken cancellationToken)
    {
        var goal = await db.Goals.SingleOrDefaultAsync(x => x.Id == goalId && x.OwnerId == ownerId, cancellationToken)
            ?? throw new KeyNotFoundException("Goal was not found.");
        if (goal.Status == GoalStatus.Archived) throw new ArgumentException("Archived goals cannot be edited.");
        if (command.CategoryId is not null)
            goal.UpdateCategory(string.IsNullOrEmpty(command.CategoryId) ? null : command.CategoryId);
        goal.UpdateDetails(command.Title, command.Description, command.TargetDate);
        await db.SaveChangesAsync(cancellationToken);
        return ToSummary(goal);
    }

    public async Task<GoalSummary> ArchiveAsync(string ownerId, Guid goalId, CancellationToken cancellationToken)
    {
        var goal = await db.Goals.SingleOrDefaultAsync(x => x.Id == goalId && x.OwnerId == ownerId, cancellationToken)
            ?? throw new KeyNotFoundException("Goal was not found.");
        goal.Archive();
        await db.SaveChangesAsync(cancellationToken);
        return ToSummary(goal);
    }

    public async Task<GoalMetricSummary> AddMetricAsync(string ownerId, Guid goalId, CreateGoalMetricCommand command, CancellationToken cancellationToken)
    {
        var exists = await db.Goals.AnyAsync(x => x.Id == goalId && x.OwnerId == ownerId && x.Status != GoalStatus.Archived, cancellationToken);
        if (!exists) throw new KeyNotFoundException("Goal was not found.");
        var metric = new GoalMetric(goalId, command.Type, command.Unit, command.TargetValue);
        db.GoalMetrics.Add(metric);
        await db.SaveChangesAsync(cancellationToken);
        return new GoalMetricSummary(metric.Id, metric.Type, metric.Unit, metric.TargetValue, 0, metric.CreatedAt);
    }

    public async Task<ProgressSummary> RecordProgressAsync(string ownerId, Guid goalId, RecordProgressCommand command, CancellationToken cancellationToken)
    {
        var metric = await db.GoalMetrics.AsNoTracking().Where(x => x.Id == command.MetricId && x.GoalId == goalId)
            .Join(db.Goals.AsNoTracking().Where(x => x.OwnerId == ownerId), x => x.GoalId, x => x.Id, (x, _) => x)
            .SingleOrDefaultAsync(cancellationToken) ?? throw new KeyNotFoundException("Goal metric was not found.");
        metric.ValidateProgress(command.Value);
        await using var transaction = metric.Type == MetricType.Milestone && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        if (metric.Type == MetricType.Milestone)
        {
            await db.GoalMetrics.FromSqlInterpolated($"SELECT * FROM partner.goal_metrics WHERE \"Id\" = {metric.Id} FOR UPDATE")
                .AsNoTracking().ToListAsync(cancellationToken);
            var previous = await db.GoalProgressEntries.AsNoTracking().Where(x => x.GoalMetricId == metric.Id)
                .OrderBy(x => x.OccurredAt).ThenBy(x => x.Id).FirstOrDefaultAsync(cancellationToken);
            if (previous is not null)
                return new ProgressSummary(previous.Id, previous.GoalMetricId, previous.Value, previous.OccurredAt, previous.Note);
        }
        var entry = new GoalProgressEntry(metric.Id, ownerId, command.Value, command.OccurredAt, command.Note);
        db.GoalProgressEntries.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return new ProgressSummary(entry.Id, entry.GoalMetricId, entry.Value, entry.OccurredAt, entry.Note);
    }

    private static GoalSummary ToSummary(Goal goal) => new(goal.Id, goal.Title, goal.Description, goal.CategoryId, goal.TargetDate, goal.Timezone, goal.Status, goal.Visibility, goal.CreatedAt);
}
