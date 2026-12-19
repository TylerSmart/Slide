using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUxRecurrenceDueTodayLabelOrderAndDefaultView : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DueTodayReminderTime",
                table: "UserNotificationPreferences",
                type: "nvarchar(5)",
                maxLength: 5,
                nullable: true,
                defaultValue: "08:00"
            );

            migrationBuilder.AddColumn<bool>(
                name: "NotifyOnDueToday",
                table: "UserNotificationPreferences",
                type: "bit",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<string>(
                name: "TimeZoneId",
                table: "UserNotificationPreferences",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsDefault",
                table: "SavedBoardViews",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AlterColumn<int>(
                name: "RecurrenceMode",
                table: "Cards",
                type: "int",
                nullable: false,
                defaultValue: 2,
                oldClrType: typeof(int),
                oldType: "int"
            );

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceDayOfMonth",
                table: "Cards",
                type: "int",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceDaysOfWeek",
                table: "Cards",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceIntervalUnit",
                table: "Cards",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceIntervalValue",
                table: "Cards",
                type: "int",
                nullable: false,
                defaultValue: 1
            );

            migrationBuilder.AddColumn<int>(
                name: "Position",
                table: "BoardLabels",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.CreateIndex(
                name: "IX_BoardLabels_BoardId_Position",
                table: "BoardLabels",
                columns: new[] { "BoardId", "Position" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BoardLabels_BoardId_Position",
                table: "BoardLabels"
            );

            migrationBuilder.DropColumn(
                name: "DueTodayReminderTime",
                table: "UserNotificationPreferences"
            );

            migrationBuilder.DropColumn(
                name: "NotifyOnDueToday",
                table: "UserNotificationPreferences"
            );

            migrationBuilder.DropColumn(name: "TimeZoneId", table: "UserNotificationPreferences");

            migrationBuilder.DropColumn(name: "IsDefault", table: "SavedBoardViews");

            migrationBuilder.DropColumn(name: "RecurrenceDayOfMonth", table: "Cards");

            migrationBuilder.DropColumn(name: "RecurrenceDaysOfWeek", table: "Cards");

            migrationBuilder.DropColumn(name: "RecurrenceIntervalUnit", table: "Cards");

            migrationBuilder.DropColumn(name: "RecurrenceIntervalValue", table: "Cards");

            migrationBuilder.DropColumn(name: "Position", table: "BoardLabels");

            migrationBuilder.AlterColumn<int>(
                name: "RecurrenceMode",
                table: "Cards",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 2
            );
        }
    }
}
