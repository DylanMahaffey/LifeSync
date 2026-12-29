using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Workouts.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProgramWeeks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "OwnerId",
                table: "ProgramDays",
                newName: "WeekId");

            migrationBuilder.RenameIndex(
                name: "IX_ProgramDays_OwnerId_Weekday",
                table: "ProgramDays",
                newName: "IX_ProgramDays_WeekId_Weekday");

            migrationBuilder.RenameColumn(
                name: "OwnerId",
                table: "PlannedMovements",
                newName: "WeekId");

            migrationBuilder.RenameIndex(
                name: "IX_PlannedMovements_OwnerId_Weekday_DayTemplateId_MovementId_R~",
                table: "PlannedMovements",
                newName: "IX_PlannedMovements_WeekId_Weekday_DayTemplateId_MovementId_Re~");

            migrationBuilder.AddColumn<DateOnly>(
                name: "ProgramStart",
                table: "People",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(2026, 1, 5));

            migrationBuilder.CreateTable(
                name: "ProgramWeeks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramWeeks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramWeeks_People_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "People",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramWeeks_OwnerId",
                table: "ProgramWeeks",
                column: "OwnerId");

            // The renamed columns still have the person's ID. What they had planned becomes their first week.
            migrationBuilder.Sql("""
                INSERT INTO "ProgramWeeks" ("Id", "OwnerId") SELECT uuidv7(), "Id" FROM "People";
                UPDATE "ProgramDays" SET "WeekId" = week."Id" FROM "ProgramWeeks" AS week WHERE week."OwnerId" = "WeekId";
                UPDATE "PlannedMovements" SET "WeekId" = week."Id" FROM "ProgramWeeks" AS week WHERE week."OwnerId" = "WeekId";
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_PlannedMovements_ProgramWeeks_WeekId",
                table: "PlannedMovements",
                column: "WeekId",
                principalTable: "ProgramWeeks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramDays_ProgramWeeks_WeekId",
                table: "ProgramDays",
                column: "WeekId",
                principalTable: "ProgramWeeks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PlannedMovements_ProgramWeeks_WeekId",
                table: "PlannedMovements");

            migrationBuilder.DropForeignKey(
                name: "FK_ProgramDays_ProgramWeeks_WeekId",
                table: "ProgramDays");

            // There is only room for one week, so everyone keeps their first one. The others are lost.
            migrationBuilder.Sql("""
                DELETE FROM "ProgramWeeks" AS week USING "ProgramWeeks" AS earlier
                WHERE earlier."OwnerId" = week."OwnerId" AND earlier."Id" < week."Id";
                DELETE FROM "ProgramDays" WHERE "WeekId" NOT IN (SELECT "Id" FROM "ProgramWeeks");
                DELETE FROM "PlannedMovements" WHERE "WeekId" NOT IN (SELECT "Id" FROM "ProgramWeeks");
                UPDATE "ProgramDays" SET "WeekId" = week."OwnerId" FROM "ProgramWeeks" AS week WHERE week."Id" = "WeekId";
                UPDATE "PlannedMovements" SET "WeekId" = week."OwnerId" FROM "ProgramWeeks" AS week WHERE week."Id" = "WeekId";
                """);

            migrationBuilder.DropTable(
                name: "ProgramWeeks");

            migrationBuilder.DropColumn(
                name: "ProgramStart",
                table: "People");

            migrationBuilder.RenameColumn(
                name: "WeekId",
                table: "ProgramDays",
                newName: "OwnerId");

            migrationBuilder.RenameIndex(
                name: "IX_ProgramDays_WeekId_Weekday",
                table: "ProgramDays",
                newName: "IX_ProgramDays_OwnerId_Weekday");

            migrationBuilder.RenameColumn(
                name: "WeekId",
                table: "PlannedMovements",
                newName: "OwnerId");

            migrationBuilder.RenameIndex(
                name: "IX_PlannedMovements_WeekId_Weekday_DayTemplateId_MovementId_Re~",
                table: "PlannedMovements",
                newName: "IX_PlannedMovements_OwnerId_Weekday_DayTemplateId_MovementId_R~");
        }
    }
}
