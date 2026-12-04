using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IczpNet.Chat.Migrations
{
    /// <inheritdoc />
    public partial class AddCallRecordingPlaybackGrant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Chat_CallRecordingPlaybackGrant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CallRecordingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IssuedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallRecordingPlaybackGrant", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_CallRecordingPlaybackGrant_Chat_CallRecording_CallRecordingId",
                        column: x => x.CallRecordingId,
                        principalTable: "Chat_CallRecording",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingPlaybackGrant_CallRecordingId_IssuedAtUtc",
                table: "Chat_CallRecordingPlaybackGrant",
                columns: new[] { "CallRecordingId", "IssuedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Chat_CallRecordingPlaybackGrant");
        }
    }
}
