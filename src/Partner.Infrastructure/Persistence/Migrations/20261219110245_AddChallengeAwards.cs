using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Partner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChallengeAwards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "challenge_awards",
                schema: "partner",
                columns: table => new
                {
                    ParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                    AwardedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challenge_awards", x => x.ParticipantId);
                    table.ForeignKey(
                        name: "FK_challenge_awards_challenge_participants_ParticipantId",
                        column: x => x.ParticipantId,
                        principalSchema: "partner",
                        principalTable: "challenge_participants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
            migrationBuilder.Sql("""
                INSERT INTO partner.challenge_awards ("ParticipantId", "AwardedAt")
                SELECT p."Id", MAX(e."RecordedAt")
                FROM partner.challenge_participants p
                JOIN partner.challenges c ON c."Id" = p."ChallengeId"
                JOIN partner.challenge_progress e ON e."ChallengeId" = p."ChallengeId" AND e."UserId" = p."UserId"
                WHERE p."Status" = 'Accepted' AND c."Status" <> 'Cancelled'
                GROUP BY p."Id", c."TargetValue"
                HAVING SUM(e."Value") >= c."TargetValue"
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "challenge_awards",
                schema: "partner");
        }
    }
}
