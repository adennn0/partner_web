using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Partner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFocusRoomMessageOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "focus_room_message_outbox",
                schema: "partner",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    QueuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_focus_room_message_outbox", x => x.Id);
                    table.ForeignKey(
                        name: "FK_focus_room_message_outbox_focus_room_messages_MessageId",
                        column: x => x.MessageId,
                        principalSchema: "partner",
                        principalTable: "focus_room_messages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_focus_room_message_outbox_focus_room_sessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "partner",
                        principalTable: "focus_room_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_message_outbox_MessageId",
                schema: "partner",
                table: "focus_room_message_outbox",
                column: "MessageId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_message_outbox_PublishedAt_NextAttemptAt_Id",
                schema: "partner",
                table: "focus_room_message_outbox",
                columns: new[] { "PublishedAt", "NextAttemptAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_focus_room_message_outbox_SessionId",
                schema: "partner",
                table: "focus_room_message_outbox",
                column: "SessionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "focus_room_message_outbox",
                schema: "partner");
        }
    }
}
