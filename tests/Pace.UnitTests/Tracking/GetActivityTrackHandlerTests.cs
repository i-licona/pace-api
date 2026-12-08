using Pace.Application.Activities;
using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Application.Tracking;
using Pace.Application.Tracking.GetActivityTrack;
namespace Pace.UnitTests.Tracking;

public sealed class GetActivityTrackHandlerTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-12-01T12:00:00Z");
    [Fact]
    public async Task Completed_page_uses_frozen_bounds_and_fetches_only_limit_plus_one()
    {
        var store = new Store(); var handler = new GetActivityTrackHandler(new Actor(), new Reader(store), new Codec(), new());
        var page = await handler.HandleAsync(new(store.Id, 1), TestContext.Current.CancellationToken);
        Assert.True(page.IsSuccess); Assert.Equal(2, store.Take); Assert.True(page.Value.HasMore);
        Assert.Equal("OutsideFinalInterval", page.Value.Items[0].TimeClassification);
        Assert.Equal(At.AddMinutes(1), page.Value.ClassificationReference.FinishedAtUtc);
        Assert.Equal("opaque-position", page.Value.NextCursor);
    }
    private sealed class Actor : ICurrentAthleteResolver
    { public Task<Result<CurrentAthleteIdentity>> ResolveAsync(CancellationToken ct) => Task.FromResult(Result<CurrentAthleteIdentity>.Success(new(Guid.NewGuid(), Guid.NewGuid()))); }
    private sealed class Codec : ITrackCursorCodec
    {
        public string Encode(CurrentAthleteIdentity owner, Guid activity, long last) => "opaque-position";
        public Result<long> Decode(string token, CurrentAthleteIdentity owner, Guid activity) => Result<long>.Success(1);
    }
    private sealed class Reader(Store store) : ITrackReadExecutor
    {
        public Task<Result<T>> ExecuteAsync<T>(Guid owner, Guid activity, Func<ActivityTrackingSnapshot,ITrackReadRepository,CancellationToken,Task<Result<T>>> action, CancellationToken ct) =>
            action(new(activity, owner, false, false, At, At.AddMinutes(10), Guid.NewGuid()), store, ct);
    }
    private sealed class Store : ITrackReadRepository
    {
        public Guid Id { get; } = Guid.NewGuid(); public int Take { get; private set; }
        public Task<TrackUploadSnapshot?> ReadUploadAsync(CancellationToken ct) => Task.FromResult<TrackUploadSnapshot?>(new(Id, "Completed", 2, 2, At, At,
            Guid.NewGuid(), At.AddMinutes(3), Guid.NewGuid(), 2, 2, 1, 1, At, At.AddMinutes(1), 5));
        public Task<IReadOnlyList<TrackSequenceRange>> ReadMissingRangesAsync(int take, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<TrackPointSnapshot>> ReadPointsAsync(long after, int take, CancellationToken ct)
        { Take = take; return Task.FromResult<IReadOnlyList<TrackPointSnapshot>>([new(1, 19, -99, At.AddMinutes(2)), new(2, 19, -99, At.AddMinutes(2))]); }
    }
}
