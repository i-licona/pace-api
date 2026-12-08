using OpenTelemetry;
using System.Net.Http.Json;
using System.Text.Json;
using System.Diagnostics;
using OpenTelemetry.Trace;
using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityPrivacyScopeTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Operation_scope_is_identity_owned_and_changed_key_cannot_target_another_owned_or_foreign_run()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);var first=await ActivityTestData.RegisterAsync(factory,ct);var second=await ActivityTestData.RegisterAsync(factory,ct);
        using var a=first.Client(factory);using var b=second.Client(factory);var id=Guid.NewGuid();var operation=Guid.NewGuid();var at=StartActivityEndpointTests.Now().AddHours(-1);
        using var created=await a.PostAsJsonAsync("/api/v1/activities",new{activityId=id,operationId=operation,sequenceNumber=1,startedAtUtc=at},ct);Assert.Equal(201,(int)created.StatusCode);
        var otherId=Guid.NewGuid();using var independent=await b.PostAsJsonAsync("/api/v1/activities",new{activityId=otherId,operationId=operation,sequenceNumber=1,startedAtUtc=at},ct);Assert.Equal(201,(int)independent.StatusCode);
        using var foreign=await ActivityLifecycleEndpointTests.Change(b,id,"pause",2,at.AddMinutes(1),operation);await ProblemContractAssertions.AssertProblem(foreign,404,"activity_not_found");
        using var idCollision=await b.PostAsJsonAsync("/api/v1/activities",new{activityId=id,operationId=Guid.NewGuid(),sequenceNumber=1,startedAtUtc=at},ct);await ProblemContractAssertions.AssertProblem(idCollision,409,"activity_identifier_conflict");
        using var discard=await ActivityLifecycleEndpointTests.Change(a,id,"discard",2,at.AddMinutes(10));Assert.Equal(200,(int)discard.StatusCode);
        var thirdId=Guid.NewGuid();using var next=await a.PostAsJsonAsync("/api/v1/activities",new{activityId=thirdId,operationId=Guid.NewGuid(),sequenceNumber=1,startedAtUtc=at.AddMinutes(20)},ct);Assert.Equal(201,(int)next.StatusCode);
        using var changed=await ActivityLifecycleEndpointTests.Change(a,thirdId,"pause",2,at.AddMinutes(21),operation);await ProblemContractAssertions.AssertProblem(changed,409,"idempotency_conflict");
        using var replay=await a.PostAsJsonAsync("/api/v1/activities",new{activityId=id,operationId=operation,sequenceNumber=1,startedAtUtc=at},ct);Assert.Equal(200,(int)replay.StatusCode);
        await using var scope=factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PaceDbContext>();Assert.Equal(2,await db.ActivityOperations.CountAsync(x=>x.OperationId==operation,ct));
    }
    [Fact]
    public async Task Private_occurrence_payload_and_token_do_not_appear_in_captured_logs_or_trace_tags()
    {
        var ct=TestContext.Current.CancellationToken;var traces=new ActivityTraceCapture();
        using var factory=new PaceApiFactory(postgres.ConnectionString,environment:"Production",configureServices:s=>s.AddOpenTelemetry().WithTracing(t=>t.AddProcessor(new SimpleActivityExportProcessor(traces))));var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);
        var id=Guid.NewGuid();const string privateTime="2020-02-03T04:05:06.123456Z";
        using var created=await client.PostAsJsonAsync("/api/v1/activities",new{activityId=id,operationId=Guid.NewGuid(),sequenceNumber=1,startedAtUtc=privateTime},ct);Assert.Equal(201,(int)created.StatusCode);
        using var invalid=await ActivityLifecycleEndpointTests.Change(client,id,"pause",2,new DateTimeOffset(2019,2,3,4,5,6,TimeSpan.Zero));var error=await ProblemContractAssertions.AssertProblem(invalid,422,"validation_error");
        using var unexpected=await client.GetAsync("/__test/throw",ct);await ProblemContractAssertions.AssertProblem(unexpected,500,"internal_error");
        Assert.NotEmpty(traces.Exported);
        var diagnostics=string.Join("\n",factory.Logs.Messages)+string.Join("\n",traces.Exported);
        foreach(var sentinel in new[]{privateTime,client.DefaultRequestHeaders.Authorization!.Parameter!,"SELECT ","Password=","SECRET-sentinel"}){Assert.DoesNotContain(sentinel,diagnostics);Assert.DoesNotContain(sentinel,error.GetRawText());}
        using var read=await client.GetAsync($"/api/v1/activities/{id}",ct);Assert.Equal(200,(int)read.StatusCode);
    }
}
