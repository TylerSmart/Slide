using App.Core.Analytics;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Mcp;
using App.Core.Workspace;

namespace App.Core.UnitTests;

[TestClass]
public sealed class SlidePromptFormatterTests
{
    [TestMethod]
    public void FormatTriageBoardPrompt_HighlightsOverWipColumnsBlockedAndOverdueCards()
    {
        var boardId = Guid.NewGuid();
        var activeColId = Guid.NewGuid();
        var doneColId = Guid.NewGuid();
        var blockedCardId = Guid.NewGuid();
        var overdueCardId = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

        var board = new BoardDetailDto(
            boardId,
            "Platform Launch",
            "Q4 production rollout",
            "PLT",
            "rocket",
            "#2563eb",
            BoardBackgroundType.Default,
            null,
            CardDensity.Comfortable,
            BoardRole.Owner,
            false,
            null,
            false,
            null,
            now.AddDays(-14),
            now,
            [],
            [
                new BoardColumnDto(
                    activeColId,
                    boardId,
                    "In Progress",
                    "H",
                    null,
                    null,
                    1,
                    false,
                    ColumnStage.Active,
                    false,
                    false,
                    null
                ),
                new BoardColumnDto(
                    doneColId,
                    boardId,
                    "Done",
                    "V",
                    null,
                    null,
                    null,
                    false,
                    ColumnStage.Done,
                    false,
                    false,
                    null
                ),
            ],
            [],
            [],
            [
                new CardSummaryDto(
                    blockedCardId,
                    boardId,
                    activeColId,
                    null,
                    1,
                    "PLT-1",
                    "Fix TLS Ingress",
                    "H",
                    CardPriority.Urgent,
                    null,
                    now.AddDays(1),
                    null,
                    5m,
                    null,
                    null,
                    false,
                    null,
                    [],
                    [],
                    0,
                    0,
                    0,
                    0,
                    1,
                    true,
                    1,
                    now.AddDays(-3),
                    now,
                    [],
                    0
                ),
                new CardSummaryDto(
                    overdueCardId,
                    boardId,
                    activeColId,
                    null,
                    2,
                    "PLT-2",
                    "Renew Billing Cert",
                    "V",
                    CardPriority.None,
                    null,
                    now.AddDays(-2),
                    null,
                    3m,
                    null,
                    null,
                    false,
                    null,
                    [],
                    [],
                    0,
                    0,
                    0,
                    0,
                    0,
                    false,
                    0,
                    now.AddDays(-5),
                    now,
                    [],
                    0
                ),
            ],
            [],
            []
        );

        var analytics = new BoardFlowAnalyticsDto(
            boardId,
            30,
            2,
            8m,
            4,
            12m,
            1,
            1,
            16.5,
            14.0,
            32.0,
            28.0,
            [
                new ColumnDistributionDto(
                    activeColId,
                    "In Progress",
                    ColumnStage.Active,
                    null,
                    2,
                    8m,
                    1,
                    true
                ),
                new ColumnDistributionDto(
                    doneColId,
                    "Done",
                    ColumnStage.Done,
                    null,
                    0,
                    0m,
                    null,
                    false
                ),
            ],
            [],
            []
        );

        var prompt = SlidePromptFormatter.FormatTriageBoardPrompt(board, analytics, now);

        StringAssert.Contains(prompt, "Platform Launch");
        StringAssert.Contains(prompt, "OVER WIP: 2/1");
        StringAssert.Contains(prompt, "[PLT-1] Fix TLS Ingress");
        StringAssert.Contains(prompt, "BLOCKED(1)");
        StringAssert.Contains(prompt, "[PLT-2] Renew Billing Cert");
        StringAssert.Contains(prompt, "OVERDUE:2026-12-15");
        StringAssert.Contains(prompt, "UNPRIORITIZED");
        StringAssert.Contains(prompt, "update_card");
    }

