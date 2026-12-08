using Pace.Application.Common;
using Pace.Application.Tracking;
namespace Pace.Api.ErrorHandling;

public sealed record MappedProblem(ErrorDescriptor Descriptor, IReadOnlyDictionary<string, object?> Extensions);

public static class ProblemExtensionMapper
{
    public static MappedProblem Map(ErrorDescriptor descriptor, ApplicationErrorDetails? details)
    {
        if (details is null) return new(descriptor, new Dictionary<string, object?>());
        if (descriptor.Status != 409 || descriptor.Code != "track_incomplete" ||
            details is not TrackIncompleteDetails d || !Valid(d))
            return new(ErrorCatalog.Status(500), new Dictionary<string, object?>());

        // Copy only approved primitive shapes; never serialize the application details object.
        return new(descriptor, new Dictionary<string, object?>
        {
            ["missingSequenceRanges"] = d.MissingSequenceRanges.Select(x => new { from = x.From, to = x.To }).ToArray(),
            ["missingRangesTruncated"] = d.MissingRangesTruncated,
            ["receivedPointCount"] = d.ReceivedPointCount,
            ["highestReceivedSequence"] = d.HighestReceivedSequence,
            ["expectedPointCount"] = d.ExpectedPointCount,
            ["lastSequenceNumber"] = d.LastSequenceNumber
        });
    }

    private static bool Valid(TrackIncompleteDetails d)
    {
        if (d.MissingSequenceRanges is null || d.MissingSequenceRanges.Count > 100 ||
            d.ReceivedPointCount < 0 || d.HighestReceivedSequence < d.ReceivedPointCount ||
            (d.ReceivedPointCount == 0) != (d.HighestReceivedSequence == 0) ||
            d.ExpectedPointCount < 0 || d.LastSequenceNumber != d.ExpectedPointCount) return false;
        long previous = 0;
        foreach (var range in d.MissingSequenceRanges)
        {
            if (range is null || range.From <= previous || range.From <= 0 || range.To < range.From ||
                range.To > d.LastSequenceNumber) return false;
            previous = range.To;
        }
        return true;
    }
}
