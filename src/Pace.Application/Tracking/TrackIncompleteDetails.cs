using Pace.Application.Common;
namespace Pace.Application.Tracking;

public sealed record TrackSequenceRange(long From, long To);
public sealed record TrackIncompleteDetails(
    IReadOnlyList<TrackSequenceRange> MissingSequenceRanges,
    bool MissingRangesTruncated,
    long ReceivedPointCount,
    long HighestReceivedSequence,
    long ExpectedPointCount,
    long LastSequenceNumber) : ApplicationErrorDetails;
