using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pace.Infrastructure.Tracking.Persistence;
namespace Pace.Infrastructure.Persistence.Configurations.Tracking;

public sealed class TrackPointConfiguration : IEntityTypeConfiguration<TrackPointRow>
{
    public void Configure(EntityTypeBuilder<TrackPointRow> b)
    {
        b.ToTable("track_points", "tracking", t =>
        {
            t.HasCheckConstraint("ck_track_points_id_sequence", "activity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND sequence_number > 0 AND first_batch_id <> '00000000-0000-0000-0000-000000000000'::uuid");
            t.HasCheckConstraint("ck_track_points_location", "NOT ST_IsEmpty(location) AND ST_NDims(location) = 2 AND ST_SRID(location) = 4326 AND GeometryType(location) = 'POINT' AND ST_X(location) >= -180 AND ST_X(location) <= 180 AND ST_Y(location) >= -90 AND ST_Y(location) <= 90");
            t.HasCheckConstraint("ck_track_points_metadata", "(altitude_meters IS NULL OR (altitude_meters > '-Infinity'::double precision AND altitude_meters < 'Infinity'::double precision)) AND (accuracy_meters IS NULL OR (accuracy_meters >= 0 AND accuracy_meters < 'Infinity'::double precision)) AND (speed_meters_per_second IS NULL OR (speed_meters_per_second >= 0 AND speed_meters_per_second < 'Infinity'::double precision)) AND (heading_degrees IS NULL OR (heading_degrees >= 0 AND heading_degrees < 360))");
        });
        b.HasKey(x => new { x.ActivityId, x.SequenceNumber }).HasName("pk_track_points");
        foreach (var property in b.Metadata.GetProperties())
            b.Property(property.Name).HasColumnName(Snake(property.Name));
        b.Property(x => x.Location).HasColumnType("geometry(Point,4326)").IsRequired();
        b.HasOne<TrackUploadRow>().WithMany().HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TrackBatchRow>().WithMany().HasForeignKey(x => new { x.ActivityId, x.FirstBatchId }).OnDelete(DeleteBehavior.Restrict);
    }
    private static string Snake(string name) => string.Concat(name.Select((c, i) =>
        i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}
