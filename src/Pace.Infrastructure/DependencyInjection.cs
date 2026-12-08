using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pace.Application.Health;
using Pace.Infrastructure.Persistence;

namespace Pace.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContextFactory<PaceDbContext>(options =>
        {
            var connectionString = configuration.GetConnectionString("Pace");

            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseNpgsql(connectionString, postgres => postgres.UseNetTopologySuite());
            }
        });

        services.AddScoped<TrackingOperationContext>();
        services.AddScoped<Pace.Application.Tracking.ITrackReadRepository, Pace.Infrastructure.Tracking.EfTrackReadRepository>();
        services.AddScoped<Pace.Application.Tracking.ITrackReadExecutor, Pace.Infrastructure.Tracking.EfTrackReadExecutor>();
        services.AddScoped<Pace.Application.Tracking.ITrackWriteRepository, Pace.Infrastructure.Tracking.EfTrackWriteRepository>();
        services.AddScoped<Pace.Application.Tracking.ITrackWriteExecutor, Pace.Infrastructure.Tracking.EfTrackWriteExecutor>();
        services.AddScoped<Pace.Application.Activities.IActivityTrackingAccess, Pace.Infrastructure.Activities.EfActivityTrackingAccess>();
        services.AddScoped<IDatabaseReadinessProbe, EfDatabaseReadinessProbe>();

        services.AddScoped<Pace.Application.Identity.IIdentityStore, Pace.Infrastructure.Identity.EfIdentityStore>();
        services.AddScoped<Pace.Application.Athletes.IAthleteRepository, Pace.Infrastructure.Athletes.EfAthleteRepository>();
        services.AddScoped<Pace.Application.Activities.IActivityRepository, Pace.Infrastructure.Activities.EfActivityRepository>();
        services.AddScoped<Pace.Application.Activities.IActivityHistoryReader,Pace.Infrastructure.Activities.EfActivityHistoryReader>();
        return services;
    }
}