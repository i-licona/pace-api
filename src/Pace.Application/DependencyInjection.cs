using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Pace.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<Pace.Application.Tracking.UploadTrackBatch.UploadTrackBatchHandler>();
        services.AddScoped<Pace.Application.Tracking.GetTrackSynchronizationStatus.GetTrackSynchronizationStatusHandler>();
        services.AddScoped<Pace.Application.Tracking.CompleteTrackUpload.CompleteTrackUploadHandler>();
        services.AddScoped<Pace.Application.Tracking.GetActivityTrack.GetActivityTrackHandler>();
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<Pace.Application.Identity.RegisterIdentity.RegisterIdentityHandler>();
        services.AddScoped<Pace.Application.Identity.GetCurrentIdentity.GetCurrentIdentityHandler>();
        services.AddScoped<Pace.Application.Identity.ICurrentIdentityResolver, Pace.Application.Identity.CurrentIdentityResolver>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<Pace.Application.Athletes.CreateAthlete.CreateAthleteHandler>();
        services.AddScoped<Pace.Application.Athletes.GetCurrentAthlete.GetCurrentAthleteHandler>();
        services.AddScoped<Pace.Application.Athletes.UpdateAthlete.UpdateAthleteHandler>();
        services.AddScoped<Pace.Application.Athletes.ICurrentAthleteResolver, Pace.Application.Athletes.CurrentAthleteResolver>();
        services.AddScoped<Pace.Application.Activities.ActivityOperationCoordinator>();
        services.AddScoped<Pace.Application.Activities.StartActivity.StartActivityHandler>();
        services.AddScoped<Pace.Application.Activities.PauseActivity.PauseActivityHandler>();
        services.AddScoped<Pace.Application.Activities.ResumeActivity.ResumeActivityHandler>();
        services.AddScoped<Pace.Application.Activities.FinishActivity.FinishActivityHandler>();
        services.AddScoped<Pace.Application.Activities.DiscardActivity.DiscardActivityHandler>();
        services.AddScoped<Pace.Application.Activities.GetActivity.GetActivityHandler>();
        services.AddScoped<Pace.Application.Activities.GetActivityHistory.GetActivityHistoryHandler>();
        return services;
    }
}