using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pace.Infrastructure.Tracking.Persistence;
namespace Pace.Infrastructure.Persistence.Configurations.Tracking;

public sealed class TrackMissingRangeConfiguration : IEntityTypeConfiguration<TrackMissingRangeRow>
{
    public void Configure(EntityTypeBuilder<TrackMissingRangeRow> b)
    {
        b.ToTable("track_missing_ranges", "tracking", t =>
        {
            t.HasCheckConstraint("ck_track_missing_ranges_bounds", "activity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND from_sequence >= 1 AND to_sequence >= from_sequence");
        });
        b.HasKey(x => new { x.ActivityId, x.FromSequence }).HasName("pk_track_missing_ranges");
        foreach (var property in b.Metadata.GetProperties())
            b.Property(property.Name).HasColumnName(Snake(property.Name));
        b.HasOne<TrackUploadRow>().WithMany().HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.Restrict);
    }
    private static string Snake(string name) => string.Concat(name.Select((c, i) =>
        i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}
