using System.Data;
using Microsoft.EntityFrameworkCore;
using Partner.Application.Activities;
using Partner.Domain.Activities;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Activities;

public sealed class EfActivityService(PartnerDbContext db) : IActivityService
{
    public async Task<ActivityPage> ListAsync(string userId, int offset, int limit, ActivityListFilter filter, CancellationToken ct)
    {
        if (offset < 0 || offset > 1_000_000) throw new ArgumentOutOfRangeException(nameof(offset));
        var rows = await BuildQuery(userId, filter)
            .OrderBy(x => x.StartsAt).ThenBy(x => x.Id)
            .Skip(offset).Take(Math.Clamp(limit, 1, 50) + 1).ToListAsync(ct);
        var items = await MapAsync(rows.Take(Math.Clamp(limit, 1, 50)).ToArray(), userId, ct);
        return new(items, rows.Count > items.Length);
    }

    public async Task<ActivityCounts> CountAsync(string userId, ActivityListFilter filter, CancellationToken ct)
    {
        var discover = await BuildQuery(userId, filter with { View = "discover" }).CountAsync(ct);
        var joined = await BuildQuery(userId, filter with { View = "joined" }).CountAsync(ct);
        var created = await BuildQuery(userId, filter with { View = "created" }).CountAsync(ct);
        var requests = await BuildQuery(userId, filter with { View = "requests" }).CountAsync(ct);
        var past = await BuildQuery(userId, filter with { View = "past" }).CountAsync(ct);
        return new(discover, joined, created, requests, past);
    }

    public async Task<ActivitySummary> GetAsync(string userId, Guid activityId, CancellationToken ct)
    {
        var activity = await db.Activities.AsNoTracking().SingleOrDefaultAsync(x => x.Id == activityId, ct)
            ?? throw new KeyNotFoundException("Activity was not found.");
        if (!await CanSeeAsync(userId, activity, ct)) throw new KeyNotFoundException("Activity was not found.");
        return (await MapAsync([activity], userId, ct)).Single();
    }

    public async Task<ActivitySummary> CreateAsync(string userId, CreateActivityCommand command, CancellationToken ct)
    {
        var activity = new Activity(userId, command.Title, command.Description, command.CategoryId,
            command.Format, command.StartsAt, command.EndsAt, command.Timezone, command.City, command.Area,
            command.PrivateJoinDetails, command.JoinPolicy, command.Capacity);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        db.Activities.Add(activity);
        db.ActivityParticipations.Add(new ActivityParticipation(activity.Id, userId, ActivityParticipationStatus.Accepted));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (await MapAsync([activity], userId, ct)).Single();
    }

    public async Task<ActivitySummary> UpdateAsync(string userId, Guid activityId, UpdateActivityCommand command, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var activity = await LockActivityAsync(activityId, ct);
        if (activity.OwnerId != userId) throw new KeyNotFoundException("Activity was not found.");
        var activeCount = await db.ActivityParticipations.CountAsync(x => x.ActivityId == activityId && x.Status == ActivityParticipationStatus.Accepted, ct);
        activity.Update(command.Title, command.Description, command.CategoryId, command.Format, command.StartsAt,
            command.EndsAt, command.Timezone, command.City, command.Area, command.PrivateJoinDetails,
            command.JoinPolicy, command.Capacity, activeCount);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (await MapAsync([activity], userId, ct)).Single();
    }

