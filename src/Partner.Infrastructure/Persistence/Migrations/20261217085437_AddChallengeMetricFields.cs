using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Partner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChallengeMetricFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MetricUnit",
                schema: "partner",
                table: "challenges",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "TargetValue",
                schema: "partner",
                table: "challenges",
                type: "numeric(14,3)",
                precision: 14,
                scale: 3,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MetricUnit",
                schema: "partner",
                table: "challenges");

            migrationBuilder.DropColumn(
                name: "TargetValue",
                schema: "partner",
                table: "challenges");
        }
    }
}
