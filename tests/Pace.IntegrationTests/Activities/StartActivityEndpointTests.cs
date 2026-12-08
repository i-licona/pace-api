using System.Net.Http.Json;
using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class StartActivityEndpointTests(PostgresFixture postgres)
{
    internal static DateTimeOffset Now()=>new(DateTimeOffset.UtcNow.UtcTicks/10*10,TimeSpan.Zero);
    [Fact]
    public async Task Creates_owned_run_and_replays_original_outcome_before_new_start_rules()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);
        var id=Guid.NewGuid();var operation=Guid.NewGuid();var started=Now().AddHours(-1);
        var body=new{activityId=id,operationId=operation,sequenceNumber=1,startedAtUtc=started};
        using var response=await client.PostAsJsonAsync("/api/v1/activities",body,ct);
        Assert.Equal(201,(int)response.StatusCode);Assert.Equal($"/api/v1/activities/{id}",response.Headers.Location?.ToString());
        Assert.Equal("false",Assert.Single(response.Headers.GetValues("Idempotency-Replayed")));Assert.True(response.Headers.CacheControl?.NoStore);
        var snapshot=await response.Content.ReadFromJsonAsync<JsonElement>(ct);Assert.Equal(12,snapshot.EnumerateObject().Count());Assert.Equal("InProgress",snapshot.GetProperty("status").GetString());Assert.Equal(0,snapshot.GetProperty("elapsedTimeSeconds").GetInt64());
        using var replay=await client.PostAsJsonAsync("/api/v1/activities",body,ct);Assert.Equal(200,(int)replay.StatusCode);Assert.Equal("true",Assert.Single(replay.Headers.GetValues("Idempotency-Replayed")));
        Assert.Equal(snapshot.GetRawText(),(await replay.Content.ReadFromJsonAsync<JsonElement>(ct)).GetRawText());
        using var changed=await client.PostAsJsonAsync("/api/v1/activities",new{activityId=id,operationId=operation,sequenceNumber=2,startedAtUtc=started},ct);
        await ProblemContractAssertions.AssertProblem(changed,409,"idempotency_conflict");
        using var invalid=await client.PostAsJsonAsync("/api/v1/activities",new{activityId=Guid.NewGuid(),operationId=Guid.NewGuid(),sequenceNumber=2,startedAtUtc=started},ct);
        await ProblemContractAssertions.AssertProblem(invalid,422,"validation_error");
        using var competing=await client.PostAsJsonAsync("/api/v1/activities",new{activityId=Guid.NewGuid(),operationId=Guid.NewGuid(),sequenceNumber=1,startedAtUtc=started},ct);
        await ProblemContractAssertions.AssertProblem(competing,409,"active_activity_exists");
    }
}