    public async Task<ActivitySummary> CancelAsync(string userId, Guid activityId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var activity = await LockActivityAsync(activityId, ct);
        if (activity.OwnerId != userId) throw new KeyNotFoundException("Activity was not found.");
        activity.Cancel(DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (await MapAsync([activity], userId, ct)).Single();
    }

    public async Task<ActivitySummary> JoinAsync(string userId, Guid activityId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var activity = await LockActivityAsync(activityId, ct);
        if (!await CanSeeAsync(userId, activity, ct)) throw new KeyNotFoundException("Activity was not found.");
        if (activity.OwnerId == userId) throw new InvalidOperationException("You already host this activity.");
        if (await IsBlockedPairAsync(userId, activity.OwnerId, ct)) throw new KeyNotFoundException("Activity was not found.");
        if (activity.StatusAt(DateTimeOffset.UtcNow) != ActivityStatus.Scheduled || activity.StartsAt <= DateTimeOffset.UtcNow)
            throw new InvalidOperationException("This activity is no longer accepting participants.");

        var participant = await db.ActivityParticipations.SingleOrDefaultAsync(x => x.ActivityId == activityId && x.UserId == userId, ct);
        var wasAccepted = participant?.Status == ActivityParticipationStatus.Accepted;
        var acceptedCount = await db.ActivityParticipations.CountAsync(x => x.ActivityId == activityId && x.Status == ActivityParticipationStatus.Accepted, ct);
        if (!wasAccepted && acceptedCount >= activity.Capacity) throw new InvalidOperationException("This activity is full.");
        if (participant is null)
        {
            participant = new ActivityParticipation(activityId, userId,
                activity.JoinPolicy == ActivityJoinPolicy.Open ? ActivityParticipationStatus.Accepted : ActivityParticipationStatus.Requested);
            db.ActivityParticipations.Add(participant);
        }
        else participant.Request(activity);

        if (participant.Status == ActivityParticipationStatus.Accepted)
        {
            if (await IsBlockedByParticipantsAsync(userId, activityId, ct)) throw new InvalidOperationException("You cannot join an activity with a blocked participant.");
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (await MapAsync([activity], userId, ct)).Single();
    }

    public async Task<ActivitySummary> LeaveAsync(string userId, Guid activityId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var activity = await LockActivityAsync(activityId, ct);
        var participant = await db.ActivityParticipations.SingleOrDefaultAsync(x => x.ActivityId == activityId && x.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Activity participation was not found.");
        participant.Leave();
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (await MapAsync([activity], userId, ct)).Single();
    }

    public async Task<ActivitySummary> DecideRequestAsync(string userId, Guid activityId, string participantUserId, bool approve, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(participantUserId)) throw new ArgumentException("A participant is required.", nameof(participantUserId));
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var activity = await LockActivityAsync(activityId, ct);
        if (activity.OwnerId != userId) throw new KeyNotFoundException("Activity was not found.");
        var participant = await db.ActivityParticipations.SingleOrDefaultAsync(x => x.ActivityId == activityId && x.UserId == participantUserId, ct)
            ?? throw new KeyNotFoundException("Participation request was not found.");
        if (approve)
        {
            if (activity.StatusAt(DateTimeOffset.UtcNow) != ActivityStatus.Scheduled || activity.StartsAt <= DateTimeOffset.UtcNow)
                throw new InvalidOperationException("This activity is no longer accepting participants.");
            var acceptedCount = await db.ActivityParticipations.CountAsync(x => x.ActivityId == activityId && x.Status == ActivityParticipationStatus.Accepted, ct);
            if (acceptedCount >= activity.Capacity) throw new InvalidOperationException("This activity is full.");
            if (await IsBlockedPairAsync(userId, participantUserId, ct)) throw new InvalidOperationException("You cannot approve a participant you have blocked or who has blocked you.");
            if (await IsBlockedByParticipantsAsync(participantUserId, activityId, ct)) throw new InvalidOperationException("This participant is blocked by someone already attending.");
            participant.Approve();
        }
        else participant.Decline();
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (await MapAsync([activity], userId, ct)).Single();
    }

    private IQueryable<Activity> BuildQuery(string userId, ActivityListFilter filter)
    {
        var memberships = db.ActivityParticipations.AsNoTracking().Where(x => x.UserId == userId);
        var query = db.Activities.AsNoTracking().AsQueryable();
        var now = DateTimeOffset.UtcNow;
        var view = string.IsNullOrWhiteSpace(filter.View) ? "discover" : filter.View.Trim().ToLowerInvariant();
        switch (view)
        {
            case "discover":
                query = query.Where(x => x.Status != ActivityStatus.Cancelled && x.EndsAt > now && x.OwnerId != userId &&
                    !db.UserBlocks.Any(b => b.BlockerUserId == userId && b.BlockedUserId == x.OwnerId) &&
                    !db.UserBlocks.Any(b => b.BlockerUserId == x.OwnerId && b.BlockedUserId == userId));
                break;
            case "created": query = query.Where(x => x.OwnerId == userId); break;
            case "joined":
                query = query.Where(x => memberships.Any(p => p.ActivityId == x.Id && (p.Status == ActivityParticipationStatus.Accepted || p.Status == ActivityParticipationStatus.Requested)) && x.EndsAt > now && x.Status != ActivityStatus.Cancelled);
                break;
            case "requests":
                query = query.Where(x => x.OwnerId == userId && db.ActivityParticipations.Any(p => p.ActivityId == x.Id && p.Status == ActivityParticipationStatus.Requested));
                break;
            case "past":
                query = query.Where(x => (x.OwnerId == userId || memberships.Any(p => p.ActivityId == x.Id)) &&
                    (x.Status == ActivityStatus.Cancelled || x.EndsAt <= now || memberships.Any(p => p.ActivityId == x.Id && (p.Status == ActivityParticipationStatus.Withdrawn || p.Status == ActivityParticipationStatus.Declined))));
                break;
            default: throw new ArgumentException("Choose a valid activity list.");
        }
        if (!string.IsNullOrWhiteSpace(filter.Category) && filter.Category != "all") query = query.Where(x => x.CategoryId == filter.Category);
        if (Enum.TryParse<ActivityFormat>(filter.Format, true, out var format)) query = query.Where(x => x.Format == format);
        if (!string.IsNullOrWhiteSpace(filter.City) && filter.City != "all")
        {
            var city = filter.City.Trim();
            query = query.Where(x => x.City != null && EF.Functions.ILike(x.City, "%" + city + "%"));
        }
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            query = query.Where(x => EF.Functions.ILike(x.Title, "%" + search + "%") ||
                x.Description != null && EF.Functions.ILike(x.Description, "%" + search + "%") ||
                x.CategoryId.Contains(search));
        }
        if (filter.From is not null) query = query.Where(x => x.StartsAt >= filter.From);
        if (filter.To is not null) query = query.Where(x => x.StartsAt < filter.To);
        return query;
    }

    private async Task<Activity> LockActivityAsync(Guid activityId, CancellationToken ct)
    {
        var rows = await db.Activities.FromSqlInterpolated($"SELECT * FROM partner.activities WHERE \"Id\" = {activityId} FOR UPDATE").ToListAsync(ct);
        return rows.SingleOrDefault() ?? throw new KeyNotFoundException("Activity was not found.");
    }

    private async Task<bool> CanSeeAsync(string userId, Activity activity, CancellationToken ct)
    {
        if (activity.OwnerId == userId || await db.ActivityParticipations.AnyAsync(x => x.ActivityId == activity.Id && x.UserId == userId && x.Status == ActivityParticipationStatus.Accepted, ct)) return true;
        return activity.Status != ActivityStatus.Cancelled && activity.EndsAt > DateTimeOffset.UtcNow &&
            !await IsBlockedPairAsync(userId, activity.OwnerId, ct);
    }

    private Task<bool> IsBlockedPairAsync(string a, string b, CancellationToken ct) => db.UserBlocks.AnyAsync(x =>
        x.BlockerUserId == a && x.BlockedUserId == b || x.BlockerUserId == b && x.BlockedUserId == a, ct);

    private Task<bool> IsBlockedByParticipantsAsync(string userId, Guid activityId, CancellationToken ct) =>
        db.ActivityParticipations.AnyAsync(participant => participant.ActivityId == activityId &&
            participant.Status == ActivityParticipationStatus.Accepted &&
            db.UserBlocks.Any(block => block.BlockerUserId == participant.UserId && block.BlockedUserId == userId ||
                block.BlockerUserId == userId && block.BlockedUserId == participant.UserId), ct);

    private async Task<ActivitySummary[]> MapAsync(IReadOnlyCollection<Activity> activities, string userId, CancellationToken ct)
    {
        if (activities.Count == 0) return [];
        var ids = activities.Select(x => x.Id).ToArray();
        var ownerIds = activities.Select(x => x.OwnerId).Distinct().ToArray();
        var profiles = await db.UserProfiles.AsNoTracking().Where(x => ownerIds.Contains(x.UserId))
            .ToDictionaryAsync(x => x.UserId, x => x.DisplayName, ct);
        var deletedIds = await db.Users.AsNoTracking().Where(x => ownerIds.Contains(x.Id) && x.Email == null)
            .Select(x => x.Id).ToArrayAsync(ct);
        var counts = await db.ActivityParticipations.AsNoTracking().Where(x => ids.Contains(x.ActivityId) && x.Status == ActivityParticipationStatus.Accepted)
            .GroupBy(x => x.ActivityId).Select(x => new { Id = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.Id, x => x.Count, ct);
        var myStatuses = await db.ActivityParticipations.AsNoTracking().Where(x => ids.Contains(x.ActivityId) && x.UserId == userId)
            .ToDictionaryAsync(x => x.ActivityId, x => (ActivityParticipationStatus?)x.Status, ct);
        var requestRows = await db.ActivityParticipations.AsNoTracking().Where(x => ids.Contains(x.ActivityId) && x.Status == ActivityParticipationStatus.Requested)
            .Select(x => new { x.ActivityId, x.UserId, RequestedAt = x.JoinedAt }).ToListAsync(ct);
        var requestUserIds = requestRows.Select(x => x.UserId).Distinct().ToArray();
        var requestProfiles = await db.UserProfiles.AsNoTracking().Where(x => requestUserIds.Contains(x.UserId))
            .ToDictionaryAsync(x => x.UserId, x => x.DisplayName, ct);
        var now = DateTimeOffset.UtcNow;
        return activities.Select(x =>
        {
            var owner = x.OwnerId == userId;
            var accepted = myStatuses.GetValueOrDefault(x.Id) == ActivityParticipationStatus.Accepted;
            return new ActivitySummary(x.Id, x.Title, x.Description, x.CategoryId, x.Format, x.StartsAt, x.EndsAt,
                x.Timezone, x.City, x.Area, owner || accepted ? x.PrivateJoinDetails : null, x.JoinPolicy,
                x.Capacity, counts.GetValueOrDefault(x.Id), x.StatusAt(now), myStatuses.GetValueOrDefault(x.Id),
                owner, owner && x.Status == ActivityStatus.Scheduled && x.StartsAt > now,
                deletedIds.Contains(x.OwnerId) ? "Partner member" : profiles.GetValueOrDefault(x.OwnerId) ?? "Partner member",
                owner ? requestRows.Where(r => r.ActivityId == x.Id).Select(r => new ActivityRequestSummary(r.UserId,
                    requestProfiles.GetValueOrDefault(r.UserId) ?? "Partner member", r.RequestedAt)).ToArray() : [], x.CreatedAt);
        }).ToArray();
    }
}
