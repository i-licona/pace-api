using Pace.Application.Tracking;
namespace Pace.Infrastructure.Tracking.Persistence;

internal static class TrackReceiptDecoder
{
    public static TrackPointSnapshot Point(TrackPointRow row) => new(row.SequenceNumber,
        row.Location.Y, row.Location.X, row.RecordedAtUtc, row.AltitudeMeters, row.AccuracyMeters,
        row.SpeedMetersPerSecond, row.HeadingDegrees);

    public static AcceptedTrackBatch Batch(TrackBatchRow row, IReadOnlyList<TrackPointRow> points)
    {
        if (row.SemanticContractVersion != 1 || row.OutcomeContractVersion != 1 || row.Status != "Accepted" ||
            row.PointCount is < 1 or > 100 || points.Count != row.PointCount ||
            points.Any(p => p.ActivityId != row.ActivityId) ||
            points.Select(p => p.SequenceNumber).Distinct().Count() != row.PointCount ||
            points.Min(p => p.SequenceNumber) != row.FirstSequenceNumber || points.Max(p => p.SequenceNumber) != row.LastSequenceNumber)
            throw new InvalidOperationException("Invalid retained tracking receipt.");
        return new(row.BatchId, Array.AsReadOnly(points.OrderBy(p => p.SequenceNumber).Select(Point).ToArray()), row.PointCount);
    }

    public static TrackUploadSnapshot Upload(TrackUploadRow row)
    {
        if (row.Status is not ("Receiving" or "Completed") || row.Version == Guid.Empty ||
            row.ReceivedPointCount < 0 || row.HighestReceivedSequence < row.ReceivedPointCount ||
            (row.ReceivedPointCount == 0) != (row.HighestReceivedSequence == 0))
            throw new InvalidOperationException("Invalid stored tracking upload.");
        if (row.Status == "Completed" && (row.CompletionSemanticVersion != 1 || row.CompletionOutcomeVersion != 1 ||
            row.CompletedAtUtc is null || row.CompletionOperationId is null || row.CompletionOperationId == Guid.Empty ||
            row.ExpectedPointCount != row.ReceivedPointCount || row.LastSequenceNumber != row.HighestReceivedSequence ||
            row.ReceivedPointCount != row.HighestReceivedSequence || row.FinalStartedAtUtc is null ||
            row.FinalFinishedAtUtc is null || row.FinalFinishedAtUtc < row.FinalStartedAtUtc || row.FinalToleranceSeconds != 5))
            throw new InvalidOperationException("Invalid retained completion receipt.");
        return new(row.ActivityId, row.Status, row.ReceivedPointCount, row.HighestReceivedSequence,
            row.LastReceivedAtUtc, row.CreatedAtUtc, row.Version, row.CompletedAtUtc, row.CompletionOperationId,
            row.ExpectedPointCount, row.LastSequenceNumber, row.CompletionSemanticVersion, row.CompletionOutcomeVersion,
            row.FinalStartedAtUtc, row.FinalFinishedAtUtc, row.FinalToleranceSeconds);
    }

    public static void Update(TrackUploadRow row, TrackUploadSnapshot value)
    {
        row.Status = value.Status; row.ReceivedPointCount = value.ReceivedPointCount;
        row.HighestReceivedSequence = value.HighestReceivedSequence; row.LastReceivedAtUtc = value.LastReceivedAtUtc;
        row.Version = value.Version; row.CompletedAtUtc = value.CompletedAtUtc;
        row.CompletionOperationId = value.CompletionOperationId; row.ExpectedPointCount = value.ExpectedPointCount;
        row.LastSequenceNumber = value.LastSequenceNumber; row.CompletionSemanticVersion = value.CompletionSemanticVersion;
        row.CompletionOutcomeVersion = value.CompletionOutcomeVersion; row.FinalStartedAtUtc = value.FinalStartedAtUtc;
        row.FinalFinishedAtUtc = value.FinalFinishedAtUtc; row.FinalToleranceSeconds = value.FinalToleranceSeconds;
    }
}
