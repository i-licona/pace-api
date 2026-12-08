using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pace.Domain.Identity;
namespace Pace.Infrastructure.Persistence.Configurations;

public sealed class ExternalIdentityConfiguration : IEntityTypeConfiguration<ExternalIdentity>
{
    public void Configure(EntityTypeBuilder<ExternalIdentity> b)
    {
        b.ToTable("external_identities", "identity", t =>
        {
            t.HasCheckConstraint("ck_external_identity_issuer", "char_length(issuer) BETWEEN 1 AND 512");
            t.HasCheckConstraint("ck_external_identity_subject", "char_length(subject) BETWEEN 1 AND 255");
        });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.Issuer).HasColumnName("issuer").HasMaxLength(512).UseCollation("C").IsRequired();
        b.Property(x => x.Subject).HasColumnName("subject").HasMaxLength(255).UseCollation("C").IsRequired();
        b.Property(x => x.LinkedAtUtc).HasColumnName("linked_at_utc");
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.Issuer, x.Subject }).IsUnique().HasDatabaseName("ux_external_identities_issuer_subject");
    }
}
