using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Domain.Accounts;
using Partner.Infrastructure.Accounts;
using Partner.Infrastructure.Persistence;
using Xunit;

namespace Partner.Integration.Tests;

public sealed class MatchRankingTests
{
    [PostgresFact]
    public async Task SavedPreferencesDriveRankingAndCategoryVisibility()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var prefix = Guid.NewGuid().ToString("N");
        var me = prefix + "-me";
        var other = prefix + "-other";
        db.Users.AddRange(new[] { me, other }.Select(id => new IdentityUser { Id = id, UserName = id }));
        await db.SaveChangesAsync();
        foreach (var id in new[] { me, other })
        {
            var profile = new UserProfile(id, "UTC");
            profile.Update(id, null, [], "UTC", true);
            db.UserProfiles.Add(profile);
        }
        await db.SaveChangesAsync();
        var service = new EfConnectService(db, null!, new MatchScoreWeights());
        await service.UpdateMatchPreferenceAsync(me, new([], ["fitness"], MatchWorkMode.Any,
            MatchLevel.Beginner, DesiredLevel.MoreExperienced, new(127, 9, 17)), default);
        await service.UpdateMatchPreferenceAsync(other, new([], ["fitness"], MatchWorkMode.Any,
            MatchLevel.Advanced, DesiredLevel.Any, new(127, 10, 16), true), default);
        var result = (await service.DiscoverAsync(me, default, "fitness")).Single(x => x.UserId == other);
        Assert.Contains("availability-overlap", result.MatchReasons);
        Assert.Contains("preferred-level", result.MatchReasons);
        Assert.Contains("fitness", result.Categories);
        await service.UpdateMatchPreferenceAsync(other, new([], ["fitness"], MatchWorkMode.Any), default);
        Assert.DoesNotContain(await service.DiscoverAsync(me, default, "fitness"), x => x.UserId == other);
        await transaction.RollbackAsync();
    }

    [PostgresFact]
    public async Task DiscoveryRanksBeforeTakingTheFirstFifty()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var prefix = Guid.NewGuid().ToString("N");
        var me = prefix + "-me";
        var best = "z-" + prefix;
        var language = prefix[..10];
        var ids = Enumerable.Range(0, 51).Select(i => prefix + "-" + i.ToString("D2")).Append(me).Append(best).ToArray();
        db.Users.AddRange(ids.Select(id => new IdentityUser { Id = id, UserName = id }));
        await db.SaveChangesAsync();
        foreach (var id in ids)
        {
            var profile = new UserProfile(id, "UTC");
            profile.Update(id == best ? "Best" : "Member", null, id == me || id == best ? [language] : [], "UTC", true);
            db.UserProfiles.Add(profile);
        }
        await db.SaveChangesAsync();
        var service = new EfConnectService(db, null!, new MatchScoreWeights());
        var results = await service.DiscoverAsync(me, default);
        Assert.Equal(50, results.Count);
        Assert.Equal(best, results[0].UserId);
        Assert.Contains(results[0].MatchReasons, x => x.StartsWith("shared-language:"));
        await transaction.RollbackAsync();
    }
}
