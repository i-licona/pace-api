using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackingQueryBoundTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Routine_queries_use_bounded_keysets_and_reads_execute_no_DML()
    {
        var ct = TestContext.Current.CancellationToken; var capture = new TrackingSqlCapture();
        using var factory = new PaceApiFactory(postgres.ConnectionString,
            configureServices: services => services.AddDbContextFactory<PaceDbContext>(o => o.AddInterceptors(capture)));
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct); using var client = data.Client(factory);
        var id = data.Activity.Start.ActivityId; var prefix = $"/api/v1/activities/{id}";
        foreach (var points in Enumerable.Range(1, 1001).Select(n => data.Point(n)).Chunk(100))
        { using var response = await client.PostAsJsonAsync(prefix + "/track-points/batches", new { batchId = Guid.NewGuid(), points }, ct); Assert.Equal(200, (int)response.StatusCode); }
        Assert.Contains(capture.Commands, sql => sql.Contains("LATERAL", StringComparison.Ordinal) && sql.Contains("LIMIT 1", StringComparison.Ordinal));
        Assert.DoesNotContain(capture.Commands, sql => sql.Contains("generate_series", StringComparison.OrdinalIgnoreCase) || sql.Contains("LAG(", StringComparison.OrdinalIgnoreCase));
        capture.Commands.Clear();
        using var status = await client.GetAsync(prefix + "/track/sync-status", ct); Assert.Equal(200, (int)status.StatusCode);
        using var page = await client.GetAsync(prefix + "/track-points?limit=500", ct); Assert.Equal(200, (int)page.StatusCode);
        Assert.DoesNotContain(capture.Commands, sql => sql.Contains("INSERT INTO", StringComparison.Ordinal) || sql.Contains("UPDATE ", StringComparison.Ordinal) || sql.Contains("DELETE FROM", StringComparison.Ordinal));
        Assert.All(capture.Commands.Where(sql => sql.Contains("FROM tracking.track_points", StringComparison.Ordinal)), sql => Assert.Contains("LIMIT", sql));
        await using var scope = factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        await db.Database.OpenConnectionAsync(ct);
        await using var explain = new NpgsqlCommand("EXPLAIN (FORMAT TEXT) SELECT sequence_number FROM tracking.track_points WHERE activity_id=@id AND sequence_number>500 ORDER BY sequence_number LIMIT 501", (NpgsqlConnection)db.Database.GetDbConnection());
        explain.Parameters.AddWithValue("id", id); await using var reader = await explain.ExecuteReaderAsync(ct); var lines = new List<string>();
        while (await reader.ReadAsync(ct)) lines.Add(reader.GetString(0));
        Assert.Contains(lines, line => line.Contains("Limit", StringComparison.Ordinal));
    }
}
