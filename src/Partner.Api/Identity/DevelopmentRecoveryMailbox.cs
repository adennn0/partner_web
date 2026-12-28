using System.Collections.Concurrent;

namespace Partner.Api.Identity;

public sealed class DevelopmentRecoveryMailbox
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private readonly ConcurrentDictionary<string, MailItem> items = new(StringComparer.OrdinalIgnoreCase);

    public void Put(string email, string code) => items[email] = new MailItem(code, DateTimeOffset.UtcNow.Add(Lifetime));

    public bool TryTake(string email, out string code)
    {
        code = string.Empty;
        if (!items.TryRemove(email, out var item) || item.ExpiresAt <= DateTimeOffset.UtcNow) return false;
        code = item.Code;
        return true;
    }

    private sealed record MailItem(string Code, DateTimeOffset ExpiresAt);
}
