using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAthleteProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "athletes");

            migrationBuilder.CreateTable(
                name: "athletes",
                schema: "athletes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    identity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    username = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false, collation: "C"),
                    display_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    height_cm = table.Column<decimal>(type: "numeric", nullable: true),
                    weight_kg = table.Column<decimal>(type: "numeric", nullable: true),
                    preferred_distance_unit = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_athletes", x => x.id);
                    table.CheckConstraint("ck_athletes_display_name", "char_length(display_name) BETWEEN 2 AND 60 AND char_length(btrim(display_name)) > 0");
                    table.CheckConstraint("ck_athletes_distance_unit", "preferred_distance_unit IN ('Kilometers','Miles')");
                    table.CheckConstraint("ck_athletes_height", "height_cm IS NULL OR (height_cm BETWEEN 80 AND 250 AND scale(height_cm) <= 2)");
                    table.CheckConstraint("ck_athletes_nonempty_ids", "id <> '00000000-0000-0000-0000-000000000000'::uuid AND identity_id <> '00000000-0000-0000-0000-000000000000'::uuid AND version <> '00000000-0000-0000-0000-000000000000'::uuid");
                    table.CheckConstraint("ck_athletes_reserved_username", "username NOT IN ('admin','administrator','support','pace','system','official','root')");
                    table.CheckConstraint("ck_athletes_timestamps", "updated_at_utc >= created_at_utc");
                    table.CheckConstraint("ck_athletes_username", "username ~ '^[a-z][a-z0-9_.]{2,23}$'");
                    table.CheckConstraint("ck_athletes_weight", "weight_kg IS NULL OR (weight_kg BETWEEN 20 AND 350 AND scale(weight_kg) <= 2)");
                    table.ForeignKey(
                        name: "FK_athletes_users_identity_id",
                        column: x => x.identity_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_athletes_identity_id",
                schema: "athletes",
                table: "athletes",
                column: "identity_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_athletes_username",
                schema: "athletes",
                table: "athletes",
                column: "username",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "athletes",
                schema: "athletes");
        }
    }
}
