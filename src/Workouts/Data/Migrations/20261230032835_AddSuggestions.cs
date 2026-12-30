using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Workouts.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSuggestions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HidesSuggestions",
                table: "People",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LastRoundEnd",
                table: "People",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LastRoundStart",
                table: "People",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LogsCountFrom",
                table: "People",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "SeenRoundEnd",
                table: "People",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HidesSuggestions",
                table: "People");

            migrationBuilder.DropColumn(
                name: "LastRoundEnd",
                table: "People");

            migrationBuilder.DropColumn(
                name: "LastRoundStart",
                table: "People");

            migrationBuilder.DropColumn(
                name: "LogsCountFrom",
                table: "People");

            migrationBuilder.DropColumn(
                name: "SeenRoundEnd",
                table: "People");
        }
    }
}
