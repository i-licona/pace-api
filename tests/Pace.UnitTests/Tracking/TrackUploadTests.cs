using Pace.Domain.Tracking;

namespace Pace.UnitTests.Tracking;

public sealed class TrackUploadTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-12-01T12:00:00Z");
    [Fact]
    public void Q1_recognizes_two_old_points_and_inserts_only_three()
    {
        var id = Guid.NewGuid();
        var old = new[] { Point(id, 1), Point(id, 2) };
        var upload = new TrackUpload(id, 2, 2, false);
        var batch = new TrackBatch(id, Guid.NewGuid(), Enumerable.Range(1, 5).Select(n => Point(id, n)));
        var changes = upload.PlanBatch(batch, old, [], [], new(At, At.AddMinutes(1)), At.AddMinutes(2));
        Assert.Equal(3, changes.NewPoints.Count);
        Assert.Equal(5, changes.ReceivedPointCount);
        Assert.Equal(5, changes.HighestReceivedSequence);
        Assert.Empty(changes.AddedGaps);
        Assert.Equal(2, upload.ReceivedPointCount);
    }

    [Fact]
    public void Huge_sparse_sequence_is_one_gap_and_repair_splits_only_the_touched_interval()
    {
        var id = Guid.NewGuid();
        var empty = new TrackUpload(id, 0, 0, false);
        var sparse = empty.PlanBatch(new(id, Guid.NewGuid(), [Point(id, long.MaxValue)]), [], [], [], new(At, null), At);
        Assert.Equal(new MissingSequenceRange(1, long.MaxValue - 1), Assert.Single(sparse.AddedGaps));
        var root = new TrackUpload(id, 1, long.MaxValue, false);
        var repaired = root.PlanBatch(new(id, Guid.NewGuid(), [Point(id, 2)]), [], [Point(id, long.MaxValue)],
            sparse.AddedGaps, new(At, null), At);
        Assert.Equal(new[] { new MissingSequenceRange(1, 1), new MissingSequenceRange(3, long.MaxValue - 1) }, repaired.AddedGaps);
        Assert.Single(repaired.RemovedGaps);
        Assert.Equal(2, repaired.ReceivedPointCount);
    }

    [Fact]
    public void Conflicting_tuple_or_neighbor_time_leaves_the_root_unchanged()
    {
        var id = Guid.NewGuid();
        var root = new TrackUpload(id, 2, 3, false);
        var batch = new TrackBatch(id, Guid.NewGuid(), [new(id, 2, new(0, 0), At.AddSeconds(5))]);
        Assert.Throws<TrackRuleException>(() => root.PlanBatch(batch, [], [Point(id, 1), Point(id, 3)],
            [new(2, 2)], new(At, null), At.AddMinutes(1)));
        Assert.Equal(2, root.ReceivedPointCount);
        Assert.Equal(3, root.HighestReceivedSequence);
        var changed = new TrackBatch(id, Guid.NewGuid(), [new(id, 1, new(1, 0), At)]);
        Assert.Equal(TrackRule.PointConflict, Assert.Throws<TrackRuleException>(() => root.PlanBatch(changed,
            [Point(id, 1)], [], [], new(At, null), At)).Rule);
    }

    [Fact]
    public void Previously_accepted_outlier_is_not_revalidated_as_a_new_point()
    {
        var id = Guid.NewGuid();
        var old = new TrackPoint(id, 1, new(0, 0), At.AddMinutes(2));
        var root = new TrackUpload(id, 1, 1, false);
        var changes = root.PlanBatch(new(id, Guid.NewGuid(), [old]), [old], [], [], new(At, At.AddMinutes(1)), At.AddMinutes(3));
        Assert.Empty(changes.NewPoints);
        Assert.Equal(1, changes.ReceivedPointCount);
        Assert.Equal(TrackTimeClassification.OutsideFinalInterval, new TrackActivityBounds(At, At.AddMinutes(1)).Classify(old.RecordedAtUtc));
        Assert.Equal(TrackRule.Timestamp, Assert.Throws<TrackRuleException>(() => root.PlanBatch(
            new(id, Guid.NewGuid(), [new(id, 2, old.Coordinate, old.RecordedAtUtc)]), [], [old], [],
            new(At, At.AddMinutes(1)), At.AddMinutes(3))).Rule);
    }

    [Theory]
    [InlineData(-50000000, true)]
    [InlineData(-50000010, false)]
    [InlineData(3000000000, true)]
    [InlineData(3000000010, false)]
    public void Time_tolerances_are_inclusive_without_an_offline_age_cutoff(long deltaTicks, bool valid)
    {
        var id = Guid.NewGuid();
        var recorded = At.AddTicks(deltaTicks);
        var root = new TrackUpload(id, 0, 0, false);
        var batch = new TrackBatch(id, Guid.NewGuid(), [new(id, 1, new(0, 0), recorded)]);
        if (valid) Assert.Single(root.PlanBatch(batch, [], [], [], new(At, null), At).NewPoints);
        else Assert.Equal(TrackRule.Timestamp, Assert.Throws<TrackRuleException>(() =>
            root.PlanBatch(batch, [], [], [], new(At, null), At)).Rule);
        var old = new TrackBatch(id, Guid.NewGuid(), [new(id, 1, new(0, 0), At.AddYears(-10))]);
        Assert.Single(root.PlanBatch(old, [], [], [], new(At.AddYears(-10), null), At).NewPoints);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(10, false)]
    public void Final_upper_tolerance_is_inclusive_to_the_microsecond(long excess, bool valid)
    {
        var id = Guid.NewGuid(); var root = new TrackUpload(id, 0, 0, false);
        var batch = new TrackBatch(id, Guid.NewGuid(), [new(id, 1, new(0, 0), At.AddMinutes(1).AddSeconds(5).AddTicks(excess))]);
        if (valid) Assert.Single(root.PlanBatch(batch, [], [], [], new(At, At.AddMinutes(1)), At.AddMinutes(2)).NewPoints);
        else Assert.Equal(TrackRule.Timestamp, Assert.Throws<TrackRuleException>(() => root.PlanBatch(batch, [], [], [], new(At, At.AddMinutes(1)), At.AddMinutes(2))).Rule);
    }

    private static TrackPoint Point(Guid activity, long sequence) => new(activity, sequence, new(0, 0), At);
}
