using Partner.Domain.Accounts;

namespace Partner.Application.Accounts;

public sealed record UpdateProfileCommand(string? DisplayName, string? Bio, string[] Languages, string Timezone, bool Discoverable);
public sealed record UserProfileView(string UserId, string? DisplayName, string? Bio, string[] Languages, string Timezone, bool Discoverable);
public sealed record UpdatePreferencesCommand(string Locale, ThemePreference Theme, bool ReducedMotion, bool? ReceiveFocusEmotes = null);
public sealed record UserPreferencesView(string Locale, ThemePreference Theme, bool ReducedMotion, bool ReceiveFocusEmotes);

public interface IProfileService
{
    Task<UserProfileView> GetProfileAsync(string userId, CancellationToken cancellationToken);
    Task<UserProfileView> UpdateProfileAsync(string userId, UpdateProfileCommand command, CancellationToken cancellationToken);
    Task<UserPreferencesView> GetPreferencesAsync(string userId, string preferredLocale, CancellationToken cancellationToken);
    Task<UserPreferencesView> UpdatePreferencesAsync(string userId, UpdatePreferencesCommand command, CancellationToken cancellationToken);
}
