using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Application.Goals;
using Partner.Application.Accounts;
using Partner.Domain.Goals;
using Partner.Infrastructure.Goals;
using Partner.Infrastructure.Accounts;
using Partner.Infrastructure.Persistence;
using Xunit;

namespace Partner.Integration.Tests;

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")))
            Skip = "Set PARTNER_TEST_CONNECTION to run PostgreSQL integration tests.";
    }
}

public sealed class GoalFlowTests
{
    [PostgresFact]
    public async Task LevelsUseLatestObservationAndMilestonesAreRecordedOnce()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var service = new EfGoalService(db);
        var goal = await service.CreateAsync(user.Id, new("Practice", null, null, null, "UTC", null, null, null), default);
        var level = await service.AddMetricAsync(user.Id, goal.Id, new(MetricType.Level, "level", 5), default);
        var milestone = await service.AddMetricAsync(user.Id, goal.Id, new(MetricType.Milestone, "milestone", null), default);
        var now = DateTimeOffset.UtcNow;
        await service.RecordProgressAsync(user.Id, goal.Id, new(level.Id, 2, now, null), default);
        await service.RecordProgressAsync(user.Id, goal.Id, new(level.Id, 1, now.AddDays(-1), null), default);
        var first = await service.RecordProgressAsync(user.Id, goal.Id, new(milestone.Id, 1, now, null), default);
        var repeated = await service.RecordProgressAsync(user.Id, goal.Id, new(milestone.Id, 1, now, null), default);
        Assert.Equal(first.Id, repeated.Id);
        Assert.Single(await db.GoalProgressEntries.Where(x => x.GoalMetricId == milestone.Id).ToListAsync());
        var details = await service.GetAsync(user.Id, goal.Id, default);
        Assert.Equal(2, details.Metrics.Single(x => x.Id == level.Id).Total);
        Assert.Equal(1, details.Metrics.Single(x => x.Id == milestone.Id).Total);
        await transaction.RollbackAsync();
    }

    [PostgresFact]
    public async Task GoalStepsAndProgressAppearOnDashboard()
    {
        var connection = Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!;
        var options = new DbContextOptionsBuilder<PartnerDbContext>().UseNpgsql(connection).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var service = new EfGoalService(db);
        var reminders = new EfGoalReminderService(db);
        Assert.False((await reminders.GetAsync(user.Id, "UTC", default)).Enabled);
        var reminder = await reminders.UpdateAsync(user.Id,
            new UpdateGoalReminderCommand(true, 7, new(18, 0), new(22, 0), new(8, 0), "UTC"), default);
        Assert.True(reminder.Enabled);
        Assert.Equal(7, (await reminders.GetAsync(user.Id, null, default)).IntervalDays);
        var goal = await service.CreateAsync(user.Id, new CreateGoalCommand(
            "Read a book", null, "reading.books", null, "UTC", MetricType.Count, "pages", 100), default);
        Assert.Equal("reading.books", goal.CategoryId);
        var suggestion = await service.SuggestCategoryAsync(user.Id, new SuggestGoalCategoryCommand("Poetry", "reading"), default);
        Assert.Equal(CategorySuggestionStatus.Pending, suggestion.Status);
        Assert.DoesNotContain(GoalCategories.All, category => category.Id == "Poetry");
        var streak = await service.UpdateStreakAsync(user.Id, goal.Id,
            new UpdateGoalStreakCommand(true, [0, 1, 2, 3, 4, 5, 6], true), default);
        Assert.True(streak.Enabled);
        Assert.Equal(0, streak.Current);
        var details = await service.GetAsync(user.Id, goal.Id, default);
        var task = await service.CreateTaskAsync(user.Id, goal.Id, new CreateGoalTaskCommand("Read chapter one"), default);
        await service.RecordProgressAsync(user.Id, goal.Id, new RecordProgressCommand(
            Assert.Single(details.Metrics).Id, 12, DateTimeOffset.UtcNow, null), default);
        Assert.Equal(1, (await service.GetStreakAsync(user.Id, goal.Id, default)).Current);

        var dashboard = await service.GetDashboardAsync(user.Id, default);
        Assert.Equal(1, dashboard.ActiveGoalCount);
        Assert.Equal(task.Id, dashboard.NextStep?.TaskId);
        Assert.Equal(12, Assert.Single(dashboard.RecentProgress).Value);

        await service.CompleteTaskAsync(user.Id, goal.Id, task.Id, default);
        Assert.Null((await service.GetDashboardAsync(user.Id, default)).NextStep);
        await transaction.RollbackAsync();
    }
}
