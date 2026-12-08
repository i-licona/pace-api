using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pace.Domain.Activities;
using Pace.Infrastructure.Activities.Persistence;
namespace Pace.Infrastructure.Persistence.Configurations;

public sealed class ActivityLifecycleOperationConfiguration:IEntityTypeConfiguration<ActivityLifecycleOperationRow>
{
    public void Configure(EntityTypeBuilder<ActivityLifecycleOperationRow> b)
    {
        b.ToTable("lifecycle_operations","activities",t=>
        {
            t.HasCheckConstraint("ck_activity_operations_ids","identity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND operation_id <> '00000000-0000-0000-0000-000000000000'::uuid AND version_after <> '00000000-0000-0000-0000-000000000000'::uuid");
            t.HasCheckConstraint("ck_activity_operations_sequence","sequence_number >= 1");
            t.HasCheckConstraint("ck_activity_operations_kind","operation_type IN ('Start','Pause','Resume','Finish','Discard') AND outcome_kind = operation_type");
            t.HasCheckConstraint("ck_activity_operations_contracts","semantic_contract_version = 1 AND outcome_contract_version = 1");
            t.HasCheckConstraint("ck_activity_operations_snapshot","jsonb_typeof(outcome_snapshot) = 'object'");
        });
        b.HasKey(x=>new{x.IdentityId,x.OperationId}).HasName("pk_activity_lifecycle_operations");
        foreach(var p in b.Metadata.GetProperties())b.Property(p.Name).HasColumnName(RunningActivityConfiguration.Snake(p.Name));
        b.Property(x=>x.OperationType).HasMaxLength(7);b.Property(x=>x.OutcomeKind).HasMaxLength(7);
        b.Property(x=>x.OutcomeSnapshot).HasColumnType("jsonb");
        b.HasOne<RunningActivity>().WithMany().HasForeignKey(x=>x.ActivityId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x=>new{x.ActivityId,x.SequenceNumber}).IsUnique().HasDatabaseName("ux_activity_lifecycle_operations_sequence");
    }
}
