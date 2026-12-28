using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Partner.Infrastructure.Persistence.Migrations;

public partial class AddCategoryReviewDetails : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "PublishedCategoryId", schema: "partner", table: "goal_category_suggestions", type: "character varying(120)", maxLength: 120, nullable: true);
        migrationBuilder.AddColumn<string>(name: "ReviewNote", schema: "partner", table: "goal_category_suggestions", type: "character varying(500)", maxLength: 500, nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>(name: "ReviewedAt", schema: "partner", table: "goal_category_suggestions", type: "timestamp with time zone", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "PublishedCategoryId", schema: "partner", table: "goal_category_suggestions");
        migrationBuilder.DropColumn(name: "ReviewNote", schema: "partner", table: "goal_category_suggestions");
        migrationBuilder.DropColumn(name: "ReviewedAt", schema: "partner", table: "goal_category_suggestions");
    }
}
