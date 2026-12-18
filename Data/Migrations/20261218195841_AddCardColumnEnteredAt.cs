using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCardColumnEnteredAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ColumnEnteredAt",
                table: "Cards",
                type: "datetimeoffset",
                nullable: false,
                defaultValue: new DateTimeOffset(
                    new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                    new TimeSpan(0, 0, 0, 0, 0)
                )
            );

            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.ColumnEnteredAt = COALESCE(
                    (
                        SELECT MAX(a.OccurredAt)
                        FROM CardActivities a
                        WHERE a.CardId = c.Id
                          AND a.ToColumnId = c.ColumnId
                          AND (a.FromColumnId IS NULL OR a.FromColumnId <> a.ToColumnId)
                    ),
                    c.CreatedAt
                )
                FROM Cards c;
                """
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "ColumnEnteredAt", table: "Cards");
        }
    }
}
