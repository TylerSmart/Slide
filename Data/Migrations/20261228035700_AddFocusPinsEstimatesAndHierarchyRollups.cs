using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFocusPinsEstimatesAndHierarchyRollups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EstimatedMinutes",
                table: "Cards",
                type: "int",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "UserFocusPins",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PinDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: false
                    ),
                    CreatedBy = table.Column<string>(
                        type: "nvarchar(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    ModifiedAt = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: false
                    ),
                    ModifiedBy = table.Column<string>(
                        type: "nvarchar(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserFocusPins", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserFocusPins_Cards_CardId",
                        column: x => x.CardId,
                        principalTable: "Cards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_UserFocusPins_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserFocusPins_CardId",
                table: "UserFocusPins",
                column: "CardId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserFocusPins_UserId_CardId_PinDate",
                table: "UserFocusPins",
                columns: new[] { "UserId", "CardId", "PinDate" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserFocusPins_UserId_PinDate_SortOrder",
                table: "UserFocusPins",
                columns: new[] { "UserId", "PinDate", "SortOrder" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "UserFocusPins");

            migrationBuilder.DropColumn(name: "EstimatedMinutes", table: "Cards");
        }
    }
}
