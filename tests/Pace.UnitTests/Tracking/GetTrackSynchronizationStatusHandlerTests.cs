using Pace.Application.Activities;
using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Application.Tracking;
using Pace.Application.Tracking.GetTrackSynchronizationStatus;

namespace Pace.UnitTests.Tracking;

public sealed class GetTrackSynchronizationStatusHandlerTests
{
    private static readonly Guid Activity = Guid.NewGuid();
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-12-01T12:00:00Z");

    [Fact]
    public async Task Empty_upload_is_logical_receiving_without_even_loading_gaps()
    {
        var store = new Store();
        var handler = new GetTrackSynchronizationStatusHandler(new Actor(), new Reader(store), new());
        var result = await handler.HandleAsync(new(Activity), TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess);
        Assert.Equal("Receiving", result.Value.UploadStatus);
        Assert.Equal(0, result.Value.ReceivedPointCount);
        Assert.Empty(result.Value.MissingSequenceRanges);
        Assert.Null(result.Value.LastReceivedAtUtc);
        Assert.False(result.Value.ClassificationReference.IsFinal);
        Assert.Equal(0, store.GapTake);
    }

    [Fact]
    public async Task Gap_feedback_uses_configured_cap_plus_one_and_keeps_exact_progress()
    {
        var store = new Store { Upload = new(Activity, "Receiving", 4, 7, At, At, Guid.NewGuid()) };
        var handler = new GetTrackSynchronizationStatusHandler(new Actor(), new Reader(store), new(MaxMissingRanges: 2));
        var result = await handler.HandleAsync(new(Activity), TestContext.Current.CancellationToken);
        Assert.Equal(3, store.GapTake);
        Assert.Equal(2, result.Value.MissingSequenceRanges.Count);
        Assert.True(result.Value.MissingRangesTruncated);
        Assert.Equal(4, result.Value.ReceivedPointCount);
        Assert.Equal(7, result.Value.HighestReceivedSequence);
    }

    private sealed class Actor : ICurrentAthleteResolver
    {
        public Task<Result<CurrentAthleteIdentity>> ResolveAsync(CancellationToken ct)
        { ct.ThrowIfCancellationRequested(); return Task.FromResult(Result<CurrentAthleteIdentity>.Success(new(Guid.NewGuid(), Guid.NewGuid()))); }
    }
    private sealed class Reader(Store store) : ITrackReadExecutor
    {
        public Task<Result<T>> ExecuteAsync<T>(Guid athleteId, Guid activityId,
            Func<ActivityTrackingSnapshot, ITrackReadRepository, CancellationToken, Task<Result<T>>> action, CancellationToken ct) =>
            action(new(activityId, athleteId, true, false, At, null, Guid.NewGuid()), store, ct);
    }
    private sealed class Store : ITrackReadRepository
    {
        public TrackUploadSnapshot? Upload { get; init; }
        public int GapTake { get; private set; }
        public Task<TrackUploadSnapshot?> ReadUploadAsync(CancellationToken ct) => Task.FromResult(Upload);
        public Task<IReadOnlyList<TrackSequenceRange>> ReadMissingRangesAsync(int take, CancellationToken ct)
        { GapTake = take; return Task.FromResult<IReadOnlyList<TrackSequenceRange>>(new TrackSequenceRange[] { new(2, 2), new(4, 4), new(6, 6) }.Take(take).ToArray()); }
        public Task<IReadOnlyList<TrackPointSnapshot>> ReadPointsAsync(long afterSequence, int take, CancellationToken ct) => throw new NotSupportedException();
    }
}
