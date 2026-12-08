using Pace.Domain.Activities;
namespace Pace.UnitTests.Activities;

public sealed class ActivityLifecycleTests
{
    private static DateTimeOffset At(int minute)=>ActivityStartTests.Time(minute);
    [Fact]
    public void Complete_candidate_is_atomic_and_fractional_pause_totals_are_not_floored_per_interval()
    {
        var a=RunningActivity.Start(Guid.NewGuid(),Guid.NewGuid(),At(0),At(60));var version=a.Version;
        Assert.Throws<ArgumentException>(()=>a.Apply(ActivityOperationType.Resume,2,At(1),At(61)));
        Assert.Equal(version,a.Version);Assert.Equal(ActivityStatus.InProgress,a.Status);
        var opened=a.Apply(ActivityOperationType.Pause,2,At(15),At(61));Assert.NotNull(opened.Interval);
        Assert.Equal(ActivityStatus.Paused,a.Status);Assert.NotNull(a.OpenPauseId);
        Assert.Throws<ArgumentException>(()=>a.Apply(ActivityOperationType.Resume,3,At(14),At(62)));
        a.Apply(ActivityOperationType.Resume,3,At(20),At(62));Assert.Null(a.OpenPauseId);
        a.Apply(ActivityOperationType.Finish,4,At(45),At(63));
        var totals=a.Observe(At(100));Assert.Equal(2700,totals.ElapsedTimeSeconds);Assert.Equal(300,totals.TotalPausedSeconds);Assert.Equal(2400,totals.MovingTimeSeconds);
        Assert.Equal(ActivityStatus.Processing,a.Status);Assert.Equal(At(45),a.FinishedAtUtc);
        version=a.Version;Assert.Throws<ArgumentException>(()=>a.Apply(ActivityOperationType.Discard,5,At(46),At(64)));Assert.Equal(version,a.Version);
        var b=RunningActivity.Start(Guid.NewGuid(),Guid.NewGuid(),At(0),At(0));
        b.Apply(ActivityOperationType.Pause,2,At(0).AddMilliseconds(100),At(1));
        b.Apply(ActivityOperationType.Resume,3,At(0).AddMilliseconds(700),At(1));
        b.Apply(ActivityOperationType.Pause,4,At(0).AddMilliseconds(800),At(1));
        b.Apply(ActivityOperationType.Finish,5,At(0).AddMilliseconds(1400),At(1));
        Assert.Equal(1,b.TotalPausedSeconds);Assert.Equal(1,b.ElapsedTimeSeconds);Assert.Equal(0,b.MovingTimeSeconds);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void Discard_freezes_at_occurrence_and_releases_open_pause_without_claiming_finish(bool paused)
    {
        var a=RunningActivity.Start(Guid.NewGuid(),Guid.NewGuid(),At(0),At(0));
        if(paused)a.Apply(ActivityOperationType.Pause,2,At(5),At(5));
        a.Apply(ActivityOperationType.Discard,paused?3:2,At(10),At(10));
        Assert.Equal(ActivityStatus.Discarded,a.Status);Assert.Null(a.FinishedAtUtc);Assert.Equal(At(10),a.DiscardedAtUtc);Assert.Null(a.OpenPauseId);
        Assert.Equal(600,a.Observe(At(100)).ElapsedTimeSeconds);Assert.Equal(paused?300:0,a.TotalPausedSeconds);
    }
}
