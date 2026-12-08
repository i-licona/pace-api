using System.Net.Http.Json;
using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityLifecycleEndpointTests(PostgresFixture postgres)
{
    internal static async Task<(ActivityTestData Owner,Guid Id,DateTimeOffset Start)> Start(PaceApiFactory factory,HttpClient client,ActivityTestData owner)
    {
        var id=Guid.NewGuid();var start=StartActivityEndpointTests.Now().AddHours(-2);
        using var response=await client.PostAsJsonAsync("/api/v1/activities",new{activityId=id,operationId=Guid.NewGuid(),sequenceNumber=1,startedAtUtc=start},TestContext.Current.CancellationToken);
        Assert.Equal(201,(int)response.StatusCode);return(owner,id,start);
    }
    internal static Task<HttpResponseMessage> Change(HttpClient client,Guid id,string action,long sequence,DateTimeOffset at,Guid? operation=null)=>
        client.PostAsJsonAsync($"/api/v1/activities/{id}/{action}",new{operationId=operation??Guid.NewGuid(),sequenceNumber=sequence,occurredAtUtc=at},TestContext.Current.CancellationToken);
    [Fact]
    public async Task Offline_chain_preserves_timing_and_historical_receipts_after_finalization()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);var run=await Start(factory,client,owner);
        using var gap=await Change(client,run.Id,"resume",3,run.Start.AddMinutes(20));await ProblemContractAssertions.AssertProblem(gap,409,"activity_sequence_gap");
        var pauseId=Guid.NewGuid();using var pause=await Change(client,run.Id,"pause",2,run.Start.AddMinutes(15),pauseId);Assert.Equal(200,(int)pause.StatusCode);var old=await pause.Content.ReadFromJsonAsync<JsonElement>(ct);
        using var again=await Change(client,run.Id,"pause",3,run.Start.AddMinutes(16));await ProblemContractAssertions.AssertProblem(again,409,"invalid_activity_state");
        using var earlier=await Change(client,run.Id,"resume",3,run.Start.AddMinutes(14));await ProblemContractAssertions.AssertProblem(earlier,422,"validation_error");
        using var resume=await Change(client,run.Id,"resume",3,run.Start.AddMinutes(20));Assert.Equal(200,(int)resume.StatusCode);
        using var finish=await Change(client,run.Id,"finish",4,run.Start.AddMinutes(45));Assert.Equal(202,(int)finish.StatusCode);var final=await finish.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(2700,final.GetProperty("elapsedTimeSeconds").GetInt64());Assert.Equal(300,final.GetProperty("totalPausedSeconds").GetInt64());Assert.Equal(2400,final.GetProperty("movingTimeSeconds").GetInt64());Assert.True(final.GetProperty("processingPending").GetBoolean());
        using var replay=await Change(client,run.Id,"pause",2,run.Start.AddMinutes(15),pauseId);Assert.Equal(200,(int)replay.StatusCode);Assert.Equal(old.GetRawText(),(await replay.Content.ReadFromJsonAsync<JsonElement>(ct)).GetRawText());
        using var stale=await Change(client,run.Id,"resume",3,run.Start.AddMinutes(20));await ProblemContractAssertions.AssertProblem(stale,409,"activity_sequence_conflict");
        using var terminal=await Change(client,run.Id,"discard",5,run.Start.AddMinutes(46));await ProblemContractAssertions.AssertProblem(terminal,409,"activity_already_finished");
        using var next=await client.PostAsJsonAsync("/api/v1/activities",new{activityId=Guid.NewGuid(),operationId=Guid.NewGuid(),sequenceNumber=1,startedAtUtc=run.Start.AddHours(1)},ct);Assert.Equal(201,(int)next.StatusCode);
        var other=await ActivityTestData.RegisterAsync(factory,ct);using var foreign=other.Client(factory);
        using var inaccessible=await Change(foreign,run.Id,"pause",5,run.Start.AddMinutes(46),pauseId);await ProblemContractAssertions.AssertProblem(inaccessible,404,"activity_not_found");
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task Finish_or_discard_while_paused_closes_interval_and_freezes_totals(bool discard)
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);var run=await Start(factory,client,owner);
        using var pause=await Change(client,run.Id,"pause",2,run.Start.AddMinutes(5));Assert.Equal(200,(int)pause.StatusCode);
        var operation=Guid.NewGuid();using var end=await Change(client,run.Id,discard?"discard":"finish",3,run.Start.AddMinutes(10),operation);Assert.Equal(discard?200:202,(int)end.StatusCode);
        var snapshot=await end.Content.ReadFromJsonAsync<JsonElement>(ct);Assert.Equal(600,snapshot.GetProperty("elapsedTimeSeconds").GetInt64());Assert.Equal(300,snapshot.GetProperty("totalPausedSeconds").GetInt64());
        if(discard)Assert.Equal(JsonValueKind.Null,snapshot.GetProperty("finishedAtUtc").ValueKind);
        using var fresh=new PaceApiFactory(postgres.ConnectionString);using var retryClient=owner.Client(fresh);
        using var replay=await Change(retryClient,run.Id,discard?"discard":"finish",3,run.Start.AddMinutes(10),operation);Assert.Equal(snapshot.GetRawText(),(await replay.Content.ReadFromJsonAsync<JsonElement>(ct)).GetRawText());
        {
            using var next=await retryClient.PostAsJsonAsync("/api/v1/activities",new{activityId=Guid.NewGuid(),operationId=Guid.NewGuid(),sequenceNumber=1,startedAtUtc=run.Start.AddHours(1)},ct);Assert.Equal(201,(int)next.StatusCode);
        }
    }
    [Fact]
    public async Task Pause_resume_of_new_run_preserves_all_older_pending_facts()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);
        var pending=await ActivityProcessingTestData.CreateAsync(factory,client,true);
        var run=await Start(factory,client,owner);
        var pauseOperation=Guid.NewGuid();using var pause=await Change(client,run.Id,"pause",2,run.Start.AddMinutes(5),pauseOperation);Assert.Equal(200,(int)pause.StatusCode);
        using var resume=await Change(client,run.Id,"resume",3,run.Start.AddMinutes(10));Assert.Equal(200,(int)resume.StatusCode);
        using var replay=await Change(client,run.Id,"pause",2,run.Start.AddMinutes(5),pauseOperation);Assert.Equal(200,(int)replay.StatusCode);
        Assert.Equal(await pause.Content.ReadAsStringAsync(ct),await replay.Content.ReadAsStringAsync(ct));
        Assert.Equal(pending.Persisted,await ActivityProcessingTestData.CaptureAsync(factory,pending.Start.ActivityId));
    }

}
