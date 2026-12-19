using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExpandDueTodayReminderTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "DueTodayReminderTime",
                table: "UserNotificationPreferences",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                defaultValue: "08:00",
                oldClrType: typeof(string),
                oldType: "nvarchar(5)",
                oldMaxLength: 5,
                oldNullable: true,
                oldDefaultValue: "08:00"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "DueTodayReminderTime",
                table: "UserNotificationPreferences",
                type: "nvarchar(5)",
                maxLength: 5,
                nullable: true,
                defaultValue: "08:00",
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true,
                oldDefaultValue: "08:00"
            );
        }
    }
}
