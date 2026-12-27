using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMonthlyRecurrencePatterns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DayOfMonth",
                table: "RecurringCardRules",
                type: "int",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "MonthlyDayType",
                table: "RecurringCardRules",
                type: "int",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "MonthlyOrdinal",
                table: "RecurringCardRules",
                type: "int",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "MonthlyPattern",
                table: "RecurringCardRules",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceMonthlyDayType",
                table: "Cards",
                type: "int",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceMonthlyOrdinal",
                table: "Cards",
                type: "int",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceMonthlyPattern",
                table: "Cards",
                type: "int",
                nullable: false,
                defaultValue: 0
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "DayOfMonth", table: "RecurringCardRules");

            migrationBuilder.DropColumn(name: "MonthlyDayType", table: "RecurringCardRules");

            migrationBuilder.DropColumn(name: "MonthlyOrdinal", table: "RecurringCardRules");

            migrationBuilder.DropColumn(name: "MonthlyPattern", table: "RecurringCardRules");

            migrationBuilder.DropColumn(name: "RecurrenceMonthlyDayType", table: "Cards");

            migrationBuilder.DropColumn(name: "RecurrenceMonthlyOrdinal", table: "Cards");

            migrationBuilder.DropColumn(name: "RecurrenceMonthlyPattern", table: "Cards");
        }
    }
}
