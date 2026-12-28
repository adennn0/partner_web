using Npgsql;
using Partner.Domain.Accounts;
using System.Globalization;

var days = 7;
if (args.Length > 1 || (args.Length == 1 && (!int.TryParse(args[0], out days) || days is < 1 or > 366)))
{
    Console.Error.WriteLine("Usage: ProductReport [days: 1-366]");
    return 1;
}
var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Partner");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Set ConnectionStrings__Partner before running the report.");
    return 1;
}
var end = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
var start = end.AddDays(-days);
var rows = new List<ProductCountRow>();
try
{
    await using var connection = new NpgsqlConnection(connectionString);
    await connection.OpenAsync();
    await using var command = new NpgsqlCommand("""
        SELECT "Day", "EventName", "Version", "Count"
        FROM partner.product_event_counts
        WHERE "Day" >= @start AND "Day" < @end
        """, connection);
    command.Parameters.AddWithValue("start", start.AddDays(-days));
    command.Parameters.AddWithValue("end", end);
    await using var reader = await command.ExecuteReaderAsync();
    while (await reader.ReadAsync())
        rows.Add(new(reader.GetFieldValue<DateOnly>(0), reader.GetString(1), reader.GetInt32(2), reader.GetInt64(3)));
}
catch (Exception)
{
    Console.Error.WriteLine("Report could not be loaded. Check the local database connection and migrations.");
    return 1;
}
Console.WriteLine($"Product events (UTC), {start:yyyy-MM-dd} to {end.AddDays(-1):yyyy-MM-dd}");
Console.WriteLine($"Previous period: {start.AddDays(-days):yyyy-MM-dd} to {start.AddDays(-1):yyyy-MM-dd}");
var trends = ProductTrendReport.Create(rows, end, days);
if (trends.Count == 0) Console.WriteLine("No events in either period.");
foreach (var trend in trends)
    Console.WriteLine($"{trend.EventName} v{trend.Version}: {trend.Current} (previous {trend.Previous}, change {trend.Difference:+0;-0;0})");
Console.WriteLine("Counts reflect opt-in events only. Unique users, repeat use and self-reported value cannot be inferred.");
return 0;
