namespace Partner.Domain.Challenges;

public sealed class ChallengeAward
{
    private ChallengeAward() { }
    public ChallengeAward(Guid participantId, DateTimeOffset awardedAt)
    {
        if (participantId == Guid.Empty) throw new ArgumentException("A participant is required.", nameof(participantId));
        ParticipantId = participantId;
        AwardedAt = awardedAt.ToUniversalTime();
    }
    public Guid ParticipantId { get; private set; }
    public DateTimeOffset AwardedAt { get; private set; }
}
