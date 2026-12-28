using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Partner.Domain.Accounts;
using Partner.Infrastructure.Accounts;
using Partner.Infrastructure.Persistence;
using Xunit;

namespace Partner.Integration.Tests;

public sealed class ProductAnalyticsTests
{
    [PostgresFact]
    public async Task CountsOnlyAfterOptInWithoutStoringUserOnEvents()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var analytics = new EfProductAnalytics(db, NullLogger<EfProductAnalytics>.Instance);
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var name = ProductEventCatalog.Name(ProductEvent.GoalCreated);
        async Task<long> Count() => await db.ProductEventCounts
            .Where(x => x.Day == day && x.EventName == name && x.Version == ProductEventCatalog.Version)
            .Select(x => x.Count).SingleOrDefaultAsync();

        var before = await Count();
        await analytics.TrackAsync(user.Id, ProductEvent.GoalCreated, default);
        Assert.Equal(before, await Count());
        await analytics.SetEnabledAsync(user.Id, "en", true, default);
        await analytics.TrackAsync(user.Id, ProductEvent.GoalCreated, default);
        await analytics.TrackAsync(user.Id, ProductEvent.GoalCreated, default);
        Assert.Equal(before + 2, await Count());
        await analytics.SetEnabledAsync(user.Id, "en", false, default);
        await analytics.TrackAsync(user.Id, ProductEvent.GoalCreated, default);
        Assert.Equal(before + 2, await Count());
        await transaction.RollbackAsync();
    }
}
