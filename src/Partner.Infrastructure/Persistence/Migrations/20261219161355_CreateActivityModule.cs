using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Partner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CreateActivityModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "activities",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CategoryId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Format = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Timezone = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Area = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PrivateJoinDetails = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    JoinPolicy = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Capacity = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_activities_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "activity_participations",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActivityId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    JoinedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activity_participations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_activity_participations_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_activity_participations_activities_ActivityId",
                        column: x => x.ActivityId,
                        principalSchema: "partner",
                        principalTable: "activities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_activities_City_StartsAt",
                schema: "partner",
                table: "activities",
                columns: new[] { "City", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_activities_OwnerId_Status_StartsAt",
                schema: "partner",
                table: "activities",
                columns: new[] { "OwnerId", "Status", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_activities_Status_StartsAt_CategoryId",
                schema: "partner",
                table: "activities",
                columns: new[] { "Status", "StartsAt", "CategoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_activity_participations_ActivityId_Status_JoinedAt",
                schema: "partner",
                table: "activity_participations",
                columns: new[] { "ActivityId", "Status", "JoinedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_activity_participations_ActivityId_UserId",
                schema: "partner",
                table: "activity_participations",
                columns: new[] { "ActivityId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_activity_participations_UserId_Status_JoinedAt",
                schema: "partner",
                table: "activity_participations",
                columns: new[] { "UserId", "Status", "JoinedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "activity_participations",
                schema: "partner");

            migrationBuilder.DropTable(
                name: "activities",
                schema: "partner");

        }
    }
}
