using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pace.Infrastructure.Tracking.Persistence;
namespace Pace.Infrastructure.Persistence.Configurations.Tracking;

public sealed class TrackUploadConfiguration : IEntityTypeConfiguration<TrackUploadRow>
{
    public void Configure(EntityTypeBuilder<TrackUploadRow> b)
    {
        b.ToTable("track_uploads", "tracking", t =>
        {
            t.HasCheckConstraint("ck_track_uploads_id_version", "activity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND version <> '00000000-0000-0000-0000-000000000000'::uuid");
            t.HasCheckConstraint("ck_track_uploads_status", "status IN ('Receiving','Completed')");
            t.HasCheckConstraint("ck_track_uploads_counts", "received_point_count >= 0 AND highest_received_sequence >= received_point_count AND ((received_point_count = 0) = (highest_received_sequence = 0))");
            t.HasCheckConstraint("ck_track_uploads_reception", "((received_point_count = 0) = (last_received_at_utc IS NULL))");
            t.HasCheckConstraint("ck_track_uploads_completion", "(status = 'Receiving' AND completed_at_utc IS NULL AND completion_operation_id IS NULL AND expected_point_count IS NULL AND last_sequence_number IS NULL AND completion_semantic_version IS NULL AND completion_outcome_version IS NULL AND final_started_at_utc IS NULL AND final_finished_at_utc IS NULL AND final_tolerance_seconds IS NULL) OR (status = 'Completed' AND completed_at_utc IS NOT NULL AND completion_operation_id IS NOT NULL AND completion_operation_id <> '00000000-0000-0000-0000-000000000000'::uuid AND expected_point_count IS NOT NULL AND last_sequence_number IS NOT NULL AND expected_point_count = last_sequence_number AND expected_point_count = received_point_count AND expected_point_count = highest_received_sequence AND completion_semantic_version IS NOT NULL AND completion_semantic_version = 1 AND completion_outcome_version IS NOT NULL AND completion_outcome_version = 1 AND final_started_at_utc IS NOT NULL AND final_finished_at_utc IS NOT NULL AND final_finished_at_utc >= final_started_at_utc AND final_tolerance_seconds IS NOT NULL AND final_tolerance_seconds = 5)");
        });
        b.HasKey(x => x.ActivityId).HasName("pk_track_uploads");
        foreach (var property in b.Metadata.GetProperties())
            b.Property(property.Name).HasColumnName(Snake(property.Name));
        b.Property(x => x.Status).HasMaxLength(9);
        b.Property(x => x.ActivityId).ValueGeneratedNever();
        b.Property(x => x.Version).IsConcurrencyToken().ValueGeneratedNever();
    }
    private static string Snake(string name) => string.Concat(name.Select((c, i) =>
        i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}
