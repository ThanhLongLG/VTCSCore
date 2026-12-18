using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BaoCaoDACS.Migrations
{
    /// <inheritdoc />
    public partial class AddBracketProgression : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BlueSourceMatchId",
                table: "match",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BracketId",
                table: "match",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RedSourceMatchId",
                table: "match",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_match_BlueSourceMatchId",
                table: "match",
                column: "BlueSourceMatchId");

            migrationBuilder.CreateIndex(
                name: "IX_match_BracketId",
                table: "match",
                column: "BracketId");

            migrationBuilder.CreateIndex(
                name: "IX_match_RedSourceMatchId",
                table: "match",
                column: "RedSourceMatchId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_match_BlueSourceMatchId",
                table: "match");

            migrationBuilder.DropIndex(
                name: "IX_match_BracketId",
                table: "match");

            migrationBuilder.DropIndex(
                name: "IX_match_RedSourceMatchId",
                table: "match");

            migrationBuilder.DropColumn(
                name: "BlueSourceMatchId",
                table: "match");

            migrationBuilder.DropColumn(
                name: "BracketId",
                table: "match");

            migrationBuilder.DropColumn(
                name: "RedSourceMatchId",
                table: "match");
        }
    }
}
