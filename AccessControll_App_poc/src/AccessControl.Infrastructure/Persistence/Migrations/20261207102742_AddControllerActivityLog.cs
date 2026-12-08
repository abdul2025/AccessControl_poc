using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddControllerActivityLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ControllerTransactions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScpId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DriverScpNumber = table.Column<int>(type: "int", nullable: false),
                    TransactionSerial = table.Column<int>(type: "int", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SourceType = table.Column<short>(type: "smallint", nullable: false),
                    SourceNumber = table.Column<short>(type: "smallint", nullable: false),
                    TransactionType = table.Column<short>(type: "smallint", nullable: false),
                    TransactionTypeName = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    TransactionCode = table.Column<short>(type: "smallint", nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ControllerTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ControllerTransactions_Scps_ScpId",
                        column: x => x.ScpId,
                        principalTable: "Scps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DriverMessages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScpId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DriverScpNumber = table.Column<int>(type: "int", nullable: true),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Kind = table.Column<short>(type: "smallint", nullable: false),
                    ReplyType = table.Column<int>(type: "int", nullable: true),
                    ReplyTypeName = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    IsProblem = table.Column<bool>(type: "bit", nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DriverMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DriverMessages_Scps_ScpId",
                        column: x => x.ScpId,
                        principalTable: "Scps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ControllerTransactions_ScpId_Id",
                table: "ControllerTransactions",
                columns: new[] { "ScpId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_ControllerTransactions_ScpId_TransactionSerial_OccurredAtUtc",
                table: "ControllerTransactions",
                columns: new[] { "ScpId", "TransactionSerial", "OccurredAtUtc" },
                unique: true,
                filter: "[ScpId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ControllerTransactions_TransactionType_Id",
                table: "ControllerTransactions",
                columns: new[] { "TransactionType", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_DriverMessages_IsProblem_Id",
                table: "DriverMessages",
                columns: new[] { "IsProblem", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_DriverMessages_Kind_Id",
                table: "DriverMessages",
                columns: new[] { "Kind", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_DriverMessages_ScpId_Id",
                table: "DriverMessages",
                columns: new[] { "ScpId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ControllerTransactions");

            migrationBuilder.DropTable(
                name: "DriverMessages");
        }
    }
}
