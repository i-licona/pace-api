using Microsoft.EntityFrameworkCore;
using Pace.Domain.Identity;
namespace Pace.Infrastructure.Persistence;

public sealed class PaceDbContext(DbContextOptions<PaceDbContext> options) : DbContext(options)
{
    public DbSet<Pace.Domain.Athletes.Athlete> Athletes => Set<Pace.Domain.Athletes.Athlete>();
    public DbSet<Pace.Domain.Activities.RunningActivity> RunningActivities => Set<Pace.Domain.Activities.RunningActivity>();
    public DbSet<Pace.Infrastructure.Activities.Persistence.ActivityPauseIntervalRow> ActivityPauses => Set<Pace.Infrastructure.Activities.Persistence.ActivityPauseIntervalRow>();
    public DbSet<Pace.Infrastructure.Activities.Persistence.ActivityLifecycleOperationRow> ActivityOperations => Set<Pace.Infrastructure.Activities.Persistence.ActivityLifecycleOperationRow>();
    public DbSet<Pace.Infrastructure.Tracking.Persistence.TrackUploadRow> TrackUploads => Set<Pace.Infrastructure.Tracking.Persistence.TrackUploadRow>();
    public DbSet<Pace.Infrastructure.Tracking.Persistence.TrackBatchRow> TrackBatches => Set<Pace.Infrastructure.Tracking.Persistence.TrackBatchRow>();
    public DbSet<Pace.Infrastructure.Tracking.Persistence.TrackPointRow> TrackPoints => Set<Pace.Infrastructure.Tracking.Persistence.TrackPointRow>();
    public DbSet<Pace.Infrastructure.Tracking.Persistence.TrackBatchPointRow> TrackBatchPoints => Set<Pace.Infrastructure.Tracking.Persistence.TrackBatchPointRow>();
    public DbSet<Pace.Infrastructure.Tracking.Persistence.TrackMissingRangeRow> TrackMissingRanges => Set<Pace.Infrastructure.Tracking.Persistence.TrackMissingRangeRow>();
    public DbSet<User> Users => Set<User>();
    public DbSet<ExternalIdentity> ExternalIdentities => Set<ExternalIdentity>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("postgis");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PaceDbContext).Assembly);
    }
}
