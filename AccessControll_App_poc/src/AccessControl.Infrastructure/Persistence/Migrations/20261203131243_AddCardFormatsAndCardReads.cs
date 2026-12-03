using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCardFormatsAndCardReads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CardFormats",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<short>(type: "smallint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FacilityCode = table.Column<int>(type: "int", nullable: true),
                    Offset = table.Column<int>(type: "int", nullable: false),
                    Flags = table.Column<short>(type: "smallint", nullable: false),
                    Bits = table.Column<short>(type: "smallint", nullable: false),
                    EvenParityLength = table.Column<short>(type: "smallint", nullable: false),
                    EvenParityStart = table.Column<short>(type: "smallint", nullable: false),
                    OddParityLength = table.Column<short>(type: "smallint", nullable: false),
                    OddParityStart = table.Column<short>(type: "smallint", nullable: false),
                    FacilityLength = table.Column<short>(type: "smallint", nullable: false),
                    FacilityStart = table.Column<short>(type: "smallint", nullable: false),
                    CardNumberLength = table.Column<short>(type: "smallint", nullable: false),
                    CardNumberStart = table.Column<short>(type: "smallint", nullable: false),
                    IssueCodeLength = table.Column<short>(type: "smallint", nullable: false),
                    IssueCodeStart = table.Column<short>(type: "smallint", nullable: false),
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
                    table.PrimaryKey("PK_CardFormats", x => x.Id);
                    table.CheckConstraint("CK_CardFormats_Number", "[Number] BETWEEN 0 AND 7");
                });

            migrationBuilder.CreateTable(
                name: "CardReads",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScpId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TransactionSerial = table.Column<int>(type: "int", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AcrNumber = table.Column<short>(type: "smallint", nullable: false),
                    TransactionType = table.Column<short>(type: "smallint", nullable: false),
                    TransactionCode = table.Column<short>(type: "smallint", nullable: false),
                    BitCount = table.Column<short>(type: "smallint", nullable: true),
                    RawBits = table.Column<byte[]>(type: "varbinary(100)", maxLength: 100, nullable: true),
                    FormatNumber = table.Column<short>(type: "smallint", nullable: true),
                    FacilityCode = table.Column<long>(type: "bigint", nullable: true),
                    CardNumber = table.Column<long>(type: "bigint", nullable: true),
                    IssueCode = table.Column<long>(type: "bigint", nullable: true)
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

            migrationBuilder.CreateIndex(
                name: "IX_CardFormats_Name",
                table: "CardFormats",
                column: "Name",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_CardFormats_Number",
                table: "CardFormats",
                column: "Number",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_CardReads_ScpId_TransactionSerial_OccurredAtUtc",
                table: "CardReads",
                columns: new[] { "ScpId", "TransactionSerial", "OccurredAtUtc" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CardFormats");

            migrationBuilder.DropTable(
                name: "CardReads");
        }
    }
}
