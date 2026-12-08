using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRunningActivities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "activities");

            migrationBuilder.CreateTable(
                name: "running_activities",
                schema: "activities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    discarded_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_occurred_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_sequence_number = table.Column<long>(type: "bigint", nullable: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false),
                    elapsed_time_seconds = table.Column<long>(type: "bigint", nullable: false),
                    moving_time_seconds = table.Column<long>(type: "bigint", nullable: false),
                    total_paused_seconds = table.Column<long>(type: "bigint", nullable: false),
                    closed_paused_microseconds = table.Column<long>(type: "bigint", nullable: false),
                    open_pause_id = table.Column<Guid>(type: "uuid", nullable: true),
                    open_pause_started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_running_activities", x => x.id);
                    table.CheckConstraint("ck_running_activities_durations", "elapsed_time_seconds >= 0 AND moving_time_seconds >= 0 AND total_paused_seconds >= 0 AND closed_paused_microseconds >= 0 AND total_paused_seconds <= elapsed_time_seconds AND moving_time_seconds = elapsed_time_seconds - total_paused_seconds");
                    table.CheckConstraint("ck_running_activities_ids", "id <> '00000000-0000-0000-0000-000000000000'::uuid AND athlete_id <> '00000000-0000-0000-0000-000000000000'::uuid AND version <> '00000000-0000-0000-0000-000000000000'::uuid");
                    table.CheckConstraint("ck_running_activities_occurrences", "last_occurred_at_utc >= started_at_utc");
                    table.CheckConstraint("ck_running_activities_open_pause", "((status = 'Paused') = (open_pause_id IS NOT NULL)) AND ((open_pause_id IS NULL) = (open_pause_started_at_utc IS NULL)) AND (open_pause_id IS NULL OR (open_pause_id <> '00000000-0000-0000-0000-000000000000'::uuid AND open_pause_started_at_utc >= started_at_utc AND open_pause_started_at_utc <= last_occurred_at_utc))");
                    table.CheckConstraint("ck_running_activities_sequence", "last_sequence_number >= 1");
                    table.CheckConstraint("ck_running_activities_status", "status IN ('InProgress','Paused','Processing','Completed','Discarded')");
                    table.CheckConstraint("ck_running_activities_terminal_times", "((status IN ('Processing','Completed')) = (finished_at_utc IS NOT NULL)) AND ((status = 'Discarded') = (discarded_at_utc IS NOT NULL)) AND (finished_at_utc IS NULL OR finished_at_utc >= started_at_utc) AND (discarded_at_utc IS NULL OR discarded_at_utc >= started_at_utc)");
                });

            migrationBuilder.CreateTable(
                name: "lifecycle_operations",
                schema: "activities",
                columns: table => new
                {
                    identity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence_number = table.Column<long>(type: "bigint", nullable: false),
                    operation_type = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    occurred_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    received_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    semantic_contract_version = table.Column<short>(type: "smallint", nullable: false),
                    long_gap_detected = table.Column<bool>(type: "boolean", nullable: false),
                    outcome_contract_version = table.Column<short>(type: "smallint", nullable: false),
                    outcome_kind = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    outcome_snapshot = table.Column<string>(type: "jsonb", nullable: false),
                    version_after = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_activity_lifecycle_operations", x => new { x.identity_id, x.operation_id });
                    table.CheckConstraint("ck_activity_operations_contracts", "semantic_contract_version = 1 AND outcome_contract_version = 1");
                    table.CheckConstraint("ck_activity_operations_ids", "identity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND operation_id <> '00000000-0000-0000-0000-000000000000'::uuid AND version_after <> '00000000-0000-0000-0000-000000000000'::uuid");
                    table.CheckConstraint("ck_activity_operations_kind", "operation_type IN ('Start','Pause','Resume','Finish','Discard') AND outcome_kind = operation_type");
                    table.CheckConstraint("ck_activity_operations_sequence", "sequence_number >= 1");
                    table.CheckConstraint("ck_activity_operations_snapshot", "jsonb_typeof(outcome_snapshot) = 'object'");
                    table.ForeignKey(
                        name: "FK_lifecycle_operations_running_activities_activity_id",
                        column: x => x.activity_id,
                        principalSchema: "activities",
                        principalTable: "running_activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "pause_intervals",
                schema: "activities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    opened_sequence_number = table.Column<long>(type: "bigint", nullable: false),
                    closed_sequence_number = table.Column<long>(type: "bigint", nullable: true),
                    closed_by = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_activity_pause_intervals", x => x.id);
                    table.CheckConstraint("ck_activity_pause_close", "opened_sequence_number > 1 AND ((ended_at_utc IS NULL) = (closed_sequence_number IS NULL)) AND ((ended_at_utc IS NULL) = (closed_by IS NULL)) AND (closed_sequence_number IS NULL OR closed_sequence_number > opened_sequence_number) AND (closed_by IS NULL OR closed_by IN ('Resume','Finish','Discard'))");
                    table.CheckConstraint("ck_activity_pause_ids", "id <> '00000000-0000-0000-0000-000000000000'::uuid");
                    table.CheckConstraint("ck_activity_pause_interval", "ended_at_utc IS NULL OR ended_at_utc >= started_at_utc");
                    table.ForeignKey(
                        name: "FK_pause_intervals_running_activities_activity_id",
                        column: x => x.activity_id,
                        principalSchema: "activities",
                        principalTable: "running_activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_activity_lifecycle_operations_sequence",
                schema: "activities",
                table: "lifecycle_operations",
                columns: new[] { "activity_id", "sequence_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_activity_pause_intervals_open",
                schema: "activities",
                table: "pause_intervals",
                column: "activity_id",
                unique: true,
                filter: "ended_at_utc IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_activity_pause_intervals_opened_sequence",
                schema: "activities",
                table: "pause_intervals",
                columns: new[] { "activity_id", "opened_sequence_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_running_activities_history",
                schema: "activities",
                table: "running_activities",
                columns: new[] { "athlete_id", "started_at_utc", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "ix_running_activities_status_history",
                schema: "activities",
                table: "running_activities",
                columns: new[] { "athlete_id", "status", "started_at_utc", "id" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "ux_running_activities_nonterminal_athlete",
                schema: "activities",
                table: "running_activities",
                column: "athlete_id",
                unique: true,
                filter: "status IN ('InProgress','Paused','Processing')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lifecycle_operations",
                schema: "activities");

            migrationBuilder.DropTable(
                name: "pause_intervals",
                schema: "activities");

            migrationBuilder.DropTable(
                name: "running_activities",
                schema: "activities");
        }
    }
}
