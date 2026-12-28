using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Partner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChallenges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "challenges",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "character varying(800)", maxLength: 800, nullable: true),
                    GoalId = table.Column<Guid>(type: "uuid", nullable: true),
                    Type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Timezone = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AllowLateJoin = table.Column<bool>(type: "boolean", nullable: false),
                    Visibility = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challenges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_challenges_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_challenges_goals_GoalId",
                        column: x => x.GoalId,
                        principalSchema: "partner",
                        principalTable: "goals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "challenge_participants",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ChallengeId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    InvitedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    JoinedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LeftAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ParticipationStartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ParticipationEndsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challenge_participants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_challenge_participants_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_challenge_participants_challenges_ChallengeId",
                        column: x => x.ChallengeId,
                        principalSchema: "partner",
                        principalTable: "challenges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "challenge_progress",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ChallengeId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Value = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                    Note = table.Column<string>(type: "character varying(280)", maxLength: 280, nullable: true),
                    SourceKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challenge_progress", x => x.Id);
                    table.ForeignKey(
                        name: "FK_challenge_progress_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_challenge_progress_challenges_ChallengeId",
                        column: x => x.ChallengeId,
                        principalSchema: "partner",
                        principalTable: "challenges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_challenge_participants_ChallengeId_UserId",
                schema: "partner",
                table: "challenge_participants",
                columns: new[] { "ChallengeId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_challenge_participants_UserId_Status_JoinedAt",
                schema: "partner",
                table: "challenge_participants",
                columns: new[] { "UserId", "Status", "JoinedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_challenge_progress_ChallengeId_UserId_RecordedAt",
                schema: "partner",
                table: "challenge_progress",
                columns: new[] { "ChallengeId", "UserId", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_challenge_progress_ChallengeId_UserId_SourceKey",
                schema: "partner",
                table: "challenge_progress",
                columns: new[] { "ChallengeId", "UserId", "SourceKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_challenge_progress_UserId",
                schema: "partner",
                table: "challenge_progress",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_challenges_CreatedBy_Status_StartsAt",
                schema: "partner",
                table: "challenges",
                columns: new[] { "CreatedBy", "Status", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_challenges_GoalId",
                schema: "partner",
                table: "challenges",
                column: "GoalId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "challenge_participants",
                schema: "partner");

            migrationBuilder.DropTable(
                name: "challenge_progress",
                schema: "partner");

            migrationBuilder.DropTable(
                name: "challenges",
                schema: "partner");
        }
    }
}
