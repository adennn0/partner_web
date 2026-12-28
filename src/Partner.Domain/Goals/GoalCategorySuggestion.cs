namespace Partner.Domain.Goals;

public sealed class GoalCategorySuggestion
{
    private GoalCategorySuggestion() { }
    public GoalCategorySuggestion(string userId, string label, string? parentId)
    {
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A user is required.");
        if (string.IsNullOrWhiteSpace(label) || label.Trim().Length > 80) throw new ArgumentException("Use a name of 1–80 characters.");
        if (parentId is not null && !GoalCategories.All.Any(x => x.Id == parentId && x.ParentId == null))
            throw new ArgumentException("Choose a valid parent category.");
        Id = Guid.CreateVersion7(); UserId = userId; Label = label.Trim(); ParentId = parentId;
        CreatedAt = DateTimeOffset.UtcNow;
    }
    public Guid Id { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public string Label { get; private set; } = string.Empty;
    public string? ParentId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public CategorySuggestionStatus Status { get; private set; } = CategorySuggestionStatus.Pending;
    public DateTimeOffset? ReviewedAt { get; private set; }
    public string? PublishedCategoryId { get; private set; }
    public string? ReviewNote { get; private set; }

    public void Review(string? categoryId, string? note)
    {
        if (Status != CategorySuggestionStatus.Pending)
            throw new InvalidOperationException("Only pending suggestions can be reviewed.");
        var category = categoryId is null ? null : GoalCategories.All.SingleOrDefault(x => x.Id == categoryId);
        if (categoryId is not null && (category is null || category.ParentId != ParentId))
            throw new ArgumentException("Choose a published category under the suggested parent.");
        if (categoryId is null && string.IsNullOrWhiteSpace(note))
            throw new ArgumentException("A rejection reason is required.");
        if (note?.Trim().Length > 500) throw new ArgumentException("Review note is too long.");
        PublishedCategoryId = categoryId;
        ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        ReviewedAt = DateTimeOffset.UtcNow;
        Status = categoryId is null ? CategorySuggestionStatus.Rejected : CategorySuggestionStatus.Approved;
    }

    public void Withdraw()
    {
        if (Status == CategorySuggestionStatus.Withdrawn) return;
        if (Status != CategorySuggestionStatus.Pending)
            throw new InvalidOperationException("Only pending suggestions can be withdrawn.");
        Status = CategorySuggestionStatus.Withdrawn;
    }
}

public enum CategorySuggestionStatus { Pending, Approved, Rejected, Withdrawn }
