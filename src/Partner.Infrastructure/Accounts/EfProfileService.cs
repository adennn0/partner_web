using Microsoft.EntityFrameworkCore;
using Partner.Application.Accounts;
using Partner.Domain.Accounts;
using Partner.Infrastructure.Persistence;

namespace Partner.Infrastructure.Accounts;

public sealed class EfProfileService(PartnerDbContext db) : IProfileService
{
    public async Task<UserProfileView> GetProfileAsync(string userId, CancellationToken cancellationToken)
    {
        var profile = await db.UserProfiles.FindAsync([userId], cancellationToken);
        if (profile is null)
        {
            profile = new UserProfile(userId, "UTC");
            db.UserProfiles.Add(profile);
            await db.SaveChangesAsync(cancellationToken);
        }
        return ToView(profile);
    }

    public async Task<UserProfileView> UpdateProfileAsync(string userId, UpdateProfileCommand command, CancellationToken cancellationToken)
    {
        var profile = await db.UserProfiles.FindAsync([userId], cancellationToken);
        if (profile is null)
        {
            profile = new UserProfile(userId, command.Timezone);
            db.UserProfiles.Add(profile);
        }
        profile.Update(command.DisplayName, command.Bio, command.Languages, command.Timezone, command.Discoverable);
        await db.SaveChangesAsync(cancellationToken);
        return ToView(profile);
    }

    public async Task<UserPreferencesView> GetPreferencesAsync(string userId, string preferredLocale, CancellationToken cancellationToken)
    {
        var preference = await db.UserPreferences.FindAsync([userId], cancellationToken);
        if (preference is null)
        {
            preference = new UserPreference(userId, preferredLocale);
            db.UserPreferences.Add(preference);
            await db.SaveChangesAsync(cancellationToken);
        }
        return ToView(preference);
    }

    public async Task<UserPreferencesView> UpdatePreferencesAsync(string userId, UpdatePreferencesCommand command, CancellationToken cancellationToken)
    {
        var preference = await db.UserPreferences.FindAsync([userId], cancellationToken);
        if (preference is null)
        {
            preference = new UserPreference(userId, command.Locale);
            db.UserPreferences.Add(preference);
        }
        preference.Update(command.Locale, command.Theme, command.ReducedMotion, command.ReceiveFocusEmotes);
        await db.SaveChangesAsync(cancellationToken);
        return ToView(preference);
    }

    private static UserProfileView ToView(UserProfile profile) => new(profile.UserId, profile.DisplayName, profile.Bio, profile.Languages, profile.Timezone, profile.Discoverable);
    private static UserPreferencesView ToView(UserPreference preference) => new(preference.Locale, preference.Theme, preference.ReducedMotion, preference.ReceiveFocusEmotes);
}
