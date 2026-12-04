using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IczpNet.Chat.Migrations
{
    /// <inheritdoc />
    public partial class AddSessionUnitBadgeWatermarks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "BadgeAppliedSeq",
                table: "Chat_SessionUnitSetting",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "ClearBadgeSessionSeq",
                table: "Chat_SessionUnitSetting",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "CounterVersion",
                table: "Chat_SessionUnitSetting",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BadgeAppliedSeq",
                table: "Chat_SessionUnitSetting");

            migrationBuilder.DropColumn(
                name: "ClearBadgeSessionSeq",
                table: "Chat_SessionUnitSetting");

            migrationBuilder.DropColumn(
                name: "CounterVersion",
                table: "Chat_SessionUnitSetting");
        }
    }
}
