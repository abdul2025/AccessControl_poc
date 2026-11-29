using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AccessControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StoreFullCommandSequence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Phase",
                table: "ScpConfigCommands",
                type: "int",
                nullable: false,
                defaultValue: 3);  // ScpCommandPhase.Configuration: every row stored so far

            // Recompile every version so its page shows the full sequence (connection, check, finish). Safe: no
            // controller has applied a version yet (apply engine = milestone 4c), and the configuration commands — and
            // therefore the command hash — come out identical.
            migrationBuilder.Sql("DELETE FROM [ScpConfigCommands];");
            migrationBuilder.Sql("UPDATE [ScpConfigVersions] SET [CompiledAtUtc] = NULL, [CommandHash] = NULL, [CompileError] = NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Phase",
                table: "ScpConfigCommands");
        }
    }
}
