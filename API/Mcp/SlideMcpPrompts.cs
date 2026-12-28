using System.ComponentModel;
using App.Core.Analytics;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Interfaces;
using App.Core.Mcp;
using App.Core.Workspace;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace App.API.Mcp;

[McpServerPromptType]
public sealed class SlideMcpPrompts(
    IBoardService boardService,
    ICardService cardService,
    IWorkspaceQueryService workspaceQueryService,
    IBoardAnalyticsService analyticsService,
    IUserContext userContext
)
{
    private Guid CurrentUserId => Guid.Parse(userContext.UserId);

    [McpServerPrompt(Name = "triage_board", Title = "Triage Board")]
    [Description(
        "Inspect WIP compliance, blocked cards, overdue work, and unprioritized cards on a Slide board and propose triage actions."
    )]
    public Task<IEnumerable<PromptMessage>> TriageBoardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteProtocolAsync<IEnumerable<PromptMessage>>(async () =>
        {
            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);
            var board = await boardService.GetBoardAsync(
                CurrentUserId,
                boardId,
                false,
                cancellationToken
            );
            var analytics = await analyticsService.GetBoardAnalyticsAsync(
                CurrentUserId,
                boardId,
                30,
                cancellationToken
            );

            var text = SlidePromptFormatter.FormatTriageBoardPrompt(board, analytics);
            return
            [
                new PromptMessage
                {
                    Role = Role.User,
                    Content = new TextContentBlock { Text = text },
                },
            ];
        });

    [McpServerPrompt(Name = "daily_standup_summary", Title = "Daily Standup Summary")]
    [Description(
        "Generate a concise daily standup brief from the authenticated user's My Focus workbench and optional scoped board metrics."
    )]
    public Task<IEnumerable<PromptMessage>> DailyStandupSummaryAsync(
        [Description("Optional board ID (Guid) to include board velocity context")]
            Guid? boardId = null,
        [Description("Timezone offset in minutes (default 0)")] int timezoneOffsetMinutes = 0,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteProtocolAsync<IEnumerable<PromptMessage>>(async () =>
        {
            var focus = await workspaceQueryService.GetMyFocusAsync(
                CurrentUserId,
                timezoneOffsetMinutes,
                cancellationToken
            );

            BoardDetailDto? scopedBoard = null;
            BoardFlowAnalyticsDto? scopedAnalytics = null;
            if (boardId is Guid targetBoardId && targetBoardId != Guid.Empty)
            {
                McpAuthorizationGuard.RequireBoardAllowed(userContext, targetBoardId);
                scopedBoard = await boardService.GetBoardAsync(
                    CurrentUserId,
                    targetBoardId,
                    false,
                    cancellationToken
                );
                scopedAnalytics = await analyticsService.GetBoardAnalyticsAsync(
                    CurrentUserId,
                    targetBoardId,
                    7,
                    cancellationToken
                );
            }

            var text = SlidePromptFormatter.FormatDailyStandupPrompt(
                focus,
                scopedBoard,
                scopedAnalytics
            );
            return
            [
                new PromptMessage
                {
                    Role = Role.User,
                    Content = new TextContentBlock { Text = text },
                },
            ];
        });

    [McpServerPrompt(Name = "break_down_card", Title = "Break Down Card")]
    [Description(
        "Inspect a card's details, checklists, and links on a Slide board and decompose it into actionable checklist items or sub-cards."
    )]
    public Task<IEnumerable<PromptMessage>> BreakDownCardAsync(
        [Description("Board unique ID (Guid)")] Guid boardId,
        [Description("Card ID (Guid) or card key (e.g. SLD-1)")] string cardIdOrKey,
        CancellationToken cancellationToken = default
    ) =>
        McpToolResultHelper.ExecuteProtocolAsync<IEnumerable<PromptMessage>>(async () =>
        {
            if (string.IsNullOrWhiteSpace(cardIdOrKey))
            {
                throw new DomainValidationException(
                    "cardIdOrKey cannot be empty.",
                    "Invalid card identifier"
                );
            }

            McpAuthorizationGuard.RequireBoardAllowed(userContext, boardId);

            var board = await boardService.GetBoardAsync(
                CurrentUserId,
                boardId,
                false,
                cancellationToken
            );

            var trimmed = cardIdOrKey.Trim();
            var card = Guid.TryParse(trimmed, out var cardId)
                ? await cardService.GetCardAsync(CurrentUserId, boardId, cardId, cancellationToken)
                : await cardService.GetCardByKeyAsync(
                    CurrentUserId,
                    boardId,
                    trimmed,
                    cancellationToken
                );

            var text = SlidePromptFormatter.FormatBreakDownCardPrompt(board, card);
            return
            [
                new PromptMessage
                {
                    Role = Role.User,
                    Content = new TextContentBlock { Text = text },
                },
            ];
        });
}
