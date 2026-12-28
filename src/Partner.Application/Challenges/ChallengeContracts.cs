using Partner.Domain.Challenges;

namespace Partner.Application.Challenges;

public sealed record CreateChallengeCommand(string Title, string? Description, Guid? GoalId, decimal TargetValue, string MetricUnit, ChallengeType Type,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Timezone, bool AllowLateJoin, ChallengeVisibility Visibility,
    string[] InviteeUserIds, string? Category = null, int? Capacity = null);
public sealed record ChallengeSummary(Guid Id, string Title, string? Description, Guid? GoalId, decimal TargetValue, string MetricUnit, ChallengeType Type,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Timezone, bool AllowLateJoin, ChallengeVisibility Visibility,
    ChallengeStatus Status, ChallengeParticipantStatus MyStatus, bool CanCancel, int ParticipantCount, int AcceptedCount, DateTimeOffset CreatedAt, string Category, int Capacity, decimal MyProgress, bool Awarded);
public sealed record ChallengeProgressCommand(decimal Value, string? Note, string SourceKey);
public sealed record UpdateChallengeCommand(string Title, string? Description, int Capacity);
public sealed record ChallengeListFilter(string? View, string? Category, string? Type, string? Status, string? Search, DateTimeOffset? From, DateTimeOffset? To);
public sealed record ChallengeCounts(int Upcoming, int Created, int Pending, int Past);
public sealed record ChallengeAchievementView(Guid ChallengeId, string Title, decimal TargetValue, string MetricUnit, DateTimeOffset AwardedAt);
public sealed record ChallengeAchievementPage(IReadOnlyList<ChallengeAchievementView> Items, bool HasMore);
public sealed record ChallengeProgressView(Guid Id, string UserId, string DisplayName, decimal Value, string? Note, DateTimeOffset RecordedAt, bool Recorded = false);

public interface IChallengeService
{
    Task<ChallengeAchievementPage> ListAchievementsAsync(string userId, int offset, CancellationToken ct);
    Task<IReadOnlyList<ChallengeSummary>> ListAsync(string userId, int offset, int limit, ChallengeListFilter filter, CancellationToken ct);
    Task<ChallengeCounts> CountAsync(string userId, ChallengeListFilter filter, CancellationToken ct);
    Task<IReadOnlyDictionary<int, int>> CalendarCountsAsync(string userId, ChallengeListFilter filter, string timezone, CancellationToken ct);
    Task<ChallengeSummary> CreateAsync(string userId, CreateChallengeCommand command, CancellationToken ct);
    Task<ChallengeSummary> UpdateAsync(string userId, Guid challengeId, UpdateChallengeCommand command, CancellationToken ct);
    Task<ChallengeSummary> DecideInvitationAsync(string userId, Guid challengeId, bool accept, CancellationToken ct);
    Task<ChallengeSummary> LeaveAsync(string userId, Guid challengeId, CancellationToken ct);
    Task<ChallengeSummary> CancelAsync(string userId, Guid challengeId, CancellationToken ct);
    Task<IReadOnlyList<ChallengeProgressView>> ListProgressAsync(string userId, Guid challengeId, int offset, int limit, CancellationToken ct);
    Task<ChallengeProgressView> RecordProgressAsync(string userId, Guid challengeId, ChallengeProgressCommand command, CancellationToken ct);
}
