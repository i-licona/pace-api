namespace Pace.Api.Contracts.Tracking;

public sealed record TrackBatchResponse(Guid ActivityId, Guid BatchId, int AcceptedPointCount,
    string Status, bool AlreadyProcessed);
