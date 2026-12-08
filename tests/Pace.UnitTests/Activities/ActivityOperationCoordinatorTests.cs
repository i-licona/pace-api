using Pace.Application.Activities;
using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.UnitTests.Activities;

public sealed class ActivityOperationCoordinatorTests
{
    private sealed class Clock:TimeProvider
    {public DateTimeOffset Instant{get;set;}=ActivityStartTests.Time(60);public override DateTimeOffset GetUtcNow()=>Instant;}
    private sealed class Owner:ICurrentAthleteResolver
    {
        public CurrentAthleteIdentity Value{get;}=new(Guid.NewGuid(),Guid.NewGuid());
        public ApplicationError? Error{get;set;}
        public Task<Result<CurrentAthleteIdentity>> ResolveAsync(CancellationToken ct){ct.ThrowIfCancellationRequested();return Task.FromResult(Error is null?Result<CurrentAthleteIdentity>.Success(Value):Result<CurrentAthleteIdentity>.Failure(Error));}
    }
    private sealed class Store:IActivityRepository
    {
        public RunningActivity? Root{get;set;}
        private readonly Dictionary<Guid,RunningActivity> roots=[];
        public Dictionary<Guid,AcceptedActivityOperation> Operations{get;}=[];
        public int Reads{get;private set;}
        public int Saves{get;private set;}
        public Task<Result<RunningActivity?>> FindByOwnerAsync(Guid id,Guid athlete,CancellationToken ct)=>Task.FromResult(Result<RunningActivity?>.Success((Root?.Id==id?Root:roots.GetValueOrDefault(id)) is {} a&&a.AthleteId==athlete?a:null));
        public Task<Result<AcceptedActivityOperation?>> FindAcceptedAsync(Guid identity,Guid operation,CancellationToken ct)
        {Reads++;return Task.FromResult(Result<AcceptedActivityOperation?>.Success(Operations.TryGetValue(operation,out var a)&&a.IdentityId==identity?a:null));}
        public Task<Result<bool>> ActivityIdExistsAsync(Guid id,CancellationToken ct)=>Task.FromResult(Result<bool>.Success(Root?.Id==id||roots.ContainsKey(id)));
        public Task<Result<bool>> HasActiveAsync(Guid athlete,CancellationToken ct)=>Task.FromResult(Result<bool>.Success(Root is {} a&&a.AthleteId==athlete&&a.Status is ActivityStatus.InProgress or ActivityStatus.Paused));
        public Task<Result<AcceptedActivityOutcome>> SaveNewAsync(RunningActivity activity,AcceptedActivityOperation operation,CancellationToken ct)
        {Saves++;roots[activity.Id]=activity;Root=activity;Operations.Add(operation.OperationId,operation);return Task.FromResult(Result<AcceptedActivityOutcome>.Success(operation.Outcome(false)));}
        public Task<Result<AcceptedActivityOutcome>> SaveMutationAsync(RunningActivity activity,Guid originalVersion,ActivityChangeSet changes,AcceptedActivityOperation operation,CancellationToken ct)=>SaveNewAsync(activity,operation,ct);
    }
    [Fact]
    public async Task Existing_key_conflict_precedes_initial_sequence_and_exact_replay_precedes_clock_state_and_slot()
    {
        var ct=TestContext.Current.CancellationToken;var owner=new Owner();var store=new Store();var clock=new Clock();
        var handler=new ActivityOperationCoordinator(owner,store,new ActivityOperationValidator(),clock);
        var input=new ActivityOperationInput(ActivityOperationType.Start,Guid.NewGuid(),Guid.NewGuid(),1,ActivityStartTests.Time());
        var first=await handler.ExecuteAsync(input,ct);Assert.True(first.IsSuccess);Assert.False(first.Value.IsReplay);
        Assert.Equal("idempotency_conflict",(await handler.ExecuteAsync(input with{SequenceNumber=2},ct)).Error?.Code);
        Assert.Equal("validation_error",(await handler.ExecuteAsync(input with{SequenceNumber=2,OperationId=Guid.NewGuid()},ct)).Error?.Code);
        clock.Instant=ActivityStartTests.Time(-1000);var replay=await handler.ExecuteAsync(input,ct);
        Assert.True(replay.IsSuccess);Assert.True(replay.Value.IsReplay);Assert.Equal(first.Value.Snapshot,replay.Value.Snapshot);Assert.Equal(1,store.Saves);
        owner.Error=new(ErrorKind.Forbidden,"identity_disabled");var reads=store.Reads;
        Assert.Same(owner.Error,(await handler.ExecuteAsync(input,ct)).Error);Assert.Equal(reads,store.Reads);
    }
    [Fact]
    public async Task Ownership_validation_sequence_and_cancellation_have_no_save_effect()
    {
        var ct=TestContext.Current.CancellationToken;var owner=new Owner();var store=new Store();var clock=new Clock();
        var handler=new ActivityOperationCoordinator(owner,store,new ActivityOperationValidator(),clock);
        var id=Guid.NewGuid();store.Root=RunningActivity.Start(id,owner.Value.AthleteId,ActivityStartTests.Time(),ActivityStartTests.Time());
        var input=new ActivityOperationInput(ActivityOperationType.Pause,id,Guid.NewGuid(),2,ActivityStartTests.Time(1));
        Assert.Equal("activity_not_found",(await handler.ExecuteAsync(input with{ActivityId=Guid.NewGuid()},ct)).Error?.Code);Assert.Equal(0,store.Reads);
        Assert.Equal("activity_sequence_gap",(await handler.ExecuteAsync(input with{SequenceNumber=3},ct)).Error?.Code);
        Assert.Equal("activity_sequence_conflict",(await handler.ExecuteAsync(input with{SequenceNumber=1},ct)).Error?.Code);
        Assert.Equal("validation_error",(await handler.ExecuteAsync(input with{OccurredAtUtc=ActivityStartTests.Time(-1)},ct)).Error?.Code);
        Assert.Equal(0,store.Saves);Assert.Equal(1,store.Root.LastSequenceNumber);
        Assert.True((await handler.ExecuteAsync(input,ct)).IsSuccess);Assert.Equal(1,store.Saves);
        Assert.Equal("invalid_activity_state",(await handler.ExecuteAsync(input with{SequenceNumber=3,OperationId=Guid.NewGuid()},ct)).Error?.Code);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>handler.ExecuteAsync(input,new CancellationToken(true)));
    }
    [Fact]
    public async Task Processing_releases_the_slot_and_old_start_replay_cannot_replace_the_new_active_root()
    {
        var ct=TestContext.Current.CancellationToken;var owner=new Owner();var store=new Store();var clock=new Clock();
        var handler=new ActivityOperationCoordinator(owner,store,new ActivityOperationValidator(),clock);
        var oldInput=new ActivityOperationInput(ActivityOperationType.Start,Guid.NewGuid(),Guid.NewGuid(),1,ActivityStartTests.Time());
        var accepted=await handler.ExecuteAsync(oldInput,ct);Assert.True(accepted.IsSuccess);
        var finish=oldInput with{Action=ActivityOperationType.Finish,OperationId=Guid.NewGuid(),SequenceNumber=2,OccurredAtUtc=ActivityStartTests.Time(10)};
        var finished=await handler.ExecuteAsync(finish,ct);Assert.True(finished.IsSuccess);
        var next=oldInput with{ActivityId=Guid.NewGuid(),OperationId=Guid.NewGuid()};
        var started=await handler.ExecuteAsync(next,ct);Assert.True(started.IsSuccess,started.Error?.Code);
        var current=store.Root;var saves=store.Saves;
        var replay=await handler.ExecuteAsync(oldInput,ct);Assert.True(replay.IsSuccess);Assert.True(replay.Value.IsReplay);
        Assert.Equal(accepted.Value.Snapshot,replay.Value.Snapshot);Assert.Same(current,store.Root);Assert.Equal(saves,store.Saves);
        var finishReplay=await handler.ExecuteAsync(finish,ct);Assert.True(finishReplay.IsSuccess);Assert.True(finishReplay.Value.IsReplay);
        Assert.Equal(finished.Value.Snapshot,finishReplay.Value.Snapshot);Assert.Same(current,store.Root);Assert.Equal(saves,store.Saves);
        Assert.Equal("idempotency_conflict",(await handler.ExecuteAsync(finish with{OccurredAtUtc=ActivityStartTests.Time(11)},ct)).Error?.Code);

        var rejected=await handler.ExecuteAsync(next with{ActivityId=Guid.NewGuid(),OperationId=Guid.NewGuid()},ct);
        Assert.Equal("active_activity_exists",rejected.Error?.Code);Assert.Equal(saves,store.Saves);
    }

}
