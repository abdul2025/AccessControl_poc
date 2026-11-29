using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReaderModelList : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Free text → ReaderModel. "VL70LF" stays VL70LF (1); any other text (only "Wiegand reader", on the deleted
            // HID reference controller) becomes Signo (2), the generic HID reader in the Aero installation guides.
            migrationBuilder.Sql("UPDATE [Readers] SET [Model] = CASE WHEN UPPER(LTRIM(RTRIM([Model]))) = 'VL70LF' THEN '1' ELSE '2' END;");

            migrationBuilder.AlterColumn<int>(
                name: "Model",
                table: "Readers",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Model",
                table: "Readers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.Sql("UPDATE [Readers] SET [Model] = CASE [Model] WHEN '1' THEN 'VL70LF' WHEN '2' THEN 'Signo' ELSE [Model] END;");
        }
    }
}
