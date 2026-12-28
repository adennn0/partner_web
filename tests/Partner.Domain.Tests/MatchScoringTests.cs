using Partner.Domain.Accounts;
using Xunit;

namespace Partner.Domain.Tests;

public sealed class MatchScoringTests
{
    [Fact]
    public void SharedSignalsProduceExplainableScore()
    {
        var score = MatchScoring.Calculate(new(), ["Fitness"], ["fitness"], ["tr"], ["TR"],
            MatchWorkMode.Quiet, MatchWorkMode.Quiet);
        Assert.Equal(65, score.Value);
        Assert.Equal(3, score.Reasons.Length);
    }

    [Fact]
    public void MissingPreferencesDoNotImplyQuietOrExcludeDifferentCategories()
    {
        var score = MatchScoring.Calculate(new(), ["fitness"], ["reading"], [], [],
            MatchWorkMode.Quiet, MatchWorkMode.Any);
        Assert.Equal(10, score.Value);
        Assert.Equal(["cross-category"], score.Reasons);
    }

    [Fact]
    public void InvalidWeightsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => MatchScoring.Calculate(new() { SharedCategory = 101 },
            [], [], [], [], MatchWorkMode.Any, MatchWorkMode.Any));
    }
}
