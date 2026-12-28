using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Partner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMatchingAvailability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AvailabilityDays",
                schema: "partner",
                table: "match_preferences",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "AvailabilityEndHour",
                schema: "partner",
                table: "match_preferences",
                type: "integer",
                nullable: false,
                defaultValue: 17);

            migrationBuilder.AddColumn<int>(
                name: "AvailabilityStartHour",
                schema: "partner",
                table: "match_preferences",
                type: "integer",
                nullable: false,
                defaultValue: 9);

            migrationBuilder.AddColumn<string>(
                name: "DesiredLevel",
                schema: "partner",
                table: "match_preferences",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Any");

            migrationBuilder.AddColumn<string>(
                name: "Level",
                schema: "partner",
                table: "match_preferences",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Unspecified");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AvailabilityDays",
                schema: "partner",
                table: "match_preferences");

            migrationBuilder.DropColumn(
                name: "AvailabilityEndHour",
                schema: "partner",
                table: "match_preferences");

            migrationBuilder.DropColumn(
                name: "AvailabilityStartHour",
                schema: "partner",
                table: "match_preferences");

            migrationBuilder.DropColumn(
                name: "DesiredLevel",
                schema: "partner",
                table: "match_preferences");

            migrationBuilder.DropColumn(
                name: "Level",
                schema: "partner",
                table: "match_preferences");
        }
    }
}
