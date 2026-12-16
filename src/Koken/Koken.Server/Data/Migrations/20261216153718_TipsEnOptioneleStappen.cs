using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Koken.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class TipsEnOptioneleStappen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Optional",
                table: "RecipeSteps",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Tip",
                table: "RecipeSteps",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Optional",
                table: "RecipeSteps");

            migrationBuilder.DropColumn(
                name: "Tip",
                table: "RecipeSteps");
        }
    }
}
