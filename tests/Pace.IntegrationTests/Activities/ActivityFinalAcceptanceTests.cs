using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pace.Application.Activities;
using Pace.Infrastructure.Activities;
using Pace.Infrastructure.Activities.Persistence;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityFinalAcceptanceTests(PostgresFixture postgres)
{
    private sealed class ContextFactory(string connection) : IDbContextFactory<PaceDbContext>
    {
        public PaceDbContext CreateDbContext() => new(new DbContextOptionsBuilder<PaceDbContext>().UseNpgsql(connection, o => o.UseNetTopologySuite()).Options);
    }

    private sealed class UnknownOutcome : IMaterializationInterceptor
    {
        public object InitializedInstance(MaterializationInterceptionData data, object entity)
        {
            if (entity is ActivityLifecycleOperationRow row) row.OutcomeContractVersion = 2;
            return entity;
        }
    }

    [Fact]
    public async Task Real_refused_connection_is_a_typed_unavailable_result_for_activity_reads()
    {
        var ct = TestContext.Current.CancellationToken;
        var factory = new ContextFactory("Host=127.0.0.1;Port=1;Database=unavailable;Username=test;Password=test;Timeout=1;Pooling=false");
        var result = await new EfActivityRepository(factory).FindByOwnerAsync(Guid.NewGuid(), Guid.NewGuid(), ct);
        Assert.Equal("service_unavailable", result.Error?.Code);
        var history = await new EfActivityHistoryReader(factory).ReadAsync(Guid.NewGuid(), new(null, null, null), null, 20, ct);
        Assert.Equal("service_unavailable", history.Error?.Code);
    }

    [Fact]
    public async Task Unknown_materialized_outcome_contract_fails_safely_without_reinterpreting_or_saving_it()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString, configureServices: s =>
            s.AddDbContextFactory<PaceDbContext>(o => o.AddInterceptors(new UnknownOutcome())));
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        var id = Guid.NewGuid();
        var operation = Guid.NewGuid();
        var input = new { activityId = id, operationId = operation, sequenceNumber = 1, startedAtUtc = StartActivityEndpointTests.Now().AddHours(-1) };
        using var created = await client.PostAsJsonAsync("/api/v1/activities", input, ct);
        Assert.Equal(201, (int)created.StatusCode);
        using var replay = await client.PostAsJsonAsync("/api/v1/activities", input, ct);
        await ProblemContractAssertions.AssertProblem(replay, 500, "internal_error");
        await using var db = new ContextFactory(postgres.ConnectionString).CreateDbContext();
        var saved = await db.ActivityOperations.SingleAsync(x => x.ActivityId == id, ct);
        Assert.Equal(1, saved.OutcomeContractVersion);
        Assert.Equal(1, await db.ActivityOperations.CountAsync(x => x.ActivityId == id, ct));
    }

    [Fact]
    public async Task Authentication_precedes_malformed_body_and_missing_target_precedes_missing_semantic_fields()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        using var anonymous = factory.CreateClient();
        using var malformed = await anonymous.PostAsync("/api/v1/activities", new StringContent("{", Encoding.UTF8, "application/json"), ct);
        await ProblemContractAssertions.AssertProblem(malformed, 401, "authentication_required");
        Assert.Contains("Bearer", malformed.Headers.WwwAuthenticate.ToString());
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        using var missing = await client.PostAsJsonAsync($"/api/v1/activities/{Guid.NewGuid()}/pause", new { }, ct);
        await ProblemContractAssertions.AssertProblem(missing, 404, "activity_not_found");
    }

    [Fact]
    public async Task History_date_interval_is_inclusive_exclusive_and_supports_both_limit_boundaries()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        var run = await ActivityLifecycleEndpointTests.Start(factory, client, owner);
        var start = Uri.EscapeDataString(run.Start.ToString("O"));
        using var included = await client.GetAsync($"/api/v1/activities?limit=100&startedFrom={start}", ct);
        Assert.Equal(200, (int)included.StatusCode);
        Assert.Single((await included.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("items").EnumerateArray());
        using var excluded = await client.GetAsync($"/api/v1/activities?limit=1&startedTo={start}", ct);
        Assert.Equal(200, (int)excluded.StatusCode);
        Assert.Empty((await excluded.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("items").EnumerateArray());
        using var invalid = await client.GetAsync($"/api/v1/activities?startedFrom={start}&startedTo={start}", ct);
        await ProblemContractAssertions.AssertProblem(invalid, 422, "validation_error");
    }

    [Theory]
    [InlineData("Processing")]
    [InlineData("Completed")]
    [InlineData("Discarded")]
    public async Task Every_new_action_rejects_a_retained_terminal_state_without_reserving_a_receipt(string state)
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        var run = await ActivityLifecycleEndpointTests.Start(factory, client, owner);
        using var final = await ActivityLifecycleEndpointTests.Change(client, run.Id, state == "Discarded" ? "discard" : "finish", 2, run.Start.AddMinutes(10));
        Assert.True(final.IsSuccessStatusCode);
        await using var db = new ContextFactory(postgres.ConnectionString).CreateDbContext();
        // Test-only future-processor output; no public completion method or worker is introduced.
        if (state == "Completed")
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE activities.running_activities SET status='Completed' WHERE id={run.Id}", ct);
        foreach (var action in new[] { "pause", "resume", "finish", "discard" })
        {
            using var rejected = await ActivityLifecycleEndpointTests.Change(client, run.Id, action, 3, run.Start.AddMinutes(11));
            await ProblemContractAssertions.AssertProblem(rejected, 409, state == "Discarded" ? "invalid_activity_state" : "activity_already_finished");
        }
        var frozen = await ActivityProcessingTestData.CaptureAsync(factory, run.Id);
        using var next = await client.PostAsJsonAsync("/api/v1/activities", new ActivityStartInput(Guid.NewGuid(), Guid.NewGuid(), 1, run.Start), ct);
        Assert.Equal(201, (int)next.StatusCode);
        Assert.Equal(frozen, await ActivityProcessingTestData.CaptureAsync(factory, run.Id));
        Assert.Equal(2, await db.ActivityOperations.CountAsync(x => x.ActivityId == run.Id, ct));
        Assert.Equal(2, (await db.RunningActivities.AsNoTracking().SingleAsync(x => x.Id == run.Id, ct)).LastSequenceNumber);
    }

    [Fact]
    public async Task Incremental_upgrade_preserves_prior_schemas_and_postgis_and_has_matching_history_indexes()
    {
        var ct = TestContext.Current.CancellationToken;
        // This database is created solely for this test, separate from every host's database.
        var connection = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = "activity_upgrade_" + Guid.NewGuid().ToString("N") }.ConnectionString;
        await using var db = new ContextFactory(connection).CreateDbContext();
        try
        {
            await db.GetService<IMigrator>().MigrateAsync("20261130172053_AddAthleteProfiles", ct);
            await db.Database.ExecuteSqlRawAsync("CREATE TABLE public.activity_upgrade_sentinel (value integer); INSERT INTO public.activity_upgrade_sentinel VALUES (42)", ct);
            await db.Database.MigrateAsync(ct);
            Assert.Equal(42, await db.Database.SqlQueryRaw<int>("SELECT value AS \"Value\" FROM public.activity_upgrade_sentinel").SingleAsync(ct));
            Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync(ct));
            Assert.Contains("20261203205842_AllowMultipleProcessingActivities", await db.Database.GetAppliedMigrationsAsync(ct));
            Assert.False(db.Database.HasPendingModelChanges());
            // Valid root summaries for planner inspection; lifecycle/journal atomicity is tested separately.
            var planOwner = Guid.NewGuid();
            var planStart = DateTimeOffset.UtcNow.AddDays(-2);
            planStart = Pace.Domain.Activities.ActivityTimeRules.NormalizeServer(planStart);
            for (var i = 0; i < 105; i++)
            {
                var root = Pace.Domain.Activities.RunningActivity.Start(Guid.NewGuid(), planOwner, planStart, planStart);
                root.Discard(2, planStart.AddMinutes(10), planStart.AddMinutes(10));
                db.RunningActivities.Add(root);
            }
            await db.SaveChangesAsync(ct);
            await using var sql = new NpgsqlConnection(connection);
            await sql.OpenAsync(ct);
            await using var extension = new NpgsqlCommand("SELECT count(*) FROM pg_extension WHERE extname='postgis'", sql);
            Assert.Equal(1L, await extension.ExecuteScalarAsync(ct));
            foreach (var status in new[] { "", " AND status='Discarded'" })
            {
                await using var explain = new NpgsqlCommand("EXPLAIN (FORMAT TEXT) SELECT id FROM activities.running_activities WHERE athlete_id=@owner" + status + " AND started_at_utc >= @from AND started_at_utc < @to ORDER BY started_at_utc DESC,id DESC LIMIT 21", sql);
                explain.Parameters.AddWithValue("owner", planOwner);
                explain.Parameters.AddWithValue("from", DateTimeOffset.UtcNow.AddDays(-10));
                explain.Parameters.AddWithValue("to", DateTimeOffset.UtcNow);
                await using var reader = await explain.ExecuteReaderAsync(ct);
                var lines = new List<string>();
                while (await reader.ReadAsync(ct)) lines.Add(reader.GetString(0));
                Assert.Contains(lines, line => line.Contains("Limit", StringComparison.Ordinal));
                Assert.Contains(lines, line => line.Contains(status.Length == 0 ? "ix_running_activities_history" : "ix_running_activities_status_history", StringComparison.Ordinal));
            }
        }
        finally { await db.Database.EnsureDeletedAsync(ct); }
    }
}
