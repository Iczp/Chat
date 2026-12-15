using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IczpNet.Chat.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSnowflakeNodeLease : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Chat_SnowflakeNodeLease");

            migrationBuilder.CreateTable(
                name: "Chat_PendingMessageWrite",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionSeq = table.Column<long>(type: "bigint", nullable: false),
                    SenderSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientMessageId = table.Column<string>(type: "nvarchar(26)", maxLength: 26, nullable: false),
                    Payload = table.Column<string>(type: "nvarchar(max)", nullable: false)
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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Chat_PendingMessageWrite");

            migrationBuilder.CreateTable(
                name: "Chat_SnowflakeNodeLease",
                columns: table => new
                {
                    WorkerId = table.Column<int>(type: "int", nullable: false),
                    IsReleased = table.Column<bool>(type: "bit", nullable: false),
                    LastHeartbeatUtcMs = table.Column<long>(type: "bigint", nullable: false),
                    LeaseEpoch = table.Column<long>(type: "bigint", nullable: false),
                    OwnerInstance = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    ReservedUntilUtcMs = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SnowflakeNodeLease", x => x.WorkerId);
                });
        }
    }
}
