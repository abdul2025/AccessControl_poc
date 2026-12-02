using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPendingScpReportDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CardCapacity",
                table: "PendingScps",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "CardsStored",
                table: "PendingScps",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<double>(
                name: "ClockOffsetSeconds",
                table: "PendingScps",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "DeviceVersion",
                table: "PendingScps",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DipSwitchesAtPowerUp",
                table: "PendingScps",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DipSwitchesCurrent",
                table: "PendingScps",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TlsStatus",
                table: "PendingScps",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CardCapacity",
                table: "PendingScps");

            migrationBuilder.DropColumn(
                name: "CardsStored",
                table: "PendingScps");

            migrationBuilder.DropColumn(
                name: "ClockOffsetSeconds",
                table: "PendingScps");

            migrationBuilder.DropColumn(
                name: "DeviceVersion",
                table: "PendingScps");

            migrationBuilder.DropColumn(
                name: "DipSwitchesAtPowerUp",
                table: "PendingScps");

            migrationBuilder.DropColumn(
                name: "DipSwitchesCurrent",
                table: "PendingScps");

            migrationBuilder.DropColumn(
                name: "TlsStatus",
                table: "PendingScps");
        }
    }
}
