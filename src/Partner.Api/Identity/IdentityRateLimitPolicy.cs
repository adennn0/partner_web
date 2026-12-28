using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;

namespace Partner.Api.Identity;

public static class IdentityRateLimitPolicy
{
    public const string PolicyName = "identity";

    public static RateLimitPartition<string> GetPartition(HttpContext context, int permitLimit, TimeSpan window)
    {
        if (permitLimit < 1) throw new ArgumentOutOfRangeException(nameof(permitLimit));
        if (window <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(window));

        // Do not trust X-Forwarded-For here. A deployment behind a proxy must configure
        // ASP.NET Core ForwardedHeaders with its trusted proxy/network list first.
        var partitionKey = context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = window,
            QueueLimit = 0,
            AutoReplenishment = true
        });
    }
}
