namespace Partner.Domain.Challenges;

public sealed class ChallengeProgress
{
    private ChallengeProgress() { }

    public ChallengeProgress(Guid challengeId, string userId, decimal value, string? note, string sourceKey)
    {
        if (challengeId == Guid.Empty) throw new ArgumentException("A challenge is required.", nameof(challengeId));
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A participant is required.", nameof(userId));
        if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value), "Progress must be greater than zero.");
        if (note?.Length > 280) throw new ArgumentException("Note cannot exceed 280 characters.", nameof(note));
        if (string.IsNullOrWhiteSpace(sourceKey) || sourceKey.Length > 100) throw new ArgumentException("An idempotency source key is required.", nameof(sourceKey));
        Id = Guid.CreateVersion7(); ChallengeId = challengeId; UserId = userId; Value = value;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(); SourceKey = sourceKey.Trim(); RecordedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid ChallengeId { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public decimal Value { get; private set; }
    public string? Note { get; private set; }
    public string SourceKey { get; private set; } = string.Empty;
    public DateTimeOffset RecordedAt { get; private set; }
}
