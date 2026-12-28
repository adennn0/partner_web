using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Application.Challenges;
using Partner.Domain.Accounts;
using Partner.Domain.Challenges;
using Partner.Domain.Goals;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Challenges;

public sealed class EfChallengeService(PartnerDbContext db, UserManager<IdentityUser> users) : IChallengeService
{
    public async Task<ChallengeAchievementPage> ListAchievementsAsync(string userId, int offset, CancellationToken ct)
    {
        if (offset < 0 || offset > 1_000_000) throw new ArgumentOutOfRangeException(nameof(offset));
        var rows = await (from award in db.ChallengeAwards.AsNoTracking()
            join participant in db.ChallengeParticipants.AsNoTracking() on award.ParticipantId equals participant.Id
            join challenge in db.Challenges.AsNoTracking() on participant.ChallengeId equals challenge.Id
            where participant.UserId == userId
            orderby award.AwardedAt descending, award.ParticipantId descending
            select new ChallengeAchievementView(challenge.Id, challenge.Title, challenge.TargetValue, challenge.MetricUnit, award.AwardedAt))
            .Skip(offset).Take(21).ToListAsync(ct);
        return new(rows.Take(20).ToArray(), rows.Count > 20);
    }

    public async Task<IReadOnlyList<ChallengeSummary>> ListAsync(string userId, int offset, int limit, ChallengeListFilter filter, CancellationToken ct)
    {
        var query = BuildQuery(userId, filter);
        var challenges = await query.OrderByDescending(x => x.StartsAt).ThenBy(x => x.Id)
            .Skip(Math.Max(0, offset)).Take(Math.Clamp(limit, 1, 100)).ToListAsync(ct);
        return await MapAsync(challenges, userId, ct);
    }

    public async Task<ChallengeCounts> CountAsync(string userId, ChallengeListFilter filter, CancellationToken ct)
    {
        var upcoming = await BuildQuery(userId, filter with { View = "upcoming" }).CountAsync(ct);
        var created = await BuildQuery(userId, filter with { View = "created" }).CountAsync(ct);
        var pending = await BuildQuery(userId, filter with { View = "pending" }).CountAsync(ct);
        var past = await BuildQuery(userId, filter with { View = "past" }).CountAsync(ct);
        return new(upcoming, created, pending, past);
    }

