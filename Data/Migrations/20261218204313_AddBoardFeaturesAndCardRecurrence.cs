using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBoardFeaturesAndCardRecurrence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastRequeuedAt",
                table: "Cards",
                type: "datetimeoffset",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NextRequeueAt",
                table: "Cards",
                type: "datetimeoffset",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceFrequency",
                table: "Cards",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceIntervalDays",
                table: "Cards",
                type: "int",
                nullable: false,
                defaultValue: 7
            );

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceMode",
                table: "Cards",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<bool>(
                name: "RecurrenceResetChecklists",
                table: "Cards",
                type: "bit",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "RecurrenceTargetColumnId",
                table: "Cards",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "FeatureSettingsJson",
                table: "BoardTemplates",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "FeatureSettingsJson",
                table: "Boards",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Cards_NextRequeueAt",
                table: "Cards",
                column: "NextRequeueAt"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_Cards_NextRequeueAt", table: "Cards");

            migrationBuilder.DropColumn(name: "LastRequeuedAt", table: "Cards");

            migrationBuilder.DropColumn(name: "NextRequeueAt", table: "Cards");

            migrationBuilder.DropColumn(name: "RecurrenceFrequency", table: "Cards");

            migrationBuilder.DropColumn(name: "RecurrenceIntervalDays", table: "Cards");

            migrationBuilder.DropColumn(name: "RecurrenceMode", table: "Cards");

            migrationBuilder.DropColumn(name: "RecurrenceResetChecklists", table: "Cards");

            migrationBuilder.DropColumn(name: "RecurrenceTargetColumnId", table: "Cards");

            migrationBuilder.DropColumn(name: "FeatureSettingsJson", table: "BoardTemplates");

            migrationBuilder.DropColumn(name: "FeatureSettingsJson", table: "Boards");
        }
    }
}
