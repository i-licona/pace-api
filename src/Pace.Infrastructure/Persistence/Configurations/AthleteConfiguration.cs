using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pace.Domain.Athletes;
using Pace.Domain.Identity;
namespace Pace.Infrastructure.Persistence.Configurations;

public sealed class AthleteConfiguration : IEntityTypeConfiguration<Athlete>
{
    public void Configure(EntityTypeBuilder<Athlete> b)
    {
        b.ToTable("athletes", "athletes", t =>
        {
            t.HasCheckConstraint("ck_athletes_username", "username ~ '^[a-z][a-z0-9_.]{2,23}$'");
            t.HasCheckConstraint("ck_athletes_reserved_username", "username NOT IN ('admin','administrator','support','pace','system','official','root')");
            t.HasCheckConstraint("ck_athletes_display_name", "char_length(display_name) BETWEEN 2 AND 60 AND char_length(btrim(display_name)) > 0");
            t.HasCheckConstraint("ck_athletes_height", "height_cm IS NULL OR (height_cm BETWEEN 80 AND 250 AND scale(height_cm) <= 2)");
            t.HasCheckConstraint("ck_athletes_weight", "weight_kg IS NULL OR (weight_kg BETWEEN 20 AND 350 AND scale(weight_kg) <= 2)");
            t.HasCheckConstraint("ck_athletes_distance_unit", "preferred_distance_unit IN ('Kilometers','Miles')");
            t.HasCheckConstraint("ck_athletes_timestamps", "updated_at_utc >= created_at_utc");
            t.HasCheckConstraint("ck_athletes_nonempty_ids", "id <> '00000000-0000-0000-0000-000000000000'::uuid AND identity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND version <> '00000000-0000-0000-0000-000000000000'::uuid");
        });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.IdentityId).HasColumnName("identity_id");
        b.HasIndex(x => x.IdentityId).IsUnique().HasDatabaseName("ux_athletes_identity_id");
        b.HasOne<User>().WithMany().HasForeignKey(x => x.IdentityId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Username).HasColumnName("username").HasConversion(x => x.Value, x => new Username(x)).HasMaxLength(24).UseCollation("C").IsRequired();
        b.HasIndex(x => x.Username).IsUnique().HasDatabaseName("ux_athletes_username");
        b.Property(x => x.DisplayName).HasColumnName("display_name").HasConversion(x => x.Value, x => new DisplayName(x)).HasMaxLength(60).IsRequired();
        b.Property(x => x.HeightCm).HasColumnName("height_cm").HasColumnType("numeric");
        b.Property(x => x.WeightKg).HasColumnName("weight_kg").HasColumnType("numeric");
        b.Property(x => x.PreferredDistanceUnit).HasColumnName("preferred_distance_unit").HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken().ValueGeneratedNever();
    }
}
