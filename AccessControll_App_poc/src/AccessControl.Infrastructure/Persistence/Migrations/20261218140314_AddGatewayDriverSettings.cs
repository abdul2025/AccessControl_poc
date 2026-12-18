using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGatewayDriverSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AppliedSettingsVersion",
                table: "GatewayDriverStates",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GatewayDriverSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MaxControllers = table.Column<int>(type: "int", nullable: false),
                    IpClientIdRangeLow = table.Column<int>(type: "int", nullable: false),
                    IpClientIdRangeHigh = table.Column<int>(type: "int", nullable: false),
                    ChannelId = table.Column<int>(type: "int", nullable: false),
                    ChannelType = table.Column<int>(type: "int", nullable: false),
                    Port = table.Column<int>(type: "int", nullable: false),
                    ReplyTimeoutMilliseconds = table.Column<int>(type: "int", nullable: false),
                    RetryIntervalMilliseconds = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    SingleRow = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GatewayDriverSettings", x => x.Id);
                    table.CheckConstraint("CK_GatewayDriverSettings_IpClientIdRange", "[IpClientIdRangeLow] >= 10000 AND [IpClientIdRangeHigh] <= 16383 AND [IpClientIdRangeLow] <= [IpClientIdRangeHigh]");
                    table.CheckConstraint("CK_GatewayDriverSettings_MaxControllers", "[MaxControllers] BETWEEN 1 AND 1024");
                    table.CheckConstraint("CK_GatewayDriverSettings_Port", "[Port] BETWEEN 1 AND 32767");
                });

            migrationBuilder.CreateIndex(
                name: "IX_GatewayDriverSettings_SingleRow",
                table: "GatewayDriverSettings",
                column: "SingleRow",
                unique: true,
                filter: "[IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GatewayDriverSettings");

            migrationBuilder.DropColumn(
                name: "AppliedSettingsVersion",
                table: "GatewayDriverStates");
        }
    }
}
