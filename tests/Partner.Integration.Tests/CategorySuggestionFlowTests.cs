using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Application.Goals;
using Partner.Domain.Goals;
using Partner.Infrastructure.Goals;
using Partner.Infrastructure.Persistence;
using Xunit;

namespace Partner.Integration.Tests;

public sealed class CategorySuggestionFlowTests
{
    [PostgresFact]
    public async Task SuggestionCanBeListedAndWithdrawn()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var service = new EfGoalService(db);
        var created = await service.SuggestCategoryAsync(user.Id, new("Trail running", "fitness"), default);
        var repeated = await service.SuggestCategoryAsync(user.Id, new("Trail running", "fitness"), default);
        Assert.Equal(created.Id, repeated.Id);
        var page = await service.ListCategorySuggestionsAsync(user.Id, 0, default);
        Assert.Single(page.Items);
        var withdrawn = await service.WithdrawCategorySuggestionAsync(user.Id, created.Id, default);
        Assert.Equal(CategorySuggestionStatus.Withdrawn, withdrawn.Status);
        Assert.Equal(CategorySuggestionStatus.Withdrawn,
            (await service.ListCategorySuggestionsAsync(user.Id, 0, default)).Items[0].Status);
        var replacement = await service.SuggestCategoryAsync(user.Id, new("Trail running", "fitness"), default);
        Assert.NotEqual(created.Id, replacement.Id);
        await transaction.RollbackAsync();
    }
}
