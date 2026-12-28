using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAutomationsV2WebhooksOutboxAndScopedPats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AllowedBoardIdsJson",
                table: "PersonalAccessTokens",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "Scopes",
                table: "PersonalAccessTokens",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "read write"
            );

            migrationBuilder.AddColumn<string>(
                name: "ClientAttribution",
                table: "CardActivities",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ActionsJson",
                table: "BoardAutomationRules",
                type: "nvarchar(max)",
                maxLength: 8000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ConditionsJson",
                table: "BoardAutomationRules",
                type: "nvarchar(max)",
                maxLength: 8000,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TriggerLabelId",
                table: "BoardAutomationRules",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "TriggerStaleHours",
                table: "BoardAutomationRules",
                type: "int",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "BoardAutomationExecutions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BoardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CardId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TriggerType = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    Summary = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Succeeded = table.Column<bool>(type: "bit", nullable: false),
                    ErrorMessage = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    ExecutedAt = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoardAutomationExecutions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BoardAutomationExecutions_BoardAutomationRules_RuleId",
                        column: x => x.RuleId,
                        principalTable: "BoardAutomationRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_BoardAutomationExecutions_Boards_BoardId",
                        column: x => x.BoardId,
                        principalTable: "Boards",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_BoardAutomationExecutions_Cards_CardId",
                        column: x => x.CardId,
                        principalTable: "Cards",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "BoardInboundWebhooks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BoardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    Provider = table.Column<int>(type: "int", nullable: false),
                    TokenHash = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    Secret = table.Column<string>(
                        type: "nvarchar(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    TargetColumnId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefaultWorkItemTypeId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LastReceivedAt = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: true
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
                    table.PrimaryKey("PK_BoardInboundWebhooks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BoardInboundWebhooks_BoardColumns_TargetColumnId",
                        column: x => x.TargetColumnId,
                        principalTable: "BoardColumns",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_BoardInboundWebhooks_Boards_BoardId",
                        column: x => x.BoardId,
                        principalTable: "Boards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "BoardWebhookDeliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BoardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WebhookId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    PayloadJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 32000,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: false
                    ),
                    LastStatusCode = table.Column<int>(type: "int", nullable: true),
                    LastError = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: false
                    ),
                    CompletedAt = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoardWebhookDeliveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BoardWebhookDeliveries_BoardWebhooks_WebhookId",
                        column: x => x.WebhookId,
                        principalTable: "BoardWebhooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_BoardWebhookDeliveries_Boards_BoardId",
                        column: x => x.BoardId,
                        principalTable: "Boards",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BoardAutomationExecutions_BoardId_ExecutedAt",
                table: "BoardAutomationExecutions",
                columns: new[] { "BoardId", "ExecutedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BoardAutomationExecutions_CardId",
                table: "BoardAutomationExecutions",
                column: "CardId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BoardAutomationExecutions_RuleId_ExecutedAt",
                table: "BoardAutomationExecutions",
                columns: new[] { "RuleId", "ExecutedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BoardInboundWebhooks_BoardId_IsEnabled",
                table: "BoardInboundWebhooks",
                columns: new[] { "BoardId", "IsEnabled" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BoardInboundWebhooks_TargetColumnId",
                table: "BoardInboundWebhooks",
                column: "TargetColumnId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BoardInboundWebhooks_TokenHash",
                table: "BoardInboundWebhooks",
                column: "TokenHash",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_BoardWebhookDeliveries_BoardId_CreatedAt",
                table: "BoardWebhookDeliveries",
                columns: new[] { "BoardId", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BoardWebhookDeliveries_Status_NextAttemptAt",
                table: "BoardWebhookDeliveries",
                columns: new[] { "Status", "NextAttemptAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BoardWebhookDeliveries_WebhookId_CreatedAt",
                table: "BoardWebhookDeliveries",
                columns: new[] { "WebhookId", "CreatedAt" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "BoardAutomationExecutions");

            migrationBuilder.DropTable(name: "BoardInboundWebhooks");

            migrationBuilder.DropTable(name: "BoardWebhookDeliveries");

            migrationBuilder.DropColumn(name: "AllowedBoardIdsJson", table: "PersonalAccessTokens");

            migrationBuilder.DropColumn(name: "Scopes", table: "PersonalAccessTokens");

            migrationBuilder.DropColumn(name: "ClientAttribution", table: "CardActivities");

            migrationBuilder.DropColumn(name: "ActionsJson", table: "BoardAutomationRules");

            migrationBuilder.DropColumn(name: "ConditionsJson", table: "BoardAutomationRules");

            migrationBuilder.DropColumn(name: "TriggerLabelId", table: "BoardAutomationRules");

            migrationBuilder.DropColumn(name: "TriggerStaleHours", table: "BoardAutomationRules");
        }
    }
}
