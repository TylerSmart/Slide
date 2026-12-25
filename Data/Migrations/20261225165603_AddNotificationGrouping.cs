using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationGrouping : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "GroupCount",
                table: "UserNotifications",
                type: "int",
                nullable: false,
                defaultValue: 1
            );

            migrationBuilder.AddColumn<string>(
                name: "GroupKey",
                table: "UserNotifications",
                type: "nvarchar(160)",
                maxLength: 160,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastPushSentAt",
                table: "UserNotifications",
                type: "datetimeoffset",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserNotifications_UserId_GroupKey_IsRead_CreatedAt",
                table: "UserNotifications",
                columns: new[] { "UserId", "GroupKey", "IsRead", "CreatedAt" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserNotifications_UserId_GroupKey_IsRead_CreatedAt",
                table: "UserNotifications"
            );

            migrationBuilder.DropColumn(name: "GroupCount", table: "UserNotifications");

            migrationBuilder.DropColumn(name: "GroupKey", table: "UserNotifications");

            migrationBuilder.DropColumn(name: "LastPushSentAt", table: "UserNotifications");
        }
    }
}
