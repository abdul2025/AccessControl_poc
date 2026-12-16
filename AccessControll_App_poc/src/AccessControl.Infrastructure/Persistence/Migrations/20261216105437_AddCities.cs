using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CityId",
                table: "Locations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Cities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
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
                    table.PrimaryKey("PK_Cities", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Locations_CityId",
                table: "Locations",
                column: "CityId");

            // City was free text on the site. Each distinct text becomes one city: code = its first three letters, or a
            // number where two cities would share them. Codes and names can be changed afterwards.
            migrationBuilder.Sql(
                """
                WITH [Names] AS (
                    SELECT MIN(LTRIM(RTRIM([City]))) AS [Name]
                    FROM [Locations]
                    WHERE LTRIM(RTRIM([City])) <> N''
                    GROUP BY LTRIM(RTRIM([City]))
                ), [Coded] AS (
                    SELECT [Name],
                           UPPER(LEFT([Name], 3)) AS [Short],
                           COUNT(*) OVER (PARTITION BY LEFT([Name], 3)) AS [Same],
                           ROW_NUMBER() OVER (PARTITION BY LEFT([Name], 3) ORDER BY [Name]) AS [Number]
                    FROM [Names]
                )
                INSERT INTO [Cities] ([Id], [Code], [Name], [CreatedAtUtc])
                SELECT NEWID(), CASE WHEN [Same] = 1 THEN [Short] ELSE CONCAT([Short], N'-', [Number]) END, [Name],
                       TODATETIMEOFFSET(SYSUTCDATETIME(), 0)
                FROM [Coded];
                """);
            migrationBuilder.Sql(
                """
                UPDATE [location] SET [CityId] = [city].[Id]
                FROM [Locations] AS [location]
                JOIN [Cities] AS [city] ON [city].[Name] = LTRIM(RTRIM([location].[City]));
                """);
            migrationBuilder.DropColumn(name: "City", table: "Locations");

            migrationBuilder.CreateIndex(
                name: "IX_Cities_Code",
                table: "Cities",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Cities_Name",
                table: "Cities",
                column: "Name",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.AddForeignKey(
                name: "FK_Locations_Cities_CityId",
                table: "Locations",
                column: "CityId",
                principalTable: "Cities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "City", table: "Locations", type: "nvarchar(100)", maxLength: 100, nullable: true);
            migrationBuilder.Sql(
                "UPDATE [location] SET [City] = LEFT([city].[Name], 100) FROM [Locations] AS [location] JOIN [Cities] AS [city] ON [city].[Id] = [location].[CityId];");

            migrationBuilder.DropForeignKey(name: "FK_Locations_Cities_CityId", table: "Locations");
            migrationBuilder.DropIndex(name: "IX_Locations_CityId", table: "Locations");
            migrationBuilder.DropColumn(name: "CityId", table: "Locations");
            migrationBuilder.DropTable(name: "Cities");
        }
    }
}
