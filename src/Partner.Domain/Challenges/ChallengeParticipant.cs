namespace Partner.Domain.Challenges;

public sealed class ChallengeParticipant
{
    private ChallengeParticipant() { }

    public ChallengeParticipant(Guid challengeId, string userId, bool accepted = false)
    {
        if (challengeId == Guid.Empty) throw new ArgumentException("A challenge is required.", nameof(challengeId));
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A participant is required.", nameof(userId));
        Id = Guid.CreateVersion7(); ChallengeId = challengeId; UserId = userId;
        Status = accepted ? ChallengeParticipantStatus.Accepted : ChallengeParticipantStatus.Invited;
        InvitedAt = DateTimeOffset.UtcNow;
        if (accepted) { JoinedAt = InvitedAt; }
    }

    public Guid Id { get; private set; }
    public Guid ChallengeId { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public ChallengeParticipantStatus Status { get; private set; }
    public DateTimeOffset InvitedAt { get; private set; }
    public DateTimeOffset? JoinedAt { get; private set; }
    public DateTimeOffset? LeftAt { get; private set; }
    public DateTimeOffset? ParticipationStartsAt { get; private set; }
    public DateTimeOffset? ParticipationEndsAt { get; private set; }

    public void Accept(DateTimeOffset now, DateTimeOffset challengeStartsAt, DateTimeOffset challengeEndsAt, bool allowLateJoin)
    {
        if (Status != ChallengeParticipantStatus.Invited) throw new InvalidOperationException("Only an invited participant can accept.");
        if (now >= challengeEndsAt || now >= challengeStartsAt && !allowLateJoin) throw new InvalidOperationException("This challenge is no longer accepting participants.");
        Status = ChallengeParticipantStatus.Accepted; JoinedAt = now.ToUniversalTime();
        ParticipationStartsAt = now < challengeStartsAt ? challengeStartsAt.ToUniversalTime() : now.ToUniversalTime();
        ParticipationEndsAt = challengeEndsAt.ToUniversalTime();
    }

    public void SetParticipationWindow(DateTimeOffset startsAt, DateTimeOffset endsAt)
    {
        if (Status != ChallengeParticipantStatus.Accepted || ParticipationStartsAt is not null)
            throw new InvalidOperationException("The participation window is already set or the member has not accepted.");
        if (endsAt <= startsAt) throw new ArgumentException("Participation end must be after its start.");
        ParticipationStartsAt = startsAt.ToUniversalTime(); ParticipationEndsAt = endsAt.ToUniversalTime();
    }

    public void Decline(DateTimeOffset now)
    {
        if (Status != ChallengeParticipantStatus.Invited) throw new InvalidOperationException("Only an invitation can be declined.");
        Status = ChallengeParticipantStatus.Declined; LeftAt = now.ToUniversalTime();
    }

    public void Leave(DateTimeOffset now)
    {
        if (Status != ChallengeParticipantStatus.Accepted) throw new InvalidOperationException("Only an accepted participant can leave.");
        Status = ChallengeParticipantStatus.Left; LeftAt = now.ToUniversalTime();
        if (ParticipationEndsAt is null || now < ParticipationEndsAt) ParticipationEndsAt = now.ToUniversalTime();
    }
}

public enum ChallengeParticipantStatus { Invited, Accepted, Declined, Left }
