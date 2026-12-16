using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccessPointLocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "InstalledInId",
                table: "SioPanels",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CountsForAttendance",
                table: "Doors",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ExitMeaning",
                table: "Doors",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FromId",
                table: "Doors",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LeadsToId",
                table: "Doors",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<short>(
                name: "LeadsToOrder",
                table: "Doors",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Purpose",
                table: "Doors",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Existing access points lead to their controller's site from outside until someone edits them (plan §8, L2).
            // Those of deleted controllers get no number, so they never reserve a generated name.
            migrationBuilder.Sql(
                """
                UPDATE door
                SET LeadsToId = scp.SiteId,
                    Purpose = 3,
                    ExitMeaning = CASE WHEN door.ExitReaderId IS NULL THEN NULL ELSE 1 END
                FROM Doors AS door
                INNER JOIN Scps AS scp ON scp.Id = door.ScpId;

                WITH numbered AS (
                    SELECT door.LeadsToOrder,
                           ROW_NUMBER() OVER (PARTITION BY door.LeadsToId ORDER BY scp.ScpNumber, door.Number) AS NewOrder
                    FROM Doors AS door
                    INNER JOIN Scps AS scp ON scp.Id = door.ScpId
                    WHERE scp.IsDeleted = 0
                )
                UPDATE numbered SET LeadsToOrder = NewOrder;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_SioPanels_InstalledInId",
                table: "SioPanels",
                column: "InstalledInId");

            migrationBuilder.CreateIndex(
                name: "IX_Doors_FromId",
                table: "Doors",
                column: "FromId");

            migrationBuilder.CreateIndex(
                name: "IX_Doors_LeadsToId_LeadsToOrder",
                table: "Doors",
                columns: new[] { "LeadsToId", "LeadsToOrder" },
                unique: true,
                filter: "[LeadsToOrder] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Doors_Locations_FromId",
                table: "Doors",
                column: "FromId",
                principalTable: "Locations",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Doors_Locations_LeadsToId",
                table: "Doors",
                column: "LeadsToId",
                principalTable: "Locations",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_SioPanels_Locations_InstalledInId",
                table: "SioPanels",
                column: "InstalledInId",
                principalTable: "Locations",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Doors_Locations_FromId",
                table: "Doors");

            migrationBuilder.DropForeignKey(
                name: "FK_Doors_Locations_LeadsToId",
                table: "Doors");

            migrationBuilder.DropForeignKey(
                name: "FK_SioPanels_Locations_InstalledInId",
                table: "SioPanels");

            migrationBuilder.DropIndex(
                name: "IX_SioPanels_InstalledInId",
                table: "SioPanels");

            migrationBuilder.DropIndex(
                name: "IX_Doors_FromId",
                table: "Doors");

            migrationBuilder.DropIndex(
                name: "IX_Doors_LeadsToId_LeadsToOrder",
                table: "Doors");

            migrationBuilder.DropColumn(
                name: "InstalledInId",
                table: "SioPanels");

            migrationBuilder.DropColumn(
                name: "CountsForAttendance",
                table: "Doors");

            migrationBuilder.DropColumn(
                name: "ExitMeaning",
                table: "Doors");

            migrationBuilder.DropColumn(
                name: "FromId",
                table: "Doors");

            migrationBuilder.DropColumn(
                name: "LeadsToId",
                table: "Doors");

            migrationBuilder.DropColumn(
                name: "LeadsToOrder",
                table: "Doors");

            migrationBuilder.DropColumn(
                name: "Purpose",
                table: "Doors");
        }
    }
}
