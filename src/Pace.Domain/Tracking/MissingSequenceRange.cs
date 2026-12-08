namespace Pace.Domain.Tracking;

public sealed record MissingSequenceRange
{
    public long From { get; }
    public long To { get; }
    public MissingSequenceRange(long from, long to)
    {
        if (from < 1 || to < from) throw new ArgumentOutOfRangeException(nameof(from));
        From = from; To = to;
    }
}
