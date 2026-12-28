namespace Partner.Domain.Accounts;

public sealed class UserBlock
{
    private UserBlock() { }

    public UserBlock(string blockerUserId, string blockedUserId)
    {
        if (string.IsNullOrWhiteSpace(blockerUserId)) throw new ArgumentException("A blocker is required.", nameof(blockerUserId));
        if (string.IsNullOrWhiteSpace(blockedUserId)) throw new ArgumentException("A blocked user is required.", nameof(blockedUserId));
        if (blockerUserId == blockedUserId) throw new ArgumentException("You cannot block yourself.", nameof(blockedUserId));
        BlockerUserId = blockerUserId;
        BlockedUserId = blockedUserId;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public string BlockerUserId { get; private set; } = string.Empty;
    public string BlockedUserId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
}
