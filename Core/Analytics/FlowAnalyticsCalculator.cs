using System.Globalization;
using App.Core.Boards;
using App.Core.Cards;

namespace App.Core.Analytics;

public static class FlowAnalyticsCalculator
{
    public static BoardFlowAnalyticsDto Compute(
        Guid boardId,
        int windowDays,
        IReadOnlyList<AnalyticsColumnInput> columns,
        IReadOnlyList<AnalyticsCardInput> cards,
        IReadOnlyList<AnalyticsTransitionInput> activities,
        DateTimeOffset? nowOverride = null
    )
    {
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var clampedWindow = Math.Clamp(windowDays, 7, 365);
        var windowEndDay = now.UtcDateTime.Date;
        var windowStartDay = windowEndDay.AddDays(-(clampedWindow - 1));
        var windowStart = new DateTimeOffset(windowStartDay, TimeSpan.Zero);

        var archivedColumnIds = columns.Where(c => c.IsArchived).Select(c => c.Id).ToHashSet();

        var liveCards = cards
            .Where(c => !c.IsArchived && !archivedColumnIds.Contains(c.ColumnId))
            .ToList();

        var activeCardCount = liveCards.Count;
        var activeStoryPoints = liveCards.Sum(c => c.StoryPoints ?? 0m);
        var blockedCardCount = liveCards.Count(c => c.IsBlocked);
        var localToday = DateOnly.FromDateTime(now.UtcDateTime);
        var overdueCardCount = liveCards.Count(c =>
            c.CurrentStage != ColumnStage.Done && CardDueDateHelper.IsOverdue(c.DueDate, localToday)
        );

        var stageTransitionsByCard = activities
            .Where(a => a.ToStage.HasValue || a.FromStage.HasValue)
            .OrderBy(a => a.OccurredAt)
            .GroupBy(a => a.CardId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var completedInWindow = cards
            .Where(c =>
                !c.IsArchived
                && c.CompletedAt.HasValue
                && c.CompletedAt.Value >= windowStart
                && c.CompletedAt.Value <= now
            )
            .ToList();

        var leadTimes = new List<double>(completedInWindow.Count);
        var cycleTimes = new List<double>(completedInWindow.Count);

        foreach (var card in completedInWindow)
        {
            var completedAt = card.CompletedAt!.Value;
            leadTimes.Add(Math.Max(0d, (completedAt - card.CreatedAt).TotalHours));

            DateTimeOffset? activeStart = null;
            if (stageTransitionsByCard.TryGetValue(card.Id, out var cardHistory))
            {
                activeStart = cardHistory
                    .Where(a => a.ToStage == ColumnStage.Active && a.OccurredAt <= completedAt)
                    .Select(a => (DateTimeOffset?)a.OccurredAt)
                    .FirstOrDefault();

                activeStart ??= cardHistory
                    .Where(a => a.ToStage == ColumnStage.Done && a.OccurredAt <= completedAt)
                    .Select(a => (DateTimeOffset?)a.OccurredAt)
                    .FirstOrDefault();
            }

            cycleTimes.Add(
                Math.Max(0d, (completedAt - (activeStart ?? card.CreatedAt)).TotalHours)
            );
        }

        var avgCycle = cycleTimes.Count > 0 ? Math.Round(cycleTimes.Average(), 1) : (double?)null;
        var medCycle = ComputeMedian(cycleTimes);
        var avgLead = leadTimes.Count > 0 ? Math.Round(leadTimes.Average(), 1) : (double?)null;
        var medLead = ComputeMedian(leadTimes);

        var distribution = columns
            .Where(c => !c.IsArchived)
            .OrderBy(c => c.Position, StringComparer.Ordinal)
            .Select(col =>
            {
                var inCol = liveCards.Where(c => c.ColumnId == col.Id).ToList();
                var count = inCol.Count;
                var pts = inCol.Sum(c => c.StoryPoints ?? 0m);
                return new ColumnDistributionDto(
                    col.Id,
                    col.Title,
                    col.Stage,
                    col.Color,
                    count,
                    pts,
                    col.WipLimit,
                    col.WipLimit.HasValue && count > col.WipLimit.Value
                );
            })
            .ToList();

        var weeklyThroughput = ComputeWeeklyThroughput(
            windowStartDay,
            windowEndDay,
            completedInWindow
        );

        var cfd = ComputeCumulativeFlow(
            windowStartDay,
            windowEndDay,
            cards,
            stageTransitionsByCard
        );

        return new BoardFlowAnalyticsDto(
            boardId,
            clampedWindow,
            activeCardCount,
            activeStoryPoints,
            completedInWindow.Count,
            completedInWindow.Sum(c => c.StoryPoints ?? 0m),
            blockedCardCount,
            overdueCardCount,
            avgCycle,
            medCycle,
            avgLead,
            medLead,
            distribution,
            weeklyThroughput,
            cfd
        );
    }

    private static List<WeeklyThroughputPointDto> ComputeWeeklyThroughput(
        DateTime windowStartDay,
        DateTime windowEndDay,
        IReadOnlyList<AnalyticsCardInput> completedCards
    )
    {
        var firstMonday = GetMondayOfWeek(windowStartDay);
        var lastMonday = GetMondayOfWeek(windowEndDay);

        var buckets = new Dictionary<DateTime, (int Count, decimal Points)>();
        foreach (var card in completedCards)
        {
            var week = GetMondayOfWeek(card.CompletedAt!.Value.UtcDateTime.Date);
            buckets.TryGetValue(week, out var existing);
            buckets[week] = (existing.Count + 1, existing.Points + (card.StoryPoints ?? 0m));
        }

        var result = new List<WeeklyThroughputPointDto>();
        for (var monday = firstMonday; monday <= lastMonday; monday = monday.AddDays(7))
        {
            buckets.TryGetValue(monday, out var val);
            result.Add(
                new WeeklyThroughputPointDto(
                    monday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    val.Count,
                    val.Points
                )
            );
        }

        return result;
    }

    private static List<CfdPointDto> ComputeCumulativeFlow(
        DateTime windowStartDay,
        DateTime windowEndDay,
        IReadOnlyList<AnalyticsCardInput> cards,
        IReadOnlyDictionary<Guid, List<AnalyticsTransitionInput>> stageTransitionsByCard
    )
    {
        var result = new List<CfdPointDto>();
        for (var day = windowStartDay; day <= windowEndDay; day = day.AddDays(1))
        {
            var endOfDay = new DateTimeOffset(day.AddDays(1).AddTicks(-1), TimeSpan.Zero);
            var backlogCards = 0;
            var activeCards = 0;
            var doneCards = 0;
            decimal backlogPoints = 0m;
            decimal activePoints = 0m;
            decimal donePoints = 0m;

            foreach (var card in cards)
            {
                if (card.CreatedAt > endOfDay)
                {
                    continue;
                }

                if (
                    card.IsArchived
                    && (!card.ArchivedAt.HasValue || card.ArchivedAt.Value <= endOfDay)
                )
                {
                    continue;
                }

                var stage = ResolveStageAt(card, endOfDay, stageTransitionsByCard);
                var pts = card.StoryPoints ?? 0m;
                switch (stage)
                {
                    case ColumnStage.Backlog:
                        backlogCards++;
                        backlogPoints += pts;
                        break;
                    case ColumnStage.Active:
                        activeCards++;
                        activePoints += pts;
                        break;
                    case ColumnStage.Done:
                        doneCards++;
                        donePoints += pts;
                        break;
                }
            }

            result.Add(
                new CfdPointDto(
                    day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    backlogCards,
                    activeCards,
                    doneCards,
                    backlogPoints,
                    activePoints,
                    donePoints
                )
            );
        }

        return result;
    }

    private static ColumnStage ResolveStageAt(
        AnalyticsCardInput card,
        DateTimeOffset endOfDay,
        IReadOnlyDictionary<Guid, List<AnalyticsTransitionInput>> stageTransitionsByCard
    )
    {
        if (!stageTransitionsByCard.TryGetValue(card.Id, out var history) || history.Count == 0)
        {
            return card.CurrentStage;
        }

        ColumnStage? lastBefore = null;
        for (var i = 0; i < history.Count; i++)
        {
            var entry = history[i];
            if (entry.OccurredAt <= endOfDay)
            {
                if (entry.ToStage.HasValue)
                {
                    lastBefore = entry.ToStage.Value;
                }
            }
            else if (lastBefore is null && entry.FromStage.HasValue)
            {
                return entry.FromStage.Value;
            }
            else if (lastBefore.HasValue)
            {
                return lastBefore.Value;
            }
        }

        return lastBefore ?? card.CurrentStage;
    }

    private static DateTime GetMondayOfWeek(DateTime date)
    {
        var diff = ((int)date.DayOfWeek + 6) % 7;
        return date.Date.AddDays(-diff);
    }

    private static double? ComputeMedian(List<double> values)
    {
        if (values.Count == 0)
        {
            return null;
        }

        values.Sort();
        var mid = values.Count / 2;
        var median = values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2.0;
        return Math.Round(median, 1);
    }
}
