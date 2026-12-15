using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IczpNet.Chat.Migrations
{
    /// <inheritdoc />
    public partial class RemovePendingMessageWrite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Chat_PendingMessageWrite");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Chat_PendingMessageWrite",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    ClientMessageId = table.Column<string>(type: "nvarchar(26)", maxLength: 26, nullable: false),
                    Payload = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SenderSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionSeq = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_PendingMessageWrite", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_PendingMessageWrite_SenderSessionUnitId_ClientMessageId",
                table: "Chat_PendingMessageWrite",
                columns: new[] { "SenderSessionUnitId", "ClientMessageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_PendingMessageWrite_SessionId_SessionSeq",
                table: "Chat_PendingMessageWrite",
                columns: new[] { "SessionId", "SessionSeq" },
                unique: true);
        }
    }
}
