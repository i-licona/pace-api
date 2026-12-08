using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pace.Domain.Activities;
using Pace.Infrastructure.Activities.Persistence;
namespace Pace.Infrastructure.Persistence.Configurations;

public sealed class ActivityPauseIntervalConfiguration:IEntityTypeConfiguration<ActivityPauseIntervalRow>
{
    public void Configure(EntityTypeBuilder<ActivityPauseIntervalRow> b)
    {
        b.ToTable("pause_intervals","activities",t=>
        {
            t.HasCheckConstraint("ck_activity_pause_ids","id <> '00000000-0000-0000-0000-000000000000'::uuid");
            t.HasCheckConstraint("ck_activity_pause_interval","ended_at_utc IS NULL OR ended_at_utc >= started_at_utc");
            t.HasCheckConstraint("ck_activity_pause_close","opened_sequence_number > 1 AND ((ended_at_utc IS NULL) = (closed_sequence_number IS NULL)) AND ((ended_at_utc IS NULL) = (closed_by IS NULL)) AND (closed_sequence_number IS NULL OR closed_sequence_number > opened_sequence_number) AND (closed_by IS NULL OR closed_by IN ('Resume','Finish','Discard'))");
        });
        b.HasKey(x=>x.Id).HasName("pk_activity_pause_intervals");b.Property(x=>x.Id).ValueGeneratedNever();
        foreach(var p in b.Metadata.GetProperties())b.Property(p.Name).HasColumnName(RunningActivityConfiguration.Snake(p.Name));
        b.Property(x=>x.ClosedBy).HasMaxLength(7);
        b.HasOne<RunningActivity>().WithMany().HasForeignKey(x=>x.ActivityId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x=>x.ActivityId).IsUnique().HasFilter("ended_at_utc IS NULL").HasDatabaseName("ux_activity_pause_intervals_open");
        b.HasIndex(x=>new{x.ActivityId,x.OpenedSequenceNumber}).IsUnique().HasDatabaseName("ux_activity_pause_intervals_opened_sequence");
    }
}
