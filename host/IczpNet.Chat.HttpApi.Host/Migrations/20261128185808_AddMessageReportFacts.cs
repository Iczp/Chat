using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IczpNet.Chat.Migrations
{
    /// <inheritdoc />
    public partial class AddMessageReportFacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "AppliedThroughBatchId",
                table: "Chat_MessageReportMonth",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "AppliedThroughBatchId",
                table: "Chat_MessageReportHour",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "AppliedThroughBatchId",
                table: "Chat_MessageReportDay",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "Chat_MessageReportFact",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    ReportType = table.Column<int>(type: "int", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageType = table.Column<int>(type: "int", nullable: false),
                    DateBucket = table.Column<long>(type: "bigint", nullable: false),
                    Delta = table.Column<long>(type: "bigint", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AppliedBatchId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_MessageReportFact", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportFact_AppliedBatchId_Id",
                table: "Chat_MessageReportFact",
                columns: new[] { "AppliedBatchId", "Id" },
                filter: "[AppliedBatchId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportFact_MessageId_ReportType",
                table: "Chat_MessageReportFact",
                columns: new[] { "MessageId", "ReportType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportFact_ReportType_AppliedBatchId_DateBucket_SessionId_MessageType",
                table: "Chat_MessageReportFact",
                columns: new[] { "ReportType", "AppliedBatchId", "DateBucket", "SessionId", "MessageType" },
                filter: "[AppliedBatchId] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Chat_MessageReportFact");

            migrationBuilder.DropColumn(
                name: "AppliedThroughBatchId",
                table: "Chat_MessageReportMonth");

            migrationBuilder.DropColumn(
                name: "AppliedThroughBatchId",
                table: "Chat_MessageReportHour");

            migrationBuilder.DropColumn(
                name: "AppliedThroughBatchId",
                table: "Chat_MessageReportDay");
        }
    }
}
