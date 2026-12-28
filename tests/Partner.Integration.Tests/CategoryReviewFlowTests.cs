using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Partner.Domain.Goals;
using Partner.Infrastructure.Goals;
using Partner.Infrastructure.Persistence;
using Xunit;

namespace Partner.Integration.Tests;

public sealed class CategoryReviewFlowTests
{
    [PostgresFact]
    public async Task ReviewIsReflectedInSuggestionHistory()
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("PARTNER_TEST_CONNECTION")!).Options;
        await using var db = new PartnerDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = $"test-{Guid.NewGuid():N}" };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var goals = new EfGoalService(db);
        var suggestion = await goals.SuggestCategoryAsync(user.Id, new("Trail running", "fitness"), default);
        var review = new CategoryReviewService(db);
        Assert.Equal(CategorySuggestionStatus.Approved,
            await review.ReviewAsync(suggestion.Id, "fitness.running", "Existing category covers this.", default));
        var history = await goals.ListCategorySuggestionsAsync(user.Id, 0, default);
        var item = Assert.Single(history.Items);
        Assert.Equal("fitness.running", item.PublishedCategory?.Id);
        Assert.Equal("Existing category covers this.", item.ReviewNote);
        await Assert.ThrowsAsync<InvalidOperationException>(() => review.ReviewAsync(suggestion.Id, null, "Reason", default));
        await transaction.RollbackAsync();
    }
}
