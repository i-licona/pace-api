using Pace.Domain.Tracking;

namespace Pace.UnitTests.Tracking;

public sealed class MissingSequenceRangeTests
{
    [Fact]
    public void Repairing_the_last_gap_position_below_Int64_max_does_not_overflow()
    {
        var id = Guid.NewGuid();
        var at = DateTimeOffset.Parse("2026-12-01T12:00:00Z");
        var root = new TrackUpload(id, 1, long.MaxValue, false);
        var change = root.PlanBatch(new(id, Guid.NewGuid(), [new(id, long.MaxValue - 1, new(0, 0), at)]),
            [], [new(id, long.MaxValue, new(0, 0), at)], [new(1, long.MaxValue - 1)], new(at, null), at);
        Assert.Equal(new MissingSequenceRange(1, long.MaxValue - 2), Assert.Single(change.AddedGaps));
        Assert.Equal(long.MaxValue, change.HighestReceivedSequence);
        Assert.Equal(2, change.ReceivedPointCount);
        Assert.Equal(new MissingSequenceRange(1, long.MaxValue - 1), Assert.Single(change.RemovedGaps));
    }
}
