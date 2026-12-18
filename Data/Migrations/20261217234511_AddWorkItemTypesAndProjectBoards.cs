using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkItemTypesAndProjectBoards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ParentCardId",
                table: "Cards",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "WorkItemTypeId",
                table: "Cards",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "ProjectBoards",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BoardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    Icon = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    Position = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_ProjectBoards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectBoards_Boards_BoardId",
                        column: x => x.BoardId,
                        principalTable: "Boards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "WorkItemTypes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BoardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(80)",
                        maxLength: 80,
                        nullable: false
                    ),
                    Icon = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    Color = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    HierarchyLevel = table.Column<int>(type: "int", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    Position = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_WorkItemTypes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkItemTypes_Boards_BoardId",
                        column: x => x.BoardId,
                        principalTable: "Boards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ProjectBoardColumns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectBoardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    Position = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    WipLimit = table.Column<int>(type: "int", nullable: true),
                    EnforceWipLimit = table.Column<bool>(type: "bit", nullable: false),
                    IsCollapsed = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_ProjectBoardColumns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectBoardColumns_ProjectBoards_ProjectBoardId",
                        column: x => x.ProjectBoardId,
                        principalTable: "ProjectBoards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ProjectBoardWorkItemTypes",
                columns: table => new
                {
                    ProjectBoardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkItemTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_ProjectBoardWorkItemTypes",
                        x => new { x.ProjectBoardId, x.WorkItemTypeId }
                    );
                    table.ForeignKey(
                        name: "FK_ProjectBoardWorkItemTypes_ProjectBoards_ProjectBoardId",
                        column: x => x.ProjectBoardId,
                        principalTable: "ProjectBoards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_ProjectBoardWorkItemTypes_WorkItemTypes_WorkItemTypeId",
                        column: x => x.WorkItemTypeId,
                        principalTable: "WorkItemTypes",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "WorkItemTypeStatuses",
                columns: table => new
                {
                    WorkItemTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StatusColumnId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_WorkItemTypeStatuses",
                        x => new { x.WorkItemTypeId, x.StatusColumnId }
                    );
                    table.ForeignKey(
                        name: "FK_WorkItemTypeStatuses_BoardColumns_StatusColumnId",
                        column: x => x.StatusColumnId,
                        principalTable: "BoardColumns",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_WorkItemTypeStatuses_WorkItemTypes_WorkItemTypeId",
                        column: x => x.WorkItemTypeId,
                        principalTable: "WorkItemTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ProjectBoardColumnStatuses",
                columns: table => new
                {
                    ProjectBoardColumnId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    StatusColumnId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_ProjectBoardColumnStatuses",
                        x => new { x.ProjectBoardColumnId, x.StatusColumnId }
                    );
                    table.ForeignKey(
                        name: "FK_ProjectBoardColumnStatuses_BoardColumns_StatusColumnId",
                        column: x => x.StatusColumnId,
                        principalTable: "BoardColumns",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_ProjectBoardColumnStatuses_ProjectBoardColumns_ProjectBoardColumnId",
                        column: x => x.ProjectBoardColumnId,
                        principalTable: "ProjectBoardColumns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Cards_ParentCardId",
                table: "Cards",
                column: "ParentCardId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Cards_WorkItemTypeId",
                table: "Cards",
                column: "WorkItemTypeId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBoardColumns_ProjectBoardId_Position",
                table: "ProjectBoardColumns",
                columns: new[] { "ProjectBoardId", "Position" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBoardColumnStatuses_StatusColumnId",
                table: "ProjectBoardColumnStatuses",
                column: "StatusColumnId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBoards_BoardId_Name",
                table: "ProjectBoards",
                columns: new[] { "BoardId", "Name" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBoards_BoardId_Position",
                table: "ProjectBoards",
                columns: new[] { "BoardId", "Position" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBoardWorkItemTypes_WorkItemTypeId",
                table: "ProjectBoardWorkItemTypes",
                column: "WorkItemTypeId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_WorkItemTypes_BoardId_Name",
                table: "WorkItemTypes",
                columns: new[] { "BoardId", "Name" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_WorkItemTypes_BoardId_Position",
                table: "WorkItemTypes",
                columns: new[] { "BoardId", "Position" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_WorkItemTypeStatuses_StatusColumnId",
                table: "WorkItemTypeStatuses",
                column: "StatusColumnId"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_Cards_Cards_ParentCardId",
                table: "Cards",
                column: "ParentCardId",
                principalTable: "Cards",
                principalColumn: "Id"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_Cards_WorkItemTypes_WorkItemTypeId",
                table: "Cards",
                column: "WorkItemTypeId",
                principalTable: "WorkItemTypes",
                principalColumn: "Id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_Cards_Cards_ParentCardId", table: "Cards");

            migrationBuilder.DropForeignKey(
                name: "FK_Cards_WorkItemTypes_WorkItemTypeId",
                table: "Cards"
            );

            migrationBuilder.DropTable(name: "ProjectBoardColumnStatuses");

            migrationBuilder.DropTable(name: "ProjectBoardWorkItemTypes");

            migrationBuilder.DropTable(name: "WorkItemTypeStatuses");

            migrationBuilder.DropTable(name: "ProjectBoardColumns");

            migrationBuilder.DropTable(name: "WorkItemTypes");

            migrationBuilder.DropTable(name: "ProjectBoards");

            migrationBuilder.DropIndex(name: "IX_Cards_ParentCardId", table: "Cards");

            migrationBuilder.DropIndex(name: "IX_Cards_WorkItemTypeId", table: "Cards");

            migrationBuilder.DropColumn(name: "ParentCardId", table: "Cards");

            migrationBuilder.DropColumn(name: "WorkItemTypeId", table: "Cards");
        }
    }
}
