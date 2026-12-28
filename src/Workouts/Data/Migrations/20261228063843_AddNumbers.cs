using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Workouts.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "UsesKilograms",
                table: "People",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "PlannedMovements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Weekday = table.Column<int>(type: "integer", nullable: false),
                    DayTemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    MovementId = table.Column<Guid>(type: "uuid", nullable: false),
                    Repeat = table.Column<int>(type: "integer", nullable: false),
                    Sets = table.Column<int>(type: "integer", nullable: true),
                    Targets = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlannedMovements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlannedMovements_Days_DayTemplateId",
                        column: x => x.DayTemplateId,
                        principalTable: "Days",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlannedMovements_Movements_MovementId",
                        column: x => x.MovementId,
                        principalTable: "Movements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlannedMovements_DayTemplateId",
                table: "PlannedMovements",
                column: "DayTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_PlannedMovements_MovementId",
                table: "PlannedMovements",
                column: "MovementId");

            migrationBuilder.CreateIndex(
                name: "IX_PlannedMovements_OwnerId_Weekday_DayTemplateId_MovementId_R~",
                table: "PlannedMovements",
                columns: new[] { "OwnerId", "Weekday", "DayTemplateId", "MovementId", "Repeat" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlannedMovements");

            migrationBuilder.DropColumn(
                name: "UsesKilograms",
                table: "People");
        }
    }
}
