using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLocationStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Sites become the top level of Locations. The table is renamed, not recreated, so every site keeps its ID
            // and its controllers stay attached.
            migrationBuilder.DropForeignKey(name: "FK_Scps_Sites_SiteId", table: "Scps");
            migrationBuilder.DropIndex(name: "IX_Sites_Code", table: "Sites");
            migrationBuilder.DropIndex(name: "IX_Sites_Name", table: "Sites");
            migrationBuilder.DropPrimaryKey(name: "PK_Sites", table: "Sites");
            migrationBuilder.RenameTable(name: "Sites", newName: "Locations");
            migrationBuilder.AddPrimaryKey(name: "PK_Locations", table: "Locations", column: "Id");

            migrationBuilder.CreateTable(
                name: "Organizations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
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
                    table.PrimaryKey("PK_Organizations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SecurityLevels",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Rank = table.Column<int>(type: "int", nullable: false),
                    ReviewMonths = table.Column<int>(type: "int", nullable: true),
                    OwnerMustApprove = table.Column<bool>(type: "bit", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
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
                    table.PrimaryKey("PK_SecurityLevels", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_Code",
                table: "Organizations",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_Name",
                table: "Organizations",
                column: "Name",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_SecurityLevels_Code",
                table: "SecurityLevels",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_SecurityLevels_Name",
                table: "SecurityLevels",
                column: "Name",
                unique: true,
                filter: "[IsDeleted] = 0");

            // Level stays nullable until the existing rows are filled in.
            migrationBuilder.AddColumn<int>(name: "Level", table: "Locations", type: "int", nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "OrganizationId", table: "Locations", type: "uniqueidentifier", nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "ParentId", table: "Locations", type: "uniqueidentifier", nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "SiteId", table: "Locations", type: "uniqueidentifier", nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "SecurityLevelId", table: "Locations", type: "uniqueidentifier", nullable: true);
            migrationBuilder.AddColumn<string>(name: "City", table: "Locations", type: "nvarchar(100)", maxLength: 100, nullable: true);

            // Starting values the user can rename. The organization is added only when there are sites that need one.
            migrationBuilder.Sql(
                """
                INSERT INTO [SecurityLevels] ([Id], [Code], [Name], [Rank], [ReviewMonths], [OwnerMustApprove], [CreatedAtUtc])
                VALUES ('5F0C1B52-7C0E-4E0B-9D0B-3B1E6C4A0001', N'GEN', N'General', 1, 12, 0, TODATETIMEOFFSET(SYSUTCDATETIME(), 0)),
                       ('5F0C1B52-7C0E-4E0B-9D0B-3B1E6C4A0002', N'RES', N'Restricted', 2, NULL, 1, TODATETIMEOFFSET(SYSUTCDATETIME(), 0));
                """);
            migrationBuilder.Sql(
                """
                INSERT INTO [Organizations] ([Id], [Code], [Name], [CreatedAtUtc])
                SELECT '5F0C1B52-7C0E-4E0B-9D0B-3B1E6C4A0011', N'SANS', N'SANS', TODATETIMEOFFSET(SYSUTCDATETIME(), 0)
                WHERE EXISTS (SELECT 1 FROM [Locations]);
                """);
            migrationBuilder.Sql(
                "UPDATE [Locations] SET [Level] = 1, [OrganizationId] = '5F0C1B52-7C0E-4E0B-9D0B-3B1E6C4A0011';");

            migrationBuilder.AlterColumn<int>(
                name: "Level",
                table: "Locations",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Locations_Level",
                table: "Locations",
                sql: "([Level] = 1 AND [OrganizationId] IS NOT NULL AND [ParentId] IS NULL AND [SiteId] IS NULL) OR ([Level] IN (2, 3, 4) AND [OrganizationId] IS NULL AND [ParentId] IS NOT NULL AND [SiteId] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Locations_OrganizationId_Code",
                table: "Locations",
                columns: new[] { "OrganizationId", "Code" },
                unique: true,
                filter: "[IsDeleted] = 0 AND [OrganizationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Locations_OrganizationId_Name",
                table: "Locations",
                columns: new[] { "OrganizationId", "Name" },
                unique: true,
                filter: "[IsDeleted] = 0 AND [OrganizationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Locations_ParentId_Code",
                table: "Locations",
                columns: new[] { "ParentId", "Code" },
                unique: true,
                filter: "[IsDeleted] = 0 AND [ParentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Locations_ParentId_Name",
                table: "Locations",
                columns: new[] { "ParentId", "Name" },
                unique: true,
                filter: "[IsDeleted] = 0 AND [ParentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Locations_SecurityLevelId",
                table: "Locations",
                column: "SecurityLevelId");

            migrationBuilder.CreateIndex(
                name: "IX_Locations_SiteId",
                table: "Locations",
                column: "SiteId");

            migrationBuilder.AddForeignKey(
                name: "FK_Locations_Locations_ParentId",
                table: "Locations",
                column: "ParentId",
                principalTable: "Locations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Locations_Locations_SiteId",
                table: "Locations",
                column: "SiteId",
                principalTable: "Locations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Locations_Organizations_OrganizationId",
                table: "Locations",
                column: "OrganizationId",
                principalTable: "Organizations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Locations_SecurityLevels_SecurityLevelId",
                table: "Locations",
                column: "SecurityLevelId",
                principalTable: "SecurityLevels",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddColumn<Guid>(
                name: "InstalledInId",
                table: "Scps",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Scps_InstalledInId",
                table: "Scps",
                column: "InstalledInId");

            migrationBuilder.AddForeignKey(
                name: "FK_Scps_Locations_InstalledInId",
                table: "Scps",
                column: "InstalledInId",
                principalTable: "Locations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Scps_Locations_SiteId",
                table: "Scps",
                column: "SiteId",
                principalTable: "Locations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Buildings, areas and rooms have no place in the old table and are lost. Fails when two organizations
            // use the same site code or name: those were unique everywhere before.
            migrationBuilder.DropForeignKey(name: "FK_Scps_Locations_InstalledInId", table: "Scps");
            migrationBuilder.DropForeignKey(name: "FK_Scps_Locations_SiteId", table: "Scps");
            migrationBuilder.DropIndex(name: "IX_Scps_InstalledInId", table: "Scps");
            migrationBuilder.DropColumn(name: "InstalledInId", table: "Scps");

            migrationBuilder.DropForeignKey(name: "FK_Locations_Locations_ParentId", table: "Locations");
            migrationBuilder.DropForeignKey(name: "FK_Locations_Locations_SiteId", table: "Locations");
            migrationBuilder.DropForeignKey(name: "FK_Locations_Organizations_OrganizationId", table: "Locations");
            migrationBuilder.DropForeignKey(name: "FK_Locations_SecurityLevels_SecurityLevelId", table: "Locations");
            migrationBuilder.DropCheckConstraint(name: "CK_Locations_Level", table: "Locations");
            migrationBuilder.DropIndex(name: "IX_Locations_OrganizationId_Code", table: "Locations");
            migrationBuilder.DropIndex(name: "IX_Locations_OrganizationId_Name", table: "Locations");
            migrationBuilder.DropIndex(name: "IX_Locations_ParentId_Code", table: "Locations");
            migrationBuilder.DropIndex(name: "IX_Locations_ParentId_Name", table: "Locations");
            migrationBuilder.DropIndex(name: "IX_Locations_SecurityLevelId", table: "Locations");
            migrationBuilder.DropIndex(name: "IX_Locations_SiteId", table: "Locations");

            migrationBuilder.Sql("DELETE FROM [Locations] WHERE [Level] <> 1;");
            migrationBuilder.DropColumn(name: "Level", table: "Locations");
            migrationBuilder.DropColumn(name: "OrganizationId", table: "Locations");
            migrationBuilder.DropColumn(name: "ParentId", table: "Locations");
            migrationBuilder.DropColumn(name: "SiteId", table: "Locations");
            migrationBuilder.DropColumn(name: "SecurityLevelId", table: "Locations");
            migrationBuilder.DropColumn(name: "City", table: "Locations");
            migrationBuilder.DropTable(name: "Organizations");
            migrationBuilder.DropTable(name: "SecurityLevels");

            migrationBuilder.DropPrimaryKey(name: "PK_Locations", table: "Locations");
            migrationBuilder.RenameTable(name: "Locations", newName: "Sites");
            migrationBuilder.AddPrimaryKey(name: "PK_Sites", table: "Sites", column: "Id");
            migrationBuilder.CreateIndex(name: "IX_Sites_Code", table: "Sites", column: "Code", unique: true, filter: "[IsDeleted] = 0");
            migrationBuilder.CreateIndex(name: "IX_Sites_Name", table: "Sites", column: "Name", unique: true, filter: "[IsDeleted] = 0");
            migrationBuilder.AddForeignKey(
                name: "FK_Scps_Sites_SiteId",
                table: "Scps",
                column: "SiteId",
                principalTable: "Sites",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
