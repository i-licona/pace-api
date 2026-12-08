using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pace.Infrastructure.Tracking.Persistence;
namespace Pace.Infrastructure.Persistence.Configurations.Tracking;

public sealed class TrackBatchConfiguration : IEntityTypeConfiguration<TrackBatchRow>
{
    public void Configure(EntityTypeBuilder<TrackBatchRow> b)
    {
        b.ToTable("track_batches", "tracking", t =>
        {
            t.HasCheckConstraint("ck_track_batches_ids", "activity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND batch_id <> '00000000-0000-0000-0000-000000000000'::uuid");
            t.HasCheckConstraint("ck_track_batches_count_range", "point_count BETWEEN 1 AND 100 AND first_sequence_number > 0 AND last_sequence_number >= first_sequence_number");
            t.HasCheckConstraint("ck_track_batches_versions_status", "semantic_contract_version = 1 AND outcome_contract_version = 1 AND status = 'Accepted'");
        });
        b.HasKey(x => new { x.ActivityId, x.BatchId }).HasName("pk_track_batches");
        foreach (var property in b.Metadata.GetProperties())
            b.Property(property.Name).HasColumnName(Snake(property.Name));
        b.Property(x => x.Status).HasMaxLength(8);
        b.HasOne<TrackUploadRow>().WithMany().HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.Restrict);
    }
    private static string Snake(string name) => string.Concat(name.Select((c, i) =>
        i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}
