namespace Pace.Domain.Activities;

public sealed class RunningActivity
{
    private RunningActivity() { }
    public Guid Id {get;private set;}
    public Guid AthleteId {get;private set;}
    public ActivityStatus Status {get;private set;}
    public DateTimeOffset StartedAtUtc {get;private set;}
    public DateTimeOffset? FinishedAtUtc {get;private set;}
    public DateTimeOffset? DiscardedAtUtc {get;private set;}
    public DateTimeOffset LastOccurredAtUtc {get;private set;}
    public long LastSequenceNumber {get;private set;}
    public Guid Version {get;private set;}
    public long ElapsedTimeSeconds {get;private set;}
    public long MovingTimeSeconds {get;private set;}
    public long TotalPausedSeconds {get;private set;}
    public long ClosedPausedMicroseconds {get;private set;}
    public Guid? OpenPauseId {get;private set;}
    public DateTimeOffset? OpenPauseStartedAtUtc {get;private set;}
    public DateTimeOffset CreatedAtUtc {get;private set;}
    public DateTimeOffset UpdatedAtUtc {get;private set;}

    public static RunningActivity Start(Guid id,Guid athlete,DateTimeOffset occurred,DateTimeOffset received)
    {
        ActivityTimeRules.RequireInstant(occurred);ActivityTimeRules.RequireInstant(received);
        if(id==Guid.Empty||athlete==Guid.Empty||!ActivityTimeRules.IsAcceptableFuture(occurred,received))throw new ArgumentException("Invalid activity start.");
        return new(){Id=id,AthleteId=athlete,Status=ActivityStatus.InProgress,StartedAtUtc=occurred,LastOccurredAtUtc=occurred,
            LastSequenceNumber=1,Version=Guid.NewGuid(),CreatedAtUtc=received,UpdatedAtUtc=received};
    }
    public ActivityTiming Observe(DateTimeOffset instant)
    {
        var at=FinishedAtUtc??DiscardedAtUtc??(instant<LastOccurredAtUtc?LastOccurredAtUtc:instant);
        var elapsed=(at.UtcTicks-StartedAtUtc.UtcTicks)/TimeSpan.TicksPerSecond;
        var pausedTicks=ClosedPausedMicroseconds*10+(OpenPauseStartedAtUtc is {} open?at.UtcTicks-open.UtcTicks:0);
        var paused=pausedTicks/TimeSpan.TicksPerSecond;
        return new(at,elapsed,elapsed-paused,paused);
    }
    public bool Allows(ActivityOperationType action)=>action switch
    {
        ActivityOperationType.Pause=>Status==ActivityStatus.InProgress,
        ActivityOperationType.Resume=>Status==ActivityStatus.Paused,
        ActivityOperationType.Finish or ActivityOperationType.Discard=>Status is ActivityStatus.InProgress or ActivityStatus.Paused,
        _=>false
    };
    public ActivityChangeSet Pause(long sequence,DateTimeOffset occurred,DateTimeOffset received)=>Apply(ActivityOperationType.Pause,sequence,occurred,received);
    public ActivityChangeSet Resume(long sequence,DateTimeOffset occurred,DateTimeOffset received)=>Apply(ActivityOperationType.Resume,sequence,occurred,received);
    public ActivityChangeSet Finish(long sequence,DateTimeOffset occurred,DateTimeOffset received)=>Apply(ActivityOperationType.Finish,sequence,occurred,received);
    public ActivityChangeSet Discard(long sequence,DateTimeOffset occurred,DateTimeOffset received)=>Apply(ActivityOperationType.Discard,sequence,occurred,received);
    public ActivityChangeSet Apply(ActivityOperationType action,long sequence,DateTimeOffset occurred,DateTimeOffset received)
    {
        ActivityTimeRules.RequireInstant(occurred);ActivityTimeRules.RequireInstant(received);
        if(!Allows(action)||LastSequenceNumber==long.MaxValue||sequence!=LastSequenceNumber+1||occurred<LastOccurredAtUtc||!ActivityTimeRules.IsAcceptableFuture(occurred,received))
            throw new ArgumentException("Invalid activity lifecycle change.");
        var gap=occurred.UtcTicks-LastOccurredAtUtc.UtcTicks>TimeSpan.TicksPerDay;
        PauseIntervalChange? interval=null;
        if(action==ActivityOperationType.Pause)
        {
            interval=new(Guid.NewGuid(),occurred,sequence,null,null,null);
            OpenPauseId=interval.Id;OpenPauseStartedAtUtc=occurred;Status=ActivityStatus.Paused;
        }
        else
        {
            if(OpenPauseId is {} openId && OpenPauseStartedAtUtc is {} start)
            {
                interval=new(openId,start,LastSequenceNumber,occurred,sequence,action);
                ClosedPausedMicroseconds+=(occurred.UtcTicks-start.UtcTicks)/10;
                OpenPauseId=null;OpenPauseStartedAtUtc=null;
            }
            if(action==ActivityOperationType.Resume)Status=ActivityStatus.InProgress;
            if(action==ActivityOperationType.Finish){Status=ActivityStatus.Processing;FinishedAtUtc=occurred;}
            if(action==ActivityOperationType.Discard){Status=ActivityStatus.Discarded;DiscardedAtUtc=occurred;}
        }
        LastSequenceNumber=sequence;LastOccurredAtUtc=occurred;UpdatedAtUtc=received;Version=Guid.NewGuid();
        var timing=Observe(occurred);ElapsedTimeSeconds=timing.ElapsedTimeSeconds;MovingTimeSeconds=timing.MovingTimeSeconds;TotalPausedSeconds=timing.TotalPausedSeconds;
        return new(interval,gap);
    }
}
