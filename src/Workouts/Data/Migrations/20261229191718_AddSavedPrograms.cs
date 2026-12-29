using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Workouts.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSavedPrograms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProgramWeeks_People_OwnerId",
                table: "ProgramWeeks");

            migrationBuilder.RenameColumn(
                name: "OwnerId",
                table: "ProgramWeeks",
                newName: "ProgramId");

            migrationBuilder.RenameIndex(
                name: "IX_ProgramWeeks_OwnerId",
                table: "ProgramWeeks",
                newName: "IX_ProgramWeeks_ProgramId");

            migrationBuilder.CreateTable(
                name: "Programs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Programs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Programs_People_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "People",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Programs_Current",
                table: "Programs",
                column: "OwnerId",
                unique: true,
                filter: "\"IsCurrent\"");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_OwnerId",
                table: "Programs",
                column: "OwnerId");

            // The renamed column still has the person's ID. Their weeks become their first program, which is the current one.
            migrationBuilder.Sql("""
                INSERT INTO "Programs" ("Id", "OwnerId", "Name", "IsCurrent") SELECT uuidv7(), "Id", 'My program', true FROM "People";
                UPDATE "ProgramWeeks" SET "ProgramId" = program."Id" FROM "Programs" AS program WHERE program."OwnerId" = "ProgramId";
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramWeeks_Programs_ProgramId",
                table: "ProgramWeeks",
                column: "ProgramId",
                principalTable: "Programs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProgramWeeks_Programs_ProgramId",
                table: "ProgramWeeks");

            // There is only room for one program, so everyone keeps their current one. The others are lost.
            migrationBuilder.Sql("""
                DELETE FROM "ProgramWeeks" WHERE "ProgramId" IN (SELECT "Id" FROM "Programs" WHERE NOT "IsCurrent");
                UPDATE "ProgramWeeks" SET "ProgramId" = program."OwnerId" FROM "Programs" AS program WHERE program."Id" = "ProgramId";
                """);

            migrationBuilder.DropTable(
                name: "Programs");

            migrationBuilder.RenameColumn(
                name: "ProgramId",
                table: "ProgramWeeks",
                newName: "OwnerId");

            migrationBuilder.RenameIndex(
                name: "IX_ProgramWeeks_ProgramId",
                table: "ProgramWeeks",
                newName: "IX_ProgramWeeks_OwnerId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramWeeks_People_OwnerId",
                table: "ProgramWeeks",
                column: "OwnerId",
                principalTable: "People",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
