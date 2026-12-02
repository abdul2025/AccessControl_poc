using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddControllerCommands : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ControllerCommands",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScpId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    AcrNumber = table.Column<short>(type: "smallint", nullable: false),
                    TargetName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    SentAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SessionScpNumber = table.Column<int>(type: "int", nullable: true),
                    DriverTag = table.Column<int>(type: "int", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ControllerCommands", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ControllerCommands_Scps_ScpId",
                        column: x => x.ScpId,
                        principalTable: "Scps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ControllerCommands_ScpId_RequestedAtUtc",
                table: "ControllerCommands",
                columns: new[] { "ScpId", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ControllerCommands_Status",
                table: "ControllerCommands",
                column: "Status");

            // A door contact / exit button is reported by its door's ACR; the domain now refuses to monitor it too
            // (it would report every door cycle again as a monitor point). Existing drafts are aligned here.
            migrationBuilder.Sql(
                """
                UPDATE [InputPoints] SET [Monitored] = 0
                WHERE [Monitored] = 1
                  AND [Id] IN (SELECT [DoorContactInputId] FROM [Doors] WHERE [DoorContactInputId] IS NOT NULL
                               UNION SELECT [ExitButtonInputId] FROM [Doors] WHERE [ExitButtonInputId] IS NOT NULL);
                """);

            // Recompile every version with the new compiler (clears of removed objects, 308 per ACR, Secure Channel
            // "no discover", no monitor points on door inputs). Safe: no controller has applied a version yet (the apply
            // engine is milestone 4c), so no stored config marker refers to the old hashes.
            migrationBuilder.Sql("DELETE FROM [ScpConfigCommands];");
            migrationBuilder.Sql("UPDATE [ScpConfigVersions] SET [CompiledAtUtc] = NULL, [CommandHash] = NULL, [CompileError] = NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ControllerCommands");
        }
    }
}
