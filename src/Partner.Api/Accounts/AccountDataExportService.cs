using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Partner.Infrastructure.Persistence;

namespace Partner.Api.Accounts;

public sealed class AccountDataExportService(PartnerDbContext db)
{
    private static readonly JsonSerializerOptions ExportJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public async Task<byte[]> CreateAsync(string userId, string? email, bool emailConfirmed, CancellationToken ct)
    {
        var profile = await db.UserProfiles.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new { x.DisplayName, x.Bio, x.Languages, x.Timezone, x.Discoverable, x.UpdatedAt }).SingleOrDefaultAsync(ct);
        var preferences = await db.UserPreferences.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new { x.Locale, x.Theme, x.ReducedMotion, x.ReceiveFocusEmotes, x.ProductAnalyticsEnabled, x.UpdatedAt }).SingleOrDefaultAsync(ct);
        var matchPreferences = await db.MatchPreferences.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new { x.Languages, x.Categories, x.WorkMode, x.ShareCategories, x.Level, x.DesiredLevel,
                x.AvailabilityDays, x.AvailabilityStartHour, x.AvailabilityEndHour, x.UpdatedAt }).SingleOrDefaultAsync(ct);
        var goalReminders = await db.GoalReminderPreferences.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new { x.Enabled, x.IntervalDays, x.ReminderTime, x.QuietStart, x.QuietEnd, x.Timezone, x.LastDismissedAt }).SingleOrDefaultAsync(ct);

        var goals = await db.Goals.AsNoTracking().Where(x => x.OwnerId == userId).OrderBy(x => x.CreatedAt).ToListAsync(ct);
        var goalIds = goals.Select(x => x.Id).ToArray();
        var metrics = await db.GoalMetrics.AsNoTracking().Where(x => goalIds.Contains(x.GoalId)).ToListAsync(ct);
        var metricIds = metrics.Select(x => x.Id).ToArray();
        var progress = await db.GoalProgressEntries.AsNoTracking().Where(x => metricIds.Contains(x.GoalMetricId) && x.UserId == userId)
            .OrderBy(x => x.OccurredAt).ToListAsync(ct);
        var tasks = await db.GoalTasks.AsNoTracking().Where(x => goalIds.Contains(x.GoalId))
            .OrderBy(x => x.CreatedAt).ToListAsync(ct);
        var streakPlans = await db.GoalStreakPlans.AsNoTracking().Where(x => goalIds.Contains(x.GoalId)).ToListAsync(ct);
        var categorySuggestions = await db.GoalCategorySuggestions.AsNoTracking().Where(x => x.UserId == userId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => new { x.Label, x.ParentId, x.CreatedAt, x.Status, x.ReviewedAt, x.PublishedCategoryId, x.ReviewNote }).ToListAsync(ct);

        var blocks = await db.UserBlocks.AsNoTracking().Where(x => x.BlockerUserId == userId || x.BlockedUserId == userId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => new { Direction = x.BlockerUserId == userId ? "blockedByMe" : "blockedMe", x.CreatedAt }).ToListAsync(ct);
        var mutedRooms = await (from mute in db.FocusRoomMutes.AsNoTracking()
            join room in db.FocusRooms.AsNoTracking() on mute.RoomId equals room.Id
            where mute.UserId == userId
            orderby mute.MutedAt
            select new { room.Title, room.Language, mute.MutedAt }).ToListAsync(ct);
        var authoredRoomMessages = await (from message in db.FocusRoomMessages.AsNoTracking()
            join session in db.FocusRoomSessions.AsNoTracking() on message.SessionId equals session.Id
            join room in db.FocusRooms.AsNoTracking() on session.RoomId equals room.Id
            where message.SenderId == userId
            orderby message.CreatedAt
            select new { room.Title, message.Kind, message.Content, message.CreatedAt }).ToListAsync(ct);
        var submittedReports = await db.FocusRoomReports.AsNoTracking().Where(x => x.ReporterId == userId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => new { TargetType = x.TargetMessageId != null ? "message" : "participant",
                x.Reason, x.Details, x.Status, x.CreatedAt, x.ReviewedAt, x.Decision }).ToListAsync(ct);
        var ownedRooms = await db.FocusRooms.AsNoTracking().Where(x => x.OwnerId == userId).OrderBy(x => x.CreatedAt)
            .Select(x => new { x.Title, x.Purpose, x.Language, x.Capacity, x.Status, x.CreatedAt, x.UpdatedAt }).ToListAsync(ct);
        var roomParticipation = await (from participant in db.FocusRoomParticipants.AsNoTracking()
            join session in db.FocusRoomSessions.AsNoTracking() on participant.SessionId equals session.Id
            join room in db.FocusRooms.AsNoTracking() on session.RoomId equals room.Id
            where participant.UserId == userId
            orderby participant.JoinedAt
            select new { ParticipantId = participant.Id, room.Title, room.Purpose, room.Language,
                SessionStartedAt = session.StartedAt, SessionEndedAt = session.EndedAt,
                participant.JoinedAt, participant.LeftAt, participant.RemovedAt }).ToListAsync(ct);
        var participantIds = roomParticipation.Select(x => x.ParticipantId).ToArray();
        var focusTimerEvents = await (from timerEvent in db.FocusTimerEvents.AsNoTracking()
            join participant in db.FocusRoomParticipants.AsNoTracking() on timerEvent.ParticipantId equals participant.Id
            join session in db.FocusRoomSessions.AsNoTracking() on participant.SessionId equals session.Id
            join room in db.FocusRooms.AsNoTracking() on session.RoomId equals room.Id
            where participantIds.Contains(timerEvent.ParticipantId)
            orderby timerEvent.OccurredAt
            select new { RoomTitle = room.Title, timerEvent.Type, timerEvent.OccurredAt }).ToListAsync(ct);

        var requests = await db.WorkRequests.AsNoTracking()
            .Where(x => x.RequesterUserId == userId || x.RecipientUserId == userId).OrderBy(x => x.CreatedAt)
            .Select(x => new { Direction = x.RequesterUserId == userId ? "outgoing" : "incoming",
                x.Message, x.Status, x.CreatedAt, x.DecidedAt }).ToListAsync(ct);
        var connections = await db.Connections.AsNoTracking()
            .Where(x => x.UserLowId == userId || x.UserHighId == userId).OrderBy(x => x.AcceptedAt)
            .Select(x => new { x.Id, x.Status, x.AcceptedAt, x.EndedAt }).ToListAsync(ct);
        var connectionIds = connections.Select(x => x.Id).ToArray();
        var conversations = await db.DirectConversations.AsNoTracking().Where(x => connectionIds.Contains(x.ConnectionId))
            .Select(x => new { x.Id, x.ConnectionId, x.CreatedAt, x.ClosedAt }).ToListAsync(ct);
        var conversationIds = conversations.Select(x => x.Id).ToArray();
        var directMessages = await (from message in db.DirectMessages.AsNoTracking()
            join conversation in db.DirectConversations.AsNoTracking() on message.ConversationId equals conversation.Id
            where conversationIds.Contains(message.ConversationId)
            orderby message.CreatedAt, message.Id
            select new { message.ConversationId, Sender = message.SenderUserId == userId ? "me" : "other",
                message.Body, message.CreatedAt }).ToListAsync(ct);

        var ownChallengeParticipants = await db.ChallengeParticipants.AsNoTracking().Where(x => x.UserId == userId).ToListAsync(ct);
        var ownParticipantIds = ownChallengeParticipants.Select(x => x.Id).ToArray();
        var ownChallengeIds = ownChallengeParticipants.Select(x => x.ChallengeId).ToArray();
        var ownedChallengeIds = await db.Challenges.AsNoTracking().Where(x => x.CreatedBy == userId).Select(x => x.Id).ToArrayAsync(ct);
        var challengeIds = ownChallengeIds.Concat(ownedChallengeIds).Distinct().ToArray();
        var challenges = await db.Challenges.AsNoTracking().Where(x => challengeIds.Contains(x.Id)).OrderBy(x => x.CreatedAt)
            .Select(x => new { x.Id, x.Title, x.Description, x.GoalId, x.Category, x.Capacity, x.TargetValue,
                x.MetricUnit, x.Type, x.StartsAt, x.EndsAt, x.Timezone, x.AllowLateJoin, x.Visibility, x.Status,
                x.CreatedAt, x.UpdatedAt, CreatedByMe = x.CreatedBy == userId }).ToListAsync(ct);
        var challengeProgress = await db.ChallengeProgress.AsNoTracking()
            .Where(x => x.UserId == userId && challengeIds.Contains(x.ChallengeId)).OrderBy(x => x.RecordedAt)
            .Select(x => new { x.ChallengeId, x.Value, x.Note, x.RecordedAt }).ToListAsync(ct);
        var challengeAwards = await db.ChallengeAwards.AsNoTracking().Where(x => ownParticipantIds.Contains(x.ParticipantId))
            .Join(db.ChallengeParticipants.AsNoTracking(), award => award.ParticipantId, participant => participant.Id,
                (award, participant) => new { participant.ChallengeId, award.AwardedAt }).ToListAsync(ct);

        var activityParticipations = await db.ActivityParticipations.AsNoTracking().Where(x => x.UserId == userId)
            .OrderBy(x => x.JoinedAt).ToListAsync(ct);
        var participationActivityIds = activityParticipations.Select(x => x.ActivityId).ToArray();
        var ownedActivityIds = await db.Activities.AsNoTracking().Where(x => x.OwnerId == userId).Select(x => x.Id).ToArrayAsync(ct);
        var activityIds = participationActivityIds.Concat(ownedActivityIds).Distinct().ToArray();
        var activities = await db.Activities.AsNoTracking().Where(x => activityIds.Contains(x.Id)).OrderBy(x => x.CreatedAt)
            .Select(x => new { x.Id, x.Title, x.Description, x.CategoryId, x.Format, x.StartsAt, x.EndsAt, x.Timezone,
                x.City, x.Area, x.PrivateJoinDetails, x.JoinPolicy, x.Capacity, x.Status, x.CreatedAt, x.UpdatedAt,
                IsHost = x.OwnerId == userId }).ToListAsync(ct);

        var export = new
        {
            schemaVersion = 4,
            exportedAt = DateTimeOffset.UtcNow,
            account = new { email, emailConfirmed },
            profile,
            preferences,
            matchPreferences,
            goalReminders,
            blocks,
            mutedRooms,
            ownedRooms,
            roomParticipation = roomParticipation.Select(x => new { x.Title, x.Purpose, x.Language,
                x.SessionStartedAt, x.SessionEndedAt, x.JoinedAt, x.LeftAt, x.RemovedAt }),
            focusTimerEvents,
            authoredRoomMessages,
            submittedReports,
            goals = goals.Select(goal => new
            {
                goal.Id, goal.Title, goal.Description, goal.CategoryId, goal.TargetDate, goal.Timezone,
                goal.Status, goal.Visibility, goal.CreatedAt, goal.UpdatedAt,
                tasks = tasks.Where(task => task.GoalId == goal.Id).Select(task => new { task.Title, task.CreatedAt, task.CompletedAt }),
                streakPlan = streakPlans.Where(plan => plan.GoalId == goal.Id)
                    .Select(plan => new { plan.Enabled, plan.DaysMask, plan.WeeklyFlex, plan.StartsOn }).SingleOrDefault(),
                metrics = metrics.Where(metric => metric.GoalId == goal.Id).Select(metric => new
                {
                    metric.Type, metric.Unit, metric.TargetValue, metric.CreatedAt,
                    progress = progress.Where(entry => entry.GoalMetricId == metric.Id)
                        .Select(entry => new { entry.Value, entry.OccurredAt, entry.Note, entry.CreatedAt })
                })
            }),
            categorySuggestions,
            connectionRequests = requests,
            connections = connections.Select(x => new { x.Status, x.AcceptedAt, x.EndedAt,
                conversation = conversations.Where(conversation => conversation.ConnectionId == x.Id)
                    .Select(conversation => new { conversation.CreatedAt, conversation.ClosedAt }).SingleOrDefault() }),
            directMessages,
            challenges = challenges.Select(challenge => new
            {
                challenge.Id, challenge.Title, challenge.Description, challenge.GoalId, challenge.Category,
                challenge.Capacity, challenge.TargetValue, challenge.MetricUnit, challenge.Type, challenge.StartsAt,
                challenge.EndsAt, challenge.Timezone, challenge.AllowLateJoin, challenge.Visibility, challenge.Status,
                challenge.CreatedAt, challenge.UpdatedAt, challenge.CreatedByMe,
                myParticipation = ownChallengeParticipants.Where(x => x.ChallengeId == challenge.Id)
                    .Select(x => new { x.Status, x.InvitedAt, x.JoinedAt, x.LeftAt, x.ParticipationStartsAt, x.ParticipationEndsAt })
                    .SingleOrDefault()
            }),
            challengeProgress,
            challengeAwards,
            activities = activities.Select(activity => new
            {
                activity.Title, activity.Description, activity.CategoryId, activity.Format,
                activity.StartsAt, activity.EndsAt, activity.Timezone, activity.City, activity.Area,
                privateJoinDetails = activity.IsHost || activityParticipations.Any(x => x.ActivityId == activity.Id && x.Status == Partner.Domain.Activities.ActivityParticipationStatus.Accepted)
                    ? activity.PrivateJoinDetails : null,
                activity.JoinPolicy, activity.Capacity, activity.Status, activity.CreatedAt, activity.UpdatedAt,
                activity.IsHost,
                myParticipation = activityParticipations.Where(x => x.ActivityId == activity.Id)
                    .Select(x => new { x.Status, x.JoinedAt, x.UpdatedAt }).SingleOrDefault()
            })
        };
        return JsonSerializer.SerializeToUtf8Bytes(export, ExportJsonOptions);
    }
}
