namespace Partner.Domain.Accounts;

public sealed class UserPreference
{
    private UserPreference() { }

    public UserPreference(string userId, string locale)
    {
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A user is required.", nameof(userId));
        UserId = userId;
        Locale = NormalizeLocale(locale);
        Theme = ThemePreference.System;
        ReducedMotion = false;
        ReceiveFocusEmotes = true;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public string UserId { get; private set; } = string.Empty;
    public string Locale { get; private set; } = "en";
    public ThemePreference Theme { get; private set; }
    public bool ReducedMotion { get; private set; }
    public bool ReceiveFocusEmotes { get; private set; }
    public bool ProductAnalyticsEnabled { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void SetProductAnalytics(bool enabled)
    {
        ProductAnalyticsEnabled = enabled;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Update(string locale, ThemePreference theme, bool reducedMotion, bool? receiveFocusEmotes = null)
    {
        Locale = NormalizeLocale(locale);
        Theme = theme;
        ReducedMotion = reducedMotion;
        if (receiveFocusEmotes.HasValue) ReceiveFocusEmotes = receiveFocusEmotes.Value;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static string NormalizeLocale(string? locale)
    {
        var normalized = locale?.Trim().Replace('_', '-');
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > 20 || normalized.Any(c => !char.IsAsciiLetter(c) && c != '-'))
            throw new ArgumentException("Locale must be a language code such as 'en' or 'tr-TR'.", nameof(locale));
        return normalized.ToLowerInvariant();
    }
}

public enum ThemePreference { System, Light, Dark }
