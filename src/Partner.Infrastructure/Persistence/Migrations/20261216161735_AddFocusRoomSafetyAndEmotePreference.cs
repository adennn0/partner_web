using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Partner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFocusRoomSafetyAndEmotePreference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ReceiveFocusEmotes",
                schema: "partner",
                table: "user_preferences",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RemovedAt",
                schema: "partner",
                table: "focus_room_participants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RemovedByUserId",
                schema: "partner",
                table: "focus_room_participants",
                type: "character varying(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "focus_room_reports",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReporterId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    TargetMessageId = table.Column<long>(type: "bigint", nullable: true),
                    TargetUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    Reason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Details = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ReviewedById = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    Decision = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_focus_room_reports", x => x.Id);
                    table.CheckConstraint("ck_focus_room_reports_target", "((\"TargetMessageId\" IS NOT NULL AND \"TargetUserId\" IS NULL) OR (\"TargetMessageId\" IS NULL AND \"TargetUserId\" IS NOT NULL))");
                    table.ForeignKey(
                        name: "FK_focus_room_reports_AspNetUsers_ReporterId",
                        column: x => x.ReporterId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_focus_room_reports_AspNetUsers_ReviewedById",
                        column: x => x.ReviewedById,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_focus_room_reports_AspNetUsers_TargetUserId",
                        column: x => x.TargetUserId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_focus_room_reports_focus_room_messages_TargetMessageId",
                        column: x => x.TargetMessageId,
                        principalSchema: "partner",
                        principalTable: "focus_room_messages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_focus_room_reports_focus_room_sessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "partner",
                        principalTable: "focus_room_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_focus_room_reports_focus_rooms_RoomId",
                        column: x => x.RoomId,
                        principalSchema: "partner",
                        principalTable: "focus_rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_participants_RemovedByUserId",
                schema: "partner",
                table: "focus_room_participants",
                column: "RemovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_reports_ReporterId_SessionId_TargetUserId",
                schema: "partner",
                table: "focus_room_reports",
                columns: new[] { "ReporterId", "SessionId", "TargetUserId" },
                unique: true,
                filter: "\"TargetUserId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_reports_ReporterId_TargetMessageId",
                schema: "partner",
                table: "focus_room_reports",
                columns: new[] { "ReporterId", "TargetMessageId" },
                unique: true,
                filter: "\"TargetMessageId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_reports_ReviewedById",
                schema: "partner",
                table: "focus_room_reports",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_reports_RoomId_Status_CreatedAt",
                schema: "partner",
                table: "focus_room_reports",
                columns: new[] { "RoomId", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_reports_SessionId",
                schema: "partner",
                table: "focus_room_reports",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_reports_TargetMessageId",
                schema: "partner",
                table: "focus_room_reports",
                column: "TargetMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_reports_TargetUserId",
                schema: "partner",
                table: "focus_room_reports",
                column: "TargetUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_focus_room_participants_AspNetUsers_RemovedByUserId",
                schema: "partner",
                table: "focus_room_participants",
                column: "RemovedByUserId",
                principalSchema: "partner",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_focus_room_participants_AspNetUsers_RemovedByUserId",
                schema: "partner",
                table: "focus_room_participants");

            migrationBuilder.DropTable(
                name: "focus_room_reports",
                schema: "partner");

            migrationBuilder.DropIndex(
                name: "IX_focus_room_participants_RemovedByUserId",
                schema: "partner",
                table: "focus_room_participants");

            migrationBuilder.DropColumn(
                name: "ReceiveFocusEmotes",
                schema: "partner",
                table: "user_preferences");

            migrationBuilder.DropColumn(
                name: "RemovedAt",
                schema: "partner",
                table: "focus_room_participants");

            migrationBuilder.DropColumn(
                name: "RemovedByUserId",
                schema: "partner",
                table: "focus_room_participants");
        }
    }
}
