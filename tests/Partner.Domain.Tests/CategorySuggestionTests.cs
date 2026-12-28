using Partner.Domain.Goals;
using Xunit;

namespace Partner.Domain.Tests;

public sealed class CategorySuggestionTests
{
    [Fact]
    public void ReviewRequiresMatchingPublishedCategoryOrRejectionReason()
    {
        var suggestion = new GoalCategorySuggestion("member", "Trail running", "fitness");
        Assert.Throws<ArgumentException>(() => suggestion.Review("reading.books", null));
        Assert.Throws<ArgumentException>(() => suggestion.Review(null, " "));
        suggestion.Review("fitness.running", "Existing category covers this.");
        Assert.Equal(CategorySuggestionStatus.Approved, suggestion.Status);
        Assert.Equal("fitness.running", suggestion.PublishedCategoryId);
        Assert.NotNull(suggestion.ReviewedAt);
        Assert.Throws<InvalidOperationException>(() => suggestion.Withdraw());
    }

    [Fact]
    public void RejectionRecordsReason()
    {
        var suggestion = new GoalCategorySuggestion("member", "Other", null);
        suggestion.Review(null, "Too broad.");
        Assert.Equal(CategorySuggestionStatus.Rejected, suggestion.Status);
        Assert.Equal("Too broad.", suggestion.ReviewNote);
    }

    [Fact]
    public void PendingSuggestionCanBeWithdrawnIdempotently()
    {
        var suggestion = new GoalCategorySuggestion("member", "Trail running", "fitness");
        suggestion.Withdraw();
        suggestion.Withdraw();
        Assert.Equal(CategorySuggestionStatus.Withdrawn, suggestion.Status);
    }

    [Fact]
    public void InvalidParentIsRejected()
    {
        Assert.Throws<ArgumentException>(() => new GoalCategorySuggestion("member", "Trail", "unknown"));
    }
}
