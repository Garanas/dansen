using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Koken.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class Verhaal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Story",
                table: "Recipes",
                type: "TEXT",
                maxLength: 10000,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Story",
                table: "Recipes");
        }
    }
}