    public async Task<IReadOnlyDictionary<int, int>> CalendarCountsAsync(string userId, ChallengeListFilter filter, string timezone, CancellationToken ct)
    {
        if (filter.From is null || filter.To is null || filter.To <= filter.From || filter.To - filter.From > TimeSpan.FromDays(32))
            throw new ArgumentException("Choose a valid month.");
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timezone);
        var starts = await BuildQuery(userId, filter with { View = null }).Select(x => x.StartsAt).ToListAsync(ct);
        return starts.GroupBy(x => TimeZoneInfo.ConvertTime(x, zone).Day).ToDictionary(g => g.Key, g => g.Count());
    }

    private IQueryable<Challenge> BuildQuery(string userId, ChallengeListFilter filter)
    {
        var memberships = db.ChallengeParticipants.AsNoTracking().Where(x => x.UserId == userId);
        var query = db.Challenges.AsNoTracking().Where(x => memberships.Any(p => p.ChallengeId == x.Id));
        var now = DateTimeOffset.UtcNow;
        if (filter.View == "created") query = query.Where(x => x.CreatedBy == userId);
        if (filter.View == "upcoming") query = query.Where(x => x.CreatedBy != userId && x.Status != ChallengeStatus.Cancelled &&
            x.EndsAt > now && memberships.Any(p => p.ChallengeId == x.Id && p.Status == ChallengeParticipantStatus.Accepted));
        if (filter.View == "pending") query = query.Where(x => x.Status != ChallengeStatus.Cancelled && x.EndsAt > now &&
            (x.StartsAt > now || x.AllowLateJoin) && memberships.Any(p => p.ChallengeId == x.Id && p.Status == ChallengeParticipantStatus.Invited));
        if (filter.View == "past") query = query.Where(x => x.Status == ChallengeStatus.Cancelled || x.EndsAt <= now ||
            memberships.Any(p => p.ChallengeId == x.Id && (p.Status == ChallengeParticipantStatus.Left ||
                p.Status == ChallengeParticipantStatus.Declined || p.Status == ChallengeParticipantStatus.Invited && x.StartsAt <= now && !x.AllowLateJoin)));
        if (!string.IsNullOrWhiteSpace(filter.Category) && filter.Category != "all") query = query.Where(x => x.Category == filter.Category);
        if (Enum.TryParse<ChallengeType>(filter.Type, true, out var type)) query = query.Where(x => x.Type == type);
        if (filter.Status == "cancelled") query = query.Where(x => x.Status == ChallengeStatus.Cancelled);
        if (filter.Status == "completed") query = query.Where(x => x.Status != ChallengeStatus.Cancelled && x.EndsAt <= now);
        if (filter.Status == "scheduled") query = query.Where(x => x.Status != ChallengeStatus.Cancelled && x.StartsAt > now);
        if (filter.Status == "active") query = query.Where(x => x.Status != ChallengeStatus.Cancelled && x.StartsAt <= now && x.EndsAt > now);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            query = query.Where(x => EF.Functions.ILike(x.Title, "%" + search + "%") ||
                x.Description != null && EF.Functions.ILike(x.Description, "%" + search + "%"));
        }
        if (filter.From is not null) query = query.Where(x => x.StartsAt >= filter.From);
        if (filter.To is not null) query = query.Where(x => x.StartsAt < filter.To);
        return query;
    }

    public async Task<ChallengeSummary> CreateAsync(string userId, CreateChallengeCommand command, CancellationToken ct)
    {
        if (!Enum.IsDefined(command.Type) || !Enum.IsDefined(command.Visibility)) throw new ArgumentException("Choose a valid challenge type and visibility.");
        if (command.Visibility != ChallengeVisibility.ParticipantsOnly)
            throw new ArgumentException("Challenge progress is shared with accepted participants only in this version.");
        var invitees = command.InviteeUserIds?.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct().ToArray() ?? [];
        if (invitees.Contains(userId)) throw new ArgumentException("You are already included as the challenge creator.");
        var capacity = command.Type == ChallengeType.Private ? 2 : command.Capacity ?? 10;
        if (capacity is < 2 or > 100 || invitees.Length >= capacity) throw new ArgumentException("Invitations must fit the participant capacity.");
        if (command.GoalId is Guid goalId && !await db.Goals.AnyAsync(x => x.Id == goalId && x.OwnerId == userId && x.Status != GoalStatus.Archived, ct))
            throw new KeyNotFoundException("The selected goal is unavailable. Refresh your goals and choose another one.");
        foreach (var invitee in invitees)
        {
            if (await users.FindByIdAsync(invitee) is null || await IsBlockedAsync(userId, invitee, ct) || !await IsConnectedAsync(userId, invitee, ct))
                throw new ArgumentException("All invitees must be existing, connected members and not blocked.");
        }

        var challenge = new Challenge(userId, command.Title, command.Description, command.GoalId, command.TargetValue, command.MetricUnit, command.Type,
            command.StartsAt, command.EndsAt, command.Timezone, command.AllowLateJoin, command.Visibility, command.Category, capacity);
        db.Challenges.Add(challenge);
        var creator = new ChallengeParticipant(challenge.Id, userId, true);
        creator.SetParticipationWindow(challenge.StartsAt, challenge.EndsAt);
        db.ChallengeParticipants.Add(creator);
        db.ChallengeParticipants.AddRange(invitees.Select(id => new ChallengeParticipant(challenge.Id, id)));
        await db.SaveChangesAsync(ct);
        return (await MapAsync([challenge], userId, ct)).Single();
    }

    public async Task<ChallengeSummary> UpdateAsync(string userId, Guid challengeId, UpdateChallengeCommand command, CancellationToken ct)
    {
        var challenge = await db.Challenges.SingleOrDefaultAsync(x => x.Id == challengeId && x.CreatedBy == userId, ct)
            ?? throw new KeyNotFoundException("Challenge was not found.");
        if (challenge.Status == ChallengeStatus.Cancelled || DateTimeOffset.UtcNow >= challenge.EndsAt)
            throw new InvalidOperationException("This challenge has ended.");
        var count = await db.ChallengeParticipants.CountAsync(x => x.ChallengeId == challengeId &&
            (x.Status == ChallengeParticipantStatus.Invited || x.Status == ChallengeParticipantStatus.Accepted), ct);
        if (command.Capacity < count) throw new ArgumentException("Capacity cannot be below the current participant count.");
        challenge.UpdateDetails(command.Title, command.Description, command.Capacity);
        await db.SaveChangesAsync(ct);
        return (await MapAsync([challenge], userId, ct)).Single();
    }

    public async Task<ChallengeSummary> DecideInvitationAsync(string userId, Guid challengeId, bool accept, CancellationToken ct)
    {
        await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var challenge = await LockChallengeAsync(challengeId, ct);
        var participant = await db.ChallengeParticipants.SingleOrDefaultAsync(x => x.ChallengeId == challengeId && x.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Challenge invitation was not found.");
        var now = DateTimeOffset.UtcNow;
        var desired = accept ? ChallengeParticipantStatus.Accepted : ChallengeParticipantStatus.Declined;
        if (participant.Status == desired) return (await MapAsync([challenge], userId, ct)).Single();
        if (challenge.StatusAt(now) is ChallengeStatus.Cancelled or ChallengeStatus.Completed)
            throw new InvalidOperationException("This challenge is no longer accepting responses.");
        if (accept) participant.Accept(now, challenge.StartsAt, challenge.EndsAt, challenge.AllowLateJoin);
        else participant.Decline(now);
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return (await MapAsync([challenge], userId, ct)).Single();
    }

    public async Task<ChallengeSummary> LeaveAsync(string userId, Guid challengeId, CancellationToken ct)
    {
        await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var challenge = await LockChallengeAsync(challengeId, ct);
        var participant = await db.ChallengeParticipants.SingleOrDefaultAsync(x => x.ChallengeId == challengeId && x.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Challenge participation was not found.");
        var now = DateTimeOffset.UtcNow;
        if (participant.Status == ChallengeParticipantStatus.Left) return (await MapAsync([challenge], userId, ct)).Single();
        if (challenge.StatusAt(now) is ChallengeStatus.Cancelled or ChallengeStatus.Completed)
            throw new InvalidOperationException("This challenge has ended.");
        participant.Leave(now); await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return (await MapAsync([challenge], userId, ct)).Single();
    }

    public async Task<ChallengeSummary> CancelAsync(string userId, Guid challengeId, CancellationToken ct)
    {
        await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var challenge = await LockChallengeAsync(challengeId, ct);
        if (challenge.CreatedBy != userId) throw new KeyNotFoundException("Challenge was not found.");
        challenge.Cancel(DateTimeOffset.UtcNow); await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return (await MapAsync([challenge], userId, ct)).Single();
    }

    public async Task<IReadOnlyList<ChallengeProgressView>> ListProgressAsync(string userId, Guid challengeId, int offset, int limit, CancellationToken ct)
    {
        if (!await db.ChallengeParticipants.AnyAsync(x => x.ChallengeId == challengeId && x.UserId == userId && x.Status == ChallengeParticipantStatus.Accepted, ct))
            throw new KeyNotFoundException("Challenge progress was not found.");
        var memberIds = await db.ChallengeParticipants.AsNoTracking()
            .Where(x => x.ChallengeId == challengeId && x.Status == ChallengeParticipantStatus.Accepted)
            .Select(x => x.UserId).ToArrayAsync(ct);
        var rows = await (from entry in db.ChallengeProgress.AsNoTracking()
            join profile in db.UserProfiles.AsNoTracking() on entry.UserId equals profile.UserId into profiles
            from profile in profiles.DefaultIfEmpty()
            where entry.ChallengeId == challengeId && memberIds.Contains(entry.UserId)
            orderby entry.RecordedAt descending, entry.Id descending
            select new { Entry = entry, profile.DisplayName })
            .Skip(Math.Max(0, offset)).Take(Math.Clamp(limit, 1, 100)).ToListAsync(ct);
        return rows.Select(x => new ChallengeProgressView(x.Entry.Id, x.Entry.UserId,
            x.DisplayName ?? "Partner member", x.Entry.Value, x.Entry.Note, x.Entry.RecordedAt)).ToArray();
    }

    public async Task<ChallengeProgressView> RecordProgressAsync(string userId, Guid challengeId, ChallengeProgressCommand command, CancellationToken ct)
    {
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(ct) : null;
        var challenge = await LockChallengeAsync(challengeId, ct);
        var participant = await db.ChallengeParticipants.SingleOrDefaultAsync(x => x.ChallengeId == challengeId && x.UserId == userId && x.Status == ChallengeParticipantStatus.Accepted, ct)
            ?? throw new KeyNotFoundException("Challenge participation was not found.");
        var now = DateTimeOffset.UtcNow;
        var sourceKey = command.SourceKey?.Trim();
        if (string.IsNullOrWhiteSpace(sourceKey)) throw new ArgumentException("A progress source key is required.");
        var existing = await db.ChallengeProgress.AsNoTracking().SingleOrDefaultAsync(x => x.ChallengeId == challengeId && x.UserId == userId && x.SourceKey == sourceKey, ct);
        if (existing is not null) return await MapProgressAsync(existing, ct);
        if (challenge.StatusAt(now) is ChallengeStatus.Cancelled or ChallengeStatus.Completed || now < (participant.ParticipationStartsAt ?? challenge.StartsAt) || now >= (participant.ParticipationEndsAt ?? challenge.EndsAt))
            throw new InvalidOperationException("Progress can only be recorded during your participation window.");
        var entry = new ChallengeProgress(challengeId, userId, command.Value, command.Note, sourceKey);
        db.ChallengeProgress.Add(entry);
        await db.SaveChangesAsync(ct);
        var total = await db.ChallengeProgress.Where(x => x.ChallengeId == challengeId && x.UserId == userId).SumAsync(x => x.Value, ct);
        if (total >= challenge.TargetValue && !await db.ChallengeAwards.AnyAsync(x => x.ParticipantId == participant.Id, ct))
        {
            db.ChallengeAwards.Add(new ChallengeAward(participant.Id, now));
            await db.SaveChangesAsync(ct);
        }
        if (transaction is not null) await transaction.CommitAsync(ct);
        return (await MapProgressAsync(entry, ct)) with { Recorded = true };
    }

    private async Task<Challenge> LockChallengeAsync(Guid challengeId, CancellationToken ct)
    {
        var rows = await db.Challenges.FromSqlInterpolated($"SELECT * FROM partner.challenges WHERE \"Id\" = {challengeId} FOR UPDATE").ToListAsync(ct);
        return rows.SingleOrDefault() ?? throw new KeyNotFoundException("Challenge was not found.");
    }

    private async Task<ChallengeProgressView> MapProgressAsync(ChallengeProgress entry, CancellationToken ct)
    {
        var displayName = await db.UserProfiles.AsNoTracking().Where(x => x.UserId == entry.UserId).Select(x => x.DisplayName).SingleOrDefaultAsync(ct);
        return new(entry.Id, entry.UserId, displayName ?? "Partner member", entry.Value, entry.Note, entry.RecordedAt);
    }

    private async Task<IReadOnlyList<ChallengeSummary>> MapAsync(IReadOnlyList<Challenge> challenges, string userId, CancellationToken ct)
    {
        var ids = challenges.Select(x => x.Id).ToArray();
        var participants = await db.ChallengeParticipants.AsNoTracking().Where(x => ids.Contains(x.ChallengeId)).ToListAsync(ct);
        var participantIds = participants.Where(x => x.UserId == userId).Select(x => x.Id).ToArray();
        var awards = await db.ChallengeAwards.AsNoTracking().Where(x => participantIds.Contains(x.ParticipantId))
            .Select(x => x.ParticipantId).ToListAsync(ct);
        var totals = await db.ChallengeProgress.AsNoTracking().Where(x => ids.Contains(x.ChallengeId) && x.UserId == userId)
            .GroupBy(x => x.ChallengeId).Select(g => new { Id = g.Key, Total = g.Sum(x => x.Value) }).ToDictionaryAsync(x => x.Id, x => x.Total, ct);
        return challenges.Select(challenge =>
        {
            var members = participants.Where(x => x.ChallengeId == challenge.Id).ToArray();
            var mine = members.Single(x => x.UserId == userId);
            var status = challenge.StatusAt(DateTimeOffset.UtcNow);
            return new ChallengeSummary(challenge.Id, challenge.Title, challenge.Description, challenge.GoalId, challenge.TargetValue, challenge.MetricUnit, challenge.Type,
                challenge.StartsAt, challenge.EndsAt, challenge.Timezone, challenge.AllowLateJoin, challenge.Visibility,
                status, mine.Status, challenge.CreatedBy == userId, members.Length, members.Count(x => x.Status == ChallengeParticipantStatus.Accepted), challenge.CreatedAt, challenge.Category, challenge.Capacity, totals.GetValueOrDefault(challenge.Id), awards.Contains(mine.Id));
        }).ToArray();
    }

    private Task<bool> IsConnectedAsync(string a, string b, CancellationToken ct) => db.Connections.AnyAsync(x => x.Status == ConnectionStatus.Active &&
        ((x.UserLowId == a && x.UserHighId == b) || (x.UserLowId == b && x.UserHighId == a)), ct);
    private Task<bool> IsBlockedAsync(string a, string b, CancellationToken ct) => db.UserBlocks.AnyAsync(x =>
        (x.BlockerUserId == a && x.BlockedUserId == b) || (x.BlockerUserId == b && x.BlockedUserId == a), ct);
}
