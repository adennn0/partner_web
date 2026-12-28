using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Domain.Accounts;
using Partner.Domain.Challenges;
using Partner.Domain.Focus;
using Partner.Domain.Activities;
using Partner.Infrastructure.Persistence;

namespace Partner.Api.Accounts;

/// <summary>
/// Removes account-specific/private data while retaining shared activity and moderation history
/// under an inaccessible, pseudonymous Identity row so foreign-key cascades cannot erase peers' data.
/// </summary>
public sealed class AccountDeletionService(PartnerDbContext db)
{
    public const string DeletedSecurityStamp = "partner-account-deleted";

    public async Task DeleteAsync(IdentityUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (string.IsNullOrWhiteSpace(user.Id)) throw new ArgumentException("An account is required.", nameof(user));

        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var connections = await db.Connections
            .Where(x => x.UserLowId == user.Id || x.UserHighId == user.Id)
            .ToListAsync(cancellationToken);
        foreach (var connection in connections)
        {
            if (connection.Status == ConnectionStatus.Active) connection.End(user.Id);
        }
        var connectionIds = connections.Select(x => x.Id).ToArray();
        var conversations = await db.DirectConversations
            .Where(x => connectionIds.Contains(x.ConnectionId))
            .ToListAsync(cancellationToken);
        foreach (var conversation in conversations) conversation.Close();

        var sourceRequestIds = connections.Select(x => x.SourceRequestId).ToArray();
        var userRequests = await db.WorkRequests
            .Where(x => x.RequesterUserId == user.Id || x.RecipientUserId == user.Id)
            .ToListAsync(cancellationToken);
        foreach (var request in userRequests.Where(x => sourceRequestIds.Contains(x.Id)))
            db.Entry(request).Property(nameof(WorkRequest.Message)).CurrentValue = null;
        db.WorkRequests.RemoveRange(userRequests.Where(x => !sourceRequestIds.Contains(x.Id)));

        var rooms = await db.FocusRooms.Where(x => x.OwnerId == user.Id).ToListAsync(cancellationToken);
        foreach (var room in rooms) room.Close();
        var roomIds = rooms.Select(x => x.Id).ToArray();
        var liveSessions = await db.FocusRoomSessions
            .Where(x => roomIds.Contains(x.RoomId) && x.EndedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var session in liveSessions) session.Complete();

        var userParticipants = await db.FocusRoomParticipants
            .Where(x => x.UserId == user.Id)
            .ToListAsync(cancellationToken);
        foreach (var participant in userParticipants.Where(x => x.LeftAt == null)) participant.Leave();
        var participantIds = userParticipants.Select(x => x.Id).ToArray();
        db.FocusTimerEvents.RemoveRange(await db.FocusTimerEvents
            .Where(x => participantIds.Contains(x.ParticipantId))
            .ToListAsync(cancellationToken));

        var ownedChallenges = await db.Challenges.Where(x => x.CreatedBy == user.Id).ToListAsync(cancellationToken);
        foreach (var challenge in ownedChallenges)
        {
            var successor = await (from participant in db.ChallengeParticipants
                    join candidate in db.Users on participant.UserId equals candidate.Id
                    where participant.ChallengeId == challenge.Id
                        && participant.UserId != user.Id
                        && participant.Status == ChallengeParticipantStatus.Accepted
                        && candidate.SecurityStamp != DeletedSecurityStamp
                    orderby participant.JoinedAt, participant.InvitedAt
                    select participant.UserId)
                .FirstOrDefaultAsync(cancellationToken);
            if (successor is not null) challenge.TransferOwnership(successor);
        }

        var challengeParticipants = await db.ChallengeParticipants
            .Where(x => x.UserId == user.Id)
            .ToListAsync(cancellationToken);
        var challengeParticipantIds = challengeParticipants.Select(x => x.Id).ToArray();
        db.ChallengeProgress.RemoveRange(await db.ChallengeProgress
            .Where(x => x.UserId == user.Id)
            .ToListAsync(cancellationToken));
        db.ChallengeAwards.RemoveRange(await db.ChallengeAwards
            .Where(x => challengeParticipantIds.Contains(x.ParticipantId))
            .ToListAsync(cancellationToken));
        foreach (var participant in challengeParticipants)
        {
            if (participant.Status == ChallengeParticipantStatus.Accepted)
                participant.Leave(DateTimeOffset.UtcNow);
            else if (participant.Status == ChallengeParticipantStatus.Invited)
                participant.Decline(DateTimeOffset.UtcNow);
        }

        var ownedActivities = await db.Activities.Where(x => x.OwnerId == user.Id).ToListAsync(cancellationToken);
        var deletionTime = DateTimeOffset.UtcNow;
        foreach (var activity in ownedActivities)
        {
            if (activity.StatusAt(deletionTime) == ActivityStatus.Scheduled) activity.Cancel(deletionTime);
            activity.ClearPrivateJoinDetails();
        }
        var activityParticipations = await db.ActivityParticipations
            .Where(x => x.UserId == user.Id)
            .ToListAsync(cancellationToken);
        foreach (var participation in activityParticipations)
        {
            if (participation.Status is ActivityParticipationStatus.Accepted or ActivityParticipationStatus.Requested)
                participation.Leave();
        }

        db.Goals.RemoveRange(await db.Goals.Where(x => x.OwnerId == user.Id).ToListAsync(cancellationToken));
        db.GoalCategorySuggestions.RemoveRange(await db.GoalCategorySuggestions
            .Where(x => x.UserId == user.Id).ToListAsync(cancellationToken));
        db.GoalReminderPreferences.RemoveRange(await db.GoalReminderPreferences
            .Where(x => x.UserId == user.Id).ToListAsync(cancellationToken));
        db.MatchPreferences.RemoveRange(await db.MatchPreferences
            .Where(x => x.UserId == user.Id).ToListAsync(cancellationToken));
        db.UserPreferences.RemoveRange(await db.UserPreferences
            .Where(x => x.UserId == user.Id).ToListAsync(cancellationToken));
        db.UserProfiles.RemoveRange(await db.UserProfiles
            .Where(x => x.UserId == user.Id).ToListAsync(cancellationToken));
        db.UserBlocks.RemoveRange(await db.UserBlocks
            .Where(x => x.BlockerUserId == user.Id || x.BlockedUserId == user.Id)
            .ToListAsync(cancellationToken));
        db.FocusRoomMutes.RemoveRange(await db.FocusRoomMutes
            .Where(x => x.UserId == user.Id).ToListAsync(cancellationToken));

        // Identity child rows can contain authentication material and must not survive account deletion.
        db.UserClaims.RemoveRange(await db.UserClaims.Where(x => x.UserId == user.Id).ToListAsync(cancellationToken));
        db.UserLogins.RemoveRange(await db.UserLogins.Where(x => x.UserId == user.Id).ToListAsync(cancellationToken));
        db.UserTokens.RemoveRange(await db.UserTokens.Where(x => x.UserId == user.Id).ToListAsync(cancellationToken));
        db.UserRoles.RemoveRange(await db.UserRoles.Where(x => x.UserId == user.Id).ToListAsync(cancellationToken));

        user.UserName = $"deleted-{user.Id}";
        user.NormalizedUserName = user.UserName.ToUpperInvariant();
        user.Email = null;
        user.NormalizedEmail = null;
        user.EmailConfirmed = false;
        user.PasswordHash = null;
        user.PhoneNumber = null;
        user.PhoneNumberConfirmed = false;
        user.TwoFactorEnabled = false;
        user.LockoutEnabled = true;
        user.LockoutEnd = DateTimeOffset.MaxValue;
        user.AccessFailedCount = 0;
        user.SecurityStamp = DeletedSecurityStamp;
        user.ConcurrencyStamp = Guid.NewGuid().ToString("N");

        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    public Task<bool> IsDeletedAsync(string userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().AnyAsync(x => x.Id == userId && x.SecurityStamp == DeletedSecurityStamp, cancellationToken);
}
