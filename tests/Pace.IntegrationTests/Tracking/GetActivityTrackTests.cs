using System.Net.Http.Json;
using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class GetActivityTrackTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Stable_1001_points_traverse_once_across_hosts_and_page_size_changes()
    {
        var ct = TestContext.Current.CancellationToken;
        using var keys = new ActivityCursorKeyFixture();
        using var first = new PaceApiFactory(postgres.ConnectionString, settings: keys.Settings);
        var data = await TrackingTestData.CreateProcessingAsync(first, ct); using var client = data.Client(first);
        var prefix = $"/api/v1/activities/{data.Activity.Start.ActivityId}";
        foreach (var chunk in Enumerable.Range(1, 1001).Select(n => data.Point(n)).Chunk(100))
        { using var posted = await client.PostAsJsonAsync(prefix + "/track-points/batches", new { batchId = Guid.NewGuid(), points = chunk }, ct); Assert.Equal(200, (int)posted.StatusCode); }
        using var completed = await client.PostAsJsonAsync(prefix + "/track/complete", new { completionOperationId = Guid.NewGuid(), expectedPointCount = 1001, lastSequenceNumber = 1001 }, ct);
        Assert.Equal(200, (int)completed.StatusCode);
        var page = await client.GetFromJsonAsync<JsonElement>(prefix + "/track-points", ct);
        Assert.Equal(100, page.GetProperty("items").GetArrayLength());
        Assert.Equal(data.Point(1).Latitude, page.GetProperty("items")[0].GetProperty("latitude").GetDouble());
        Assert.Equal(data.Point(1).Longitude, page.GetProperty("items")[0].GetProperty("longitude").GetDouble());
        Assert.Equal(data.Point(1).RecordedAtUtc, page.GetProperty("items")[0].GetProperty("recordedAtUtc").GetDateTimeOffset());
        var seen = page.GetProperty("items").EnumerateArray().Select(p => p.GetProperty("sequenceNumber").GetInt64()).ToList();
        using var second = new PaceApiFactory(postgres.ConnectionString, settings: keys.Settings); using var retry = data.Client(second);
        while (page.GetProperty("hasMore").GetBoolean())
        {
            var cursor = page.GetProperty("nextCursor").GetString();
            page = await retry.GetFromJsonAsync<JsonElement>(prefix + "/track-points?limit=500&cursor=" + Uri.EscapeDataString(cursor!), ct);
            seen.AddRange(page.GetProperty("items").EnumerateArray().Select(p => p.GetProperty("sequenceNumber").GetInt64()));
        }
        Assert.Equal(Enumerable.Range(1, 1001).Select(n => (long)n), seen);
        var one = await retry.GetFromJsonAsync<JsonElement>(prefix + "/track-points?limit=1", ct);
        Assert.Equal(1, one.GetProperty("items").GetArrayLength());
        Assert.Equal("WithinFinalInterval", one.GetProperty("items")[0].GetProperty("timeClassification").GetString());
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(second));
    }
    [Theory]
    [InlineData("limit=0", 422)]
    [InlineData("limit=501", 422)]
    [InlineData("limit=bad", 422)]
    [InlineData("cursor=", 422)]
    [InlineData("cursor=tampered", 422)]
    [InlineData("limit=1&limit=2", 400)]
    [InlineData("owner=other", 400)]
    public async Task Invalid_page_input_uses_the_shared_error_contract(string query, int status)
    {
        var ct = TestContext.Current.CancellationToken; using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct); using var client = data.Client(factory);
        using var response = await client.GetAsync($"/api/v1/activities/{data.Activity.Start.ActivityId}/track-points?{query}", ct);
        await ProblemContractAssertions.AssertProblem(response, status, status == 400 ? "invalid_request" : "validation_error");
    }
    [Fact]
    public async Task Empty_page_is_write_free_and_oversized_cursor_is_transport_validation()
    {
        var ct = TestContext.Current.CancellationToken; using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct); using var client = data.Client(factory);
        var url = $"/api/v1/activities/{data.Activity.Start.ActivityId}/track-points";
        var page = await client.GetFromJsonAsync<JsonElement>(url, ct);
        Assert.Empty(page.GetProperty("items").EnumerateArray()); Assert.False(page.GetProperty("hasMore").GetBoolean());
        Assert.Equal(JsonValueKind.Null, page.GetProperty("nextCursor").ValueKind);
        using var denied = await client.GetAsync(url + "?cursor=" + new string('a', 4097), ct);
        await ProblemContractAssertions.AssertProblem(denied, 400, "invalid_request");
        await using var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateAsyncScope(factory.Services);
        var db = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Pace.Infrastructure.Persistence.PaceDbContext>(scope.ServiceProvider);
        Assert.False(await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(db.TrackUploads.Where(x => x.ActivityId == data.Activity.Start.ActivityId), ct));
    }

}
