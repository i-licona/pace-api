using System.Diagnostics;
using System.Diagnostics.Metrics;
using Pace.Application.Common;
namespace Pace.Application.Tracking;

public static class TrackingTelemetry
{
    public const string MeterName = "Pace.Tracking";
    private static readonly Meter Meter = new(MeterName, "1.0");
    private static readonly Counter<long> Requests = Meter.CreateCounter<long>("pace.tracking.operations");
    private static readonly Counter<long> Accepted = Meter.CreateCounter<long>("pace.tracking.batches.accepted");
    private static readonly Counter<long> Rejected = Meter.CreateCounter<long>("pace.tracking.operations.rejected");
    private static readonly Counter<long> Replayed = Meter.CreateCounter<long>("pace.tracking.operations.replayed");
    private static readonly Counter<long> Points = Meter.CreateCounter<long>("pace.tracking.points.inserted");
    private static readonly Counter<long> Completed = Meter.CreateCounter<long>("pace.tracking.uploads.completed");
    private static readonly Counter<long> Incomplete = Meter.CreateCounter<long>("pace.tracking.uploads.incomplete");
    private static readonly Histogram<double> Latency = Meter.CreateHistogram<double>("pace.tracking.duration", "ms");
    public static void Record(string operation, Result<TrackWriteOutcome>? result, long started)
    {
        operation = operation is "batch" or "complete" ? operation : "other";
        var outcome = result is null ? "cancelled" : !result.IsSuccess ? (result.Error?.Code == "track_incomplete" ? "incomplete" : "rejected")
            : result.Value.Replayed ? "replayed" : "accepted";
        var tags = new TagList { { "operation", operation }, { "outcome", outcome } };
        Requests.Add(1, tags); Latency.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, tags);
        if (outcome == "replayed") Replayed.Add(1, tags);
        else if (outcome == "incomplete") { Incomplete.Add(1, tags); Rejected.Add(1, tags); }
        else if (outcome is "rejected" or "cancelled") Rejected.Add(1, tags);
        else if (result?.Value is TrackCompletionOutcome) Completed.Add(1, tags);
        else if (result?.Value is TrackBatchOutcome batch)
        {
            Accepted.Add(1, tags);
            if (batch.InsertedPointCount is > 0 and <= 100) Points.Add(batch.InsertedPointCount, tags);
        }
        Activity.Current?.SetTag("pace.tracking.operation", operation);
        Activity.Current?.SetTag("pace.tracking.outcome", outcome);
    }
}
