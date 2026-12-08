using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
using Xunit;

namespace Pace.IntegrationTests.Persistence;

[Collection(PostgresCollection.Name)]
public sealed class PostgisAndMigrationTests(PostgresFixture postgresFixture)
{
    [Fact]
    public async Task Postgis_extension_is_available_in_the_real_database()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new NpgsqlConnection(postgresFixture.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new NpgsqlCommand("SELECT PostGIS_Full_Version()", connection);
        var version = await command.ExecuteScalarAsync(cancellationToken);

        Assert.NotNull(version);
        Assert.Contains("POSTGIS", version.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Empty_baseline_migration_is_applied_without_business_tables()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgresFixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PaceDbContext>();

        await dbContext.Database.MigrateAsync(cancellationToken);

        var appliedMigrations = await dbContext.Database.GetAppliedMigrationsAsync(cancellationToken);
        Assert.Contains(appliedMigrations, migration => migration.EndsWith("InitialBaseline", StringComparison.Ordinal));

        await using var connection = new NpgsqlConnection(postgresFixture.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT table_name FROM information_schema.tables " +
            "WHERE table_schema = 'public' AND table_type = 'BASE TABLE' " +
            "AND table_name NOT IN ('__EFMigrationsHistory', 'spatial_ref_sys')",
            connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        Assert.False(await reader.ReadAsync(cancellationToken), "The foundation must not create business tables.");
    }
}