using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BaoCaoDACS.Migrations
{
    /// <inheritdoc />
    public partial class AddMatchDurationAndRest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DurationMinutes",
                table: "match",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RestMinutes",
                table: "match",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DurationMinutes",
                table: "match");

            migrationBuilder.DropColumn(
                name: "RestMinutes",
                table: "match");
        }
    }
}
