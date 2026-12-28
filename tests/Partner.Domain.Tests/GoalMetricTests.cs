using Partner.Domain.Goals;
using Xunit;

namespace Partner.Domain.Tests;

public sealed class GoalMetricTests
{
    [Fact]
    public void MilestoneIsBinary()
    {
        var metric = new GoalMetric(Guid.NewGuid(), MetricType.Milestone, "milestone");
        Assert.Equal(1, metric.TargetValue);
        metric.ValidateProgress(1);
        Assert.Throws<ArgumentException>(() => metric.ValidateProgress(2));
        Assert.Throws<ArgumentException>(() => new GoalMetric(Guid.NewGuid(), MetricType.Milestone, "milestone", 5));
    }

    [Fact]
    public void LevelAcceptsPositiveValues()
    {
        var metric = new GoalMetric(Guid.NewGuid(), MetricType.Level, "level");
        metric.ValidateProgress(2);
        Assert.Throws<ArgumentException>(() => metric.ValidateProgress(0));
        Assert.Throws<ArgumentException>(() => metric.ValidateProgress(2.5m));
        Assert.Throws<ArgumentException>(() => new GoalMetric(Guid.NewGuid(), MetricType.Level, "level", 4.5m));
    }
}