    [TestMethod]
    public void FormatDailyStandupPrompt_IncludesFocusBucketsActiveTimerAndScopedBoard()
    {
        var boardId = Guid.NewGuid();
        var colId = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

        var focus = new MyFocusResponseDto(
            Overdue:
            [
                new FocusCardItemDto(
                    Guid.NewGuid(),
                    boardId,
                    "Core API",
                    "#2563eb",
                    "COR-10",
                    "Patch Auth Header",
                    colId,
                    "In Progress",
                    ColumnStage.Active,
                    null,
                    CardPriority.Urgent,
                    null,
                    now.AddDays(-1),
                    2m,
                    false,
                    600,
                    false
                ),
            ],
            DueToday: [],
            Upcoming: [],
            InProgressAndOther: [],
            ActiveTimer: new ActiveTimerDto(
                Guid.NewGuid(),
                boardId,
                "Core API",
                Guid.NewGuid(),
                "COR-12",
                "Write Migration",
                now.AddMinutes(-20),
                "Checking indexes"
            )
        );

        var scopedBoard = new BoardDetailDto(
            boardId,
            "Core API",
            null,
            "COR",
            "api",
            "#2563eb",
            BoardBackgroundType.Default,
            null,
            CardDensity.Comfortable,
            BoardRole.Owner,
            false,
            null,
            false,
            null,
            now,
            now,
            [],
            [],
            [],
            [],
            [],
            [],
            []
        );

        var scopedAnalytics = new BoardFlowAnalyticsDto(
            boardId,
            7,
            3,
            8m,
            5,
            13m,
            1,
            1,
            12,
            10,
            24,
            20,
            [],
            [],
            []
        );

        var prompt = SlidePromptFormatter.FormatDailyStandupPrompt(
            focus,
            scopedBoard,
            scopedAnalytics
        );

        StringAssert.Contains(prompt, "Active Running Timer");
        StringAssert.Contains(prompt, "[COR-12] Write Migration");
        StringAssert.Contains(prompt, "Checking indexes");
        StringAssert.Contains(prompt, "Overdue (1)");
        StringAssert.Contains(prompt, "[COR-10] Patch Auth Header");
        StringAssert.Contains(prompt, "Core API");
        StringAssert.Contains(prompt, "Recent 7d completed: 5 card(s)");
    }

    [TestMethod]
    public void FormatBreakDownCardPrompt_IncludesDescriptionChecklistsLinksAndBoardStructure()
    {
        var boardId = Guid.NewGuid();
        var colId = Guid.NewGuid();
        var labelId = Guid.NewGuid();
        var cardId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var board = new BoardDetailDto(
            boardId,
            "Billing V2",
            null,
            "BIL",
            "payments",
            "#2563eb",
            BoardBackgroundType.Default,
            null,
            CardDensity.Comfortable,
            BoardRole.Editor,
            false,
            null,
            false,
            null,
            now,
            now,
            [],
            [
                new BoardColumnDto(
                    colId,
                    boardId,
                    "To Do",
                    "H",
                    null,
                    null,
                    null,
                    false,
                    ColumnStage.Active,
                    false,
                    false,
                    null
                ),
            ],
            [],
            [new BoardLabelDto(labelId, boardId, "Backend", "#2563eb")],
            [],
            [],
            []
        );

        var card = new CardDetailDto(
            cardId,
            boardId,
            colId,
            null,
            7,
            "BIL-7",
            "Implement Stripe Webhook Idempotency",
            "Ensure replay-safe webhook ingestion with DB unique constraints.",
            "H",
            CardPriority.High,
            null,
            now.AddDays(3),
            null,
            8m,
            null,
            null,
            false,
            null,
            true,
            1,
            [labelId],
            [],
            [
                new CardChecklistDto(
                    Guid.NewGuid(),
                    cardId,
                    "Schema",
                    "H",
                    [
                        new CardChecklistItemDto(
                            Guid.NewGuid(),
                            Guid.NewGuid(),
                            "Add EventId index",
                            true,
                            "H",
                            null,
                            null,
                            null
                        ),
                        new CardChecklistItemDto(
                            Guid.NewGuid(),
                            Guid.NewGuid(),
                            "Write handler test",
                            false,
                            "V",
                            null,
                            null,
                            null
                        ),
                    ]
                ),
            ],
            [],
            [],
            [],
            [
                new CardLinkViewDto(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "BIL-4",
                    "Provision Stripe Key",
                    ColumnStage.Active,
                    false,
                    CardLinkDirection.BlockedBy,
                    now
                ),
            ],
            now,
            now,
            [],
            [],
            0
        );

        var prompt = SlidePromptFormatter.FormatBreakDownCardPrompt(board, card);

        StringAssert.Contains(prompt, "[BIL-7] \"Implement Stripe Webhook Idempotency\"");
        StringAssert.Contains(prompt, "Ensure replay-safe webhook ingestion");
        StringAssert.Contains(prompt, "Schema (1/2 completed)");
        StringAssert.Contains(prompt, "[x] Add EventId index");
        StringAssert.Contains(prompt, "[ ] Write handler test");
        StringAssert.Contains(prompt, "BlockedBy: [BIL-4] Provision Stripe Key");
        StringAssert.Contains(prompt, "Backend");
        StringAssert.Contains(prompt, "add_checklist_item");
    }
}
