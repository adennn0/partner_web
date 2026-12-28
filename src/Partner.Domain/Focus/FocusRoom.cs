namespace Partner.Domain.Focus;

public sealed class FocusRoom
{
    private FocusRoom() { }

    public FocusRoom(string ownerId, string title, string purpose, string language, int capacity)
    {
        if (string.IsNullOrWhiteSpace(ownerId)) throw new ArgumentException("An owner is required.", nameof(ownerId));
        OwnerId = ownerId;
        Id = Guid.CreateVersion7();
        Title = Required(title, 80, nameof(title));
        Purpose = Required(purpose, 280, nameof(purpose));
        Language = Required(language, 20, nameof(language)).ToLowerInvariant();
        if (capacity is < 2 or > 20) throw new ArgumentOutOfRangeException(nameof(capacity), "Room capacity must be between 2 and 20.");
        Capacity = capacity;
        Status = FocusRoomStatus.Open;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }
    public string OwnerId { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Purpose { get; private set; } = string.Empty;
    public string Language { get; private set; } = "en";
    public int Capacity { get; private set; }
    public FocusRoomStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Close()
    {
        Status = FocusRoomStatus.Closed;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static string Required(string? value, int maxLength, string name)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength)
            throw new ArgumentException($"Value must contain 1–{maxLength} characters.", name);
        return normalized;
    }
}

public enum FocusRoomStatus { Open, Closed }
