using Microsoft.EntityFrameworkCore;
using Partner.Domain.Goals;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Goals;

public sealed record CategoryReviewItem(Guid Id, string Label, string? ParentId, DateTimeOffset CreatedAt);

public sealed class CategoryReviewService(PartnerDbContext db)
{
    public Task<List<CategoryReviewItem>> ListPendingAsync(int offset, CancellationToken ct)
    {
        if (offset < 0 || offset > 1_000_000) throw new ArgumentOutOfRangeException(nameof(offset));
        return db.GoalCategorySuggestions.AsNoTracking()
            .Where(x => x.Status == CategorySuggestionStatus.Pending)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).Skip(offset).Take(50)
            .Select(x => new CategoryReviewItem(x.Id, x.Label, x.ParentId, x.CreatedAt)).ToListAsync(ct);
    }

    public async Task<CategorySuggestionStatus> ReviewAsync(Guid id, string? categoryId, string? note, CancellationToken ct)
    {
        var item = await db.GoalCategorySuggestions.SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new KeyNotFoundException("Suggestion not found.");
        item.Review(categoryId, note);
        await db.SaveChangesAsync(ct);
        return item.Status;
    }
}
