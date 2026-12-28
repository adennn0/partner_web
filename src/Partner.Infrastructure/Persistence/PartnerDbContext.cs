using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Partner.Domain.Goals;
using Partner.Domain.Accounts;
using Partner.Domain.Focus;
using Partner.Domain.Challenges;
using Partner.Domain.Activities;

namespace Partner.Infrastructure.Persistence;

public sealed class PartnerDbContext(DbContextOptions<PartnerDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Goal> Goals => Set<Goal>();
    public DbSet<GoalTask> GoalTasks => Set<GoalTask>();
    public DbSet<GoalStreakPlan> GoalStreakPlans => Set<GoalStreakPlan>();
    public DbSet<GoalCategorySuggestion> GoalCategorySuggestions => Set<GoalCategorySuggestion>();
    public DbSet<GoalMetric> GoalMetrics => Set<GoalMetric>();
    public DbSet<GoalProgressEntry> GoalProgressEntries => Set<GoalProgressEntry>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<UserPreference> UserPreferences => Set<UserPreference>();
    public DbSet<ProductEventCount> ProductEventCounts => Set<ProductEventCount>();
    public DbSet<GoalReminderPreference> GoalReminderPreferences => Set<GoalReminderPreference>();
    public DbSet<MatchPreference> MatchPreferences => Set<MatchPreference>();
    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();
    public DbSet<WorkRequest> WorkRequests => Set<WorkRequest>();
    public DbSet<Connection> Connections => Set<Connection>();
    public DbSet<DirectConversation> DirectConversations => Set<DirectConversation>();
    public DbSet<DirectMessage> DirectMessages => Set<DirectMessage>();
    public DbSet<FocusRoom> FocusRooms => Set<FocusRoom>();
    public DbSet<FocusRoomSession> FocusRoomSessions => Set<FocusRoomSession>();
    public DbSet<FocusRoomParticipant> FocusRoomParticipants => Set<FocusRoomParticipant>();
    public DbSet<FocusTimerEvent> FocusTimerEvents => Set<FocusTimerEvent>();
    public DbSet<FocusRoomMessage> FocusRoomMessages => Set<FocusRoomMessage>();
    public DbSet<FocusRoomMessageOutbox> FocusRoomMessageOutbox => Set<FocusRoomMessageOutbox>();
    public DbSet<FocusRoomReport> FocusRoomReports => Set<FocusRoomReport>();
    public DbSet<FocusRoomMute> FocusRoomMutes => Set<FocusRoomMute>();
    public DbSet<Challenge> Challenges => Set<Challenge>();
    public DbSet<ChallengeParticipant> ChallengeParticipants => Set<ChallengeParticipant>();
    public DbSet<ChallengeProgress> ChallengeProgress => Set<ChallengeProgress>();
    public DbSet<ChallengeAward> ChallengeAwards => Set<ChallengeAward>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<ActivityParticipation> ActivityParticipations => Set<ActivityParticipation>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema("partner");
        builder.Entity<ProductEventCount>(entity =>
        {
            entity.ToTable("product_event_counts");
            entity.HasKey(x => new { x.Day, x.EventName, x.Version });
            entity.Property(x => x.EventName).HasMaxLength(80);
        });
        builder.Entity<GoalReminderPreference>(entity =>
        {
            entity.ToTable("goal_reminder_preferences");
            entity.HasKey(x => x.UserId);
            entity.Property(x => x.UserId).HasMaxLength(450);
            entity.Property(x => x.Timezone).HasMaxLength(100).IsRequired();
            entity.HasOne<IdentityUser>().WithOne().HasForeignKey<GoalReminderPreference>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<GoalCategorySuggestion>(entity =>
        {
            entity.ToTable("goal_category_suggestions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Label).HasMaxLength(80).IsRequired();
            entity.Property(x => x.ParentId).HasMaxLength(120);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsConcurrencyToken();
            entity.Property(x => x.PublishedCategoryId).HasMaxLength(120);
            entity.Property(x => x.ReviewNote).HasMaxLength(500);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.Status, x.CreatedAt });
        });
        builder.Entity<GoalStreakPlan>(entity =>
        {
            entity.ToTable("goal_streak_plans");
            entity.HasKey(x => x.GoalId);
            entity.HasOne<Goal>().WithMany().HasForeignKey(x => x.GoalId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<GoalTask>(entity =>
        {
            entity.ToTable("goal_tasks");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(160).IsRequired();
            entity.HasOne<Goal>().WithMany().HasForeignKey(x => x.GoalId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.GoalId, x.CreatedAt });
        });
        builder.Entity<UserProfile>(entity =>
        {
            entity.ToTable("user_profiles");
            entity.HasKey(x => x.UserId);
            entity.Property(x => x.UserId).HasMaxLength(450);
            entity.Property(x => x.DisplayName).HasMaxLength(50);
            entity.Property(x => x.Bio).HasMaxLength(280);
            entity.Property(x => x.Languages).HasColumnType("text[]").IsRequired();
            entity.Property(x => x.Timezone).HasMaxLength(100).IsRequired();
            entity.HasOne<IdentityUser>().WithOne().HasForeignKey<UserProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<UserPreference>(entity =>
        {
            entity.ToTable("user_preferences");
            entity.HasKey(x => x.UserId);
            entity.Property(x => x.UserId).HasMaxLength(450);
            entity.Property(x => x.Locale).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Theme).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.ReceiveFocusEmotes).HasDefaultValue(true).IsRequired();
            entity.Property(x => x.ProductAnalyticsEnabled).HasDefaultValue(false).IsRequired();
            entity.HasOne<IdentityUser>().WithOne().HasForeignKey<UserPreference>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<MatchPreference>(entity =>
        {
            entity.ToTable("match_preferences");
            entity.HasKey(x => x.UserId);
            entity.Property(x => x.UserId).HasMaxLength(450);
            entity.Property(x => x.Languages).HasColumnType("text[]").IsRequired();
            entity.Property(x => x.Categories).HasColumnType("text[]").IsRequired();
            entity.Property(x => x.WorkMode).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.ShareCategories).HasDefaultValue(false);
            entity.Property(x => x.Level).HasConversion<string>().HasMaxLength(16).HasDefaultValue(MatchLevel.Unspecified);
            entity.Property(x => x.DesiredLevel).HasConversion<string>().HasMaxLength(16).HasDefaultValue(DesiredLevel.Any);
            entity.Property(x => x.AvailabilityDays).HasDefaultValue(0);
            entity.Property(x => x.AvailabilityStartHour).HasDefaultValue(9);
            entity.Property(x => x.AvailabilityEndHour).HasDefaultValue(17);
            entity.HasOne<IdentityUser>().WithOne().HasForeignKey<MatchPreference>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<UserBlock>(entity =>
        {
            entity.ToTable("user_blocks", table => table.HasCheckConstraint("ck_user_blocks_not_self", "\"BlockerUserId\" <> \"BlockedUserId\""));
            entity.HasKey(x => new { x.BlockerUserId, x.BlockedUserId });
            entity.Property(x => x.BlockerUserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.BlockedUserId).HasMaxLength(450).IsRequired();
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.BlockerUserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.BlockedUserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.BlockedUserId, x.BlockerUserId });
        });
        builder.Entity<WorkRequest>(entity =>
        {
            entity.ToTable("work_requests", table => table.HasCheckConstraint("ck_work_requests_distinct_users", "\"RequesterUserId\" <> \"RecipientUserId\""));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequesterUserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.RecipientUserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Message).HasMaxLength(280);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.RequesterUserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.RecipientUserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.RequesterUserId, x.Status, x.CreatedAt });
            entity.HasIndex(x => new { x.RecipientUserId, x.Status, x.CreatedAt });
        });
        builder.Entity<Connection>(entity =>
        {
            entity.ToTable("connections", table => table.HasCheckConstraint("ck_connections_distinct_users", "\"UserLowId\" < \"UserHighId\""));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.UserLowId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.UserHighId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserLowId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserHighId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<WorkRequest>().WithMany().HasForeignKey(x => x.SourceRequestId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.UserLowId, x.UserHighId, x.Status }).IsUnique().HasFilter("\"Status\" = 'Active'");
        });
        builder.Entity<DirectConversation>(entity =>
        {
            entity.ToTable("direct_conversations");
            entity.HasKey(x => x.Id);
            entity.HasOne<Connection>().WithMany().HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => x.ConnectionId).IsUnique();
        });
        builder.Entity<DirectMessage>(entity =>
        {
            entity.ToTable("direct_messages", table => table.HasCheckConstraint("ck_direct_messages_body_length", "char_length(btrim(\"Body\")) between 1 and 1000"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityByDefaultColumn();
            entity.Property(x => x.SenderUserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Body).HasMaxLength(1000).IsRequired();
            entity.HasOne<DirectConversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.SenderUserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.ConversationId, x.Id });
            entity.HasIndex(x => new { x.SenderUserId, x.CreatedAt });
        });
        builder.Entity<Goal>(entity =>
        {
            entity.ToTable("goals", table => table.HasCheckConstraint("ck_goals_title_length", "char_length(\"Title\") between 1 and 160"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OwnerId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.Property(x => x.CategoryId).HasMaxLength(120);
            entity.Property(x => x.Timezone).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            entity.Property(x => x.Visibility).HasConversion<string>().HasMaxLength(24);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.OwnerId, x.Status, x.UpdatedAt });
        });
        builder.Entity<GoalMetric>(entity =>
        {
            entity.ToTable("goal_metrics", table => table.HasCheckConstraint("ck_goal_metrics_target_nonnegative", "\"TargetValue\" is null or \"TargetValue\" >= 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(24);
            entity.Property(x => x.Unit).HasMaxLength(32).IsRequired();
            entity.Property(x => x.TargetValue).HasPrecision(18, 4);
            entity.HasOne<Goal>().WithMany().HasForeignKey(x => x.GoalId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => x.GoalId);
        });
        builder.Entity<GoalProgressEntry>(entity =>
        {
            entity.ToTable("goal_progress_entries", table => table.HasCheckConstraint("ck_goal_progress_positive_value", "\"Value\" > 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Value).HasPrecision(18, 4);
            entity.Property(x => x.Note).HasMaxLength(500);
            entity.HasOne<GoalMetric>().WithMany().HasForeignKey(x => x.GoalMetricId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.GoalMetricId, x.OccurredAt });
        });
        builder.Entity<FocusRoom>(entity =>
        {
            entity.ToTable("focus_rooms", table => table.HasCheckConstraint("ck_focus_rooms_capacity", "\"Capacity\" between 2 and 20"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OwnerId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Purpose).HasMaxLength(280).IsRequired();
            entity.Property(x => x.Language).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.Status, x.Language, x.CreatedAt });
        });
        builder.Entity<FocusRoomSession>(entity =>
        {
            entity.ToTable("focus_room_sessions");
            entity.HasKey(x => x.Id);
            entity.HasOne<FocusRoom>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => x.RoomId).IsUnique().HasFilter("\"EndedAt\" IS NULL");
        });
        builder.Entity<FocusRoomParticipant>(entity =>
        {
            entity.ToTable("focus_room_participants");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.RemovedByUserId).HasMaxLength(450);
            entity.HasOne<FocusRoomSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.RemovedByUserId).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(x => new { x.SessionId, x.UserId }).IsUnique().HasFilter("\"LeftAt\" IS NULL");
            entity.HasIndex(x => new { x.SessionId, x.JoinedAt });
        });
        builder.Entity<FocusTimerEvent>(entity =>
        {
            entity.ToTable("focus_timer_events", table => table.HasCheckConstraint("ck_focus_timer_events_payload_version", "\"PayloadVersion\" > 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
            entity.HasOne<FocusRoomParticipant>().WithMany().HasForeignKey(x => x.ParticipantId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.ParticipantId, x.OccurredAt, x.Id });
            entity.HasIndex(x => new { x.ParticipantId, x.CommandId }).IsUnique();
        });
        builder.Entity<FocusRoomMessage>(entity =>
        {
            entity.ToTable("focus_room_messages", table => table.HasCheckConstraint("ck_focus_room_messages_payload",
                "((\"Kind\" = 'Chat' AND \"RecipientId\" IS NULL AND char_length(btrim(\"Content\")) BETWEEN 1 AND 1000) OR (\"Kind\" = 'Emote' AND \"RecipientId\" IS NOT NULL AND \"SenderId\" <> \"RecipientId\" AND \"Content\" IN ('keep-up','you-got-this','nice-work')))"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityByDefaultColumn();
            entity.Property(x => x.SenderId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.RecipientId).HasMaxLength(450);
            entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.Content).HasMaxLength(1000).IsRequired();
            entity.HasOne<FocusRoomSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.SenderId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.RecipientId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.SessionId, x.Id });
            entity.HasIndex(x => new { x.SenderId, x.CreatedAt });
        });
        builder.Entity<FocusRoomMessageOutbox>(entity =>
        {
            entity.ToTable("focus_room_message_outbox");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).UseIdentityByDefaultColumn();
            entity.Property(x => x.LastError).HasMaxLength(400);
            entity.HasOne<FocusRoomSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<FocusRoomMessage>().WithMany().HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.PublishedAt, x.NextAttemptAt, x.Id });
            entity.HasIndex(x => x.MessageId).IsUnique();
        });
        builder.Entity<FocusRoomReport>(entity =>
        {
            entity.ToTable("focus_room_reports", table => table.HasCheckConstraint("ck_focus_room_reports_target", "((\"TargetMessageId\" IS NOT NULL AND \"TargetUserId\" IS NULL) OR (\"TargetMessageId\" IS NULL AND \"TargetUserId\" IS NOT NULL))"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ReporterId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.TargetUserId).HasMaxLength(450);
            entity.Property(x => x.ReviewedById).HasMaxLength(450);
            entity.Property(x => x.Reason).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.Decision).HasConversion<string>().HasMaxLength(24);
            entity.Property(x => x.Details).HasMaxLength(500);
            entity.HasOne<FocusRoom>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<FocusRoomSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.ReporterId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.TargetUserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<FocusRoomMessage>().WithMany().HasForeignKey(x => x.TargetMessageId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.RoomId, x.Status, x.CreatedAt });
            entity.HasIndex(x => new { x.ReporterId, x.TargetMessageId }).IsUnique().HasFilter("\"TargetMessageId\" IS NOT NULL");
            entity.HasIndex(x => new { x.ReporterId, x.SessionId, x.TargetUserId }).IsUnique().HasFilter("\"TargetUserId\" IS NOT NULL");
        });
        builder.Entity<FocusRoomMute>(entity =>
        {
            entity.ToTable("focus_room_mutes");
            entity.HasKey(x => new { x.UserId, x.RoomId });
            entity.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<FocusRoom>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => x.RoomId);
        });
        builder.Entity<Challenge>(entity =>
        {
            entity.ToTable("challenges");
            entity.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(800);
            entity.Property(x => x.TargetValue).HasPrecision(14, 3);
            entity.Property(x => x.MetricUnit).HasMaxLength(32).IsRequired();
              entity.Property(x => x.Category).HasMaxLength(24).HasDefaultValue("other").IsRequired();
              entity.Property(x => x.Capacity).HasDefaultValue(10).IsRequired();
            entity.Property(x => x.Timezone).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.Visibility).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Goal>().WithMany().HasForeignKey(x => x.GoalId).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(x => new { x.CreatedBy, x.Status, x.StartsAt });
        });
        builder.Entity<ChallengeParticipant>(entity =>
        {
            entity.ToTable("challenge_participants");
            entity.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.HasOne<Challenge>().WithMany().HasForeignKey(x => x.ChallengeId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.ChallengeId, x.UserId }).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.Status, x.JoinedAt });
        });
        builder.Entity<ChallengeProgress>(entity =>
        {
            entity.ToTable("challenge_progress");
            entity.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Value).HasPrecision(14, 3);
            entity.Property(x => x.Note).HasMaxLength(280);
            entity.Property(x => x.SourceKey).HasMaxLength(100).IsRequired();
            entity.HasOne<Challenge>().WithMany().HasForeignKey(x => x.ChallengeId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.ChallengeId, x.UserId, x.RecordedAt });
            entity.HasIndex(x => new { x.ChallengeId, x.UserId, x.SourceKey }).IsUnique();
        });
        builder.Entity<ChallengeAward>(entity =>
        {
            entity.ToTable("challenge_awards");
            entity.HasKey(x => x.ParticipantId);
            entity.HasOne<ChallengeParticipant>().WithMany().HasForeignKey(x => x.ParticipantId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<Activity>(entity =>
        {
            entity.ToTable("activities");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OwnerId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000);
            entity.Property(x => x.CategoryId).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Format).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.Timezone).HasMaxLength(100).IsRequired();
            entity.Property(x => x.City).HasMaxLength(100);
            entity.Property(x => x.Area).HasMaxLength(100);
            entity.Property(x => x.PrivateJoinDetails).HasMaxLength(1000);
            entity.Property(x => x.JoinPolicy).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.Status, x.StartsAt, x.CategoryId });
            entity.HasIndex(x => new { x.OwnerId, x.Status, x.StartsAt });
            entity.HasIndex(x => new { x.City, x.StartsAt });
        });
        builder.Entity<ActivityParticipation>(entity =>
        {
            entity.ToTable("activity_participations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.HasOne<Activity>().WithMany().HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.ActivityId, x.UserId }).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.Status, x.JoinedAt });
            entity.HasIndex(x => new { x.ActivityId, x.Status, x.JoinedAt });
        });
    }
}
