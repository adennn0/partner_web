using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Partner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddConnect : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS partner.focus_room_mutes (
                    "UserId" character varying(450) NOT NULL,
                    "RoomId" uuid NOT NULL,
                    "MutedAt" timestamp with time zone NOT NULL,
                    CONSTRAINT "PK_focus_room_mutes" PRIMARY KEY ("UserId", "RoomId"),
                    CONSTRAINT "FK_focus_room_mutes_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES partner."AspNetUsers" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_focus_room_mutes_focus_rooms_RoomId" FOREIGN KEY ("RoomId") REFERENCES partner.focus_rooms ("Id") ON DELETE CASCADE
                );
                CREATE INDEX IF NOT EXISTS "IX_focus_room_mutes_RoomId" ON partner.focus_room_mutes ("RoomId");
                """);

            migrationBuilder.CreateTable(
                name: "work_requests",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RequesterUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    RecipientUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Message = table.Column<string>(type: "character varying(280)", maxLength: 280, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_requests", x => x.Id);
                    table.CheckConstraint("ck_work_requests_distinct_users", "\"RequesterUserId\" <> \"RecipientUserId\"");
                    table.ForeignKey(
                        name: "FK_work_requests_AspNetUsers_RecipientUserId",
                        column: x => x.RecipientUserId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_work_requests_AspNetUsers_RequesterUserId",
                        column: x => x.RequesterUserId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "connections",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserLowId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    UserHighId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    SourceRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    AcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_connections", x => x.Id);
                    table.CheckConstraint("ck_connections_distinct_users", "\"UserLowId\" < \"UserHighId\"");
                    table.ForeignKey(
                        name: "FK_connections_AspNetUsers_UserHighId",
                        column: x => x.UserHighId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_connections_AspNetUsers_UserLowId",
                        column: x => x.UserLowId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_connections_work_requests_SourceRequestId",
                        column: x => x.SourceRequestId,
                        principalSchema: "partner",
                        principalTable: "work_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "direct_conversations",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_direct_conversations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_direct_conversations_connections_ConnectionId",
                        column: x => x.ConnectionId,
                        principalSchema: "partner",
                        principalTable: "connections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_connections_SourceRequestId",
                schema: "partner",
                table: "connections",
                column: "SourceRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_connections_UserHighId",
                schema: "partner",
                table: "connections",
                column: "UserHighId");

            migrationBuilder.CreateIndex(
                name: "IX_connections_UserLowId_UserHighId_Status",
                schema: "partner",
                table: "connections",
                columns: new[] { "UserLowId", "UserHighId", "Status" },
                unique: true,
                filter: "\"Status\" = 'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_direct_conversations_ConnectionId",
                schema: "partner",
                table: "direct_conversations",
                column: "ConnectionId",
                unique: true);

            // The table predates this migration in databases that applied the original mute migration.

            migrationBuilder.CreateIndex(
                name: "IX_work_requests_RecipientUserId_Status_CreatedAt",
                schema: "partner",
                table: "work_requests",
                columns: new[] { "RecipientUserId", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_work_requests_RequesterUserId_Status_CreatedAt",
                schema: "partner",
                table: "work_requests",
                columns: new[] { "RequesterUserId", "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "direct_conversations",
                schema: "partner");

            migrationBuilder.DropTable(
                name: "connections",
                schema: "partner");

            migrationBuilder.DropTable(
                name: "work_requests",
                schema: "partner");
        }
    }
}
