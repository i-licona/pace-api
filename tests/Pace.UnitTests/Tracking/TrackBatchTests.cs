using Pace.Domain.Tracking;

namespace Pace.UnitTests.Tracking;

public sealed class TrackBatchTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-12-01T12:00:00Z");
    [Fact]
    public void Canonical_batch_sorts_sequences_and_keeps_all_metadata()
    {
        var id = Guid.NewGuid();
        var first = new TrackPoint(id, 1, new(1, 2), At, -20, 999, 0, 359.9);
        var batch = new TrackBatch(id, Guid.NewGuid(), [new(id, 3, new(3, 4), At.AddSeconds(1)), first]);
        Assert.Equal(new long[] { 1, 3 }, batch.Points.Select(x => x.SequenceNumber));
        Assert.Equal(first, batch.Points[0]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void Batches_are_bounded(int count)
    {
        var id = Guid.NewGuid();
        Assert.Throws<TrackRuleException>(() => new TrackBatch(id, Guid.NewGuid(),
            Enumerable.Range(1, count).Select(n => new TrackPoint(id, n, new(0, 0), At))));
    }

    [Fact]
    public void Duplicate_sequences_are_invalid_even_when_tuples_are_identical()
    {
        var id = Guid.NewGuid();
        var point = new TrackPoint(id, 1, new(0, 0), At);
        Assert.Throws<TrackRuleException>(() => new TrackBatch(id, Guid.NewGuid(), [point, point]));
    }
}
