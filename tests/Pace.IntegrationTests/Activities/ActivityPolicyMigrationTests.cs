using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Pace.Application.Activities;
using Pace.Domain.Activities;
using Pace.Infrastructure.Activities;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityPolicyMigrationTests(PostgresFixture postgres)
{
    private const string Previous = "20261201045341_AddRunningActivities";
    private sealed class Factory(string connection) : IDbContextFactory<PaceDbContext>
    {
        public PaceDbContext CreateDbContext() => new(new DbContextOptionsBuilder<PaceDbContext>()
            .UseNpgsql(connection, o => o.UseNetTopologySuite()).Options);
    }

    private static async Task<RunningActivity> Accept(Factory factory, Guid owner, bool finish, bool pause = false)
    {
        var ct = TestContext.Current.CancellationToken;
        var repository = new EfActivityRepository(factory);
        var at = StartActivityEndpointTests.Now().AddDays(-2);
        var root = RunningActivity.Start(Guid.NewGuid(), owner, at, at);
        var identity = Guid.NewGuid();
        AcceptedActivityOperation Receipt(ActivityOperationType action, long sequence, DateTimeOffset occurred) =>
            new(identity, Guid.NewGuid(), new(root.Id, action, sequence, occurred), occurred, false,
                ActivitySnapshot.From(root, occurred), root.Version);
        Assert.True((await repository.SaveNewAsync(root, Receipt(ActivityOperationType.Start, 1, at), ct)).IsSuccess);
        if (pause)
        {
            var version = root.Version;
            var changes = root.Pause(2, at.AddMinutes(5), at.AddMinutes(5));
            Assert.True((await repository.SaveMutationAsync(root, version, changes,
                Receipt(ActivityOperationType.Pause, 2, at.AddMinutes(5)), ct)).IsSuccess);
        }
        if (finish)
        {
            var sequence = pause ? 3 : 2;
            var version = root.Version;
            var changes = root.Finish(sequence, at.AddMinutes(10), at.AddMinutes(10));
            Assert.True((await repository.SaveMutationAsync(root, version, changes,
                Receipt(ActivityOperationType.Finish, sequence, at.AddMinutes(10)), ct)).IsSuccess);
        }
        return root;
    }

    private static async Task<string> Facts(Factory factory)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = factory.CreateDbContext();
        return JsonSerializer.Serialize(new
        {
            Roots = await db.RunningActivities.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(ct),
            Pauses = await db.ActivityPauses.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(ct),
            Operations = await db.ActivityOperations.AsNoTracking().OrderBy(x => x.IdentityId).ThenBy(x => x.OperationId).ToArrayAsync(ct)
        });
    }

    private static async Task<string> IndexDefinition(PaceDbContext db) =>
        await db.Database.SqlQueryRaw<string>("SELECT indexdef AS \"Value\" FROM pg_indexes WHERE schemaname='activities' AND indexname='ux_running_activities_nonterminal_athlete'")
            .SingleAsync(TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("compatible")]
    [InlineData("processing")]
    [InlineData("active")]
    public async Task Upgrade_preserves_facts_and_downgrade_is_transactional_and_data_preserving(string history)
    {
        var ct = TestContext.Current.CancellationToken;
        var connection = new NpgsqlConnectionStringBuilder(postgres.ConnectionString)
            { Database = "activity_policy_" + Guid.NewGuid().ToString("N") }.ConnectionString;
        var factory = new Factory(connection);
        await using var db = factory.CreateDbContext();
        var migration = Assert.Single(db.Database.GetMigrations(), x => x.EndsWith("_AllowMultipleProcessingActivities", StringComparison.Ordinal));
        try
        {
            await db.GetService<IMigrator>().MigrateAsync(Previous, ct);
            var owner = Guid.NewGuid();
            await Accept(factory, owner, true, true);
            await Accept(factory, Guid.NewGuid(), false, true);
            var before = await Facts(factory);
            await db.Database.MigrateAsync(ct);
            Assert.Equal(before, await Facts(factory));
            Assert.False(db.Database.HasPendingModelChanges());
            Assert.DoesNotContain("Processing", await IndexDefinition(db));
            Assert.Contains(migration, await db.Database.GetAppliedMigrationsAsync(ct));
            Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT count(*)::integer AS \"Value\" FROM pg_extension WHERE extname='postgis'").SingleAsync(ct));

            if (history != "compatible")
            {
                await Accept(factory, owner, history == "processing");
                before = await Facts(factory);
                var error = await Assert.ThrowsAsync<PostgresException>(() => db.GetService<IMigrator>().MigrateAsync(Previous, ct));
                Assert.Equal("23505", error.SqlState);
                Assert.Equal(before, await Facts(factory));
                Assert.DoesNotContain("Processing", await IndexDefinition(db));
                Assert.Contains(migration, await db.Database.GetAppliedMigrationsAsync(ct));
            }
            else
            {
                await db.GetService<IMigrator>().MigrateAsync(Previous, ct);
                Assert.Contains("Processing", await IndexDefinition(db));
                Assert.DoesNotContain(migration, await db.Database.GetAppliedMigrationsAsync(ct));
                Assert.Equal(before, await Facts(factory));
                await db.Database.MigrateAsync(ct);
            }

            // Revised index allows pending history plus one active, and rejects a second active directly.
            var activeOwner = Guid.NewGuid();
            await Accept(factory, activeOwner, true);
            await Accept(factory, activeOwner, true);
            await Accept(factory, activeOwner, false, true);
            await using var direct = factory.CreateDbContext();
            var at = StartActivityEndpointTests.Now().AddHours(-1);
            direct.RunningActivities.Add(RunningActivity.Start(Guid.NewGuid(), activeOwner, at, at));
            var duplicate = await Assert.ThrowsAsync<DbUpdateException>(() => direct.SaveChangesAsync(ct));
            var pg = Assert.IsType<PostgresException>(duplicate.InnerException);
            Assert.Equal("23505", pg.SqlState);
            Assert.Equal("ux_running_activities_nonterminal_athlete", pg.ConstraintName);
        }
        finally { await db.Database.EnsureDeletedAsync(CancellationToken.None); }
    }
}
