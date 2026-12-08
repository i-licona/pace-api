using System.Net.Http.Json;
using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityReadTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Pending_details_and_status_filters_remain_frozen_and_reads_do_not_rewrite_the_active_run()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        var pending = new List<ActivityProcessingTestData>();
        for (var i = 0; i < 3; i++) pending.Add(await ActivityProcessingTestData.CreateAsync(factory, client, true));
        var active = await ActivityLifecycleEndpointTests.Start(factory, client, owner);
        var before = await ActivityProcessingTestData.CaptureAsync(factory, active.Id);
        using var fresh = new PaceApiFactory(postgres.ConnectionString);
        using var reader = owner.Client(fresh);
        foreach (var old in pending)
        {
            using var response = await reader.GetAsync($"/api/v1/activities/{old.Start.ActivityId}", ct);
            Assert.Equal(200, (int)response.StatusCode);
            Assert.Equal(old.FinishJson, await response.Content.ReadAsStringAsync(ct));
            Assert.Equal(old.Persisted, await ActivityProcessingTestData.CaptureAsync(fresh, old.Start.ActivityId));
        }
        foreach (var state in new[] { "Processing", "InProgress", "Paused" })
        {
            using var response = await reader.GetAsync("/api/v1/activities?status=" + state, ct);
            Assert.Equal(200, (int)response.StatusCode);
            var page = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            var items = page.GetProperty("items").EnumerateArray().ToArray();
            Assert.Equal(state == "Processing" ? 3 : state == "InProgress" ? 1 : 0, items.Length);
            Assert.All(items, x => Assert.Equal(state, x.GetProperty("status").GetString()));
        }
        var bound = Uri.EscapeDataString(active.Start.ToString("O"));
        using var from = await reader.GetAsync("/api/v1/activities?startedFrom=" + bound, ct);
        Assert.Single((await from.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("items").EnumerateArray());
        using var to = await reader.GetAsync("/api/v1/activities?startedTo=" + bound, ct);
        Assert.Equal(3, (await to.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("items").GetArrayLength());
        Assert.Equal(before, await ActivityProcessingTestData.CaptureAsync(fresh, active.Id));
    }
    [Fact]
    public async Task Point_read_is_private_write_free_and_history_is_bounded_and_filterable()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);var run=await ActivityLifecycleEndpointTests.Start(factory,client,owner);
        using var read=await client.GetAsync($"/api/v1/activities/{run.Id}",ct);Assert.Equal(200,(int)read.StatusCode);Assert.Null(read.Headers.ETag);Assert.True(read.Headers.CacheControl?.NoStore);
        var snapshot=await read.Content.ReadFromJsonAsync<JsonElement>(ct);Assert.Equal(1,snapshot.GetProperty("lastSequenceNumber").GetInt64());Assert.True(snapshot.GetProperty("elapsedTimeSeconds").GetInt64()>=7200);
        using var history=await client.GetAsync("/api/v1/activities?limit=1&status=InProgress",ct);Assert.Equal(200,(int)history.StatusCode);
        var page=await history.Content.ReadFromJsonAsync<JsonElement>(ct);Assert.Single(page.GetProperty("items").EnumerateArray());Assert.False(page.GetProperty("hasMore").GetBoolean());Assert.Equal(JsonValueKind.Null,page.GetProperty("nextCursor").ValueKind);
        var other=await ActivityTestData.RegisterAsync(factory,ct);using var foreign=other.Client(factory);
        using var hidden=await foreign.GetAsync($"/api/v1/activities/{run.Id}",ct);await ProblemContractAssertions.AssertProblem(hidden,404,"activity_not_found");
        using var empty=await foreign.GetAsync("/api/v1/activities",ct);Assert.Empty((await empty.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("items").EnumerateArray());
    }
    [Theory][InlineData("limit=0",422)][InlineData("limit=101",422)][InlineData("limit=x",422)][InlineData("status=other",422)]
    [InlineData("startedFrom=invalid",422)][InlineData("cursor=garbage",422)][InlineData("cursor=",422)][InlineData("limit=1&limit=2",400)][InlineData("owner=forged",400)]
    public async Task Invalid_history_query_is_normalized(string query,int status)
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);
        using var response=await client.GetAsync("/api/v1/activities?"+query,ct);await ProblemContractAssertions.AssertProblem(response,status,status==422?"validation_error":"invalid_request");
    }
}
