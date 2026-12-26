using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Recipes.Data.Migrations
{
    /// <inheritdoc />
    public partial class Tags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<string>>(
                name: "Tags",
                table: "Recipes",
                type: "text[]",
                nullable: true);

            // "Both" becomes two tags. The cuisine "Other" becomes none, because it says nothing as a tag.
            migrationBuilder.Sql("""
                UPDATE "Recipes" SET "Tags" = array_remove(ARRAY[
                    CASE WHEN "Taste" IN ('Sweet', 'Both') THEN 'Sweet' END,
                    CASE WHEN "Taste" IN ('Savory', 'Both') THEN 'Savory' END,
                    CASE WHEN "Method" IN ('Cooking', 'Both') THEN 'Cooking' END,
                    CASE WHEN "Method" IN ('Baking', 'Both') THEN 'Baking' END,
                    CASE "Cuisine"
                        WHEN 'EasternEuropean' THEN 'Eastern European'
                        WHEN 'LatinAmerican' THEN 'Latin American'
                        WHEN 'MiddleEastern' THEN 'Middle Eastern'
                        WHEN 'Other' THEN NULL
                        ELSE "Cuisine"
                    END], NULL);
                """);

            migrationBuilder.AlterColumn<List<string>>(
                name: "Tags",
                table: "Recipes",
                type: "text[]",
                nullable: false,
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "Cuisine",
                table: "Recipes");

            migrationBuilder.DropColumn(
                name: "Method",
                table: "Recipes");

            migrationBuilder.DropColumn(
                name: "Taste",
                table: "Recipes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Cuisine",
                table: "Recipes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Method",
                table: "Recipes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Taste",
                table: "Recipes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            // Each recipe goes back to one cuisine at most, and loses the tags that people made up. A recipe without a
            // taste or a method gets "both".
            migrationBuilder.Sql("""
                UPDATE "Recipes" SET
                    "Taste" = CASE
                        WHEN 'Sweet' = ANY("Tags") AND NOT 'Savory' = ANY("Tags") THEN 'Sweet'
                        WHEN 'Savory' = ANY("Tags") AND NOT 'Sweet' = ANY("Tags") THEN 'Savory'
                        ELSE 'Both' END,
                    "Method" = CASE
                        WHEN 'Cooking' = ANY("Tags") AND NOT 'Baking' = ANY("Tags") THEN 'Cooking'
                        WHEN 'Baking' = ANY("Tags") AND NOT 'Cooking' = ANY("Tags") THEN 'Baking'
                        ELSE 'Both' END,
                    "Cuisine" = (
                        SELECT replace(tag, ' ', '') FROM unnest("Tags") WITH ORDINALITY AS each(tag, position)
                        WHERE tag IN ('African', 'American', 'British', 'Caribbean', 'Chinese', 'Eastern European', 'French',
                            'German', 'Greek', 'Indian', 'Italian', 'Japanese', 'Korean', 'Latin American', 'Mediterranean',
                            'Mexican', 'Middle Eastern', 'Nordic', 'Spanish', 'Thai', 'Vietnamese')
                        ORDER BY position LIMIT 1);
                """);

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "Recipes");
        }
    }
}
