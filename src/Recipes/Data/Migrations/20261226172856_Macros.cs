using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Recipes.Data.Migrations
{
    /// <inheritdoc />
    public partial class Macros : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Macros_Calories",
                table: "Recipes",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Macros_Carbs",
                table: "Recipes",
                type: "numeric(5,1)",
                precision: 5,
                scale: 1,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Macros_Fat",
                table: "Recipes",
                type: "numeric(5,1)",
                precision: 5,
                scale: 1,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Macros_Protein",
                table: "Recipes",
                type: "numeric(5,1)",
                precision: 5,
                scale: 1,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Macros_Calories",
                table: "Recipes");

            migrationBuilder.DropColumn(
                name: "Macros_Carbs",
                table: "Recipes");

            migrationBuilder.DropColumn(
                name: "Macros_Fat",
                table: "Recipes");

            migrationBuilder.DropColumn(
                name: "Macros_Protein",
                table: "Recipes");
        }
    }
}
