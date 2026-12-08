using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pace.Domain.Activities;
namespace Pace.Infrastructure.Persistence.Configurations;

public sealed class RunningActivityConfiguration:IEntityTypeConfiguration<RunningActivity>
{
    public void Configure(EntityTypeBuilder<RunningActivity> b)
    {
        b.ToTable("running_activities","activities",t=>
        {
            t.HasCheckConstraint("ck_running_activities_ids","id <> '00000000-0000-0000-0000-000000000000'::uuid AND athlete_id <> '00000000-0000-0000-0000-000000000000'::uuid AND version <> '00000000-0000-0000-0000-000000000000'::uuid");
            t.HasCheckConstraint("ck_running_activities_status","status IN ('InProgress','Paused','Processing','Completed','Discarded')");
            t.HasCheckConstraint("ck_running_activities_sequence","last_sequence_number >= 1");
            t.HasCheckConstraint("ck_running_activities_occurrences","last_occurred_at_utc >= started_at_utc");
            t.HasCheckConstraint("ck_running_activities_terminal_times","((status IN ('Processing','Completed')) = (finished_at_utc IS NOT NULL)) AND ((status = 'Discarded') = (discarded_at_utc IS NOT NULL)) AND (finished_at_utc IS NULL OR finished_at_utc >= started_at_utc) AND (discarded_at_utc IS NULL OR discarded_at_utc >= started_at_utc)");
            t.HasCheckConstraint("ck_running_activities_open_pause","((status = 'Paused') = (open_pause_id IS NOT NULL)) AND ((open_pause_id IS NULL) = (open_pause_started_at_utc IS NULL)) AND (open_pause_id IS NULL OR (open_pause_id <> '00000000-0000-0000-0000-000000000000'::uuid AND open_pause_started_at_utc >= started_at_utc AND open_pause_started_at_utc <= last_occurred_at_utc))");
            t.HasCheckConstraint("ck_running_activities_durations","elapsed_time_seconds >= 0 AND moving_time_seconds >= 0 AND total_paused_seconds >= 0 AND closed_paused_microseconds >= 0 AND total_paused_seconds <= elapsed_time_seconds AND moving_time_seconds = elapsed_time_seconds - total_paused_seconds");
        });
        b.HasKey(x=>x.Id).HasName("pk_running_activities");b.Property(x=>x.Id).ValueGeneratedNever();
        foreach(var property in b.Metadata.GetProperties())b.Property(property.Name).HasColumnName(Snake(property.Name));
        b.Property(x=>x.Status).HasConversion<string>().HasMaxLength(10);
        b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x=>x.AthleteId).IsUnique().HasDatabaseName("ux_running_activities_nonterminal_athlete").HasFilter("status IN ('InProgress','Paused')");
        b.HasIndex(x=>new{x.AthleteId,x.StartedAtUtc,x.Id}).IsDescending(false,true,true).HasDatabaseName("ix_running_activities_history");
        b.HasIndex(x=>new{x.AthleteId,x.Status,x.StartedAtUtc,x.Id}).IsDescending(false,false,true,true).HasDatabaseName("ix_running_activities_status_history");
    }
    internal static string Snake(string value)=>System.Text.RegularExpressions.Regex.Replace(value,"([a-z0-9])([A-Z])","$1_$2").ToLowerInvariant();
}
