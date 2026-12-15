using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPendingIpServerControllers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PendingScps_SerialNumber",
                table: "PendingScps");

            migrationBuilder.AlterColumn<int>(
                name: "SerialNumber",
                table: "PendingScps",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "ConnectionMode",
                table: "PendingScps",
                type: "int",
                nullable: false,
                defaultValue: 1);   // existing rows called in: IP Client

            migrationBuilder.AddColumn<string>(
                name: "IpAddress",
                table: "PendingScps",
                type: "nvarchar(253)",
                maxLength: 253,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsConnecting",
                table: "PendingScps",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LastConnectionError",
                table: "PendingScps",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Port",
                table: "PendingScps",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PendingScps_SerialNumber",
                table: "PendingScps",
                column: "SerialNumber",
                unique: true,
                filter: "[SerialNumber] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PendingScps_SerialNumber",
                table: "PendingScps");

            migrationBuilder.DropColumn(
                name: "ConnectionMode",
                table: "PendingScps");

            migrationBuilder.DropColumn(
                name: "IpAddress",
                table: "PendingScps");

            migrationBuilder.DropColumn(
                name: "IsConnecting",
                table: "PendingScps");

            migrationBuilder.DropColumn(
                name: "LastConnectionError",
                table: "PendingScps");

            migrationBuilder.DropColumn(
                name: "Port",
                table: "PendingScps");

            migrationBuilder.AlterColumn<int>(
                name: "SerialNumber",
                table: "PendingScps",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PendingScps_SerialNumber",
                table: "PendingScps",
                column: "SerialNumber",
                unique: true);
        }
    }
}
