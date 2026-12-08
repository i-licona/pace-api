using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace Pace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGpsTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "tracking");

            migrationBuilder.CreateTable(
                name: "track_uploads",
                schema: "tracking",
                columns: table => new
                {
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                    received_point_count = table.Column<long>(type: "bigint", nullable: false),
                    highest_received_sequence = table.Column<long>(type: "bigint", nullable: false),
                    last_received_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completion_operation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    expected_point_count = table.Column<long>(type: "bigint", nullable: true),
                    last_sequence_number = table.Column<long>(type: "bigint", nullable: true),
                    completion_semantic_version = table.Column<short>(type: "smallint", nullable: true),
                    completion_outcome_version = table.Column<short>(type: "smallint", nullable: true),
                    final_started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    final_finished_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    final_tolerance_seconds = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_track_uploads", x => x.activity_id);
                    table.CheckConstraint("ck_track_uploads_completion", "(status = 'Receiving' AND completed_at_utc IS NULL AND completion_operation_id IS NULL AND expected_point_count IS NULL AND last_sequence_number IS NULL AND completion_semantic_version IS NULL AND completion_outcome_version IS NULL AND final_started_at_utc IS NULL AND final_finished_at_utc IS NULL AND final_tolerance_seconds IS NULL) OR (status = 'Completed' AND completed_at_utc IS NOT NULL AND completion_operation_id IS NOT NULL AND completion_operation_id <> '00000000-0000-0000-0000-000000000000'::uuid AND expected_point_count IS NOT NULL AND last_sequence_number IS NOT NULL AND expected_point_count = last_sequence_number AND expected_point_count = received_point_count AND expected_point_count = highest_received_sequence AND completion_semantic_version IS NOT NULL AND completion_semantic_version = 1 AND completion_outcome_version IS NOT NULL AND completion_outcome_version = 1 AND final_started_at_utc IS NOT NULL AND final_finished_at_utc IS NOT NULL AND final_finished_at_utc >= final_started_at_utc AND final_tolerance_seconds IS NOT NULL AND final_tolerance_seconds = 5)");
                    table.CheckConstraint("ck_track_uploads_counts", "received_point_count >= 0 AND highest_received_sequence >= received_point_count AND ((received_point_count = 0) = (highest_received_sequence = 0))");
                    table.CheckConstraint("ck_track_uploads_id_version", "activity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND version <> '00000000-0000-0000-0000-000000000000'::uuid");
                    table.CheckConstraint("ck_track_uploads_reception", "((received_point_count = 0) = (last_received_at_utc IS NULL))");
                    table.CheckConstraint("ck_track_uploads_status", "status IN ('Receiving','Completed')");
                });

            migrationBuilder.CreateTable(
                name: "track_batches",
                schema: "tracking",
                columns: table => new
                {
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    point_count = table.Column<int>(type: "integer", nullable: false),
                    first_sequence_number = table.Column<long>(type: "bigint", nullable: false),
                    last_sequence_number = table.Column<long>(type: "bigint", nullable: false),
                    received_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    semantic_contract_version = table.Column<short>(type: "smallint", nullable: false),
                    outcome_contract_version = table.Column<short>(type: "smallint", nullable: false),
                    status = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_track_batches", x => new { x.activity_id, x.batch_id });
                    table.CheckConstraint("ck_track_batches_count_range", "point_count BETWEEN 1 AND 100 AND first_sequence_number > 0 AND last_sequence_number >= first_sequence_number");
                    table.CheckConstraint("ck_track_batches_ids", "activity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND batch_id <> '00000000-0000-0000-0000-000000000000'::uuid");
                    table.CheckConstraint("ck_track_batches_versions_status", "semantic_contract_version = 1 AND outcome_contract_version = 1 AND status = 'Accepted'");
                    table.ForeignKey(
                        name: "FK_track_batches_track_uploads_activity_id",
                        column: x => x.activity_id,
                        principalSchema: "tracking",
                        principalTable: "track_uploads",
                        principalColumn: "activity_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "track_missing_ranges",
                schema: "tracking",
                columns: table => new
                {
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_sequence = table.Column<long>(type: "bigint", nullable: false),
                    to_sequence = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_track_missing_ranges", x => new { x.activity_id, x.from_sequence });
                    table.CheckConstraint("ck_track_missing_ranges_bounds", "activity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND from_sequence >= 1 AND to_sequence >= from_sequence");
                    table.ForeignKey(
                        name: "FK_track_missing_ranges_track_uploads_activity_id",
                        column: x => x.activity_id,
                        principalSchema: "tracking",
                        principalTable: "track_uploads",
                        principalColumn: "activity_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "track_points",
                schema: "tracking",
                columns: table => new
                {
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence_number = table.Column<long>(type: "bigint", nullable: false),
                    location = table.Column<Point>(type: "geometry(Point,4326)", nullable: false),
                    altitude_meters = table.Column<double>(type: "double precision", nullable: true),
                    accuracy_meters = table.Column<double>(type: "double precision", nullable: true),
                    speed_meters_per_second = table.Column<double>(type: "double precision", nullable: true),
                    heading_degrees = table.Column<double>(type: "double precision", nullable: true),
                    recorded_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    received_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    first_batch_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_track_points", x => new { x.activity_id, x.sequence_number });
                    table.CheckConstraint("ck_track_points_id_sequence", "activity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND sequence_number > 0 AND first_batch_id <> '00000000-0000-0000-0000-000000000000'::uuid");
                    table.CheckConstraint("ck_track_points_location", "NOT ST_IsEmpty(location) AND ST_NDims(location) = 2 AND ST_SRID(location) = 4326 AND GeometryType(location) = 'POINT' AND ST_X(location) >= -180 AND ST_X(location) <= 180 AND ST_Y(location) >= -90 AND ST_Y(location) <= 90");
                    table.CheckConstraint("ck_track_points_metadata", "(altitude_meters IS NULL OR (altitude_meters > '-Infinity'::double precision AND altitude_meters < 'Infinity'::double precision)) AND (accuracy_meters IS NULL OR (accuracy_meters >= 0 AND accuracy_meters < 'Infinity'::double precision)) AND (speed_meters_per_second IS NULL OR (speed_meters_per_second >= 0 AND speed_meters_per_second < 'Infinity'::double precision)) AND (heading_degrees IS NULL OR (heading_degrees >= 0 AND heading_degrees < 360))");
                    table.ForeignKey(
                        name: "FK_track_points_track_batches_activity_id_first_batch_id",
                        columns: x => new { x.activity_id, x.first_batch_id },
                        principalSchema: "tracking",
                        principalTable: "track_batches",
                        principalColumns: new[] { "activity_id", "batch_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_track_points_track_uploads_activity_id",
                        column: x => x.activity_id,
                        principalSchema: "tracking",
                        principalTable: "track_uploads",
                        principalColumn: "activity_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "track_batch_points",
                schema: "tracking",
                columns: table => new
                {
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence_number = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_track_batch_points", x => new { x.activity_id, x.batch_id, x.sequence_number });
                    table.CheckConstraint("ck_track_batch_points_ids_sequence", "activity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND batch_id <> '00000000-0000-0000-0000-000000000000'::uuid AND sequence_number > 0");
                    table.ForeignKey(
                        name: "FK_track_batch_points_track_batches_activity_id_batch_id",
                        columns: x => new { x.activity_id, x.batch_id },
                        principalSchema: "tracking",
                        principalTable: "track_batches",
                        principalColumns: new[] { "activity_id", "batch_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_track_batch_points_track_points_activity_id_sequence_number",
                        columns: x => new { x.activity_id, x.sequence_number },
                        principalSchema: "tracking",
                        principalTable: "track_points",
                        principalColumns: new[] { "activity_id", "sequence_number" },
                        onDelete: ReferentialAction.Restrict);
                });


            migrationBuilder.CreateIndex(
                name: "IX_track_batch_points_activity_id_sequence_number",
                schema: "tracking", table: "track_batch_points", columns: new[] { "activity_id", "sequence_number" });
            migrationBuilder.CreateIndex(
                name: "IX_track_points_activity_id_first_batch_id",
                schema: "tracking", table: "track_points", columns: new[] { "activity_id", "first_batch_id" });

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "track_batch_points",
                schema: "tracking");

            migrationBuilder.DropTable(
                name: "track_missing_ranges",
                schema: "tracking");

            migrationBuilder.DropTable(
                name: "track_points",
                schema: "tracking");

            migrationBuilder.DropTable(
                name: "track_batches",
                schema: "tracking");

            migrationBuilder.DropTable(
                name: "track_uploads",
                schema: "tracking");
        }
    }
}
