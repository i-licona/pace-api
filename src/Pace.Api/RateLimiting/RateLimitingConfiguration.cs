using System.Threading.RateLimiting;
using Pace.Api.ErrorHandling;
namespace Pace.Api.RateLimiting;

public static class RateLimitingConfiguration
{
    public static IServiceCollection AddPaceRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddRateLimiter(options =>
        {
            var registration = configuration.GetValue("RateLimiting:RegistrationPermits", 60);
            var read = configuration.GetValue("RateLimiting:ReadPermits", 120);
            var create = configuration.GetValue("RateLimiting:AthleteCreatePermits", 60);
            var athleteRead = configuration.GetValue("RateLimiting:AthleteReadPermits", 120);
            var update = configuration.GetValue("RateLimiting:AthleteUpdatePermits", 60);
            var activityMutation = configuration.GetValue("RateLimiting:ActivityMutationPermits", 600);
            var activityRead = configuration.GetValue("RateLimiting:ActivityReadPermits", 120);
            var trackingMutation = configuration.GetValue("RateLimiting:TrackingMutationPermits", 600);
            var trackingRead = configuration.GetValue("RateLimiting:TrackingReadPermits", 120);
            var seconds = configuration.GetValue("RateLimiting:WindowSeconds", 60);
            if (registration <= 0 || read <= 0 || create <= 0 || athleteRead <= 0 || update <= 0 || activityMutation <= 0 || activityRead <= 0 || trackingMutation <= 0 || trackingRead <= 0 || seconds <= 0) throw new InvalidOperationException("Rate limits must be positive.");
            options.RejectionStatusCode = 429;
            options.OnRejected = async (rejected, ct) =>
            {
                if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
                    rejected.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retry.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
                await rejected.HttpContext.RequestServices.GetRequiredService<ApiProblemResponder>().WriteAsync(rejected.HttpContext, ErrorCatalog.Status(429));
            };
            foreach (var name in new[] { "identity.register", "identity.read", "athletes.create", "athletes.read", "athletes.update", "activities.mutation", "activities.read", "tracking.mutation", "tracking.read" })
                options.AddPolicy(name, http => RateLimitPartition.GetFixedWindowLimiter(
                    (http.User.Identity?.IsAuthenticated == true ? http.User.FindFirst("iss")?.Value + "\0" + http.User.FindFirst("sub")?.Value : http.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = name == "tracking.mutation" ? trackingMutation : name == "tracking.read" ? trackingRead : name == "activities.mutation" ? activityMutation : name == "activities.read" ? activityRead : name == "athletes.update" ? update : name == "athletes.read" ? athleteRead : name == "athletes.create" ? create : name == "identity.register" ? registration : read, Window = TimeSpan.FromSeconds(seconds), QueueLimit = 0, AutoReplenishment = true }));
        });
        return services;
    }
}
