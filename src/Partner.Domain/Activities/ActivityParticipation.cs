namespace Partner.Domain.Activities;

public sealed class ActivityParticipation
{
    private ActivityParticipation() { }

    public ActivityParticipation(Guid activityId, string userId, ActivityParticipationStatus status)
    {
        if (activityId == Guid.Empty) throw new ArgumentException("An activity is required.", nameof(activityId));
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A participant is required.", nameof(userId));
        Id = Guid.CreateVersion7(); ActivityId = activityId; UserId = userId;
        Status = status; JoinedAt = DateTimeOffset.UtcNow; UpdatedAt = JoinedAt;
    }

    public Guid Id { get; private set; }
    public Guid ActivityId { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public ActivityParticipationStatus Status { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Request(Activity activity)
    {
        if (activity.StatusAt(DateTimeOffset.UtcNow) != ActivityStatus.Scheduled || activity.StartsAt <= DateTimeOffset.UtcNow)
            throw new InvalidOperationException("This activity is no longer accepting participants.");
        if (Status is not (ActivityParticipationStatus.Withdrawn or ActivityParticipationStatus.Declined))
            throw new InvalidOperationException("You already have an active participation request.");
        Status = activity.JoinPolicy == ActivityJoinPolicy.Open ? ActivityParticipationStatus.Accepted : ActivityParticipationStatus.Requested;
        JoinedAt = UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Approve()
    {
        if (Status != ActivityParticipationStatus.Requested) throw new InvalidOperationException("Only a pending request can be approved.");
        Status = ActivityParticipationStatus.Accepted; UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Decline()
    {
        if (Status != ActivityParticipationStatus.Requested) throw new InvalidOperationException("Only a pending request can be declined.");
        Status = ActivityParticipationStatus.Declined; UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Leave()
    {
        if (Status is not (ActivityParticipationStatus.Requested or ActivityParticipationStatus.Accepted))
            throw new InvalidOperationException("There is no active activity participation to leave.");
        Status = ActivityParticipationStatus.Withdrawn; UpdatedAt = DateTimeOffset.UtcNow;
    }
}

public enum ActivityParticipationStatus { Requested, Accepted, Declined, Withdrawn }
