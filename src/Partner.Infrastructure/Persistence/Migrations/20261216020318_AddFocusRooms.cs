using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Partner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFocusRooms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "focus_rooms",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Title = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Purpose = table.Column<string>(type: "character varying(280)", maxLength: 280, nullable: false),
                    Language = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Capacity = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_focus_rooms", x => x.Id);
                    table.CheckConstraint("ck_focus_rooms_capacity", "\"Capacity\" between 2 and 20");
                    table.ForeignKey(
                        name: "FK_focus_rooms_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "focus_room_sessions",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_focus_room_sessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_focus_room_sessions_focus_rooms_RoomId",
                        column: x => x.RoomId,
                        principalSchema: "partner",
                        principalTable: "focus_rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "focus_room_participants",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    JoinedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LeftAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_focus_room_participants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_focus_room_participants_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_focus_room_participants_focus_room_sessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "partner",
                        principalTable: "focus_room_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_participants_SessionId_JoinedAt",
                schema: "partner",
                table: "focus_room_participants",
                columns: new[] { "SessionId", "JoinedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_participants_SessionId_UserId",
                schema: "partner",
                table: "focus_room_participants",
                columns: new[] { "SessionId", "UserId" },
                unique: true,
                filter: "\"LeftAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_participants_UserId",
                schema: "partner",
                table: "focus_room_participants",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_sessions_RoomId",
                schema: "partner",
                table: "focus_room_sessions",
                column: "RoomId",
                unique: true,
                filter: "\"EndedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_focus_rooms_OwnerId",
                schema: "partner",
                table: "focus_rooms",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_focus_rooms_Status_Language_CreatedAt",
                schema: "partner",
                table: "focus_rooms",
                columns: new[] { "Status", "Language", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "focus_room_participants",
                schema: "partner");

            migrationBuilder.DropTable(
                name: "focus_room_sessions",
                schema: "partner");

            migrationBuilder.DropTable(
                name: "focus_rooms",
                schema: "partner");
        }
    }
}
