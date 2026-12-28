namespace Partner.Application.Accounts;

public sealed record UserBlockView(string UserId, string DisplayName, DateTimeOffset BlockedAt);

public interface IUserBlockService
{
    Task<IReadOnlyList<UserBlockView>> ListAsync(string userId, CancellationToken cancellationToken);
    Task BlockAsync(string userId, string targetUserId, CancellationToken cancellationToken);
    Task UnblockAsync(string userId, string targetUserId, CancellationToken cancellationToken);
    Task<bool> BlocksEitherWayAsync(string firstUserId, string secondUserId, CancellationToken cancellationToken);
}
