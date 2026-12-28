using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Workouts.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProgram : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProgramDays",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Weekday = table.Column<int>(type: "integer", nullable: false),
                    DayTemplateId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramDays", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramDays_Days_DayTemplateId",
                        column: x => x.DayTemplateId,
                        principalTable: "Days",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramDays_DayTemplateId",
                table: "ProgramDays",
                column: "DayTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramDays_OwnerId_Weekday",
                table: "ProgramDays",
                columns: new[] { "OwnerId", "Weekday" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramDays");
        }
    }
}
