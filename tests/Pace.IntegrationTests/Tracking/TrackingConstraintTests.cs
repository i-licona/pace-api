using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackingConstraintTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("UPDATE tracking.track_points SET location=ST_SetSRID(ST_MakePoint(181,0),4326) WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_points SET location=ST_SetSRID(ST_MakePoint(0,91),4326) WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_points SET altitude_meters='NaN'::float8 WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_points SET accuracy_meters='Infinity'::float8 WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_points SET speed_meters_per_second=-1 WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_points SET heading_degrees=360 WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_uploads SET received_point_count=-1 WHERE activity_id={0}", "23514")]
    [InlineData("INSERT INTO tracking.track_missing_ranges(activity_id,from_sequence,to_sequence) VALUES({0},0,1)", "23514")]
    [InlineData("INSERT INTO tracking.track_points SELECT * FROM tracking.track_points WHERE activity_id={0}", "23505")]
    [InlineData("UPDATE tracking.track_points SET first_batch_id='11111111-1111-1111-1111-111111111111' WHERE activity_id={0}", "23503")]
    [InlineData("UPDATE tracking.track_uploads SET version='00000000-0000-0000-0000-000000000000' WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_uploads SET status='Bogus' WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_uploads SET last_received_at_utc=NULL WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_uploads SET status='Completed' WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_batches SET batch_id='00000000-0000-0000-0000-000000000000' WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_batches SET point_count=101 WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_batches SET outcome_contract_version=2 WHERE activity_id={0}", "23514")]
    [InlineData("UPDATE tracking.track_points SET sequence_number=0 WHERE activity_id={0}", "23514")]
    [InlineData("INSERT INTO tracking.track_batch_points(activity_id,batch_id,sequence_number) SELECT activity_id,batch_id,0 FROM tracking.track_batches WHERE activity_id={0}", "23514")]
    [InlineData("INSERT INTO tracking.track_batches SELECT * FROM tracking.track_batches WHERE activity_id={0}", "23505")]
    [InlineData("INSERT INTO tracking.track_batch_points SELECT * FROM tracking.track_batch_points WHERE activity_id={0}", "23505")]
    [InlineData("INSERT INTO tracking.track_missing_ranges SELECT * FROM tracking.track_missing_ranges WHERE activity_id={0}", "23505")]
    [InlineData("INSERT INTO tracking.track_batch_points(activity_id,batch_id,sequence_number) SELECT activity_id,batch_id,2 FROM tracking.track_batches WHERE activity_id={0}", "23503")]
    [InlineData("UPDATE tracking.track_missing_ranges SET activity_id='11111111-1111-1111-1111-111111111111' WHERE activity_id={0}", "23503")]
    public async Task Physical_database_constraints_reject_invalid_location_metadata_keys_and_references(string sql, string state)
    {
        var ct = TestContext.Current.CancellationToken; using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct); using var client = data.Client(factory);
        var id = data.Activity.Start.ActivityId;
        using var posted = await client.PostAsJsonAsync($"/api/v1/activities/{id}/track-points/batches", new { batchId = Guid.NewGuid(), points = new[] { data.Point(sql.Contains("track_missing_ranges SELECT", StringComparison.Ordinal) || sql.Contains("UPDATE tracking.track_missing_ranges", StringComparison.Ordinal) ? 3 : 1) } }, ct);
        Assert.Equal(200, (int)posted.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var failure = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(FormattableStringFactory.Create(sql, id), ct));
        Assert.Equal(state, failure.SqlState); Assert.False(string.IsNullOrWhiteSpace(failure.ConstraintName));
        await transaction.RollbackAsync(ct);
        Assert.Equal(1, await db.TrackPoints.CountAsync(x => x.ActivityId == id, ct));
    }
}
