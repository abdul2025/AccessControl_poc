using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSimulatedCardRead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "CardBitCount",
                table: "ControllerCommands",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "CardFacilityCode",
                table: "ControllerCommands",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "CardFormatNumber",
                table: "ControllerCommands",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "CardIssueCode",
                table: "ControllerCommands",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "CardNumber",
                table: "ControllerCommands",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CardRawHex",
                table: "ControllerCommands",
                type: "varchar(100)",
                unicode: false,
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CardBitCount",
                table: "ControllerCommands");

            migrationBuilder.DropColumn(
                name: "CardFacilityCode",
                table: "ControllerCommands");

            migrationBuilder.DropColumn(
                name: "CardFormatNumber",
                table: "ControllerCommands");

            migrationBuilder.DropColumn(
                name: "CardIssueCode",
                table: "ControllerCommands");

            migrationBuilder.DropColumn(
                name: "CardNumber",
                table: "ControllerCommands");

            migrationBuilder.DropColumn(
                name: "CardRawHex",
                table: "ControllerCommands");
        }
    }
}
