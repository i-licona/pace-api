using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pace.Infrastructure.Tracking.Persistence;
namespace Pace.Infrastructure.Persistence.Configurations.Tracking;

public sealed class TrackBatchPointConfiguration : IEntityTypeConfiguration<TrackBatchPointRow>
{
    public void Configure(EntityTypeBuilder<TrackBatchPointRow> b)
    {
        b.ToTable("track_batch_points", "tracking", t =>
        {
            t.HasCheckConstraint("ck_track_batch_points_ids_sequence", "activity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND batch_id <> '00000000-0000-0000-0000-000000000000'::uuid AND sequence_number > 0");
        });
        b.HasKey(x => new { x.ActivityId, x.BatchId, x.SequenceNumber }).HasName("pk_track_batch_points");
        foreach (var property in b.Metadata.GetProperties())
            b.Property(property.Name).HasColumnName(Snake(property.Name));
        b.HasOne<TrackBatchRow>().WithMany().HasForeignKey(x => new { x.ActivityId, x.BatchId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TrackPointRow>().WithMany().HasForeignKey(x => new { x.ActivityId, x.SequenceNumber }).OnDelete(DeleteBehavior.Restrict);
    }
    private static string Snake(string name) => string.Concat(name.Select((c, i) =>
        i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}
