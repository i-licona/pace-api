using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Pace.Infrastructure.Persistence;

public sealed class PaceDbContextFactory : IDesignTimeDbContextFactory<PaceDbContext>
{
    public PaceDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Pace");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set the ConnectionStrings__Pace environment variable before using EF tooling.");
        }

        var options = new DbContextOptionsBuilder<PaceDbContext>()
            .UseNpgsql(connectionString, postgres => postgres.UseNetTopologySuite())
            .Options;

        return new PaceDbContext(options);
    }
}