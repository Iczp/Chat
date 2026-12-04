using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IczpNet.Chat.Migrations
{
    /// <inheritdoc />
    public partial class AddGroupCallRecordingAndHost : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Chat_CallRecording_CallId_RoomEpoch",
                table: "Chat_CallRecording");

            migrationBuilder.AddColumn<int>(
                name: "RecordingSeq",
                table: "Chat_CallRecordingConsent",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RecordingSeq",
                table: "Chat_CallRecording",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "HostUnitId",
                table: "Chat_CallRecord",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecording_CallId_RoomEpoch_RecordingSeq",
                table: "Chat_CallRecording",
                columns: new[] { "CallId", "RoomEpoch", "RecordingSeq" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Chat_CallRecording_CallId_RoomEpoch_RecordingSeq",
                table: "Chat_CallRecording");

            migrationBuilder.DropColumn(
                name: "RecordingSeq",
                table: "Chat_CallRecordingConsent");

            migrationBuilder.DropColumn(
                name: "RecordingSeq",
                table: "Chat_CallRecording");

            migrationBuilder.DropColumn(
                name: "HostUnitId",
                table: "Chat_CallRecord");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecording_CallId_RoomEpoch",
                table: "Chat_CallRecording",
                columns: new[] { "CallId", "RoomEpoch" },
                unique: true);
        }
    }
}
