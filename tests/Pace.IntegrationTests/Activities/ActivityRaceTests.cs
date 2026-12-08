using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pace.Application.Activities;
using Pace.Application.Common;
using Pace.Domain.Activities;
using Pace.Infrastructure.Activities;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityRaceTests(PostgresFixture postgres)
{
    private sealed class HeldAvailability(EfActivityRepository inner, bool observeBefore,
        TaskCompletionSource ready, Task released) : IActivityRepository
    {
        public Task<Result<RunningActivity?>> FindByOwnerAsync(Guid id, Guid athlete, CancellationToken ct) => inner.FindByOwnerAsync(id, athlete, ct);
        public Task<Result<AcceptedActivityOperation?>> FindAcceptedAsync(Guid identity, Guid operation, CancellationToken ct) => inner.FindAcceptedAsync(identity, operation, ct);
        public Task<Result<bool>> ActivityIdExistsAsync(Guid id, CancellationToken ct) => inner.ActivityIdExistsAsync(id, ct);
        public async Task<Result<bool>> HasActiveAsync(Guid athlete, CancellationToken ct)
        {
            var original = observeBefore ? await inner.HasActiveAsync(athlete, ct) : null;
            ready.TrySetResult();
            await released.WaitAsync(ct);
            return original ?? await inner.HasActiveAsync(athlete, ct);
        }
        public Task<Result<AcceptedActivityOutcome>> SaveNewAsync(RunningActivity root, AcceptedActivityOperation op, CancellationToken ct) => inner.SaveNewAsync(root, op, ct);
        public Task<Result<AcceptedActivityOutcome>> SaveMutationAsync(RunningActivity root, Guid version, ActivityChangeSet changes, AcceptedActivityOperation op, CancellationToken ct) => inner.SaveMutationAsync(root, version, changes, op, ct);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Finish_start_observation_order_allows_explicit_retry_without_two_active_runs(bool observeBefore)
    {
        var ct = TestContext.Current.CancellationToken;
        using var first = new PaceApiFactory(postgres.ConnectionString);
        var owner = await ActivityTestData.RegisterAsync(first, ct);
        using var finisher = owner.Client(first);
        var pending = await ActivityProcessingTestData.CreateAsync(first, finisher);
        var old = await ActivityLifecycleEndpointTests.Start(first, finisher, owner);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var second = new PaceApiFactory(postgres.ConnectionString, configureServices: services =>
        {
            services.AddScoped<EfActivityRepository>();
            services.Replace(ServiceDescriptor.Scoped<IActivityRepository>(sp =>
                new HeldAvailability(sp.GetRequiredService<EfActivityRepository>(), observeBefore, ready, released.Task)));
        });
        using var starter = owner.Client(second);
        var input = new ActivityStartInput(Guid.NewGuid(), Guid.NewGuid(), 1, old.Start);
        var starting = starter.PostAsJsonAsync("/api/v1/activities", input, ct);
        try
        {
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(20), ct);
            using var finish = await ActivityLifecycleEndpointTests.Change(finisher, old.Id, "finish", 2, old.Start.AddMinutes(10));
            Assert.Equal(202, (int)finish.StatusCode);
        }
        finally { released.TrySetResult(); }
        using var initial = await starting;
        if (observeBefore)
        {
            await ProblemContractAssertions.AssertProblem(initial, 409, "active_activity_exists");
            await using (var scope = first.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
                Assert.False(await db.ActivityOperations.AnyAsync(x => x.OperationId == input.OperationId, ct));
                Assert.False(await db.RunningActivities.AnyAsync(x => x.Id == input.ActivityId, ct));
            }
            using var retry = await starter.PostAsJsonAsync("/api/v1/activities", input, ct);
            Assert.Equal(201, (int)retry.StatusCode);
        }
        else Assert.Equal(201, (int)initial.StatusCode);

        await using var check = first.Services.CreateAsyncScope();
        var context = check.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.Equal(1, await context.RunningActivities.CountAsync(x => x.AthleteId == owner.AthleteId &&
            (x.Status == ActivityStatus.InProgress || x.Status == ActivityStatus.Paused), ct));
        Assert.Equal(1, await context.ActivityOperations.CountAsync(x => x.OperationId == input.OperationId, ct));
        Assert.Equal(pending.Persisted, await ActivityProcessingTestData.CaptureAsync(first, pending.Start.ActivityId));
    }
    private sealed class HeldSnapshot(EfActivityRepository inner,TaskCompletionSource loaded,Task release):IActivityRepository
    {
        public async Task<Result<RunningActivity?>> FindByOwnerAsync(Guid id,Guid athlete,CancellationToken ct)
        {var snapshot=await inner.FindByOwnerAsync(id,athlete,ct);loaded.TrySetResult();await release.WaitAsync(ct);return snapshot;}
        public Task<Result<AcceptedActivityOperation?>> FindAcceptedAsync(Guid id,Guid operation,CancellationToken ct)=>inner.FindAcceptedAsync(id,operation,ct);
        public Task<Result<bool>> ActivityIdExistsAsync(Guid id,CancellationToken ct)=>inner.ActivityIdExistsAsync(id,ct);
        public Task<Result<bool>> HasActiveAsync(Guid athlete,CancellationToken ct)=>inner.HasActiveAsync(athlete,ct);
        public Task<Result<AcceptedActivityOutcome>> SaveNewAsync(RunningActivity activity,AcceptedActivityOperation operation,CancellationToken ct)=>inner.SaveNewAsync(activity,operation,ct);
        public Task<Result<AcceptedActivityOutcome>> SaveMutationAsync(RunningActivity activity,Guid version,ActivityChangeSet changes,AcceptedActivityOperation operation,CancellationToken ct)=>inner.SaveMutationAsync(activity,version,changes,operation,ct);
    }

    [Fact]
    public async Task Interleaved_resume_cannot_mix_new_interval_state_with_an_old_paused_root_snapshot()
    {
        var ct=TestContext.Current.CancellationToken;
        using var seed=new PaceApiFactory(postgres.ConnectionString);
        var owner=await ActivityTestData.RegisterAsync(seed,ct);using var client=owner.Client(seed);
        var run=await ActivityLifecycleEndpointTests.Start(seed,client,owner);
        using var paused=await ActivityLifecycleEndpointTests.Change(client,run.Id,"pause",2,run.Start.AddMinutes(5));Assert.Equal(200,(int)paused.StatusCode);
        var loaded=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var other=new PaceApiFactory(postgres.ConnectionString,configureServices:s=>
        {
            s.AddScoped<EfActivityRepository>();
            s.Replace(ServiceDescriptor.Scoped<IActivityRepository>(sp=>new HeldSnapshot(sp.GetRequiredService<EfActivityRepository>(),loaded,release.Task)));
        });
        using var competing=owner.Client(other);
        var finishing=ActivityLifecycleEndpointTests.Change(competing,run.Id,"finish",3,run.Start.AddMinutes(15));
        await loaded.Task.WaitAsync(ct);
        try
        {
            using var resumed=await ActivityLifecycleEndpointTests.Change(client,run.Id,"resume",3,run.Start.AddMinutes(10));Assert.Equal(200,(int)resumed.StatusCode);
        }
        finally{release.TrySetResult();}
        using var rejected=await finishing;await ProblemContractAssertions.AssertProblem(rejected,409,"activity_concurrency_conflict");
        await using var scope=seed.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        var root=await db.RunningActivities.AsNoTracking().SingleAsync(x=>x.Id==run.Id,ct);
        Assert.Equal(ActivityStatus.InProgress,root.Status);Assert.Equal(3,root.LastSequenceNumber);Assert.Null(root.OpenPauseId);
        Assert.Equal(300,root.TotalPausedSeconds);Assert.Equal(3,await db.ActivityOperations.CountAsync(x=>x.ActivityId==run.Id,ct));
        var interval=await db.ActivityPauses.SingleAsync(x=>x.ActivityId==run.Id,ct);Assert.Equal("Resume",interval.ClosedBy);Assert.Equal(run.Start.AddMinutes(10),interval.EndedAtUtc);
        var version=root.Version;var updated=root.UpdatedAtUtc;
        using var read=await client.GetAsync($"/api/v1/activities/{run.Id}",ct);Assert.Equal(200,(int)read.StatusCode);
        var after=await db.RunningActivities.AsNoTracking().SingleAsync(x=>x.Id==run.Id,ct);Assert.Equal(version,after.Version);Assert.Equal(updated,after.UpdatedAtUtc);
        Assert.Equal(3,await db.ActivityOperations.CountAsync(x=>x.ActivityId==run.Id,ct));
    }
    private sealed class Gated(EfActivityRepository inner,ActivityRaceGate gate,bool creates):IActivityRepository
    {
        public Task<Result<RunningActivity?>> FindByOwnerAsync(Guid id,Guid athlete,CancellationToken ct)=>inner.FindByOwnerAsync(id,athlete,ct);
        public Task<Result<AcceptedActivityOperation?>> FindAcceptedAsync(Guid id,Guid operation,CancellationToken ct)=>inner.FindAcceptedAsync(id,operation,ct);
        public Task<Result<bool>> ActivityIdExistsAsync(Guid id,CancellationToken ct)=>inner.ActivityIdExistsAsync(id,ct);
        public Task<Result<bool>> HasActiveAsync(Guid athlete,CancellationToken ct)=>inner.HasActiveAsync(athlete,ct);
        public async Task<Result<AcceptedActivityOutcome>> SaveNewAsync(RunningActivity activity,AcceptedActivityOperation operation,CancellationToken ct)
        {if(creates)await gate.ArriveAsync(ct);return await inner.SaveNewAsync(activity,operation,ct);}
        public async Task<Result<AcceptedActivityOutcome>> SaveMutationAsync(RunningActivity activity,Guid version,ActivityChangeSet changes,AcceptedActivityOperation operation,CancellationToken ct)
        {if(!creates)await gate.ArriveAsync(ct);return await inner.SaveMutationAsync(activity,version,changes,operation,ct);}
    }
    [Theory][InlineData(true,false,20,false)][InlineData(true,true,20,false)][InlineData(false,true,20,false)][InlineData(false,false,2,false)]
    [InlineData(true,false,20,true)][InlineData(true,true,20,true)]
    public async Task Two_hosts_preserve_one_winner_and_recover_identical_receipts(bool start,bool identical,int count,bool processingHistory)
    {
        var ct=TestContext.Current.CancellationToken;using var seed=new PaceApiFactory(postgres.ConnectionString);var owner=await ActivityTestData.RegisterAsync(seed,ct);
        var pending=new List<ActivityProcessingTestData>();
        if(processingHistory)
        {
            using var seedClient=owner.Client(seed);
            for(var i=0;i<3;i++)pending.Add(await ActivityProcessingTestData.CreateAsync(seed,seedClient));
        }
        var gate=new ActivityRaceGate(count);
        void Configure(IServiceCollection services){services.AddScoped<EfActivityRepository>();services.Replace(ServiceDescriptor.Scoped<IActivityRepository>(sp=>new Gated(sp.GetRequiredService<EfActivityRepository>(),gate,start)));}
        using var first=new PaceApiFactory(postgres.ConnectionString,configureServices:Configure);using var second=new PaceApiFactory(postgres.ConnectionString,configureServices:Configure);
        using var a=owner.Client(first);using var b=owner.Client(second);var id=Guid.NewGuid();var operation=Guid.NewGuid();var at=StartActivityEndpointTests.Now().AddHours(-2);
        if(!start)
        {
            using var initial=await a.PostAsJsonAsync("/api/v1/activities",new{activityId=id,operationId=Guid.NewGuid(),sequenceNumber=1,startedAtUtc=at},ct);Assert.Equal(201,(int)initial.StatusCode);
        }
        var requests=Enumerable.Range(0,count).Select(i=>start?(i%2==0?a:b).PostAsJsonAsync("/api/v1/activities",new{activityId=identical?id:Guid.NewGuid(),operationId=identical?operation:Guid.NewGuid(),sequenceNumber=1,startedAtUtc=at},ct)
            :ActivityLifecycleEndpointTests.Change(i%2==0?a:b,id,"pause",2,at.AddMinutes(5),identical?operation:Guid.NewGuid()));
        var responses=await Task.WhenAll(requests);
        try
        {
            Assert.Single(responses,r=>r.IsSuccessStatusCode&&r.Headers.GetValues("Idempotency-Replayed").Single()=="false");
            if(identical)Assert.All(responses,r=>Assert.True(r.IsSuccessStatusCode));
            else foreach(var loser in responses.Where(r=>!r.IsSuccessStatusCode))await ProblemContractAssertions.AssertProblem(loser,409,start?"active_activity_exists":"activity_concurrency_conflict");
            await using var scope=seed.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PaceDbContext>();
            Assert.Equal(1+pending.Count,await db.RunningActivities.CountAsync(x=>x.AthleteId==owner.AthleteId,ct));
            foreach(var old in pending)Assert.Equal(old.Persisted,await ActivityProcessingTestData.CaptureAsync(seed,old.Start.ActivityId));
            var stored=await db.RunningActivities.AsNoTracking().SingleAsync(x=>x.AthleteId==owner.AthleteId&&(x.Status==ActivityStatus.InProgress||x.Status==ActivityStatus.Paused),ct);
            Assert.Equal(start?1:2,stored.LastSequenceNumber);Assert.Equal(start?1:2,await db.ActivityOperations.CountAsync(x=>x.ActivityId==stored.Id,ct));
            Assert.Equal(start?0:1,await db.ActivityPauses.CountAsync(x=>x.ActivityId==stored.Id,ct));
        }
        finally{foreach(var response in responses)response.Dispose();}
    }
}
