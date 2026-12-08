namespace Pace.Application.Tracking;

public enum TrackOperationKind { Batch, Completion }
public sealed record TrackOperationIdentity(TrackOperationKind Kind, Guid Id);
public sealed record TrackPointSnapshot(long SequenceNumber, double Latitude, double Longitude,
    DateTimeOffset RecordedAtUtc, double? AltitudeMeters = null, double? AccuracyMeters = null,
    double? SpeedMetersPerSecond = null, double? HeadingDegrees = null);
public abstract record CanonicalTrackRequest(Guid OperationId);
public sealed record CanonicalTrackBatch(Guid BatchId, IReadOnlyList<TrackPointSnapshot> Points) : CanonicalTrackRequest(BatchId);
public sealed record CanonicalTrackCompletion(Guid CompletionOperationId, long ExpectedPointCount,
    long LastSequenceNumber) : CanonicalTrackRequest(CompletionOperationId);
public abstract record TrackWriteOutcome(bool Replayed);
public sealed record TrackBatchOutcome(Guid ActivityId, Guid BatchId, int AcceptedPointCount,
    bool AlreadyProcessed, int InsertedPointCount = 0) : TrackWriteOutcome(AlreadyProcessed);
public sealed record TrackCompletionOutcome(Guid ActivityId, long ReceivedPointCount,
    DateTimeOffset CompletedAtUtc, bool AlreadyProcessed) : TrackWriteOutcome(AlreadyProcessed);
public sealed record AcceptedTrackBatch(Guid BatchId, IReadOnlyList<TrackPointSnapshot> Points,
    int AcceptedPointCount);
public sealed record TrackUploadSnapshot(Guid ActivityId, string Status, long ReceivedPointCount,
    long HighestReceivedSequence, DateTimeOffset? LastReceivedAtUtc, DateTimeOffset CreatedAtUtc,
    Guid Version, DateTimeOffset? CompletedAtUtc = null, Guid? CompletionOperationId = null,
    long? ExpectedPointCount = null, long? LastSequenceNumber = null,
    short? CompletionSemanticVersion = null, short? CompletionOutcomeVersion = null,
    DateTimeOffset? FinalStartedAtUtc = null, DateTimeOffset? FinalFinishedAtUtc = null,
    int? FinalToleranceSeconds = null);
public sealed record TrackBatchContext(IReadOnlyList<TrackPointSnapshot> ExistingPoints,
    IReadOnlyList<TrackPointSnapshot> Neighbors, IReadOnlyList<TrackSequenceRange> TouchedGaps);
public sealed record TrackBatchPersistence(TrackUploadSnapshot Upload, Guid BatchId,
    IReadOnlyList<TrackPointSnapshot> RecognizedPoints, IReadOnlyList<TrackPointSnapshot> NewPoints,
    IReadOnlyList<TrackSequenceRange> RemovedGaps, IReadOnlyList<TrackSequenceRange> AddedGaps,
    DateTimeOffset ReceivedAtUtc);
