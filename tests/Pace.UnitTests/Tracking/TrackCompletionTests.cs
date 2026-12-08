using Pace.Domain.Tracking;
namespace Pace.UnitTests.Tracking;

public sealed class TrackCompletionTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-12-01T12:00:00Z");
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(long.MaxValue)]
    public void Exact_count_highest_and_no_gap_prove_completion_without_materializing_points(long count)
    {
        var id = Guid.NewGuid();
        var root = new TrackUpload(id, count, count, false);
        var manifest = new CompletionManifest(id, Guid.NewGuid(), count, count);
        var result = root.PlanCompletion(manifest, false, new(At, At.AddMinutes(1)), At.AddMinutes(2));
        Assert.Equal(manifest, result.Manifest);
        Assert.Equal(count, result.ReceivedPointCount);
        Assert.Equal(At.AddMinutes(1), result.FinalBounds.FinishedAtUtc);
        Assert.NotEqual(Guid.Empty, result.Version);
    }
    [Theory]
    [InlineData(2, 3, 3, true)]
    [InlineData(3, 3, 2, false)]
    [InlineData(1, 1, 0, false)]
    public void Missing_or_extra_data_leaves_receiving_unchanged(long count, long highest, long expected, bool gaps)
    {
        var id = Guid.NewGuid();
        var root = new TrackUpload(id, count, highest, false);
        var violation = Assert.Throws<TrackRuleException>(() => root.PlanCompletion(
            new(id, Guid.NewGuid(), expected, expected), gaps, new(At, At.AddMinutes(1)), At));
        Assert.Equal(TrackRule.Incomplete, violation.Rule);
        Assert.False(root.Completed);
        Assert.Equal(count, root.ReceivedPointCount);
    }
    [Fact]
    public void A_retained_outside_interval_sample_does_not_invalidate_an_exact_manifest()
    {
        var id = Guid.NewGuid();
        var bounds = new TrackActivityBounds(At, At.AddMinutes(1));
        Assert.Equal(TrackTimeClassification.OutsideFinalInterval, bounds.Classify(At.AddMinutes(2)));
        var root = new TrackUpload(id, 2, 2, false);
        Assert.Equal(2, root.PlanCompletion(new(id, Guid.NewGuid(), 2, 2), false, bounds, At.AddMinutes(3)).ReceivedPointCount);
        Assert.Throws<TrackRuleException>(() => new CompletionManifest(id, Guid.Empty, 0, 0));
        Assert.Throws<TrackRuleException>(() => new CompletionManifest(id, Guid.NewGuid(), 1, 2));
    }
}
