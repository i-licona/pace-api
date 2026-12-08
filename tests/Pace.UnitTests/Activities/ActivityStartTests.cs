using Pace.Domain.Activities;
namespace Pace.UnitTests.Activities;

public sealed class ActivityStartTests
{
    internal static DateTimeOffset Time(int minutes=0)=>new DateTimeOffset(2026,11,30,12,0,0,TimeSpan.Zero).AddMinutes(minutes);
    [Fact]
    public void Starts_owned_run_with_microsecond_utc_and_zero_initial_totals()
    {
        var id=Guid.NewGuid();var owner=Guid.NewGuid();var a=RunningActivity.Start(id,owner,Time(),Time(60));
        Assert.Equal(id,a.Id);Assert.Equal(owner,a.AthleteId);Assert.Equal(ActivityStatus.InProgress,a.Status);
        Assert.Equal(1,a.LastSequenceNumber);Assert.NotEqual(Guid.Empty,a.Version);Assert.Equal(Time(),a.LastOccurredAtUtc);
        Assert.Equal(0,a.Observe(Time()).ElapsedTimeSeconds);Assert.Null(a.OpenPauseId);
        Assert.Throws<ArgumentException>(()=>RunningActivity.Start(Guid.Empty,owner,Time(),Time()));
        Assert.Throws<ArgumentException>(()=>RunningActivity.Start(id,Guid.Empty,Time(),Time()));
        Assert.Throws<ArgumentException>(()=>RunningActivity.Start(id,owner,Time().AddTicks(1),Time()));
    }
    [Fact]
    public void Precision_and_future_boundary_never_round_client_instants()
    {
        Assert.True(ActivityTimeRules.IsRepresentable(Time().AddTicks(10)));
        Assert.False(ActivityTimeRules.IsRepresentable(Time().AddTicks(1)));
        Assert.True(ActivityTimeRules.IsAcceptableFuture(Time(5),Time()));
        Assert.False(ActivityTimeRules.IsAcceptableFuture(Time(5).AddTicks(10),Time()));
        Assert.Equal(Time(),ActivityTimeRules.NormalizeServer(Time().AddTicks(9)));
        Assert.True(ActivityTimeRules.IsAcceptableFuture(Time(-100000),Time()));
    }
}
