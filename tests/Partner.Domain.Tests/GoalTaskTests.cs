using Partner.Domain.Goals;
using Xunit;

namespace Partner.Domain.Tests;

public sealed class GoalTaskTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectsEmptyTitle(string title) =>
        Assert.Throws<ArgumentException>(() => new GoalTask(Guid.NewGuid(), title));

    [Fact]
    public void RejectsMissingGoal() =>
        Assert.Throws<ArgumentException>(() => new GoalTask(Guid.Empty, "Read"));

    [Fact]
    public void CompletionPreservesFirstCompletionTime()
    {
        var task = new GoalTask(Guid.NewGuid(), "  Read  ");
        var first = DateTimeOffset.UtcNow;
        task.Complete(first);
        task.Complete(first.AddMinutes(1));
        Assert.Equal("Read", task.Title);
        Assert.Equal(first, task.CompletedAt);
    }
}
