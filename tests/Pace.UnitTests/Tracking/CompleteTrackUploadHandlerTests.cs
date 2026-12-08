using Pace.Application.Activities;
using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Application.Tracking;
using Pace.Application.Tracking.CompleteTrackUpload;
namespace Pace.UnitTests.Tracking;

public sealed class CompleteTrackUploadHandlerTests
{
    private static readonly Guid Activity = Guid.NewGuid();
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-12-01T12:00:00Z");
    [Fact]
    public async Task Invalid_manifest_never_registers_or_stages_an_operation()
    {
        var store = new Store(); var handler = Handler(store);
        var result = await handler.HandleAsync(new(Activity, Guid.NewGuid(), 1, 2), TestContext.Current.CancellationToken);
        Assert.Equal("validation_error", result.Error?.Code); Assert.Equal(0, store.Locks); Assert.Equal(0, store.Stages);
    }
    [Fact]
    public async Task Incomplete_manifest_produces_bounded_safe_details_without_staging()
    {
        var store = new Store { Root = new(Activity, "Receiving", 1, 2, At, At, Guid.NewGuid()), Gaps = [new(1, 1)] };
        var result = await Handler(store).HandleAsync(new(Activity, Guid.NewGuid(), 3, 3), TestContext.Current.CancellationToken);
        Assert.Equal("track_incomplete", result.Error?.Code);
        var details = Assert.IsType<TrackIncompleteDetails>(result.Error!.Details);
        Assert.Equal(new[] { new TrackSequenceRange(1, 1), new TrackSequenceRange(3, 3) }, details.MissingSequenceRanges);
        Assert.Equal(0, store.Stages);
    }
    [Fact]
    public async Task Accepted_replay_precedes_new_activity_eligibility_and_keeps_original_completion_time()
    {
        var operation = Guid.NewGuid();
        var store = new Store { Root = new(Activity, "Completed", 0, 0, null, At, Guid.NewGuid(), At,
            operation, 0, 0, 1, 1, At, At.AddMinutes(1), 5) };
        var result = await Handler(store, false).HandleAsync(new(Activity, operation, 0, 0), TestContext.Current.CancellationToken);
        var accepted = Assert.IsType<TrackCompletionOutcome>(result.Value);
        Assert.True(accepted.AlreadyProcessed); Assert.Equal(At, accepted.CompletedAtUtc); Assert.Equal(0, store.Stages);
    }
    private static CompleteTrackUploadHandler Handler(Store store, bool eligible = true) => new(new Actor(), new Executor(store, eligible), new(), new(), new Clock());
    private sealed class Actor : ICurrentAthleteResolver
    {
        public Task<Result<CurrentAthleteIdentity>> ResolveAsync(CancellationToken ct) => Task.FromResult(Result<CurrentAthleteIdentity>.Success(new(Guid.NewGuid(), Guid.NewGuid())));
    }
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => At.AddMinutes(2); }
    private sealed class Executor(Store store, bool eligible) : ITrackWriteExecutor
    {
        public Task<Result<TrackWriteOutcome>> ExecuteAsync(Guid athlete, Guid activity, TrackOperationIdentity identity,
            Func<ActivityTrackingSnapshot, ITrackWriteRepository, CancellationToken, Task<Result<TrackWriteOutcome>>> action, CancellationToken ct) =>
            action(new(activity, athlete, true, eligible, At, At.AddMinutes(1), Guid.NewGuid()), store, ct);
    }
    private sealed class Store : ITrackWriteRepository
    {
        public TrackUploadSnapshot Root { get; init; } = new(Activity, "Receiving", 0, 0, null, At, Guid.NewGuid());
        public IReadOnlyList<TrackSequenceRange> Gaps { get; init; } = [];
        public int Locks { get; private set; } public int Stages { get; private set; }
        public Task<TrackUploadSnapshot> LockOrCreateAsync(CanonicalTrackRequest request, DateTimeOffset at, CancellationToken ct) { Locks++; return Task.FromResult(Root); }
        public Task<IReadOnlyList<TrackSequenceRange>> ReadMissingRangesAsync(int take, CancellationToken ct) => Task.FromResult<IReadOnlyList<TrackSequenceRange>>(Gaps.Take(take).ToArray());
        public Task StageCompletionAsync(TrackUploadSnapshot value, CancellationToken ct) { Stages++; return Task.CompletedTask; }
        public Task<AcceptedTrackBatch?> FindAcceptedBatchAsync(Guid batch, CancellationToken ct) => throw new NotSupportedException();
        public Task<TrackBatchContext> LoadBatchContextAsync(IReadOnlyList<long> positions, CancellationToken ct) => throw new NotSupportedException();
        public Task StageBatchAsync(TrackBatchPersistence changes, CancellationToken ct) => throw new NotSupportedException();
    }
}
