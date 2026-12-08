using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Pace.Domain.Activities;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Persistence;

[Collection(PostgresCollection.Name)]
public sealed class TrackingMigrationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Upgrade_from_five_migrations_preserves_existing_activity_and_adds_only_internal_tracking_tables()
    {
        var ct = TestContext.Current.CancellationToken;
        var connection = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = "tracking_upgrade_" + Guid.NewGuid().ToString("N") }.ConnectionString;
        await using var db = new PaceDbContext(new DbContextOptionsBuilder<PaceDbContext>().UseNpgsql(connection, o => o.UseNetTopologySuite()).Options);
        try
        {
            await db.GetService<IMigrator>().MigrateAsync("20261203205842_AllowMultipleProcessingActivities", ct);
            var at = DateTimeOffset.Parse("2026-12-01T12:00:00Z"); var user = Pace.Domain.Identity.User.Create("Upgrade sentinel"); db.Users.Add(user); await db.SaveChangesAsync(ct);
            var link = Pace.Domain.Identity.ExternalIdentity.Link(user.Id, "https://issuer.test/realms/pace", Guid.NewGuid().ToString("N")); db.ExternalIdentities.Add(link);
            var athlete = Pace.Domain.Athletes.Athlete.CreateProfile(user.Id, "u" + Guid.NewGuid().ToString("N")[..20], "Upgrade athlete", null, null, Pace.Domain.Athletes.DistanceUnit.Kilometers, at.UtcDateTime);
            db.Athletes.Add(athlete);
            var activity = RunningActivity.Start(Guid.NewGuid(), athlete.Id, at, at); db.RunningActivities.Add(activity);
            var receipt = Pace.Infrastructure.Activities.ActivityOutcomeSerializer.ToRow(new(user.Id, Guid.NewGuid(),
                new(activity.Id, ActivityOperationType.Start, 1, at), at, false,
                Pace.Application.Activities.ActivitySnapshot.From(activity, at), activity.Version));
            db.ActivityOperations.Add(receipt); await db.SaveChangesAsync(ct); var version = activity.Version;
            var prior = System.Text.Json.JsonSerializer.Serialize(new { Users = await db.Users.AsNoTracking().ToArrayAsync(ct), Links = await db.ExternalIdentities.AsNoTracking().ToArrayAsync(ct), Athletes = await db.Athletes.AsNoTracking().ToArrayAsync(ct), Receipts = await db.ActivityOperations.AsNoTracking().ToArrayAsync(ct) });
            await db.Database.MigrateAsync(ct); db.ChangeTracker.Clear();
            Assert.Equal(version, (await db.RunningActivities.SingleAsync(x => x.Id == activity.Id, ct)).Version);
            Assert.Equal(prior, System.Text.Json.JsonSerializer.Serialize(new { Users = await db.Users.AsNoTracking().ToArrayAsync(ct), Links = await db.ExternalIdentities.AsNoTracking().ToArrayAsync(ct), Athletes = await db.Athletes.AsNoTracking().ToArrayAsync(ct), Receipts = await db.ActivityOperations.AsNoTracking().ToArrayAsync(ct) }));
            Assert.Equal(6, (await db.Database.GetAppliedMigrationsAsync(ct)).Count()); Assert.False(db.Database.HasPendingModelChanges());
            var tables = await db.Database.SqlQueryRaw<string>("SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_schema='tracking'").ToArrayAsync(ct);
            Assert.Equal(new[] { "track_batch_points", "track_batches", "track_missing_ranges", "track_points", "track_uploads" }, tables.Order());
            Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT count(*)::integer AS \"Value\" FROM information_schema.referential_constraints r JOIN information_schema.constraint_table_usage u ON r.unique_constraint_name=u.constraint_name WHERE r.constraint_schema='tracking' AND u.table_schema <> 'tracking'").SingleAsync(ct));
            Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT count(*)::integer AS \"Value\" FROM pg_extension WHERE extname='postgis'").SingleAsync(ct));
        }
        finally { await db.Database.EnsureDeletedAsync(ct); }
    }
}
