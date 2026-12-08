using System.Diagnostics;
using Pace.Api.Observability;
namespace Pace.IntegrationTests.Activities;

public sealed class ActivityTraceRedactionTests
{
    [Fact]
    public void Export_pipeline_redacts_raw_database_query_and_error_status_description()
    {
        using var activity=new Activity("private fault");activity.SetTag("db.query.text","SELECT PRIVATE-sentinel");activity.SetStatus(ActivityStatusCode.Error,"PRIVATE-raw-exception");
        new SafeActivityProcessor().OnEnd(activity);
        Assert.Null(activity.GetTagItem("db.query.text"));Assert.Equal(ActivityStatusCode.Error,activity.Status);Assert.Null(activity.StatusDescription);
    }
}
