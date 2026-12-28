using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Partner.Infrastructure.Persistence;

public sealed class PartnerDbContextFactory : IDesignTimeDbContextFactory<PartnerDbContext>
{
    public PartnerDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PartnerDbContext>()
            // Only used by EF tooling to scaffold migrations; application runtime requires its own configured secret.
            .UseNpgsql(Environment.GetEnvironmentVariable("ConnectionStrings__Partner")
                ?? "Host=localhost;Database=partner_dev;Username=partner_dev;Password=design-time-only")
            .Options;
        return new PartnerDbContext(options);
    }
}
