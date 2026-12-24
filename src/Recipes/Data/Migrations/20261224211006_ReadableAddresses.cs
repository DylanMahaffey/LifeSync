using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Recipes.Data.Migrations
{
    /// <inheritdoc />
    public partial class ReadableAddresses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Slug",
                table: "Recipes",
                type: "character varying(90)",
                maxLength: 90,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "Addresses",
                columns: table => new
                {
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Slug = table.Column<string>(type: "character varying(90)", maxLength: 90, nullable: false),
                    RecipeId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Addresses", x => new { x.OwnerId, x.Slug });
                    table.ForeignKey(
                        name: "FK_Addresses_Recipes_RecipeId",
                        column: x => x.RecipeId,
                        principalTable: "Recipes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "People",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Username = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_People", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Addresses_RecipeId",
                table: "Addresses",
                column: "RecipeId");

            migrationBuilder.CreateIndex(
                name: "IX_People_Username",
                table: "People",
                column: "Username",
                unique: true);

            // Makes addresses for the recipes that exist already, much as Slugs.cs does for new ones.
            migrationBuilder.Sql(
                """
                DO $$
                DECLARE
                    recipe record;
                    wanted text;
                    chosen text;
                    number int;
                BEGIN
                    FOR recipe IN SELECT "Id", "OwnerId", "Title" FROM "Recipes" ORDER BY "CreatedAtUtc", "Id" LOOP
                        wanted := regexp_replace(normalize(lower(recipe."Title"), NFD), '([a-z])[\u0300-\u036f]+', '\1', 'g');
                        wanted := regexp_replace(normalize(wanted, NFC), '[''’]', '', 'g');
                        wanted := trim(both '-' from left(regexp_replace(wanted, '[^[:alnum:]]+', '-', 'g'), 80));
                        IF wanted = '' THEN
                            wanted := 'recipe';
                        END IF;

                        chosen := wanted;
                        number := 1;
                        WHILE EXISTS (SELECT FROM "Addresses" WHERE "OwnerId" = recipe."OwnerId" AND "Slug" = chosen) LOOP
                            number := number + 1;
                            chosen := wanted || '-' || number;
                        END LOOP;

                        INSERT INTO "Addresses" ("OwnerId", "Slug", "RecipeId")
                        VALUES (recipe."OwnerId", chosen, recipe."Id");
                        UPDATE "Recipes" SET "Slug" = chosen WHERE "Id" = recipe."Id";
                    END LOOP;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Addresses");

            migrationBuilder.DropTable(
                name: "People");

            migrationBuilder.DropColumn(
                name: "Slug",
                table: "Recipes");
        }
    }
}
