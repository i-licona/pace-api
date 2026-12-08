namespace Pace.Api.Contracts.Tracking;

public sealed record CompleteTrackUploadResponse(Guid ActivityId, string UploadStatus, long ReceivedPointCount, DateTimeOffset CompletedAtUtc);
