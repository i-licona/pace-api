using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Trace;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackingPrivacyTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Location_is_private_and_exported_diagnostics_and_metrics_have_only_safe_dimensions()
    {
        var ct = TestContext.Current.CancellationToken;
        var spans = new ActivityTraceCapture(); var labels = new ConcurrentQueue<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meter) => { if (instrument.Meter.Name == "Pace.Tracking") meter.EnableMeasurementEvents(instrument); };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, state) => { foreach (var tag in tags) labels.Enqueue(tag.Key + "=" + tag.Value); });
        listener.SetMeasurementEventCallback<double>((instrument, value, tags, state) => { foreach (var tag in tags) labels.Enqueue(tag.Key + "=" + tag.Value); });
        listener.Start();
        using var factory = new PaceApiFactory(postgres.ConnectionString, configureServices: services =>
            services.AddOpenTelemetry().WithTracing(t => t.AddProcessor(new SimpleActivityExportProcessor(spans))));
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId; var prefix = $"/api/v1/activities/{activity}";
        var body = new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) with { Latitude = 19.87654321, Longitude = -99.87654321 } } };
        using var accepted = await client.PostAsJsonAsync(prefix + "/track-points/batches", body, ct); Assert.Equal(200, (int)accepted.StatusCode);
        using var replay = await client.PostAsJsonAsync(prefix + "/track-points/batches", body, ct); Assert.Equal(200, (int)replay.StatusCode);
        var outsider = await ActivityTestData.RegisterAsync(factory, ct); using var other = outsider.Client(factory);
        using var hidden = await other.GetAsync(prefix + "/track/sync-status", ct); await ProblemContractAssertions.AssertProblem(hidden, 404, "activity_not_found");
        using var conflict = await client.PostAsJsonAsync(prefix + "/track-points/batches", new { batchId = body.batchId, points = new[] { body.points[0] with { AccuracyMeters = 80 } } }, ct);
        await ProblemContractAssertions.AssertProblem(conflict, 409, "track_batch_conflict");
        var diagnostics = string.Join("\n", factory.Logs.Messages.Concat(spans.Exported).Concat(labels));
        Assert.DoesNotContain("19.87654321", diagnostics); Assert.DoesNotContain("-99.87654321", diagnostics);
        Assert.DoesNotContain("INSERT INTO", diagnostics); Assert.DoesNotContain("Bearer ey", diagnostics);
        Assert.NotEmpty(labels);
        Assert.All(labels, label => Assert.True(label.StartsWith("operation=", StringComparison.Ordinal) || label.StartsWith("outcome=", StringComparison.Ordinal)));
        Assert.DoesNotContain(labels, label => label.Contains(activity.ToString(), StringComparison.Ordinal));
    }
}
