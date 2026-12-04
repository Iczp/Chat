using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IczpNet.Chat.Migrations
{
    /// <inheritdoc />
    public partial class AddCallRecording : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RecordingNextAttemptAtUtc",
                table: "Chat_CallWebhookEvent",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecordingPayload",
                table: "Chat_CallWebhookEvent",
                type: "nvarchar(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Chat_CallRecording",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CallId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomEpoch = table.Column<int>(type: "int", nullable: false),
                    RoomName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    RoomSid = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Mode = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    EgressId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Bucket = table.Column<string>(type: "nvarchar(63)", maxLength: 63, nullable: false),
                    ObjectKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: true),
                    DurationMilliseconds = table.Column<long>(type: "bigint", nullable: true),
                    MaxDurationSeconds = table.Column<int>(type: "int", nullable: false),
                    RetentionDays = table.Column<int>(type: "int", nullable: false),
                    RoomCloseGraceSeconds = table.Column<int>(type: "int", nullable: false),
                    NoticeVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StartDeadlineAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StopRequestedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DispatchedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LeaseUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LeaseToken = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PublishingSuspendedParticipantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    LastEgressUpdateNs = table.Column<long>(type: "bigint", nullable: false),
                    FailureCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallRecording", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_CallRecording_Chat_CallRecord_CallId",
                        column: x => x.CallId,
                        principalTable: "Chat_CallRecord",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_CallRecordingConsent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CallId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomEpoch = table.Column<int>(type: "int", nullable: false),
                    CallParticipantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Decision = table.Column<int>(type: "int", nullable: false),
                    NoticeVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallRecordingConsent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_CallRecordingConsent_Chat_CallParticipant_CallParticipantId",
                        column: x => x.CallParticipantId,
                        principalTable: "Chat_CallParticipant",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallWebhookEvent_RecordingNextAttemptAtUtc_Id",
                table: "Chat_CallWebhookEvent",
                columns: new[] { "RecordingNextAttemptAtUtc", "Id" },
                filter: "[RecordingNextAttemptAtUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecording_Bucket_ObjectKey",
                table: "Chat_CallRecording",
                columns: new[] { "Bucket", "ObjectKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecording_CallId_RoomEpoch",
                table: "Chat_CallRecording",
                columns: new[] { "CallId", "RoomEpoch" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecording_EgressId",
                table: "Chat_CallRecording",
                column: "EgressId",
                unique: true,
                filter: "[EgressId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecording_NextAttemptAtUtc_Id",
                table: "Chat_CallRecording",
                columns: new[] { "NextAttemptAtUtc", "Id" },
                filter: "[NextAttemptAtUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecording_Status_ExpiresAtUtc_Id",
                table: "Chat_CallRecording",
                columns: new[] { "Status", "ExpiresAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingConsent_CallId_RoomEpoch_CallParticipantId_DecidedAtUtc",
                table: "Chat_CallRecordingConsent",
                columns: new[] { "CallId", "RoomEpoch", "CallParticipantId", "DecidedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingConsent_CallId_RoomEpoch_CallParticipantId_RequestId",
                table: "Chat_CallRecordingConsent",
                columns: new[] { "CallId", "RoomEpoch", "CallParticipantId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingConsent_CallParticipantId",
                table: "Chat_CallRecordingConsent",
                column: "CallParticipantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Chat_CallRecording");

            migrationBuilder.DropTable(
                name: "Chat_CallRecordingConsent");

            migrationBuilder.DropIndex(
                name: "IX_Chat_CallWebhookEvent_RecordingNextAttemptAtUtc_Id",
                table: "Chat_CallWebhookEvent");

            migrationBuilder.DropColumn(
                name: "RecordingNextAttemptAtUtc",
                table: "Chat_CallWebhookEvent");

            migrationBuilder.DropColumn(
                name: "RecordingPayload",
                table: "Chat_CallWebhookEvent");
        }
    }
}
