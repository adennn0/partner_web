using Microsoft.EntityFrameworkCore;
using Partner.Application.Focus;
using Partner.Domain.Accounts;
using Partner.Domain.Focus;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Focus;

public sealed class EfFocusRoomChatService(PartnerDbContext db) : IFocusRoomChatService
{
    private static readonly HashSet<string> AllowedEmotes = ["keep-up", "you-got-this", "nice-work"];

    public Task<Guid> GetActiveSessionIdAsync(string userId, Guid roomId, CancellationToken cancellationToken) =>
        RequireActiveMembershipAsync(userId, roomId, cancellationToken);

    public async Task<FocusRoomMuteView> GetMuteAsync(string userId, Guid roomId, CancellationToken cancellationToken)
    {
        await RequireActiveMembershipAsync(userId, roomId, cancellationToken);
        var mutedAt = await db.FocusRoomMutes.AsNoTracking().Where(x => x.UserId == userId && x.RoomId == roomId)
            .Select(x => (DateTimeOffset?)x.MutedAt).SingleOrDefaultAsync(cancellationToken);
        return new FocusRoomMuteView(mutedAt);
    }

    public async Task<FocusRoomMuteView> SetMuteAsync(string userId, Guid roomId, bool muted, CancellationToken cancellationToken)
    {
        await RequireActiveMembershipAsync(userId, roomId, cancellationToken);
        var preference = await db.FocusRoomMutes.SingleOrDefaultAsync(x => x.UserId == userId && x.RoomId == roomId, cancellationToken);
        if (muted && preference is null)
        {
            preference = new FocusRoomMute(userId, roomId);
            db.FocusRoomMutes.Add(preference);
        }
        else if (!muted && preference is not null)
        {
            db.FocusRoomMutes.Remove(preference);
            preference = null;
        }
        await db.SaveChangesAsync(cancellationToken);
        return new FocusRoomMuteView(preference?.MutedAt);
    }

    public async Task<IReadOnlyList<FocusRoomParticipantView>> ListParticipantsAsync(string userId, Guid roomId, CancellationToken cancellationToken)
    {
        var sessionId = await RequireActiveMembershipAsync(userId, roomId, cancellationToken);
        var activeAfter = DateTimeOffset.UtcNow.AddSeconds(-90);
        var userIds = await db.FocusRoomParticipants.AsNoTracking()
            .Where(x => x.SessionId == sessionId && x.LeftAt == null && x.LastSeenAt >= activeAfter)
            .Select(x => x.UserId).Distinct().ToListAsync(cancellationToken);
        var profiles = await db.UserProfiles.AsNoTracking().Where(x => userIds.Contains(x.UserId))
            .ToDictionaryAsync(x => x.UserId, x => x.DisplayName, cancellationToken);
        return userIds.Select(id => new FocusRoomParticipantView(id, profiles.GetValueOrDefault(id))).ToList();
    }

    public async Task<IReadOnlyList<FocusRoomMessageView>> ListMessagesAsync(string userId, Guid roomId, long? afterId, long? beforeId, int take, CancellationToken cancellationToken)
    {
        var sessionId = await RequireActiveMembershipAsync(userId, roomId, cancellationToken);
        take = Math.Clamp(take, 1, 100);
        var blockedUserIds = await db.UserBlocks.AsNoTracking().Where(x => x.BlockerUserId == userId)
            .Select(x => x.BlockedUserId).ToArrayAsync(cancellationToken);
        var query = db.FocusRoomMessages.AsNoTracking().Where(x => x.SessionId == sessionId &&
            (x.Kind == FocusRoomMessageKind.Chat || x.SenderId == userId || x.RecipientId == userId) &&
            (x.Kind == FocusRoomMessageKind.Chat ||
             (!blockedUserIds.Contains(x.SenderId) && (x.RecipientId == null || !blockedUserIds.Contains(x.RecipientId)))));
        List<FocusRoomMessage> messages;
        if (afterId is >= 0)
            messages = await query.Where(x => x.Id > afterId).OrderBy(x => x.Id).Take(take).ToListAsync(cancellationToken);
        else if (beforeId is > 0)
            messages = (await query.Where(x => x.Id < beforeId).OrderByDescending(x => x.Id).Take(take).ToListAsync(cancellationToken)).OrderBy(x => x.Id).ToList();
        else
            messages = (await query.OrderByDescending(x => x.Id).Take(take).ToListAsync(cancellationToken)).OrderBy(x => x.Id).ToList();

        return await MapMessagesAsync(messages, cancellationToken);
    }

