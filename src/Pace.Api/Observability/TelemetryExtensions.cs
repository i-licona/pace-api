using Microsoft.Extensions.Logging;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Pace.Api.Observability;

public static class TelemetryExtensions
{
    public static IServiceCollection AddPaceObservability(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<LoggerFactoryOptions>(options =>
        {
            options.ActivityTrackingOptions = ActivityTrackingOptions.TraceId |
                                             ActivityTrackingOptions.SpanId |
                                             ActivityTrackingOptions.ParentId;
        });

        var telemetry = services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("PACE"))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation()
                .AddProcessor(new SafeActivityProcessor())
                .AddHttpClientInstrumentation()
                .AddNpgsql())
            .WithMetrics(metrics => metrics
                .AddMeter(Pace.Application.Tracking.TrackingTelemetry.MeterName)
                .AddAspNetCoreInstrumentation()
                .AddRuntimeInstrumentation());

        if (!string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            telemetry.UseOtlpExporter();
        }

        return services;
    }

    public static IApplicationBuilder UseRequestCorrelation(this IApplicationBuilder app)
    {
        return app.Use(async (context, next) =>
        {
            var logger = context.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("Pace.RequestCorrelation");
            using (logger.BeginScope(new Dictionary<string, object?>
            {
                ["TraceId"] = context.TraceIdentifier,
            }))
            {
                try { await next(context); }
                catch (Exception exception) when (context.Response.HasStarted || context.RequestAborted.IsCancellationRequested)
                {
                    if (!context.Items.TryGetValue(Pace.Api.ErrorHandling.ApiProblemResponder.StateKey, out var state) || !Equals(state, "Failed"))
                        logger.LogError("Request terminated after response ownership; type {ExceptionType}, trace {TraceId}", exception.GetType().FullName, context.TraceIdentifier);
                    context.Abort();
                }
            }
        });
    }
}