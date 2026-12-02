using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDoorExitAccessMode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ExitAccessMode",
                table: "Doors",
                type: "int",
                nullable: true);

            // Doors with an exit reader so far ran it in the door's own mode; keep that until a user changes it.
            migrationBuilder.Sql("UPDATE Doors SET ExitAccessMode = AccessMode WHERE ExitReaderId IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExitAccessMode",
                table: "Doors");
        }
    }
}
