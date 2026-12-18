using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FullDriverCommandFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AssignmentFlags",
                table: "GatewayDriverStates",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "IpServerChannelType",
                table: "GatewayDriverStates",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MaxChannels",
                table: "GatewayDriverStates",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "AssignmentFlags",
                table: "GatewayDriverSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "ChannelSaved",
                table: "GatewayDriverSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IdAssignmentSaved",
                table: "GatewayDriverSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "IpServerChannelType",
                table: "GatewayDriverSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MaxChannels",
                table: "GatewayDriverSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "SystemSaved",
                table: "GatewayDriverSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Existing rows: one number was sent for both nPorts and nScps, and IP Server channels used cType 4. The *Saved
            // flags stay 0: the forms have new fields, so a user checks and saves each command once.
            migrationBuilder.Sql("EXEC(N'UPDATE GatewayDriverStates SET MaxChannels = MaxControllers, IpServerChannelType = 4');");
            migrationBuilder.Sql("EXEC(N'UPDATE GatewayDriverSettings SET MaxChannels = MaxControllers, IpServerChannelType = 4');");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GatewayDriverSettings_MaxChannels",
                table: "GatewayDriverSettings",
                sql: "[MaxChannels] BETWEEN 1 AND 1024");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_GatewayDriverSettings_MaxChannels",
                table: "GatewayDriverSettings");

            migrationBuilder.DropColumn(
                name: "AssignmentFlags",
                table: "GatewayDriverStates");

            migrationBuilder.DropColumn(
                name: "IpServerChannelType",
                table: "GatewayDriverStates");

            migrationBuilder.DropColumn(
                name: "MaxChannels",
                table: "GatewayDriverStates");

            migrationBuilder.DropColumn(
                name: "AssignmentFlags",
                table: "GatewayDriverSettings");

            migrationBuilder.DropColumn(
                name: "ChannelSaved",
                table: "GatewayDriverSettings");

            migrationBuilder.DropColumn(
                name: "IdAssignmentSaved",
                table: "GatewayDriverSettings");

            migrationBuilder.DropColumn(
                name: "IpServerChannelType",
                table: "GatewayDriverSettings");

            migrationBuilder.DropColumn(
                name: "MaxChannels",
                table: "GatewayDriverSettings");

            migrationBuilder.DropColumn(
                name: "SystemSaved",
                table: "GatewayDriverSettings");
        }
    }
}
