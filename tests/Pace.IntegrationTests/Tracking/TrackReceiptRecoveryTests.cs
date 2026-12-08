using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackReceiptRecoveryTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Exact_replay_performs_no_tracking_DML_and_survives_lowered_soft_limit()
    {
        var ct = TestContext.Current.CancellationToken;
        var capture = new TrackingSqlCapture();
        using var first = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(first, ct);
        using var client = data.Client(first);
        var activity = data.Activity.Start.ActivityId;
        var batch = Guid.NewGuid();
        var points = new[] { data.Point(1), data.Point(2) };
        var url = $"/api/v1/activities/{activity}/track-points/batches";
        using var accepted = await client.PostAsJsonAsync(url, new { batchId = batch, points }, ct);
        Assert.Equal(200, (int)accepted.StatusCode);
        using var second = new PaceApiFactory(postgres.ConnectionString,
            configureServices: services => services.AddDbContextFactory<PaceDbContext>(options => options.AddInterceptors(capture)),
            settings: new Dictionary<string, string?> { ["Tracking:MaxBatchPoints"] = "1" });
        using var retry = data.Client(second);
        capture.Commands.Clear();
        using var replay = await retry.PostAsJsonAsync(url, new { batchId = batch, points = points.Reverse() }, ct);
        Assert.Equal(200, (int)replay.StatusCode);
        Assert.Equal("true", Assert.Single(replay.Headers.GetValues("Idempotency-Replayed")));
        Assert.DoesNotContain(capture.Commands, sql => sql.Contains("INSERT INTO tracking.", StringComparison.Ordinal) ||
            sql.Contains("UPDATE tracking.", StringComparison.Ordinal) || sql.Contains("DELETE FROM tracking.", StringComparison.Ordinal));
        using var changed = await retry.PostAsJsonAsync(url, new { batchId = batch, points = new[] { points[0] with { AccuracyMeters = 99 }, points[1] } }, ct);
        await ProblemContractAssertions.AssertProblem(changed, 409, "track_batch_conflict");
        using var newBatch = await retry.PostAsJsonAsync(url, new { batchId = Guid.NewGuid(), points }, ct);
        await ProblemContractAssertions.AssertProblem(newBatch, 413, "track_batch_too_large");
    }

    [Fact]
    public async Task Corrupt_membership_count_fails_safe_instead_of_synthesizing_a_replay()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        var batch = Guid.NewGuid();
        var body = new { batchId = batch, points = new[] { data.Point(1) } };
        var url = $"/api/v1/activities/{activity}/track-points/batches";
        using var accepted = await client.PostAsJsonAsync(url, body, ct);
        Assert.Equal(200, (int)accepted.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        var before = await db.TrackUploads.AsNoTracking().SingleAsync(x => x.ActivityId == activity, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE tracking.track_batches SET point_count = 2 WHERE activity_id = {activity} AND batch_id = {batch}", ct);
        using var corrupt = await client.PostAsJsonAsync(url, body, ct);
        await ProblemContractAssertions.AssertProblem(corrupt, 500, "internal_error");
        var after = await db.TrackUploads.AsNoTracking().SingleAsync(x => x.ActivityId == activity, ct);
        Assert.Equal(before.Version, after.Version);
        Assert.Equal(before.LastReceivedAtUtc, after.LastReceivedAtUtc);
    }

    [Fact]
    public async Task Actual_guard_lock_timeout_is_recoverable_and_reserves_no_accepted_identity()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString,
            settings: new Dictionary<string, string?> { ["Tracking:WriteLockTimeoutSeconds"] = "1" });
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        await using var scope = factory.Services.CreateAsyncScope();
        var contexts = scope.ServiceProvider.GetRequiredService<IDbContextFactory<PaceDbContext>>();
        await using var held = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await held.Database.BeginTransactionAsync(ct);
        await held.Database.ExecuteSqlInterpolatedAsync($"UPDATE activities.running_activities SET status = status WHERE id = {activity}", ct);
        var body = new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) } };
        var url = $"/api/v1/activities/{activity}/track-points/batches";
        using var blocked = await client.PostAsJsonAsync(url, body, ct);
        await ProblemContractAssertions.AssertProblem(blocked, 409, "track_concurrency_conflict");
        await transaction.RollbackAsync(ct);
        using var retry = await client.PostAsJsonAsync(url, body, ct);
        Assert.Equal(200, (int)retry.StatusCode);
        Assert.Equal("false", Assert.Single(retry.Headers.GetValues("Idempotency-Replayed")));
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }
    [Fact]
    public async Task Canonical_numeric_offset_and_null_spelling_replays_but_changed_fields_conflict()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        var batch = Guid.NewGuid();
        var point = data.Point(1) with { Latitude = 0, Longitude = 0, AltitudeMeters = 0,
            AccuracyMeters = null, SpeedMetersPerSecond = null, HeadingDegrees = null };
        var url = $"/api/v1/activities/{activity}/track-points/batches";
        using var accepted = await client.PostAsJsonAsync(url, new { batchId = batch, points = new[] { point } }, ct);
        Assert.Equal(200, (int)accepted.StatusCode);
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        var equivalent = System.Text.Json.JsonSerializer.Serialize(new { batchId = batch.ToString().ToUpperInvariant(),
            points = new[] { point with { RecordedAtUtc = point.RecordedAtUtc.ToOffset(TimeSpan.FromHours(-6)) } } }, options);
        var node = System.Text.Json.Nodes.JsonNode.Parse(equivalent)!;
        var item = node["points"]![0]!.AsObject();
        item.Remove("accuracyMeters"); item.Remove("speedMetersPerSecond"); item.Remove("headingDegrees");
        var spelling = node.ToJsonString().Replace("\"latitude\":0", "\"latitude\":-0e0", StringComparison.Ordinal);
        using var replay = await client.PostAsync(url, new StringContent(spelling, System.Text.Encoding.UTF8, "application/json"), ct);
        Assert.Equal(200, (int)replay.StatusCode);
        Assert.Equal("true", Assert.Single(replay.Headers.GetValues("Idempotency-Replayed")));
        foreach (var changed in new[] { point with { SequenceNumber = 2 }, point with { Longitude = 1 },
            point with { RecordedAtUtc = point.RecordedAtUtc.AddTicks(10) }, point with { HeadingDegrees = 1 } })
        {
            using var conflict = await client.PostAsJsonAsync(url, new { batchId = batch, points = new[] { changed } }, ct);
            await ProblemContractAssertions.AssertProblem(conflict, 409, "track_batch_conflict");
        }
    }

    [Fact]
    public async Task Cancellation_during_save_rolls_back_the_provisional_root_and_all_child_facts()
    {
        var ct = TestContext.Current.CancellationToken;
        var pause = new SaveGate();
        using var factory = new PaceApiFactory(postgres.ConnectionString,
            configureServices: services => services.AddDbContextFactory<PaceDbContext>(options => options.AddInterceptors(pause)));
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        var body = new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) } };
        var url = $"/api/v1/activities/{activity}/track-points/batches";
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cancellation.CancelAfter(TimeSpan.FromSeconds(20));
        var writing = client.PostAsJsonAsync(url, body, cancellation.Token);
        await pause.Gate.WaitUntilReachedAsync(cancellation.Token);
        await cancellation.CancelAsync();
        pause.Gate.Release();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writing);
        using var retry = await client.PostAsJsonAsync(url, body, ct);
        Assert.Equal(200, (int)retry.StatusCode);
        Assert.Equal("false", Assert.Single(retry.Headers.GetValues("Idempotency-Replayed")));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.Equal(1, await db.TrackBatches.CountAsync(x => x.ActivityId == activity, ct));
        Assert.Equal(1, await db.TrackPoints.CountAsync(x => x.ActivityId == activity, ct));
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }

    [Fact]
    public async Task Unknown_retained_outcome_version_fails_closed_without_guessing_the_receipt()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        var batch = Guid.NewGuid();
        var body = new { batchId = batch, points = new[] { data.Point(1) } };
        var url = $"/api/v1/activities/{activity}/track-points/batches";
        using var accepted = await client.PostAsJsonAsync(url, body, ct);
        Assert.Equal(200, (int)accepted.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE tracking.track_batches DROP CONSTRAINT ck_track_batches_versions_status", ct);
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE tracking.track_batches SET outcome_contract_version = 2 WHERE activity_id = {activity} AND batch_id = {batch}", ct);
            using var unknown = await client.PostAsJsonAsync(url, body, ct);
            await ProblemContractAssertions.AssertProblem(unknown, 500, "internal_error");
        }
        finally
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE tracking.track_batches SET outcome_contract_version = 1 WHERE activity_id = {activity} AND batch_id = {batch}", ct);
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE tracking.track_batches ADD CONSTRAINT ck_track_batches_versions_status CHECK (semantic_contract_version = 1 AND outcome_contract_version = 1 AND status = 'Accepted')", ct);
        }
    }

    [Fact]
    public async Task Real_database_connection_refusal_uses_the_existing_safe_dependency_contract()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory("Host=127.0.0.1;Port=1;Database=pace_tracking_unavailable;Username=pace_test;Timeout=1;Command Timeout=1");
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Oidc.Token(scope: ""));
        using var response = await client.PostAsJsonAsync($"/api/v1/activities/{Guid.NewGuid()}/track-points/batches",
            new { batchId = Guid.NewGuid(), points = new[] { new TrackingPointInput(1, 19, -99, DateTimeOffset.UtcNow) } }, ct);
        await ProblemContractAssertions.AssertProblem(response, 503, "service_unavailable");
        Assert.DoesNotContain(factory.Logs.Messages, message => message.Contains("SELECT", StringComparison.Ordinal) || message.Contains("pace_tracking_unavailable", StringComparison.Ordinal));
    }

    private sealed class SaveGate : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor
    {
        private int armed = 1;
        public TrackingRaceGate Gate { get; } = new();
        public override async ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(
            System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbDataReader> result, CancellationToken ct = default)
        {
            if (command.CommandText.Contains("INSERT INTO tracking.track_batches", StringComparison.Ordinal) && Interlocked.Exchange(ref armed, 0) == 1)
                await Gate.PauseAsync(ct);
            return result;
        }
    }

}
