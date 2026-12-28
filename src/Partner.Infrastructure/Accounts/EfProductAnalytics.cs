using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Partner.Application.Accounts;
using Partner.Domain.Accounts;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Accounts;

public sealed class EfProductAnalytics(PartnerDbContext db, ILogger<EfProductAnalytics> logger) : IProductAnalytics
{
    public async Task<bool> GetEnabledAsync(string userId, CancellationToken ct) =>
        await db.UserPreferences.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => x.ProductAnalyticsEnabled).SingleOrDefaultAsync(ct);

    public async Task SetEnabledAsync(string userId, string locale, bool enabled, CancellationToken ct)
    {
        var preference = await db.UserPreferences.SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if (preference is null)
        {
            preference = new UserPreference(userId, locale);
            db.UserPreferences.Add(preference);
        }
        preference.SetProductAnalytics(enabled);
        await db.SaveChangesAsync(ct);
    }

    public async Task TrackAsync(string userId, ProductEvent kind, CancellationToken ct)
    {
        try
        {
            if (!await GetEnabledAsync(userId, ct)) return;
            var name = ProductEventCatalog.Name(kind);
            var day = DateOnly.FromDateTime(DateTime.UtcNow);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO partner.product_event_counts AS counts ("Day", "EventName", "Version", "Count")
                VALUES ({day}, {name}, {ProductEventCatalog.Version}, 1)
                ON CONFLICT ("Day", "EventName", "Version")
                DO UPDATE SET "Count" = counts."Count" + 1
                """, ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Product event {Event} could not be recorded.", kind);
        }
    }
}
