namespace Pace.Application.Tracking.CompleteTrackUpload;

public sealed record CompleteTrackUploadCommand(Guid ActivityId, Guid? CompletionOperationId,
    long? ExpectedPointCount, long? LastSequenceNumber);
