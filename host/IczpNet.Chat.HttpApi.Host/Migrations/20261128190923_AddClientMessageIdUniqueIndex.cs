using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IczpNet.Chat.Migrations
{
    /// <inheritdoc />
    public partial class AddClientMessageIdUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UX_Chat_Message_SenderUnit_ClientMsgId",
                table: "Chat_Message",
                columns: new[] { "SenderSessionUnitId", "ClientMessageId" },
                unique: true,
                filter: "[SenderSessionUnitId] IS NOT NULL AND [ClientMessageId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Chat_Message_SenderUnit_ClientMsgId",
                table: "Chat_Message");
        }
    }
}
