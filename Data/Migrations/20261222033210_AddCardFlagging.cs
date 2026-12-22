using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCardFlagging : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FlagNote",
                table: "Cards",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FlaggedAt",
                table: "Cards",
                type: "datetimeoffset",
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsFlagged",
                table: "Cards",
                type: "bit",
                nullable: false,
                defaultValue: false
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "FlagNote", table: "Cards");

            migrationBuilder.DropColumn(name: "FlaggedAt", table: "Cards");

            migrationBuilder.DropColumn(name: "IsFlagged", table: "Cards");
        }
    }
}
