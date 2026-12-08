namespace Pace.Domain.Activities;

public static class ActivityTimeRules
{
    public static bool IsRepresentable(DateTimeOffset value)=>value.UtcTicks%10==0;
    public static DateTimeOffset NormalizeServer(DateTimeOffset value)=>new(value.UtcTicks-value.UtcTicks%10,TimeSpan.Zero);
    public static bool IsAcceptableFuture(DateTimeOffset occurred,DateTimeOffset received)=>occurred.UtcTicks-received.UtcTicks<=TimeSpan.TicksPerMinute*5;
    public static void RequireInstant(DateTimeOffset value)
    {
        if(value.Offset!=TimeSpan.Zero||!IsRepresentable(value))throw new ArgumentException("Use a UTC microsecond instant.");
    }
}
public sealed record ActivityTiming(DateTimeOffset CalculatedAtUtc,long ElapsedTimeSeconds,long MovingTimeSeconds,long TotalPausedSeconds);
public sealed record PauseIntervalChange(Guid Id,DateTimeOffset StartedAtUtc,long OpenedSequenceNumber,DateTimeOffset? EndedAtUtc,long? ClosedSequenceNumber,ActivityOperationType? ClosedBy);
public sealed record ActivityChangeSet(PauseIntervalChange? Interval,bool LongGapDetected);
