using System.Collections.Concurrent;
using System.Diagnostics;
using OpenTelemetry;
namespace Pace.IntegrationTests.Infrastructure;

public sealed class ActivityTraceCapture:BaseExporter<Activity>
{
    public ConcurrentQueue<string> Exported{get;}=new();
    public override ExportResult Export(in Batch<Activity> batch)
    {
        foreach(var activity in batch)
            Exported.Enqueue(activity.StatusDescription+";"+string.Join(";",activity.TagObjects.Select(t=>t.Key+"="+t.Value))+string.Join(";",activity.Events.SelectMany(e=>e.Tags).Select(t=>t.Key+"="+t.Value)));
        return ExportResult.Success;
    }
}
