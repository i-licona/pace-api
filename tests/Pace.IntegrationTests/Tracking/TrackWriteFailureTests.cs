using System.Data.Common;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackWriteFailureTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("root_version", 409, "track_concurrency_conflict")]
    [InlineData("deadlock", 409, "track_concurrency_conflict")]
    [InlineData("unrelated_unique", 500, "internal_error")]
    [InlineData("foreign_key", 500, "internal_error")]
    [InlineData("check", 500, "internal_error")]
    [InlineData("missing_batch_receipt", 500, "internal_error")]
    [InlineData("missing_member_receipt", 500, "internal_error")]
    [InlineData("missing_point_evidence", 500, "internal_error")]
    public async Task Save_failures_use_only_explicit_mappings_and_never_reserve_a_batch(string category, int status, string code)
    {
        var ct = TestContext.Current.CancellationToken;
        var fault = new SaveFailure(category);
        using var factory = new PaceApiFactory(postgres.ConnectionString,
            configureServices: services => services.AddDbContextFactory<PaceDbContext>(options => options.AddInterceptors(fault)));
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        var url = $"/api/v1/activities/{activity}/track-points/batches";
        var body = new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) } };
        using var rejected = await client.PostAsJsonAsync(url, body, ct);
        await ProblemContractAssertions.AssertProblem(rejected, status, code);
        Assert.Equal(1, fault.Thrown);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.False(await db.TrackUploads.AnyAsync(x => x.ActivityId == activity, ct));
        Assert.False(await db.TrackBatches.AnyAsync(x => x.ActivityId == activity, ct));
        Assert.False(await db.TrackPoints.AnyAsync(x => x.ActivityId == activity, ct));
        using var retry = await client.PostAsJsonAsync(url, body, ct);
        Assert.Equal(200, (int)retry.StatusCode);
        Assert.Equal("false", Assert.Single(retry.Headers.GetValues("Idempotency-Replayed")));
        Assert.Equal(1, fault.Thrown);
    }

    private sealed class SaveFailure(string category) : DbCommandInterceptor
    {
        private int armed = 1;
        public int Thrown { get; private set; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (command.CommandText.Contains("INSERT INTO tracking.track_batches", StringComparison.Ordinal) && Interlocked.Exchange(ref armed, 0) == 1)
            {
                Thrown++;
                if (category == "root_version") throw new DbUpdateConcurrencyException("PRIVATE-root-version");
                var state = category switch { "deadlock" => "40P01", "foreign_key" => "23503", "check" => "23514", _ => "23505" };
                var constraint = category switch
                {
                    "missing_batch_receipt" => "pk_track_batches", "missing_member_receipt" => "pk_track_batch_points",
                    "missing_point_evidence" => "pk_track_points", _ => "unrelated_constraint"
                };
                throw new PostgresException("PRIVATE-tracking-fault", "ERROR", "ERROR", state, constraintName: constraint);
            }
            return ValueTask.FromResult(result);
        }
    }
}
