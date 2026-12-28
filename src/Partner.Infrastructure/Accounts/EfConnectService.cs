using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Application.Accounts;
using Partner.Domain.Accounts;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Accounts;

public sealed class EfConnectService(PartnerDbContext db, UserManager<IdentityUser> users, MatchScoreWeights weights) : IConnectService
{
    public async Task<IReadOnlyList<DiscoverUserView>> DiscoverAsync(string userId, CancellationToken cancellationToken,
        string? category = null, string? language = null, string? search = null, bool byName = false)
    {
        var blockedIds = await db.UserBlocks.AsNoTracking()
            .Where(x => x.BlockerUserId == userId || x.BlockedUserId == userId)
            .Select(x => x.BlockerUserId == userId ? x.BlockedUserId : x.BlockerUserId)
            .ToArrayAsync(cancellationToken);
        var connectedIds = await db.Connections.AsNoTracking()
            .Where(x => x.Status == ConnectionStatus.Active && (x.UserLowId == userId || x.UserHighId == userId))
            .Select(x => x.UserLowId == userId ? x.UserHighId : x.UserLowId)
            .ToArrayAsync(cancellationToken);
        var excluded = blockedIds.Concat(connectedIds).Append(userId).Distinct().ToArray();
        var mine = await db.UserProfiles.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new { x.Languages, x.Timezone }).SingleOrDefaultAsync(cancellationToken);
        var myPreference = await db.MatchPreferences.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);
        var preferredLanguages = myPreference?.Languages.Length > 0 ? myPreference.Languages : mine?.Languages ?? [];
        var preferredCategories = myPreference?.Categories ?? [];
        var myMode = myPreference?.WorkMode ?? MatchWorkMode.Any;
        // Rank before limiting results. Read bounded batches to avoid loading all profiles at once.
        const int batchSize = 100;
        var overlapCache = new Dictionary<(int, int, int, string), bool>();
        var now = DateTimeOffset.UtcNow;
        var best = new List<DiscoverUserView>();
        for (var offset = 0; ; offset += batchSize)
        {
            var candidates = await db.UserProfiles.AsNoTracking()
                .Where(x => x.Discoverable && !excluded.Contains(x.UserId))
                .OrderBy(x => x.UserId).Skip(offset).Take(batchSize)
                .Select(x => new { x.UserId, x.DisplayName, x.Bio, x.Languages, x.Timezone })
                .ToListAsync(cancellationToken);
            var ids = candidates.Select(x => x.UserId).ToArray();
            var preferences = await db.MatchPreferences.AsNoTracking().Where(x => ids.Contains(x.UserId))
                .ToDictionaryAsync(x => x.UserId, cancellationToken);
            foreach (var candidate in candidates)
            {
                var preference = preferences.GetValueOrDefault(candidate.UserId);
                if (!string.IsNullOrWhiteSpace(category) && (preference?.ShareCategories != true || !preference.Categories.Contains(category, StringComparer.OrdinalIgnoreCase))) continue;
                if (!string.IsNullOrWhiteSpace(language) && !candidate.Languages.Contains(language, StringComparer.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrWhiteSpace(search) &&
                    !(new[] { candidate.DisplayName ?? "", candidate.Bio ?? "" }.Concat(candidate.Languages)
                        .Concat(preference?.ShareCategories == true ? preference.Categories : [])
                        .Any(x => x.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)))) continue;
                var languages = preference?.Languages.Length > 0 ? preference.Languages : candidate.Languages;
                var mode = preference?.WorkMode ?? MatchWorkMode.Any;
                var overlap = false;
                if (myPreference is not null && preference is not null && mine is not null &&
                    myPreference.AvailabilityDays != 0 && preference.AvailabilityDays != 0)
                {
                    var key = (preference.AvailabilityDays, preference.AvailabilityStartHour, preference.AvailabilityEndHour, candidate.Timezone);
                    if (!overlapCache.TryGetValue(key, out overlap))
                    {
                        overlap = WeeklyAvailability.Overlaps(
                            new(myPreference.AvailabilityDays, myPreference.AvailabilityStartHour, myPreference.AvailabilityEndHour), mine.Timezone,
                            new(key.Item1, key.Item2, key.Item3), key.Item4, now);
                        overlapCache[key] = overlap;
                    }
                }
                var score = MatchScoring.Calculate(weights, preferredCategories, preference?.Categories ?? [],
                    preferredLanguages, languages, myMode, mode, overlap, myPreference?.Level ?? MatchLevel.Unspecified,
                    preference?.Level ?? MatchLevel.Unspecified, myPreference?.DesiredLevel ?? DesiredLevel.Any);
                best.Add(new DiscoverUserView(candidate.UserId, candidate.DisplayName ?? "Partner member",
                    candidate.Bio, candidate.Languages, score.Value, score.Reasons, mode.ToString(), preference?.ShareCategories == true ? preference.Categories : []));
            }
            best = (byName ? best.OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase).ThenByDescending(x => x.MatchScore)
                : best.OrderByDescending(x => x.MatchScore))
                .ThenBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.UserId, StringComparer.Ordinal).Take(50).ToList();
            if (candidates.Count < batchSize) break;
        }
        return best;
    }
    public async Task<MatchPreferenceView> GetMatchPreferenceAsync(string userId, CancellationToken cancellationToken)
    {
        var preference = await db.MatchPreferences.FindAsync([userId], cancellationToken);
        if (preference is null)
        {
            preference = new MatchPreference(userId);
            db.MatchPreferences.Add(preference);
            await db.SaveChangesAsync(cancellationToken);
        }
        return new MatchPreferenceView(preference.Languages, preference.Categories, preference.WorkMode, preference.Level, preference.DesiredLevel, new(preference.AvailabilityDays, preference.AvailabilityStartHour, preference.AvailabilityEndHour), preference.ShareCategories);
    }

    public async Task<MatchPreferenceView> UpdateMatchPreferenceAsync(string userId, UpdateMatchPreferenceCommand command, CancellationToken cancellationToken)
    {
        var preference = await db.MatchPreferences.FindAsync([userId], cancellationToken);
        if (preference is null)
        {
            preference = new MatchPreference(userId);
            db.MatchPreferences.Add(preference);
        }
        preference.Update(command.Languages, command.Categories, command.WorkMode);
        preference.UpdateMatchingDetails(command.Level, command.DesiredLevel, command.Availability ?? new(0, 9, 17), command.ShareCategories);
        await db.SaveChangesAsync(cancellationToken);
        return new MatchPreferenceView(preference.Languages, preference.Categories, preference.WorkMode, preference.Level, preference.DesiredLevel, new(preference.AvailabilityDays, preference.AvailabilityStartHour, preference.AvailabilityEndHour), preference.ShareCategories);
    }

    public async Task<IReadOnlyList<WorkRequestView>> ListRequestsAsync(string userId, CancellationToken cancellationToken)
    {
        var rows = await db.WorkRequests.AsNoTracking()
            .Where(x => (x.RequesterUserId == userId || x.RecipientUserId == userId) && x.Status == WorkRequestStatus.Pending)
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);
        return await MapRequestsAsync(rows, cancellationToken);
    }

    public async Task<WorkRequestView> SendRequestAsync(string userId, SendWorkRequestCommand command, CancellationToken cancellationToken)
    {
        var recipientId = command.RecipientUserId?.Trim();
        if (string.IsNullOrWhiteSpace(recipientId) || recipientId == userId)
            throw new ArgumentException("Choose another Partner member.", nameof(command));
        var recipient = await db.UserProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == recipientId && x.Discoverable, cancellationToken);
        if (recipient is null || await users.FindByIdAsync(recipientId) is null)
            throw new KeyNotFoundException("This member is not available for connection requests.");
        if (await BlocksEitherWayAsync(userId, recipientId, cancellationToken))
            throw new KeyNotFoundException("This member is not available for connection requests.");
        if (await db.Connections.AnyAsync(x => x.Status == ConnectionStatus.Active &&
            ((x.UserLowId == userId && x.UserHighId == recipientId) || (x.UserLowId == recipientId && x.UserHighId == userId)), cancellationToken))
            throw new InvalidOperationException("You are already connected.");
        if (await db.WorkRequests.AnyAsync(x => x.Status == WorkRequestStatus.Pending &&
            ((x.RequesterUserId == userId && x.RecipientUserId == recipientId) || (x.RequesterUserId == recipientId && x.RecipientUserId == userId)), cancellationToken))
            throw new InvalidOperationException("A request between these members is already pending.");

        var since = DateTimeOffset.UtcNow.AddDays(-1);
        if (await db.WorkRequests.CountAsync(x => x.RequesterUserId == userId && x.CreatedAt >= since, cancellationToken) >= 10)
            throw new InvalidOperationException("Daily connection request limit reached. Try again tomorrow.");

        var request = new WorkRequest(userId, recipientId, command.Message);
        db.WorkRequests.Add(request);
        await db.SaveChangesAsync(cancellationToken);
        return (await MapRequestsAsync([request], cancellationToken)).Single();
    }

    public async Task<ConnectionView> AcceptRequestAsync(string userId, Guid requestId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var request = await db.WorkRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken)
            ?? throw new KeyNotFoundException("The request was not found.");
        if (await BlocksEitherAsync(request.RequesterUserId, request.RecipientUserId, cancellationToken))
            throw new KeyNotFoundException("This request is no longer available.");
        request.Accept(userId);
        var connection = new Connection(request.RequesterUserId, request.RecipientUserId, request.Id);
        db.Connections.Add(connection);
        var conversation = new DirectConversation(connection.Id);
        db.DirectConversations.Add(conversation);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await MapConnectionAsync(connection, conversation.Id, userId, cancellationToken);
    }

    public async Task DeclineRequestAsync(string userId, Guid requestId, CancellationToken cancellationToken)
    {
        var request = await db.WorkRequests.SingleOrDefaultAsync(x => x.Id == requestId && x.RecipientUserId == userId, cancellationToken)
            ?? throw new KeyNotFoundException("The request was not found.");
        request.Decline(userId);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task WithdrawRequestAsync(string userId, Guid requestId, CancellationToken cancellationToken)
    {
        var request = await db.WorkRequests.SingleOrDefaultAsync(x => x.Id == requestId && x.RequesterUserId == userId, cancellationToken)
            ?? throw new KeyNotFoundException("The request was not found.");
        request.Withdraw(userId);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ConnectionView>> ListConnectionsAsync(string userId, CancellationToken cancellationToken)
    {
        var rows = await (from connection in db.Connections.AsNoTracking()
            join conversation in db.DirectConversations.AsNoTracking() on connection.Id equals conversation.ConnectionId
            where connection.Status == ConnectionStatus.Active && (connection.UserLowId == userId || connection.UserHighId == userId)
            orderby connection.AcceptedAt descending
            select new { Connection = connection, conversation.Id }).ToListAsync(cancellationToken);
        var views = new List<ConnectionView>(rows.Count);
        foreach (var row in rows)
            views.Add(await MapConnectionAsync(row.Connection, row.Id, userId, cancellationToken));
        return views;
    }

    public async Task EndConnectionAsync(string userId, Guid connectionId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var connection = await db.Connections.SingleOrDefaultAsync(x => x.Id == connectionId, cancellationToken)
            ?? throw new KeyNotFoundException("The connection was not found.");
        connection.End(userId);
        var conversation = await db.DirectConversations.SingleAsync(x => x.ConnectionId == connectionId, cancellationToken);
        conversation.Close();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DirectMessageView>> ListMessagesAsync(string userId, Guid conversationId, long? beforeId, int take, CancellationToken cancellationToken)
    {
        await RequireConversationAsync(userId, conversationId, cancellationToken);
        take = Math.Clamp(take, 1, 100);
        var query = db.DirectMessages.AsNoTracking().Where(x => x.ConversationId == conversationId);
        var messages = beforeId is > 0
            ? await query.Where(x => x.Id < beforeId).OrderByDescending(x => x.Id).Take(take).ToListAsync(cancellationToken)
            : await query.OrderByDescending(x => x.Id).Take(take).ToListAsync(cancellationToken);
        messages.Reverse();
        var userIds = messages.Select(x => x.SenderUserId).Distinct().ToArray();
        var names = await db.UserProfiles.AsNoTracking().Where(x => userIds.Contains(x.UserId))
            .ToDictionaryAsync(x => x.UserId, x => x.DisplayName ?? "Partner member", cancellationToken);
        return messages.Select(x => new DirectMessageView(x.Id, x.SenderUserId, names.GetValueOrDefault(x.SenderUserId, "Partner member"), x.Body, x.CreatedAt)).ToArray();
    }

    public async Task<DirectMessageView> SendMessageAsync(string userId, Guid conversationId, SendDirectMessageCommand command, CancellationToken cancellationToken)
    {
        var connection = await RequireConversationAsync(userId, conversationId, cancellationToken);
        var since = DateTimeOffset.UtcNow.AddMinutes(-1);
        if (await db.DirectMessages.CountAsync(x => x.SenderUserId == userId && x.CreatedAt >= since, cancellationToken) >= 10)
            throw new InvalidOperationException("Message rate limit reached. Please wait before sending another message.");
        var message = new DirectMessage(conversationId, userId, command.Body);
        db.DirectMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
        var name = await db.UserProfiles.AsNoTracking().Where(x => x.UserId == userId).Select(x => x.DisplayName).SingleOrDefaultAsync(cancellationToken);
        return new DirectMessageView(message.Id, userId, name ?? "Partner member", message.Body, message.CreatedAt);
    }

    private async Task<Connection> RequireConversationAsync(string userId, Guid conversationId, CancellationToken cancellationToken)
    {
        var connection = await (from conversation in db.DirectConversations.AsNoTracking()
            join item in db.Connections.AsNoTracking() on conversation.ConnectionId equals item.Id
            where conversation.Id == conversationId && conversation.ClosedAt == null && item.Status == ConnectionStatus.Active &&
                (item.UserLowId == userId || item.UserHighId == userId)
            select item).SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("An active connection is required for this conversation.");
        if (await BlocksEitherWayAsync(connection.UserLowId, connection.UserHighId, cancellationToken))
            throw new KeyNotFoundException("This conversation is no longer available.");
        return connection;
    }

    private async Task<ConnectionView> MapConnectionAsync(Connection connection, Guid conversationId, string userId, CancellationToken cancellationToken)
    {
        var otherId = connection.Other(userId);
        var profile = await db.UserProfiles.AsNoTracking().Where(x => x.UserId == otherId)
            .Select(x => new { x.DisplayName, x.Bio, x.Languages }).SingleOrDefaultAsync(cancellationToken);
        return new ConnectionView(connection.Id, otherId, profile?.DisplayName ?? "Partner member", profile?.Bio,
            profile?.Languages ?? [], conversationId, connection.AcceptedAt);
    }

    private async Task<IReadOnlyList<WorkRequestView>> MapRequestsAsync(IReadOnlyList<WorkRequest> requests, CancellationToken cancellationToken)
    {
        if (requests.Count == 0) return [];
        var ids = requests.SelectMany(x => new[] { x.RequesterUserId, x.RecipientUserId }).Distinct().ToArray();
        var names = await db.UserProfiles.AsNoTracking().Where(x => ids.Contains(x.UserId))
            .ToDictionaryAsync(x => x.UserId, x => x.DisplayName ?? "Partner member", cancellationToken);
        return requests.Select(x => new WorkRequestView(x.Id, x.RequesterUserId, names.GetValueOrDefault(x.RequesterUserId, "Partner member"),
            x.RecipientUserId, names.GetValueOrDefault(x.RecipientUserId, "Partner member"), x.Message, x.Status.ToString(), x.CreatedAt)).ToArray();
    }

    private Task<bool> BlocksEitherWayAsync(string first, string second, CancellationToken cancellationToken) =>
        db.UserBlocks.AnyAsync(x => (x.BlockerUserId == first && x.BlockedUserId == second) || (x.BlockerUserId == second && x.BlockedUserId == first), cancellationToken);

    private Task<bool> BlocksEitherAsync(string first, string second, CancellationToken cancellationToken) =>
        BlocksEitherWayAsync(first, second, cancellationToken);
}
