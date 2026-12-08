using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDriverSdkVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SdkDriverFileVersion",
                table: "GatewayDriverStates",
                type: "varchar(40)",
                unicode: false,
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SdkDriverPath",
                table: "GatewayDriverStates",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SdkDriverProductVersion",
                table: "GatewayDriverStates",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SdkVersion",
                table: "GatewayDriverStates",
                type: "varchar(40)",
                unicode: false,
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SdkWrapperAssemblyVersion",
                table: "GatewayDriverStates",
                type: "varchar(40)",
                unicode: false,
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SdkWrapperFileVersion",
                table: "GatewayDriverStates",
                type: "varchar(40)",
                unicode: false,
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SdkWrapperPath",
                table: "GatewayDriverStates",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SdkDriverFileVersion",
                table: "GatewayDriverStates");

            migrationBuilder.DropColumn(
                name: "SdkDriverPath",
                table: "GatewayDriverStates");

            migrationBuilder.DropColumn(
                name: "SdkDriverProductVersion",
                table: "GatewayDriverStates");

            migrationBuilder.DropColumn(
                name: "SdkVersion",
                table: "GatewayDriverStates");

            migrationBuilder.DropColumn(
                name: "SdkWrapperAssemblyVersion",
                table: "GatewayDriverStates");

            migrationBuilder.DropColumn(
                name: "SdkWrapperFileVersion",
                table: "GatewayDriverStates");

            migrationBuilder.DropColumn(
                name: "SdkWrapperPath",
                table: "GatewayDriverStates");
        }
    }
}
