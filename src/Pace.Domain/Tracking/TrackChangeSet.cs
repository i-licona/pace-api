namespace Pace.Domain.Tracking;

public sealed record TrackChangeSet(IReadOnlyList<TrackPoint> NewPoints,
    IReadOnlyList<MissingSequenceRange> RemovedGaps, IReadOnlyList<MissingSequenceRange> AddedGaps,
    long ReceivedPointCount, long HighestReceivedSequence, DateTimeOffset LastReceivedAtUtc, Guid Version);
