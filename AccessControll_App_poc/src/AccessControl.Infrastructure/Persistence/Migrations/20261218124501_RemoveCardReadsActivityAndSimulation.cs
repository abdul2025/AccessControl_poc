using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveCardReadsActivityAndSimulation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Simulated card reads (kinds 3 and 4) were removed with the Card reads page; no code handles them any more.
            migrationBuilder.Sql("DELETE FROM ControllerCommands WHERE Kind IN (3, 4);");

            migrationBuilder.DropTable(
                name: "CardReads");

            migrationBuilder.DropTable(
                name: "ControllerTransactions");

            migrationBuilder.DropTable(
                name: "DriverMessages");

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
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

            migrationBuilder.CreateTable(
                name: "CardReads",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AcrNumber = table.Column<short>(type: "smallint", nullable: false),
                    BitCount = table.Column<short>(type: "smallint", nullable: true),
                    CardNumber = table.Column<long>(type: "bigint", nullable: true),
                    FacilityCode = table.Column<long>(type: "bigint", nullable: true),
                    FormatNumber = table.Column<short>(type: "smallint", nullable: true),
                    IssueCode = table.Column<long>(type: "bigint", nullable: true),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RawBits = table.Column<byte[]>(type: "varbinary(100)", maxLength: 100, nullable: true),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ScpId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TransactionCode = table.Column<short>(type: "smallint", nullable: false),
                    TransactionSerial = table.Column<int>(type: "int", nullable: false),
                    TransactionType = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CardReads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CardReads_Scps_ScpId",
                        column: x => x.ScpId,
                        principalTable: "Scps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ControllerTransactions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Detail = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DriverScpNumber = table.Column<int>(type: "int", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ScpId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceNumber = table.Column<short>(type: "smallint", nullable: false),
                    SourceType = table.Column<short>(type: "smallint", nullable: false),
                    TransactionCode = table.Column<short>(type: "smallint", nullable: false),
                    TransactionSerial = table.Column<int>(type: "int", nullable: false),
                    TransactionType = table.Column<short>(type: "smallint", nullable: false),
                    TransactionTypeName = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true)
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
                    Detail = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DriverScpNumber = table.Column<int>(type: "int", nullable: true),
                    IsProblem = table.Column<bool>(type: "bit", nullable: false),
                    Kind = table.Column<short>(type: "smallint", nullable: false),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReplyType = table.Column<int>(type: "int", nullable: true),
                    ReplyTypeName = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    ScpId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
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
                name: "IX_CardReads_ScpId_TransactionSerial_OccurredAtUtc",
                table: "CardReads",
                columns: new[] { "ScpId", "TransactionSerial", "OccurredAtUtc" },
                unique: true);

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
    }
}
