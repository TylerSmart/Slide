using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRecurringRuleScheduleFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DaysOfWeek",
                table: "RecurringCardRules",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<int>(
                name: "IntervalUnit",
                table: "RecurringCardRules",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<int>(
                name: "IntervalValue",
                table: "RecurringCardRules",
                type: "int",
                nullable: false,
                defaultValue: 1
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "DaysOfWeek", table: "RecurringCardRules");

            migrationBuilder.DropColumn(name: "IntervalUnit", table: "RecurringCardRules");

            migrationBuilder.DropColumn(name: "IntervalValue", table: "RecurringCardRules");
        }
    }
}
