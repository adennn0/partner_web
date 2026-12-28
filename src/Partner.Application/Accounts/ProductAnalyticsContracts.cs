using Partner.Domain.Accounts;

namespace Partner.Application.Accounts;

public sealed record UpdateProductAnalyticsCommand(bool Enabled, string Locale);

public interface IProductAnalytics
{
    Task<bool> GetEnabledAsync(string userId, CancellationToken ct);
    Task SetEnabledAsync(string userId, string locale, bool enabled, CancellationToken ct);
    Task TrackAsync(string userId, ProductEvent kind, CancellationToken ct);
}

public sealed record FocusValueFeedbackCommand(string Value);
