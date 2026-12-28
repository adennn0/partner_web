using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Partner.Api.Identity;
using Xunit;

namespace Partner.Integration.Tests;

public sealed class IdentityRateLimitPolicyTests
{
    [Fact]
    public async Task Partition_limits_requests_from_one_ip_without_affecting_another_ip()
    {
        using var limiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            IdentityRateLimitPolicy.GetPartition(context, permitLimit: 2, window: TimeSpan.FromMinutes(1)));
        var firstIp = Context(IPAddress.Parse("192.0.2.10"));
        var secondIp = Context(IPAddress.Parse("192.0.2.11"));

        Assert.True((await limiter.AcquireAsync(firstIp)).IsAcquired);
        Assert.True((await limiter.AcquireAsync(firstIp)).IsAcquired);
        Assert.False((await limiter.AcquireAsync(firstIp)).IsAcquired);
        Assert.True((await limiter.AcquireAsync(secondIp)).IsAcquired);
    }

    [Fact]
    public void Policy_rejects_invalid_configuration()
    {
        var context = Context(IPAddress.Loopback);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            IdentityRateLimitPolicy.GetPartition(context, permitLimit: 0, window: TimeSpan.FromMinutes(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            IdentityRateLimitPolicy.GetPartition(context, permitLimit: 1, window: TimeSpan.Zero));
    }

    private static HttpContext Context(IPAddress address) => new DefaultHttpContext
    {
        Connection = { RemoteIpAddress = address }
    };
}
