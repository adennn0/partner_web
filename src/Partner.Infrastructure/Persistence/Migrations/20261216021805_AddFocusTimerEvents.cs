using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Partner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFocusTimerEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "focus_timer_events",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CommandId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PayloadVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_focus_timer_events", x => x.Id);
                    table.CheckConstraint("ck_focus_timer_events_payload_version", "\"PayloadVersion\" > 0");
                    table.ForeignKey(
                        name: "FK_focus_timer_events_focus_room_participants_ParticipantId",
                        column: x => x.ParticipantId,
                        principalSchema: "partner",
                        principalTable: "focus_room_participants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_focus_timer_events_ParticipantId_CommandId",
                schema: "partner",
                table: "focus_timer_events",
                columns: new[] { "ParticipantId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_focus_timer_events_ParticipantId_OccurredAt_Id",
                schema: "partner",
                table: "focus_timer_events",
                columns: new[] { "ParticipantId", "OccurredAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "focus_timer_events",
                schema: "partner");
        }
    }
}
