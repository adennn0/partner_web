using Partner.Domain.Accounts;
using Xunit;

namespace Partner.Domain.Tests;

public sealed class ProductTrendReportTests
{
    [Fact]
    public void SeparatesPeriodsAndVersionsAndExcludesOutsideDates()
    {
        var end = new DateOnly(2026, 12, 20);
        ProductCountRow[] rows = [
            new(end.AddDays(-1), "goal.created", 1, 4),
            new(end.AddDays(-7), "goal.created", 1, 2),
            new(end.AddDays(-8), "goal.created", 1, 3),
            new(end.AddDays(-14), "goal.created", 1, 1),
            new(end.AddDays(-15), "goal.created", 1, 99),
            new(end, "goal.created", 1, 99),
            new(end.AddDays(-1), "goal.created", 2, 7)
        ];
        var report = ProductTrendReport.Create(rows, end, 7);
        Assert.Equal(2, report.Count);
        Assert.Equal(new ProductTrend("goal.created", 1, 6, 4), report[0]);
        Assert.Equal(2, report[0].Difference);
        Assert.Equal(new ProductTrend("goal.created", 2, 7, 0), report[1]);
    }

    [Fact]
    public void RejectsInvalidPeriodAndHandlesEmptyData()
    {
        var end = new DateOnly(2026, 12, 20);
        Assert.Throws<ArgumentOutOfRangeException>(() => ProductTrendReport.Create([], end, 0));
        Assert.Empty(ProductTrendReport.Create([], end, 7));
    }
}
