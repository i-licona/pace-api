using Microsoft.Extensions.Options;
using Pace.Application.Tracking;
namespace Pace.Api.Tracking;

public static class TrackingConfiguration
{
    public static IServiceCollection AddTrackingConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TrackingOptions>().Bind(configuration.GetSection("Tracking"))
            .Validate(TrackingOptions.Valid, "Tracking limits are outside the supported ranges.").ValidateOnStart();
        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IOptions<TrackingOptions>>().Value;
            return new TrackingPolicy(options.MaxBatchPoints, options.MaxMissingRanges, options.WriteLockTimeoutSeconds);
        });
        return services;
    }
}
