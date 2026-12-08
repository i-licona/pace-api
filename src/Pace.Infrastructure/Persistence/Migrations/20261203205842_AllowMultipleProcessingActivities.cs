using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowMultipleProcessingActivities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_running_activities_nonterminal_athlete",
                schema: "activities",
                table: "running_activities");

            migrationBuilder.CreateIndex(
                name: "ux_running_activities_nonterminal_athlete",
                schema: "activities",
                table: "running_activities",
                column: "athlete_id",
                unique: true,
                filter: "status IN ('InProgress','Paused')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_running_activities_nonterminal_athlete",
                schema: "activities",
                table: "running_activities");

            migrationBuilder.CreateIndex(
                name: "ux_running_activities_nonterminal_athlete",
                schema: "activities",
                table: "running_activities",
                column: "athlete_id",
                unique: true,
                filter: "status IN ('InProgress','Paused','Processing')");
        }
    }
}
