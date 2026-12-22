using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Data.Migrations
{
    /// <inheritdoc />
    public partial class SplitImmediateRecurrenceAndOverdueNotificationToggles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "NotifyOnOverdue",
                table: "UserNotificationPreferences",
                type: "bit",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AlterColumn<int>(
                name: "RecurrenceMode",
                table: "Cards",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 2
            );

            migrationBuilder.AddColumn<bool>(
                name: "RecurrenceRequeueImmediately",
                table: "Cards",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.Sql(
                """
                UPDATE [Cards]
                SET [RecurrenceRequeueImmediately] = CASE
                        WHEN [RecurrenceFrequency] <> 0 THEN CAST(1 AS bit)
                        ELSE CAST(0 AS bit)
                    END,
                    [RecurrenceMode] = CASE
                        WHEN [RecurrenceFrequency] <> 0
                             AND ([RecurrenceDaysOfWeek] <> 0 OR [RecurrenceDayOfMonth] IS NOT NULL)
                            THEN 1
                        ELSE 0
                    END
                WHERE [RecurrenceMode] = 2;

                UPDATE [UserNotificationPreferences]
                SET [NotifyOnOverdue] = [NotifyOnDueSoon];
                """
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE [Cards]
                SET [RecurrenceMode] = 2
                WHERE [RecurrenceRequeueImmediately] = CAST(1 AS bit);
                """
            );

            migrationBuilder.DropColumn(
                name: "NotifyOnOverdue",
                table: "UserNotificationPreferences"
            );

            migrationBuilder.DropColumn(name: "RecurrenceRequeueImmediately", table: "Cards");

            migrationBuilder.AlterColumn<int>(
                name: "RecurrenceMode",
                table: "Cards",
                type: "int",
                nullable: false,
                defaultValue: 2,
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 0
            );
        }
    }
}
