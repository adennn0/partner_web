namespace Partner.Domain.Accounts;

public sealed record ProductCountRow(DateOnly Day, string EventName, int Version, long Count);
public sealed record ProductTrend(string EventName, int Version, long Current, long Previous)
{
    public long Difference => Current - Previous;
}

public static class ProductTrendReport
{
    public static IReadOnlyList<ProductTrend> Create(
        IEnumerable<ProductCountRow> rows, DateOnly endExclusive, int days)
    {
        if (days is < 1 or > 366) throw new ArgumentOutOfRangeException(nameof(days));
        var start = endExclusive.AddDays(-days);
        var previousStart = start.AddDays(-days);
        return rows.Where(x => x.Day >= previousStart && x.Day < endExclusive)
            .GroupBy(x => (x.EventName, x.Version))
            .Select(g => new ProductTrend(g.Key.EventName, g.Key.Version,
                g.Where(x => x.Day >= start).Sum(x => x.Count),
                g.Where(x => x.Day < start).Sum(x => x.Count)))
            .OrderBy(x => x.EventName, StringComparer.Ordinal).ThenBy(x => x.Version).ToArray();
    }
}
