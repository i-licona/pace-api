using Pace.Application.Activities;
using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Application.Tracking;
using Pace.Application.Tracking.UploadTrackBatch;

namespace Pace.UnitTests.Tracking;

public sealed class UploadTrackBatchHandlerTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-12-01T12:00:00Z");
    private static readonly Guid Activity = Guid.NewGuid();
    private static readonly Guid Athlete = Guid.NewGuid();

    [Fact]
    public async Task Admission_failure_prevents_owned_access_and_any_repository_work()
    {
        var executor = new Executor(new Repository());
        var handler = Handler(executor, admission: new(ErrorKind.Forbidden, "identity_disabled"));
        var result = await handler.HandleAsync(new(Activity, Guid.NewGuid(), [Input(1)]), TestContext.Current.CancellationToken);
        Assert.Equal("identity_disabled", result.Error?.Code);
        Assert.Equal(0, executor.Calls);
        Assert.Equal(0, executor.Store.LockCalls);
    }

    [Fact]
    public async Task Owner_guard_precedes_semantic_validation_and_invalid_input_never_registers_a_key()
    {
        var executor = new Executor(new Repository()) { GuardError = new(ErrorKind.NotFound, "activity_not_found") };
        var handler = Handler(executor);
        var command = new UploadTrackBatchCommand(Activity, Guid.Empty, [Input(0) with { Latitude = 999, RecordedAtUtc = null }]);
        var hidden = await handler.HandleAsync(command, TestContext.Current.CancellationToken);
        Assert.Equal("activity_not_found", hidden.Error?.Code);
        executor.GuardError = null;
        var invalid = await handler.HandleAsync(command, TestContext.Current.CancellationToken);
        Assert.Equal("invalid_gps_coordinates", invalid.Error?.Code);
        Assert.DoesNotContain(invalid.Error!.Failures!, f => f.Message.Contains("999", StringComparison.Ordinal));
        Assert.Equal(0, executor.Store.LockCalls);
        Assert.Equal(0, executor.Store.StageCalls);
    }

    [Fact]
    public async Task Exact_receipt_replays_before_terminal_state_and_new_soft_limit_without_staging()
    {
        var batch = Guid.NewGuid();
        var store = new Repository { Receipt = new(batch, [Snapshot(1), Snapshot(2)], 2) };
        var executor = new Executor(store) { CanReceive = false };
        var handler = Handler(executor, maximum: 1);
        var result = await handler.HandleAsync(new(Activity, batch, [Input(2), Input(1)]), TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess);
        var outcome = Assert.IsType<TrackBatchOutcome>(result.Value);
        Assert.True(outcome.AlreadyProcessed);
        Assert.Equal(2, outcome.AcceptedPointCount);
        Assert.Equal(0, store.LoadCalls);
        Assert.Equal(0, store.StageCalls);
    }

    [Fact]
    public async Task New_batch_stages_one_complete_candidate_and_cancellation_is_propagated()
    {
        var store = new Repository();
        var handler = Handler(new(store));
        var command = new UploadTrackBatchCommand(Activity, Guid.NewGuid(), [Input(1)]);
        var accepted = await handler.HandleAsync(command, TestContext.Current.CancellationToken);
        Assert.True(accepted.IsSuccess);
        Assert.Equal(1, store.StageCalls);
        Assert.Equal(1, store.Changes!.Upload.ReceivedPointCount);
        Assert.Single(store.Changes.NewPoints);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.HandleAsync(command, cancelled.Token));
        Assert.Equal(1, store.StageCalls);
    }

    private static TrackPointInput Input(long sequence) => new(sequence, 19.4326077, -99.133208, At);
    private static TrackPointSnapshot Snapshot(long sequence) => new(sequence, 19.4326077, -99.133208, At);
    private static UploadTrackBatchHandler Handler(Executor executor, int maximum = 100, ApplicationError? admission = null) =>
        new(new Resolver(admission), executor, new(), new(maximum), new Clock());
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => At.AddMinutes(2); }
    private sealed class Resolver(ApplicationError? error) : ICurrentAthleteResolver
    {
        public Task<Result<CurrentAthleteIdentity>> ResolveAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(error is null ? Result<CurrentAthleteIdentity>.Success(new(Guid.NewGuid(), Athlete))
                : Result<CurrentAthleteIdentity>.Failure(error));
        }
    }
    private sealed class Executor(Repository store) : ITrackWriteExecutor
    {
        public Repository Store { get; } = store;
        public int Calls { get; private set; }
        public bool CanReceive { get; init; } = true;
        public ApplicationError? GuardError { get; set; }
        public Task<Result<TrackWriteOutcome>> ExecuteAsync(Guid athleteId, Guid activityId, TrackOperationIdentity identity,
            Func<ActivityTrackingSnapshot, ITrackWriteRepository, CancellationToken, Task<Result<TrackWriteOutcome>>> action, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested(); Calls++;
            return GuardError is { } error ? Task.FromResult(Result<TrackWriteOutcome>.Failure(error))
                : action(new(activityId, athleteId, CanReceive, true, At, At.AddMinutes(1), Guid.NewGuid()), Store, ct);
        }
    }
    private sealed class Repository : ITrackWriteRepository
    {
        public AcceptedTrackBatch? Receipt { get; init; }
        public int LockCalls { get; private set; }
        public int LoadCalls { get; private set; }
        public int StageCalls { get; private set; }
        public TrackBatchPersistence? Changes { get; private set; }
        public Task<TrackUploadSnapshot> LockOrCreateAsync(CanonicalTrackRequest request, DateTimeOffset receivedAtUtc, CancellationToken ct)
        {
            LockCalls++;
            return Task.FromResult(new TrackUploadSnapshot(Activity, "Receiving", 0, 0, null, receivedAtUtc, Guid.NewGuid()));
        }
        public Task<AcceptedTrackBatch?> FindAcceptedBatchAsync(Guid batchId, CancellationToken ct) => Task.FromResult(Receipt);
        public Task<TrackBatchContext> LoadBatchContextAsync(IReadOnlyList<long> sequences, CancellationToken ct)
        { LoadCalls++; return Task.FromResult(new TrackBatchContext([], [], [])); }
        public Task StageBatchAsync(TrackBatchPersistence changes, CancellationToken ct)
        { StageCalls++; Changes = changes; return Task.CompletedTask; }
        public Task<IReadOnlyList<TrackSequenceRange>> ReadMissingRangesAsync(int take, CancellationToken ct) => Task.FromResult<IReadOnlyList<TrackSequenceRange>>([]);
        public Task StageCompletionAsync(TrackUploadSnapshot completed, CancellationToken ct) => throw new NotSupportedException();
    }
}