    public async Task<FocusRoomMessageView> SendMessageAsync(string userId, Guid roomId, SendFocusRoomMessageCommand command, CancellationToken cancellationToken)
    {
        var sessionId = await RequireActiveMembershipAsync(userId, roomId, cancellationToken);
        var content = command.Content?.Trim();
        if (string.IsNullOrWhiteSpace(content) || content.Length > 1000)
            throw new ArgumentException("Messages must contain 1–1000 characters.", nameof(command));
        await EnforceRateLimitAsync(userId, cancellationToken);
        var message = FocusRoomMessage.Chat(sessionId, userId, content);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.FocusRoomMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
        db.FocusRoomMessageOutbox.Add(new FocusRoomMessageOutbox(sessionId, message.Id));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await MapMessagesAsync([message], cancellationToken)).Single();
    }

    public async Task<FocusRoomMessageView> SendEmoteAsync(string userId, Guid roomId, SendFocusRoomEmoteCommand command, CancellationToken cancellationToken)
    {
        var sessionId = await RequireActiveMembershipAsync(userId, roomId, cancellationToken);
        var recipientId = command.RecipientId?.Trim();
        var emoteKey = command.EmoteKey?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(recipientId) || recipientId == userId || !AllowedEmotes.Contains(emoteKey ?? ""))
            throw new ArgumentException("Choose another active room participant and a supported positive emote.", nameof(command));
        var activeAfter = DateTimeOffset.UtcNow.AddSeconds(-90);
        var recipientIsActive = await db.FocusRoomParticipants.AnyAsync(x => x.SessionId == sessionId && x.UserId == recipientId && x.LeftAt == null && x.LastSeenAt >= activeAfter, cancellationToken);
        if (!recipientIsActive) throw new KeyNotFoundException("The recipient is not an active participant in this room.");
        if (await db.UserBlocks.AnyAsync(x => (x.BlockerUserId == userId && x.BlockedUserId == recipientId) ||
            (x.BlockerUserId == recipientId && x.BlockedUserId == userId), cancellationToken))
            throw new ArgumentException("This direct interaction is unavailable.");
        var receivesEmotes = await db.UserPreferences.AsNoTracking().Where(x => x.UserId == recipientId)
            .Select(x => (bool?)x.ReceiveFocusEmotes).SingleOrDefaultAsync(cancellationToken);
        if (receivesEmotes == false) throw new ArgumentException("This participant has turned off encouragement emotes.");
        await EnforceRateLimitAsync(userId, cancellationToken);
        var message = FocusRoomMessage.Emote(sessionId, userId, recipientId, emoteKey!);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.FocusRoomMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
        db.FocusRoomMessageOutbox.Add(new FocusRoomMessageOutbox(sessionId, message.Id));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (await MapMessagesAsync([message], cancellationToken)).Single();
    }

    private async Task<Guid> RequireActiveMembershipAsync(string userId, Guid roomId, CancellationToken cancellationToken)
    {
        var activeAfter = DateTimeOffset.UtcNow.AddSeconds(-90);
        var sessionId = await (from session in db.FocusRoomSessions.AsNoTracking()
            join participant in db.FocusRoomParticipants.AsNoTracking() on session.Id equals participant.SessionId
            where session.RoomId == roomId && session.EndedAt == null && participant.UserId == userId && participant.LeftAt == null && participant.LastSeenAt >= activeAfter
            select session.Id).SingleOrDefaultAsync(cancellationToken);
        return sessionId != Guid.Empty ? sessionId : throw new KeyNotFoundException("An active room membership is required.");
    }

    private async Task EnforceRateLimitAsync(string userId, CancellationToken cancellationToken)
    {
        var since = DateTimeOffset.UtcNow.AddSeconds(-5);
        var recent = await db.FocusRoomMessages.CountAsync(x => x.SenderId == userId && x.CreatedAt >= since, cancellationToken);
        if (recent >= 6) throw new ArgumentException("Please wait a moment before sending another room message.");
    }

    private async Task<IReadOnlyList<FocusRoomMessageView>> MapMessagesAsync(IReadOnlyList<FocusRoomMessage> messages, CancellationToken cancellationToken)
    {
        if (messages.Count == 0) return [];
        var userIds = messages.Select(x => x.SenderId).Concat(messages.Where(x => x.RecipientId is not null).Select(x => x.RecipientId!)).Distinct().ToArray();
        var profiles = await db.UserProfiles.AsNoTracking().Where(x => userIds.Contains(x.UserId))
            .ToDictionaryAsync(x => x.UserId, x => x.DisplayName, cancellationToken);
        return messages.Select(x => new FocusRoomMessageView(x.Id, x.SenderId, profiles.GetValueOrDefault(x.SenderId) ?? "", x.RecipientId,
            x.RecipientId is null ? null : profiles.GetValueOrDefault(x.RecipientId) ?? "", x.Kind, x.Content, x.CreatedAt)).ToList();
    }
}
