using Microsoft.EntityFrameworkCore;
using Partner.Domain.Goals;
using Partner.Infrastructure.Goals;
using Partner.Infrastructure.Persistence;

static int Usage()
{
    Console.Error.WriteLine("Commands: list [offset] | catalog | approve <id> <published-category-id> [note] | reject <id> <reason>");
    return 1;
}

if (args.Length == 0) return Usage();
if (args[0] == "catalog" && args.Length == 1)
{
    foreach (var category in GoalCategories.All)
        Console.WriteLine($"{category.Id} | {category.Tr} | {category.En}");
    return 0;
}
var valid = args[0] == "list" && (args.Length == 1 || args.Length == 2 && int.TryParse(args[1], out _)) ||
    args[0] == "approve" && args.Length is 3 or 4 && Guid.TryParse(args[1], out _) ||
    args[0] == "reject" && args.Length == 3 && Guid.TryParse(args[1], out _);
if (!valid) return Usage();
var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Partner");
if (string.IsNullOrWhiteSpace(connection))
{
    Console.Error.WriteLine("Set ConnectionStrings__Partner before running this tool.");
    return 1;
}
try
{
    var options = new DbContextOptionsBuilder<PartnerDbContext>().UseNpgsql(connection).Options;
    await using var db = new PartnerDbContext(options);
    var service = new CategoryReviewService(db);
    if (args[0] == "list")
    {
        var rows = await service.ListPendingAsync(args.Length == 2 ? int.Parse(args[1]) : 0, default);
        foreach (var row in rows)
            Console.WriteLine($"{row.Id} | {row.CreatedAt:yyyy-MM-dd} | {row.ParentId ?? "root"} | {row.Label.Replace('\n', ' ').Replace('\r', ' ')}");
        if (rows.Count == 0) Console.WriteLine("No pending suggestions.");
        return 0;
    }
    var status = await service.ReviewAsync(Guid.Parse(args[1]), args[0] == "approve" ? args[2] : null,
        args[0] == "reject" ? args[2] : args.Length == 4 ? args[3] : null, default);
    Console.WriteLine($"Suggestion marked {status}.");
    return 0;
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}
catch (KeyNotFoundException)
{
    Console.Error.WriteLine("Suggestion not found.");
    return 1;
}
catch (InvalidOperationException)
{
    Console.Error.WriteLine("Suggestion is no longer pending.");
    return 1;
}
catch (DbUpdateConcurrencyException)
{
    Console.Error.WriteLine("Suggestion changed. Reload the queue.");
    return 1;
}
catch (Exception)
{
    Console.Error.WriteLine("Review failed. Check the local database and migrations.");
    return 1;
}
