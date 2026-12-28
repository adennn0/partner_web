using Partner.Domain.Accounts;
using Xunit;

namespace Partner.Domain.Tests;

public sealed class FocusValueEventTests
{
    [Theory]
    [InlineData(ProductEvent.FocusValueHelpful, "focus.value_helpful")]
    [InlineData(ProductEvent.FocusValueNeutral, "focus.value_neutral")]
    [InlineData(ProductEvent.FocusValueNotHelpful, "focus.value_not_helpful")]
    public void FeedbackEventsHaveDistinctStableNames(ProductEvent kind, string name) =>
        Assert.Equal(name, ProductEventCatalog.Name(kind));
}
