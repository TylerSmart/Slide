using System.Globalization;
using App.Core.Boards;
using App.Core.Cards;

namespace App.Core.Analytics;

public static class FlowAnalyticsCalculator
{
    private static readonly HashSet<string> NonDeliveryResolutions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "Won't Do",
        "Wont Do",
        "Duplicate",
        "Invalid",
        "Cancelled",
        "Canceled",
    };

    public static bool IsNonDeliveryResolution(string? resolution) =>
        !string.IsNullOrWhiteSpace(resolution)
        && NonDeliveryResolutions.Contains(resolution.Trim());

    public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    public static double ComputeElapsedHours(
        DateTimeOffset start,
        DateTimeOffset end,
        bool excludeWeekends,
        TimeZoneInfo tz
    )
    {
        if (end <= start)
        {
            return 0d;
        }

        if (!excludeWeekends)
        {
            return (end - start).TotalHours;
        }

        var totalHours = 0d;
        var startLocalDate = TimeZoneInfo.ConvertTime(start, tz).Date;
        var endLocalDate = TimeZoneInfo.ConvertTime(end, tz).Date;

        for (var day = startLocalDate; day <= endLocalDate; day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            var dayStart = ToLocalDayBoundary(day, TimeSpan.Zero, tz);
            var dayEnd = ToLocalDayBoundary(day.AddDays(1), TimeSpan.Zero, tz);
            var segStart = start > dayStart ? start : dayStart;
            var segEnd = end < dayEnd ? end : dayEnd;
            if (segEnd > segStart)
            {
                totalHours += (segEnd - segStart).TotalHours;
            }
        }

        return totalHours;
    }

    public static BoardFlowAnalyticsDto Compute(
        Guid boardId,
        int windowDays,
        IReadOnlyList<AnalyticsColumnInput> columns,
        IReadOnlyList<AnalyticsCardInput> cards,
        IReadOnlyList<AnalyticsTransitionInput> activities,
        DateTimeOffset? nowOverride = null,
        bool excludeWeekends = false,
        bool windowRelativeCfd = false,
        string? timeZoneId = null
    )
    {
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var tz = ResolveTimeZone(timeZoneId);
        var clampedWindow = Math.Clamp(windowDays, 7, 365);
        var localNow = TimeZoneInfo.ConvertTime(now, tz);
        var windowEndDay = localNow.Date;
        var windowStartDay = windowEndDay.AddDays(-(clampedWindow - 1));
        var windowStart = ToLocalDayBoundary(windowStartDay, TimeSpan.Zero, tz);

        var activeColumnsById = columns.Where(c => !c.IsArchived).ToDictionary(c => c.Id, c => c);
        var archivedColumnIds = columns.Where(c => c.IsArchived).Select(c => c.Id).ToHashSet();

        var liveCards = cards
            .Where(c => !c.IsArchived && !archivedColumnIds.Contains(c.ColumnId))
            .ToList();

        var openCards = liveCards.Where(c => c.CurrentStage != ColumnStage.Done).ToList();

        var activeCardCount = openCards.Count;
        var activeStoryPoints = openCards.Sum(c => c.StoryPoints ?? 0m);
        var blockedCardCount = openCards.Count(c => c.IsBlocked);
        var localToday = DateOnly.FromDateTime(windowEndDay);
        var overdueCardCount = openCards.Count(c =>
            CardDueDateHelper.IsOverdue(c.DueDate, localToday)
        );

        var stageTransitionsByCard = activities
            .Where(a => a.ToStage.HasValue || a.FromStage.HasValue)
            .OrderBy(a => a.OccurredAt)
            .GroupBy(a => a.CardId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var completedInWindowRaw = cards
            .Where(c =>
                !c.IsArchived
                && c.CompletedAt.HasValue
                && c.CompletedAt.Value >= windowStart
                && c.CompletedAt.Value <= now
            )
            .ToList();

        var excludedNonDeliveryCount = completedInWindowRaw.Count(c =>
            IsNonDeliveryResolution(c.Resolution)
        );

        var completedInWindow = completedInWindowRaw
            .Where(c => !IsNonDeliveryResolution(c.Resolution))
            .ToList();

        var leadTimes = new List<double>(completedInWindow.Count);
        var cycleTimes = new List<double>(completedInWindow.Count);

        foreach (var card in completedInWindow)
        {
            var completedAt = card.CompletedAt!.Value;
            leadTimes.Add(
                Math.Max(0d, ComputeElapsedHours(card.CreatedAt, completedAt, excludeWeekends, tz))
            );

            stageTransitionsByCard.TryGetValue(card.Id, out var cardHistory);
            cycleTimes.Add(
                ComputeCompletedCycleHours(card, cardHistory, completedAt, excludeWeekends, tz)
            );
        }

        var avgCycle = cycleTimes.Count > 0 ? Math.Round(cycleTimes.Average(), 1) : (double?)null;
        var totalCycleSum = cycleTimes.Sum();
        var totalLeadSum = leadTimes.Sum();
        var medCycle = ComputeMedian(cycleTimes);
        var sle85 = ComputePercentile(cycleTimes, 0.85);
        var avgLead = leadTimes.Count > 0 ? Math.Round(leadTimes.Average(), 1) : (double?)null;
        var medLead = ComputeMedian(leadTimes);
        var flowEfficiency =
            leadTimes.Count == 0 ? (double?)null
            : totalLeadSum > 0.0001
                ? Math.Round(Math.Clamp(100.0 * totalCycleSum / totalLeadSum, 0.0, 100.0), 1)
            : 100.0;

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
            completedInWindow,
            tz
        );

        var cfd = ComputeCumulativeFlow(
            windowStartDay,
            windowEndDay,
            cards,
            stageTransitionsByCard,
            windowRelativeCfd,
            tz
        );

        var agingWip = ComputeAgingWip(
            liveCards,
            activeColumnsById,
            stageTransitionsByCard,
            now,
            sle85,
            excludeWeekends,
            tz
        );

        var epicBurnup = ComputeEpicBurnup(liveCards);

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
            cfd,
            sle85,
            flowEfficiency,
            excludedNonDeliveryCount,
            excludeWeekends,
            windowRelativeCfd,
            string.IsNullOrWhiteSpace(timeZoneId) ? tz.Id : timeZoneId.Trim(),
            agingWip,
            epicBurnup
        );
    }

    private static double ComputeCompletedCycleHours(
        AnalyticsCardInput card,
        IReadOnlyList<AnalyticsTransitionInput>? cardHistory,
        DateTimeOffset completedAt,
        bool excludeWeekends,
        TimeZoneInfo tz
    )
    {
        if (cardHistory is not { Count: > 0 })
        {
            return Math.Max(
                0d,
                ComputeElapsedHours(card.CreatedAt, completedAt, excludeWeekends, tz)
            );
        }

        var (summedActive, sawActive, firstDone) = SumActiveDwell(
            card.CreatedAt,
            cardHistory,
            completedAt,
            excludeWeekends,
            tz
        );

        if (sawActive)
        {
            return Math.Max(0d, summedActive);
        }

        if (firstDone.HasValue)
        {
            return Math.Max(
                0d,
                ComputeElapsedHours(firstDone.Value, completedAt, excludeWeekends, tz)
            );
        }

        return Math.Max(0d, ComputeElapsedHours(card.CreatedAt, completedAt, excludeWeekends, tz));
    }

    private static (
        double TotalActiveHours,
        bool SawActive,
        DateTimeOffset? FirstDoneAt
    ) SumActiveDwell(
        DateTimeOffset createdAt,
        IReadOnlyList<AnalyticsTransitionInput> cardHistory,
        DateTimeOffset cutoff,
        bool excludeWeekends,
        TimeZoneInfo tz
    )
    {
        var totalActiveHours = 0d;
        var sawActive = false;
        DateTimeOffset? activeStart = null;
        DateTimeOffset? firstDone = null;
        var checkedInitialStage = false;

        foreach (var entry in cardHistory)
        {
            if (entry.OccurredAt > cutoff)
            {
                break;
            }

            if (!checkedInitialStage)
            {
                checkedInitialStage = true;
                if (
                    entry.EventType != CardActivityType.Created
                    && entry.FromStage == ColumnStage.Active
                )
                {
                    activeStart = createdAt <= entry.OccurredAt ? createdAt : entry.OccurredAt;
                    sawActive = true;
                }
            }

            if (entry.ToStage == ColumnStage.Active)
            {
                if (!activeStart.HasValue)
                {
                    activeStart = entry.OccurredAt;
                }
                sawActive = true;
            }
            else if (entry.ToStage.HasValue && activeStart.HasValue)
            {
                totalActiveHours += ComputeElapsedHours(
                    activeStart.Value,
                    entry.OccurredAt,
                    excludeWeekends,
                    tz
                );
                activeStart = null;
            }

            if (entry.ToStage == ColumnStage.Done && !firstDone.HasValue)
            {
                firstDone = entry.OccurredAt;
            }
        }

        if (activeStart.HasValue)
        {
            totalActiveHours += ComputeElapsedHours(activeStart.Value, cutoff, excludeWeekends, tz);
        }

        return (totalActiveHours, sawActive, firstDone);
    }

    private static List<AgingWipItemDto> ComputeAgingWip(
        IReadOnlyList<AnalyticsCardInput> liveCards,
        IReadOnlyDictionary<Guid, AnalyticsColumnInput> activeColumnsById,
        IReadOnlyDictionary<Guid, List<AnalyticsTransitionInput>> stageTransitionsByCard,
        DateTimeOffset now,
        double? sle85Hours,
        bool excludeWeekends,
        TimeZoneInfo tz
    )
    {
        var result = new List<AgingWipItemDto>();

        foreach (var card in liveCards)
        {
            if (card.CurrentStage != ColumnStage.Active)
            {
                continue;
            }

            stageTransitionsByCard.TryGetValue(card.Id, out var history);
            var enteredAt = card.ColumnEnteredAt ?? card.CreatedAt;
            double activeHours;
            if (history is { Count: > 0 })
            {
                var (summed, sawActive, _) = SumActiveDwell(
                    card.CreatedAt,
                    history,
                    now,
                    excludeWeekends,
                    tz
                );
                activeHours = sawActive
                    ? summed
                    : ComputeElapsedHours(enteredAt, now, excludeWeekends, tz);
            }
            else
            {
                activeHours = ComputeElapsedHours(enteredAt, now, excludeWeekends, tz);
            }

            var colHours = ComputeElapsedHours(enteredAt, now, excludeWeekends, tz);
            var roundedActive = Math.Round(Math.Max(0d, activeHours), 1);
            var roundedCol = Math.Round(Math.Max(0d, colHours), 1);
            var colTitle = activeColumnsById.TryGetValue(card.ColumnId, out var col)
                ? col.Title
                : string.Empty;

            result.Add(
                new AgingWipItemDto(
                    card.Id,
                    card.CardKey,
                    card.Title,
                    card.ColumnId,
                    colTitle,
                    roundedActive,
                    roundedCol,
                    sle85Hours,
                    sle85Hours.HasValue && roundedActive > sle85Hours.Value,
                    card.IsBlocked,
                    card.IsFlagged
                )
            );
        }

        return result
            .OrderByDescending(i => i.AgeInActiveHours)
            .ThenByDescending(i => i.IsBlocked)
            .ThenBy(i => i.CardKey, StringComparer.Ordinal)
            .Take(25)
            .ToList();
    }

    private static List<EpicBurnupItemDto> ComputeEpicBurnup(
        IReadOnlyList<AnalyticsCardInput> liveCards
    )
    {
        var eligible = liveCards.Where(c => !IsNonDeliveryResolution(c.Resolution)).ToList();
        var childrenByParent = new Dictionary<Guid, List<AnalyticsCardInput>>();

        foreach (var c in eligible)
        {
            if (c.ParentCardId is { } parentId && parentId != c.Id)
            {
                if (!childrenByParent.TryGetValue(parentId, out var list))
                {
                    list = [];
                    childrenByParent[parentId] = list;
                }
                list.Add(c);
            }
        }

        var result = new List<EpicBurnupItemDto>();

        foreach (var parent in eligible)
        {
            if (!childrenByParent.ContainsKey(parent.Id))
            {
                continue;
            }

            var visited = new HashSet<Guid> { parent.Id };
            var queue = new Queue<AnalyticsCardInput>(childrenByParent[parent.Id]);
            var totalChildren = 0;
            var completedChildren = 0;
            var totalPoints = 0m;
            var completedPoints = 0m;

            while (queue.Count > 0)
            {
                var child = queue.Dequeue();
                if (!visited.Add(child.Id))
                {
                    continue;
                }

                totalChildren++;
                var pts = child.StoryPoints ?? 0m;
                totalPoints += pts;
                if (child.CurrentStage == ColumnStage.Done)
                {
                    completedChildren++;
                    completedPoints += pts;
                }

                if (childrenByParent.TryGetValue(child.Id, out var nested))
                {
                    foreach (var n in nested)
                    {
                        queue.Enqueue(n);
                    }
                }
            }

            if (totalChildren == 0)
            {
                continue;
            }

            var pct = (int)Math.Round(100.0 * completedChildren / totalChildren);
            result.Add(
                new EpicBurnupItemDto(
                    parent.Id,
                    parent.CardKey,
                    parent.Title,
                    totalChildren,
                    completedChildren,
                    totalPoints,
                    completedPoints,
                    pct
                )
            );
        }

        return result
            .OrderByDescending(e => e.CompletionPercent)
            .ThenByDescending(e => e.TotalChildCards)
            .ThenBy(e => e.CardKey, StringComparer.Ordinal)
            .Take(20)
            .ToList();
    }

    private static List<WeeklyThroughputPointDto> ComputeWeeklyThroughput(
        DateTime windowStartDay,
        DateTime windowEndDay,
        IReadOnlyList<AnalyticsCardInput> completedCards,
        TimeZoneInfo tz
    )
    {
        var firstMonday = GetMondayOfWeek(windowStartDay);
        var lastMonday = GetMondayOfWeek(windowEndDay);

        var buckets = new Dictionary<DateTime, (int Count, decimal Points)>();
        foreach (var card in completedCards)
        {
            var localCompletedDate = TimeZoneInfo.ConvertTime(card.CompletedAt!.Value, tz).Date;
            var week = GetMondayOfWeek(localCompletedDate);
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
        IReadOnlyDictionary<Guid, List<AnalyticsTransitionInput>> stageTransitionsByCard,
        bool windowRelativeCfd,
        TimeZoneInfo tz
    )
    {
        var baselineDoneCards = 0;
        var baselineDonePoints = 0m;
        if (windowRelativeCfd)
        {
            var preWindowEnd = ToLocalDayBoundary(windowStartDay, TimeSpan.Zero, tz).AddTicks(-1);
            foreach (var card in cards)
            {
                if (card.CreatedAt > preWindowEnd)
                {
                    continue;
                }
                if (
                    card.IsArchived
                    && (!card.ArchivedAt.HasValue || card.ArchivedAt.Value <= preWindowEnd)
                )
                {
                    continue;
                }
                if (ResolveStageAt(card, preWindowEnd, stageTransitionsByCard) == ColumnStage.Done)
                {
                    baselineDoneCards++;
                    baselineDonePoints += card.StoryPoints ?? 0m;
                }
            }
        }

        var result = new List<CfdPointDto>();
        for (var day = windowStartDay; day <= windowEndDay; day = day.AddDays(1))
        {
            var endOfDay = ToLocalDayBoundary(day.AddDays(1), TimeSpan.Zero, tz).AddTicks(-1);
            var backlogCards = 0;
            var activeCards = 0;
            var doneCards = 0;
            var backlogPoints = 0m;
            var activePoints = 0m;
            var donePoints = 0m;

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

            if (windowRelativeCfd)
            {
                doneCards = Math.Max(0, doneCards - baselineDoneCards);
                donePoints = Math.Max(0m, donePoints - baselineDonePoints);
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

    private static DateTimeOffset ToLocalDayBoundary(
        DateTime localDate,
        TimeSpan timeOfDay,
        TimeZoneInfo tz
    )
    {
        var local = DateTime.SpecifyKind(localDate.Date + timeOfDay, DateTimeKind.Unspecified);
        if (tz.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }

        var utc = TimeZoneInfo.ConvertTimeToUtc(local, tz);
        return new DateTimeOffset(utc, TimeSpan.Zero);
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

    private static double? ComputePercentile(List<double> sortedValues, double percentile)
    {
        if (sortedValues.Count == 0)
        {
            return null;
        }

        if (sortedValues.Count == 1)
        {
            return Math.Round(sortedValues[0], 1);
        }

        var index = percentile * (sortedValues.Count - 1);
        var lower = (int)Math.Floor(index);
        var upper = (int)Math.Ceiling(index);
        var weight = index - lower;
        var value = sortedValues[lower] + (sortedValues[upper] - sortedValues[lower]) * weight;
        return Math.Round(value, 1);
    }
}
