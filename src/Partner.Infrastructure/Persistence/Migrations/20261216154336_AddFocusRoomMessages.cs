using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Partner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFocusRoomMessages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "focus_room_messages",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    SenderId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    RecipientId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Content = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_focus_room_messages", x => x.Id);
                    table.CheckConstraint("ck_focus_room_messages_payload", "((\"Kind\" = 'Chat' AND \"RecipientId\" IS NULL AND char_length(btrim(\"Content\")) BETWEEN 1 AND 1000) OR (\"Kind\" = 'Emote' AND \"RecipientId\" IS NOT NULL AND \"SenderId\" <> \"RecipientId\" AND \"Content\" IN ('keep-up','you-got-this','nice-work')))");
                    table.ForeignKey(
                        name: "FK_focus_room_messages_AspNetUsers_RecipientId",
                        column: x => x.RecipientId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_focus_room_messages_AspNetUsers_SenderId",
                        column: x => x.SenderId,
                        principalSchema: "partner",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_focus_room_messages_focus_room_sessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "partner",
                        principalTable: "focus_room_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_messages_RecipientId",
                schema: "partner",
                table: "focus_room_messages",
                column: "RecipientId");

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_messages_SenderId_CreatedAt",
                schema: "partner",
                table: "focus_room_messages",
                columns: new[] { "SenderId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_messages_SessionId_Id",
                schema: "partner",
                table: "focus_room_messages",
                columns: new[] { "SessionId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "focus_room_messages",
                schema: "partner");
        }
    }
}
