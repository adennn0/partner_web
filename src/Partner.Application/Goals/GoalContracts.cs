using Partner.Domain.Goals;

namespace Partner.Application.Goals;

public sealed record CreateGoalTaskCommand(string Title);
public sealed record GoalTaskView(Guid Id, string Title, DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt);
public sealed record DashboardNextStep(Guid GoalId, string GoalTitle, Guid TaskId, string TaskTitle);
public sealed record DashboardProgress(Guid GoalId, string GoalTitle, decimal Value, string Unit, DateTimeOffset OccurredAt);
public sealed record GoalDashboard(int ActiveGoalCount, DashboardNextStep? NextStep, IReadOnlyList<DashboardProgress> RecentProgress);
public sealed record UpdateGoalStreakCommand(bool Enabled, int[] Days, bool WeeklyFlex);
public sealed record GoalStreakView(bool Enabled, int[] Days, bool WeeklyFlex, DateOnly? StartsOn, int Current);
public sealed record SuggestGoalCategoryCommand(string Label, string? ParentId);
public sealed record GoalCategorySuggestionView(Guid Id, string Label, string? ParentId, CategorySuggestionStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset? ReviewedAt, GoalCategory? PublishedCategory, string? ReviewNote);
public sealed record GoalCategorySuggestionPage(IReadOnlyList<GoalCategorySuggestionView> Items, bool HasMore);

public sealed record CreateGoalCommand(string Title, string? Description, string? CategoryId, DateOnly? TargetDate, string Timezone, MetricType? MetricType, string? Unit, decimal? TargetValue);
public sealed record UpdateGoalCommand(string Title, string? Description, DateOnly? TargetDate, string? CategoryId = null);
public sealed record CreateGoalMetricCommand(MetricType Type, string Unit, decimal? TargetValue);
public sealed record GoalSummary(Guid Id, string Title, string? Description, string? CategoryId, DateOnly? TargetDate, string Timezone, GoalStatus Status, GoalVisibility Visibility, DateTimeOffset CreatedAt);
public sealed record GoalMetricSummary(Guid Id, MetricType Type, string Unit, decimal? TargetValue, decimal Total, DateTimeOffset CreatedAt);
public sealed record GoalDetails(GoalSummary Goal, IReadOnlyList<GoalMetricSummary> Metrics, IReadOnlyList<ProgressSummary> Progress);
public sealed record RecordProgressCommand(Guid MetricId, decimal Value, DateTimeOffset OccurredAt, string? Note);
public sealed record ProgressSummary(Guid Id, Guid MetricId, decimal Value, DateTimeOffset OccurredAt, string? Note);

public interface IGoalService
{
    Task<GoalCategorySuggestionView> SuggestCategoryAsync(string ownerId, SuggestGoalCategoryCommand command, CancellationToken ct);
    Task<GoalCategorySuggestionPage> ListCategorySuggestionsAsync(string ownerId, int offset, CancellationToken ct);
    Task<GoalCategorySuggestionView> WithdrawCategorySuggestionAsync(string ownerId, Guid id, CancellationToken ct);
    Task<GoalStreakView> GetStreakAsync(string ownerId, Guid goalId, CancellationToken ct);
    Task<GoalStreakView> UpdateStreakAsync(string ownerId, Guid goalId, UpdateGoalStreakCommand command, CancellationToken ct);
    Task<GoalDashboard> GetDashboardAsync(string ownerId, CancellationToken ct);
    Task<IReadOnlyList<GoalTaskView>> ListTasksAsync(string ownerId, Guid goalId, CancellationToken ct);
    Task<GoalTaskView> CreateTaskAsync(string ownerId, Guid goalId, CreateGoalTaskCommand command, CancellationToken ct);
    Task<GoalTaskView> CompleteTaskAsync(string ownerId, Guid goalId, Guid taskId, CancellationToken ct);
    Task<GoalSummary> CreateAsync(string ownerId, CreateGoalCommand command, CancellationToken cancellationToken);
    Task<IReadOnlyList<GoalSummary>> ListAsync(string ownerId, CancellationToken cancellationToken);
    Task<GoalDetails> GetAsync(string ownerId, Guid goalId, CancellationToken cancellationToken);
    Task<GoalSummary> UpdateAsync(string ownerId, Guid goalId, UpdateGoalCommand command, CancellationToken cancellationToken);
    Task<GoalSummary> ArchiveAsync(string ownerId, Guid goalId, CancellationToken cancellationToken);
    Task<GoalMetricSummary> AddMetricAsync(string ownerId, Guid goalId, CreateGoalMetricCommand command, CancellationToken cancellationToken);
    Task<ProgressSummary> RecordProgressAsync(string ownerId, Guid goalId, RecordProgressCommand command, CancellationToken cancellationToken);
}
