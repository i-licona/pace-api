using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pace.Application.Identity;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Persistence;

[Collection(PostgresCollection.Name)]
public sealed class IdentityPersistenceTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Identity_keys_are_exact_and_invalid_input_has_no_database_effects()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString); await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>(); await db.Database.MigrateAsync(ct);
        var store = scope.ServiceProvider.GetRequiredService<IIdentityStore>(); var subject = Guid.NewGuid().ToString();
        var a = await store.RegisterOrGetAsync("https://issuer-a", subject, "Runner", ct);
        var b = await store.RegisterOrGetAsync("https://issuer-b", subject, "Runner", ct);
        var c = await store.RegisterOrGetAsync("https://issuer-a", subject.ToUpperInvariant(), "Runner", ct);
        Assert.True(a.IsSuccess); Assert.True(b.IsSuccess); Assert.True(c.IsSuccess);
        Assert.NotEqual(a.Value.Id, b.Value.Id); Assert.NotEqual(a.Value.Id, c.Value.Id);
        var count = await db.Users.CountAsync(ct); using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Oidc.Token("new-" + subject));
        using var response = await client.PostAsJsonAsync("/api/v1/identity/registrations", new { displayName = "" }, ct);
        await ProblemContractAssertions.AssertProblem(response, 400, "validation_failed"); Assert.Equal(count, await db.Users.CountAsync(ct));
    }
    [Fact]
    public async Task Baseline_upgrade_keeps_postgis_and_adds_constraints()
    {
        var ct = TestContext.Current.CancellationToken; var database = "pace_upgrade_" + Guid.NewGuid().ToString("N");
        await using var admin = new NpgsqlConnection(postgres.ConnectionString); await admin.OpenAsync(ct);
        await using (var create = new NpgsqlCommand($"CREATE DATABASE {database}", admin)) await create.ExecuteNonQueryAsync(ct);
        var connection = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = database }.ConnectionString;
        await using var db = new PaceDbContext(new DbContextOptionsBuilder<PaceDbContext>().UseNpgsql(connection, o => o.UseNetTopologySuite()).Options);
        await db.GetService<IMigrator>().MigrateAsync("20261106033759_InitialBaseline", ct);
        Assert.Single(await db.Database.GetAppliedMigrationsAsync(ct));
        await db.Database.MigrateAsync(ct); Assert.Empty(await db.Database.GetPendingMigrationsAsync(ct));
        Assert.False(db.Database.HasPendingModelChanges());
        await db.Database.OpenConnectionAsync(ct);
        await using var check = db.Database.GetDbConnection().CreateCommand(); check.CommandText = "SELECT PostGIS_Full_Version()";
        Assert.Contains("POSTGIS", (await check.ExecuteScalarAsync(ct))!.ToString());
    }
}
