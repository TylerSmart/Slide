using System.Globalization;
using System.Text;
using App.Core.Analytics;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Workspace;

namespace App.Core.Mcp;

public static class SlidePromptFormatter
{
    public static string FormatTriageBoardPrompt(
        BoardDetailDto board,
        BoardFlowAnalyticsDto analytics,
        DateTimeOffset? utcNow = null
    )
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(analytics);

        var now = utcNow ?? DateTimeOffset.UtcNow;
        var columnLookup = board.Columns.ToDictionary(c => c.Id);
        var activeCards = board
            .Cards.Where(c => !c.IsArchived)
            .Where(c =>
                !columnLookup.TryGetValue(c.ColumnId, out var col) || col.Stage != ColumnStage.Done
            )
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"You are triaging Slide Kanban board \"{board.Title}\" ({board.KeyPrefix}, BoardId: {board.Id})."
        );
        if (!string.IsNullOrWhiteSpace(board.Description))
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"Description: {board.Description}");
        }

        sb.AppendLine();
        sb.AppendLine("## Board Snapshot");
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"- Active open cards: {analytics.ActiveCardCount} ({analytics.ActiveStoryPoints:0.##} pts)"
        );
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"- Completed in last {analytics.WindowDays}d: {analytics.CompletedInWindowCount} ({analytics.CompletedInWindowPoints:0.##} pts)"
        );
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"- Blocked cards: {analytics.BlockedCardCount} · Overdue cards: {analytics.OverdueCardCount}"
        );
        if (analytics.FlowEfficiencyPercent.HasValue || analytics.CycleTimeSle85Hours.HasValue)
        {
            var effText = analytics.FlowEfficiencyPercent.HasValue
                ? $"{analytics.FlowEfficiencyPercent.Value:0.0}%"
                : "--";
            var sleText = analytics.CycleTimeSle85Hours.HasValue
                ? $"{analytics.CycleTimeSle85Hours.Value:0.0}h"
                : "--";
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"- Flow Efficiency: {effText} · 85th-percentile Cycle Time SLE: {sleText}"
            );
        }

        if (analytics.AgingWip is { Count: > 0 })
        {
            var overSle = analytics.AgingWip.Where(a => a.ExceedsSle).Take(5).ToList();
            if (overSle.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Aging WIP Exceeding 85th SLE");
                foreach (var item in overSle)
                {
                    sb.AppendLine(
                        CultureInfo.InvariantCulture,
                        $"- [{item.CardKey}] {item.Title} ({item.ColumnTitle}): {item.AgeInActiveHours:0.0}h active"
                    );
                }
            }
        }

        sb.AppendLine();
        sb.AppendLine("## Columns & WIP Compliance");
        foreach (var col in analytics.ColumnDistribution)
        {
            var wipText = col.WipLimit.HasValue
                ? col.IsOverWip
                    ? $" [OVER WIP: {col.CardCount}/{col.WipLimit.Value}]"
                    : $" [WIP: {col.CardCount}/{col.WipLimit.Value}]"
                : string.Empty;
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"- {col.Title} ({col.Stage}, ColumnId: {col.ColumnId}): {col.CardCount} card(s), {col.StoryPoints:0.##} pts{wipText}"
            );
        }

        var triageCandidates = activeCards
            .Select(c =>
            {
                var isOverdue = c.DueDate.HasValue && c.DueDate.Value < now;
                return new
                {
                    Card = c,
                    IsOverdue = isOverdue,
                    NeedsTriage = isOverdue
                        || c.IsBlocked
                        || c.Priority >= CardPriority.High
                        || c.Priority == CardPriority.None,
                };
            })
            .Where(x => x.NeedsTriage)
            .OrderByDescending(x => x.Card.IsBlocked)
            .ThenByDescending(x => x.IsOverdue)
            .ThenByDescending(x => x.Card.Priority)
            .ThenBy(x => x.Card.DueDate ?? DateTimeOffset.MaxValue)
            .Take(25)
            .ToList();

        sb.AppendLine();
        sb.AppendLine("## Cards Needing Attention");
        if (triageCandidates.Count == 0)
        {
            sb.AppendLine("- No blocked, overdue, high-priority, or unprioritized active cards.");
        }
        else
        {
            foreach (var item in triageCandidates)
            {
                var c = item.Card;
                var colTitle = columnLookup.TryGetValue(c.ColumnId, out var col)
                    ? col.Title
                    : "Unknown";
                var flags = new List<string>();
                if (c.IsBlocked)
                {
                    flags.Add($"BLOCKED({c.ActiveBlockerCount})");
                }
                if (item.IsOverdue)
                {
                    flags.Add($"OVERDUE:{c.DueDate:yyyy-MM-dd}");
                }
                else if (c.DueDate.HasValue)
                {
                    flags.Add($"Due:{c.DueDate:yyyy-MM-dd}");
                }
                if (c.Priority == CardPriority.None)
                {
                    flags.Add("UNPRIORITIZED");
                }
                if (c.IsFlagged)
                {
                    flags.Add("FLAGGED");
                }
                var typeSegment = !string.IsNullOrWhiteSpace(c.WorkItemTypeName)
                    ? $"Type: {c.WorkItemTypeName}, "
                    : string.Empty;
                var ptsText = c.StoryPoints.HasValue ? $"{c.StoryPoints.Value:0.##}pts" : "no-pts";
                var flagText = flags.Count > 0 ? $" [{string.Join(", ", flags)}]" : string.Empty;
                sb.AppendLine(
                    CultureInfo.InvariantCulture,
                    $"- [{c.CardKey}] {c.Title} (Id: {c.Id}, {typeSegment}Col: {colTitle}, Priority: {c.Priority}, {ptsText}){flagText}"
                );
            }
        }

        sb.AppendLine();
        sb.AppendLine("## Instructions");
        sb.AppendLine(
            "1. Identify bottlenecks (especially columns flagged OVER WIP), blocked dependencies, overdue items, and unprioritized cards."
        );
        sb.AppendLine(
            "2. Propose concrete triage recommendations (re-prioritizing, moving cards to clear WIP, unblocking or archiving stale work) referencing exact CardKeys."
        );
        sb.AppendLine(
            "3. Ask the user for confirmation before executing mutations, then apply approved changes using MCP tools (`update_card`, `move_card`, `archive_card`, `bulk_update_cards`, `add_comment`)."
        );

        return sb.ToString().TrimEnd();
    }

    public static string FormatDailyStandupPrompt(
        MyFocusResponseDto focus,
        BoardDetailDto? scopedBoard = null,
        BoardFlowAnalyticsDto? scopedAnalytics = null
    )
    {
        ArgumentNullException.ThrowIfNull(focus);

        var sb = new StringBuilder();
        sb.AppendLine("Prepare a concise daily standup summary from Slide workspace data.");

        if (focus.ActiveTimer is { } timer)
        {
            sb.AppendLine();
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"## Active Running Timer\n- [{timer.CardKey}] {timer.CardTitle} on \"{timer.BoardTitle}\" (started {timer.StartedAt:u}{(string.IsNullOrWhiteSpace(timer.Note) ? string.Empty : $", note: {timer.Note}")})"
            );
        }

        AppendFocusBucket(sb, "Overdue", focus.Overdue);
        AppendFocusBucket(sb, "Due Today", focus.DueToday);
        AppendFocusBucket(sb, "Upcoming (7 Days)", focus.Upcoming);
        AppendFocusBucket(sb, "In Progress & Backlog Focus", focus.InProgressAndOther);

        if (scopedBoard is not null && scopedAnalytics is not null)
        {
            sb.AppendLine();
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"## Scoped Board Context: \"{scopedBoard.Title}\" ({scopedBoard.KeyPrefix})"
            );
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"- Recent {scopedAnalytics.WindowDays}d completed: {scopedAnalytics.CompletedInWindowCount} card(s) ({scopedAnalytics.CompletedInWindowPoints:0.##} pts)"
            );
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"- Currently blocked: {scopedAnalytics.BlockedCardCount} · Overdue: {scopedAnalytics.OverdueCardCount}"
            );
        }

        sb.AppendLine();
        sb.AppendLine("## Output Format");
        sb.AppendLine(
            "Organize the standup brief into three short sections: **Recent Progress**, **Today's Top Priorities**, and **Risks & Blockers**. Include exact CardKeys and recommend starting or adjusting any timers or due dates if needed."
        );

        return sb.ToString().TrimEnd();
    }

    public static string FormatBreakDownCardPrompt(BoardDetailDto board, CardDetailDto card)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(card);

        var currentColumn = board.Columns.FirstOrDefault(c => c.Id == card.ColumnId);
        var labelNames = board
            .Labels.Where(l => card.LabelIds.Contains(l.Id))
            .Select(l => l.Name)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Break down Slide card [{card.CardKey}] \"{card.Title}\" (CardId: {card.Id}) on board \"{board.Title}\" (BoardId: {board.Id})."
        );
        sb.AppendLine();
        sb.AppendLine("## Card Details");
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"- Column: {currentColumn?.Title ?? "Unknown"} ({currentColumn?.Stage.ToString() ?? "Unknown"})"
        );
        sb.AppendLine(CultureInfo.InvariantCulture, $"- Priority: {card.Priority}");
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"- Story Points: {(card.StoryPoints.HasValue ? card.StoryPoints.Value.ToString("0.##", CultureInfo.InvariantCulture) : "Unestimated")}"
        );
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"- Due Date: {(card.DueDate.HasValue ? card.DueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "None")}"
        );
        if (labelNames.Count > 0)
        {
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"- Labels: {string.Join(", ", labelNames)}"
            );
        }
        if (card.IsBlocked)
        {
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"- Blocked by {card.ActiveBlockerCount} active dependency card(s)"
            );
        }

        sb.AppendLine();
        sb.AppendLine("## Description");
        sb.AppendLine(
            string.IsNullOrWhiteSpace(card.DescriptionMarkdown)
                ? "(No description provided.)"
                : card.DescriptionMarkdown
        );

        sb.AppendLine();
        sb.AppendLine("## Existing Checklists");
        if (card.Checklists.Count == 0)
        {
            sb.AppendLine("- None yet.");
        }
        else
        {
            foreach (var checklist in card.Checklists)
            {
                var done = checklist.Items.Count(i => i.IsCompleted);
                sb.AppendLine(
                    CultureInfo.InvariantCulture,
                    $"- {checklist.Title} ({done}/{checklist.Items.Count} completed)"
                );
                foreach (var item in checklist.Items)
                {
                    sb.AppendLine(
                        CultureInfo.InvariantCulture,
                        $"  - [{(item.IsCompleted ? 'x' : ' ')}] {item.Title}"
                    );
                }
            }
        }

        if (card.Links.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("## Related & Dependency Links");
            foreach (var link in card.Links)
            {
                sb.AppendLine(
                    CultureInfo.InvariantCulture,
                    $"- {link.Direction}: [{link.OtherCardKey}] {link.OtherCardTitle} ({link.OtherCardStage})"
                );
            }
        }

        sb.AppendLine();
        sb.AppendLine("## Available Board Columns & Labels");
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"- Columns: {string.Join(", ", board.Columns.Where(c => !c.IsArchived).Select(c => $"{c.Title} ({c.Id})"))}"
        );
        if (board.Labels.Count > 0)
        {
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"- Labels: {string.Join(", ", board.Labels.Select(l => $"{l.Name} ({l.Id})"))}"
            );
        }

        sb.AppendLine();
        sb.AppendLine("## Instructions");
        sb.AppendLine(
            "Propose an actionable implementation breakdown: either fine-grained checklist steps (`create_checklist` + `add_checklist_item`) or independent sub-cards linked back via `create_card` + `link_cards` (`SubCardOf` / `Blocks`). Highlight effort sizing and ask before mutating unless already requested."
        );

        return sb.ToString().TrimEnd();
    }

    private static void AppendFocusBucket(
        StringBuilder sb,
        string heading,
        IReadOnlyList<FocusCardItemDto> items
    )
    {
        sb.AppendLine();
        sb.AppendLine(CultureInfo.InvariantCulture, $"## {heading} ({items.Count})");
        if (items.Count == 0)
        {
            sb.AppendLine("- None.");
            return;
        }

        foreach (var item in items.Take(20))
        {
            var blocked = item.IsBlocked ? " [BLOCKED]" : string.Empty;
            var due = item.DueDate.HasValue ? $" · Due {item.DueDate:yyyy-MM-dd}" : string.Empty;
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"- [{item.CardKey}] {item.Title} ({item.BoardTitle} / {item.ColumnTitle}, Priority: {item.Priority}{due}){blocked}"
            );
        }
    }
}
