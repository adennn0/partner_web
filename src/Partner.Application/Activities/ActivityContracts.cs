using Partner.Domain.Activities;

namespace Partner.Application.Activities;

public sealed record CreateActivityCommand(string Title, string? Description, string CategoryId,
    ActivityFormat Format, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Timezone,
    string? City, string? Area, string? PrivateJoinDetails, ActivityJoinPolicy JoinPolicy, int Capacity);
public sealed record UpdateActivityCommand(string Title, string? Description, string CategoryId,
    ActivityFormat Format, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Timezone,
    string? City, string? Area, string? PrivateJoinDetails, ActivityJoinPolicy JoinPolicy, int Capacity);
public sealed record ActivityListFilter(string? View, string? Category, string? Format,
    string? City, string? Search, DateTimeOffset? From, DateTimeOffset? To);
public sealed record ActivitySummary(Guid Id, string Title, string? Description, string CategoryId,
    ActivityFormat Format, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Timezone,
    string? City, string? Area, string? PrivateJoinDetails, ActivityJoinPolicy JoinPolicy,
    int Capacity, int ParticipantCount, ActivityStatus Status, ActivityParticipationStatus? MyStatus,
    bool IsOwner, bool CanEdit, string OwnerDisplayName, IReadOnlyList<ActivityRequestSummary> PendingRequests, DateTimeOffset CreatedAt);
public sealed record ActivityRequestSummary(string UserId, string DisplayName, DateTimeOffset RequestedAt);
public sealed record ActivityPage(IReadOnlyList<ActivitySummary> Items, bool HasMore);
public sealed record ActivityCounts(int Discover, int Joined, int Created, int Requests, int Past);

public interface IActivityService
{
    Task<ActivityPage> ListAsync(string userId, int offset, int limit, ActivityListFilter filter, CancellationToken ct);
    Task<ActivityCounts> CountAsync(string userId, ActivityListFilter filter, CancellationToken ct);
    Task<ActivitySummary> GetAsync(string userId, Guid activityId, CancellationToken ct);
    Task<ActivitySummary> CreateAsync(string userId, CreateActivityCommand command, CancellationToken ct);
    Task<ActivitySummary> UpdateAsync(string userId, Guid activityId, UpdateActivityCommand command, CancellationToken ct);
    Task<ActivitySummary> CancelAsync(string userId, Guid activityId, CancellationToken ct);
    Task<ActivitySummary> JoinAsync(string userId, Guid activityId, CancellationToken ct);
    Task<ActivitySummary> LeaveAsync(string userId, Guid activityId, CancellationToken ct);
    Task<ActivitySummary> DecideRequestAsync(string userId, Guid activityId, string participantUserId, bool approve, CancellationToken ct);
}
