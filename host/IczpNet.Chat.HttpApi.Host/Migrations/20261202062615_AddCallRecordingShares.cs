using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IczpNet.Chat.Migrations
{
    /// <inheritdoc />
    public partial class AddCallRecordingShares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Chat_CallRecordingShare",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CallRecordingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeliveryAttempts = table.Column<int>(type: "int", nullable: false),
                    DeliveryError = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallRecordingShare", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_CallRecordingShare_Chat_CallRecording_CallRecordingId",
                        column: x => x.CallRecordingId,
                        principalTable: "Chat_CallRecording",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingShare_CallRecordingId_CreatedAtUtc_Id",
                table: "Chat_CallRecordingShare",
                columns: new[] { "CallRecordingId", "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingShare_NextAttemptAtUtc_Id",
                table: "Chat_CallRecordingShare",
                columns: new[] { "NextAttemptAtUtc", "Id" },
                filter: "[NextAttemptAtUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingShare_RecipientSessionUnitId_RevokedAtUtc_Id",
                table: "Chat_CallRecordingShare",
                columns: new[] { "RecipientSessionUnitId", "RevokedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingShare_SenderUserId_RequestId",
                table: "Chat_CallRecordingShare",
                columns: new[] { "SenderUserId", "RequestId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Chat_CallRecordingShare");
        }
    }
}
