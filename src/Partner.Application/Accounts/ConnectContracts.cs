using Partner.Domain.Accounts;

namespace Partner.Application.Accounts;

public sealed record WorkRequestView(Guid Id, string RequesterUserId, string RequesterName, string RecipientUserId, string RecipientName, string? Message, string Status, DateTimeOffset CreatedAt);
public sealed record ConnectionView(Guid Id, string UserId, string DisplayName, string? Bio, string[] Languages, Guid ConversationId, DateTimeOffset ConnectedAt);
public sealed record DiscoverUserView(string UserId, string DisplayName, string? Bio, string[] Languages, int MatchScore, string[] MatchReasons, string WorkMode, string[] Categories);
public sealed record MatchPreferenceView(string[] Languages, string[] Categories, MatchWorkMode WorkMode, MatchLevel Level, DesiredLevel DesiredLevel, WeeklyAvailability Availability, bool ShareCategories);
public sealed record UpdateMatchPreferenceCommand(string[] Languages, string[] Categories, MatchWorkMode WorkMode, MatchLevel Level = MatchLevel.Unspecified, DesiredLevel DesiredLevel = DesiredLevel.Any, WeeklyAvailability? Availability = null, bool ShareCategories = false);
public sealed record SendWorkRequestCommand(string RecipientUserId, string? Message);
public sealed record DirectMessageView(long Id, string SenderUserId, string SenderName, string Body, DateTimeOffset CreatedAt);
public sealed record SendDirectMessageCommand(string Body);

public interface IConnectService
{
    Task<IReadOnlyList<DiscoverUserView>> DiscoverAsync(string userId, CancellationToken cancellationToken,
        string? category = null, string? language = null, string? search = null, bool byName = false);
    Task<MatchPreferenceView> GetMatchPreferenceAsync(string userId, CancellationToken cancellationToken);
    Task<MatchPreferenceView> UpdateMatchPreferenceAsync(string userId, UpdateMatchPreferenceCommand command, CancellationToken cancellationToken);
    Task<IReadOnlyList<WorkRequestView>> ListRequestsAsync(string userId, CancellationToken cancellationToken);
    Task<WorkRequestView> SendRequestAsync(string userId, SendWorkRequestCommand command, CancellationToken cancellationToken);
    Task<ConnectionView> AcceptRequestAsync(string userId, Guid requestId, CancellationToken cancellationToken);
    Task DeclineRequestAsync(string userId, Guid requestId, CancellationToken cancellationToken);
    Task WithdrawRequestAsync(string userId, Guid requestId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ConnectionView>> ListConnectionsAsync(string userId, CancellationToken cancellationToken);
    Task EndConnectionAsync(string userId, Guid connectionId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DirectMessageView>> ListMessagesAsync(string userId, Guid conversationId, long? beforeId, int take, CancellationToken cancellationToken);
    Task<DirectMessageView> SendMessageAsync(string userId, Guid conversationId, SendDirectMessageCommand command, CancellationToken cancellationToken);
}
