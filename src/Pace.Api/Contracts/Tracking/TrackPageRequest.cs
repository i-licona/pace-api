using System.Globalization;
using System.Text;
using Pace.Application.Tracking.GetActivityTrack;
namespace Pace.Api.Contracts.Tracking;
public sealed record TrackPageRequest(GetActivityTrackQuery Query)
{
    public static ValueTask<TrackPageRequest> BindAsync(HttpContext context)
    {
        foreach (var pair in context.Request.Query)
            if (pair.Key is not ("limit" or "cursor") || pair.Value.Count != 1) throw new BadHttpRequestException("Unknown or duplicate tracking query.", 400);
        var cursor = context.Request.Query.TryGetValue("cursor", out var token) ? token.ToString() : null;
        if (cursor is not null && Encoding.UTF8.GetByteCount(cursor) > 4096) throw new BadHttpRequestException("Tracking cursor is too large.", 400);
        int? limit = null; List<string> invalid = [];
        if (context.Request.Query.TryGetValue("limit", out var raw))
        { if (int.TryParse(raw.ToString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed)) limit = parsed; else invalid.Add("limit"); }
        return ValueTask.FromResult(new TrackPageRequest(new GetActivityTrackQuery(Guid.Empty, limit, cursor, invalid)));
    }
}
