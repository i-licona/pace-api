using System.Diagnostics;
using OpenTelemetry;
namespace Pace.Api.Observability;

public sealed class SafeActivityProcessor : BaseProcessor<Activity>
{
    public override void OnEnd(Activity activity)
    {
        if(activity.Status==ActivityStatusCode.Error)activity.SetStatus(ActivityStatusCode.Error);
        foreach (var tag in new[] { "db.statement", "db.query.text", "exception.message", "exception.stacktrace", "url.query" }) activity.SetTag(tag, null);
        foreach (var tag in new[] { "url.full", "http.url" })
            if (activity.GetTagItem(tag) is string value && Uri.TryCreate(value, UriKind.Absolute, out var uri))
                activity.SetTag(tag, uri.GetLeftPart(UriPartial.Path));
    }
}
