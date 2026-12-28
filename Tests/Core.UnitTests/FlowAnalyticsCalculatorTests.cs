using App.Core.Analytics;
using App.Core.Boards;

namespace App.Core.UnitTests;

[TestClass]
public sealed class FlowAnalyticsCalculatorTests
{
    [TestMethod]
    public void Compute_CalculatesLeadCycleThroughputCfdAndWip()
    {
        var boardId = Guid.NewGuid();
        var colBacklog = Guid.NewGuid();
        var colActive = Guid.NewGuid();
        var colDone = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

        IReadOnlyList<AnalyticsColumnInput> columns =
        [
            new(colBacklog, "Backlog", "7", ColumnStage.Backlog, null, null, false),
            new(colActive, "In Progress", "H", ColumnStage.Active, "#d97706", 1, false),
            new(colDone, "Done", "V", ColumnStage.Done, "#16a34a", null, false),
        ];

        var card1Id = Guid.NewGuid(); // Created 5d ago, Active 3d ago, Done 1d ago -> Lead 96h, Cycle 48h
        var card2Id = Guid.NewGuid(); // Created 2d ago in Active, Done 1d ago -> Lead 24h, Cycle 24h
        var card3Id = Guid.NewGuid(); // Still in Active (2 cards in Active -> over WIP of 1), overdue & blocked
        var card4Id = Guid.NewGuid(); // Still in Active

        IReadOnlyList<AnalyticsCardInput> cards =
        [
            new(
                card1Id,
                colDone,
                ColumnStage.Done,
                CardPriority.High,
                5m,
                now.AddDays(-5),
                now.AddDays(-1),
                now.AddDays(-1),
                false,
                null,
                false
            ),
            new(
                card2Id,
                colDone,
                ColumnStage.Done,
                CardPriority.Medium,
                3m,
                now.AddDays(-2),
                null,
                now.AddDays(-1),
                false,
                null,
                false
            ),
            new(
                card3Id,
                colActive,
                ColumnStage.Active,
                CardPriority.Urgent,
                2m,
                now.AddDays(-3),
                now.AddDays(-1),
                null,
                false,
                null,
                true
            ),
            new(
                card4Id,
                colActive,
                ColumnStage.Active,
                CardPriority.Low,
                1m,
                now.AddDays(-1),
                null,
                null,
                false,
                null,
                false
            ),
        ];

        IReadOnlyList<AnalyticsTransitionInput> activities =
        [
            new(card1Id, CardActivityType.Created, null, ColumnStage.Backlog, now.AddDays(-5)),
            new(
                card1Id,
                CardActivityType.Moved,
                ColumnStage.Backlog,
                ColumnStage.Active,
                now.AddDays(-3)
            ),
            new(
                card1Id,
                CardActivityType.Moved,
                ColumnStage.Active,
                ColumnStage.Done,
                now.AddDays(-1)
            ),
            new(card2Id, CardActivityType.Created, null, ColumnStage.Active, now.AddDays(-2)),
            new(
                card2Id,
                CardActivityType.Moved,
                ColumnStage.Active,
                ColumnStage.Done,
                now.AddDays(-1)
            ),
        ];

        var result = FlowAnalyticsCalculator.Compute(boardId, 14, columns, cards, activities, now);

        Assert.AreEqual(boardId, result.BoardId);
        Assert.AreEqual(14, result.WindowDays);
        Assert.AreEqual(2, result.ActiveCardCount);
        Assert.AreEqual(3m, result.ActiveStoryPoints);
        Assert.AreEqual(2, result.CompletedInWindowCount);
        Assert.AreEqual(8m, result.CompletedInWindowPoints);
        Assert.AreEqual(1, result.BlockedCardCount);
        Assert.AreEqual(1, result.OverdueCardCount);
        Assert.AreEqual(36.0, result.AverageCycleTimeHours);
        Assert.AreEqual(36.0, result.MedianCycleTimeHours);
        Assert.AreEqual(60.0, result.AverageLeadTimeHours);
        Assert.AreEqual(60.0, result.MedianLeadTimeHours);

        Assert.HasCount(3, result.ColumnDistribution);
        var activeDist = result.ColumnDistribution[1];
        Assert.AreEqual(2, activeDist.CardCount);
        Assert.AreEqual(3m, activeDist.StoryPoints);
        Assert.IsTrue(activeDist.IsOverWip);

        Assert.HasCount(14, result.CumulativeFlow);
        // 4 days ago: card1 in Backlog, card3 & card2 & card4 not yet active/created
        var fourDaysAgo = result.CumulativeFlow.First(p => p.DateIso == "2026-12-13");
        Assert.AreEqual(1, fourDaysAgo.BacklogCards);
        Assert.AreEqual(0, fourDaysAgo.ActiveCards);

        // Today: 0 Backlog, 2 Active (3pts), 2 Done (8pts)
        var today = result.CumulativeFlow[^1];
        Assert.AreEqual(0, today.BacklogCards);
        Assert.AreEqual(2, today.ActiveCards);
        Assert.AreEqual(2, today.DoneCards);
        Assert.AreEqual(3m, today.ActivePoints);
        Assert.AreEqual(8m, today.DonePoints);
        Assert.AreEqual(60.0, result.FlowEfficiencyPercent);
        Assert.AreEqual(44.4, result.CycleTimeSle85Hours);
    }

    [TestMethod]
    public void Compute_SumsActiveDwellExcludesWeekendsNonDeliveryAndComputesAgingWipAndEpicBurnup()
    {
        var boardId = Guid.NewGuid();
        var colBacklog = Guid.NewGuid();
        var colActive = Guid.NewGuid();
        var colDone = Guid.NewGuid();
        // Wednesday 2026-12-23 12:00 UTC
        var now = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

        IReadOnlyList<AnalyticsColumnInput> columns =
        [
            new(colBacklog, "Backlog", "7", ColumnStage.Backlog, null, null, false),
            new(colActive, "In Progress", "H", ColumnStage.Active, null, null, false),
            new(colDone, "Done", "V", ColumnStage.Done, null, null, false),
        ];

        var epicId = Guid.NewGuid();
        var donePauseResumeId = Guid.NewGuid();
        var wontDoId = Guid.NewGuid();
        var activeAgingId = Guid.NewGuid();

        IReadOnlyList<AnalyticsCardInput> cards =
        [
            new(
                epicId,
                colActive,
                ColumnStage.Active,
                CardPriority.High,
                8m,
                now.AddDays(-10),
                null,
                null,
                false,
                null,
                false,
                "FLOW-1",
                "Parent Epic"
            ),
            // Created Friday Dec 18 12:00 -> Active Fri 12:00..Mon Dec 21 12:00 (24h weekday; Sat/Sun excluded!)
            // Paused to Backlog Mon 12:00..Tue 12:00 -> Back to Active Tue 12:00..Wed 12:00 (+24h) => Summed Active = 48h!
            new(
                donePauseResumeId,
                colDone,
                ColumnStage.Done,
                CardPriority.Medium,
                5m,
                new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero),
                null,
                now,
                false,
                null,
                false,
                "FLOW-2",
                "Delivered Story",
                "Done",
                ParentCardId: epicId
            ),
            // Won't Do must be excluded from delivery throughput/cycle/lead & Epic Burnup scope
            new(
                wontDoId,
                colDone,
                ColumnStage.Done,
                CardPriority.Low,
                3m,
                now.AddDays(-8),
                null,
                now.AddDays(-1),
                false,
                null,
                false,
                "FLOW-3",
                "Cancelled Story",
                "Won't Do",
                ParentCardId: epicId
            ),
            // Aging WIP child under Epic (exceeds 48h SLE once weekend excluded? Active since Thu Dec 17 12:00 -> Thu 12h + Fri 24h + Mon 24h + Tue 24h + Wed 12h = 96h)
            new(
                activeAgingId,
                colActive,
                ColumnStage.Active,
                CardPriority.Urgent,
                3m,
                new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero),
                null,
                null,
                false,
                null,
                true,
                "FLOW-4",
                "Aged Child Task",
                ColumnEnteredAt: new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero),
                ParentCardId: epicId,
                IsFlagged: true
            ),
        ];

        var fri = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
        var mon = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
        var tue = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        IReadOnlyList<AnalyticsTransitionInput> activities =
        [
            new(donePauseResumeId, CardActivityType.Created, null, ColumnStage.Active, fri),
            new(
                donePauseResumeId,
                CardActivityType.Moved,
                ColumnStage.Active,
                ColumnStage.Backlog,
                mon
            ),
            new(
                donePauseResumeId,
                CardActivityType.Moved,
                ColumnStage.Backlog,
                ColumnStage.Active,
                tue
            ),
            new(
                donePauseResumeId,
                CardActivityType.Moved,
                ColumnStage.Active,
                ColumnStage.Done,
                now
            ),
        ];

        var result = FlowAnalyticsCalculator.Compute(
            boardId,
            14,
            columns,
            cards,
            activities,
            nowOverride: now,
            excludeWeekends: true,
            windowRelativeCfd: true,
            timeZoneId: "UTC"
        );

        Assert.AreEqual(1, result.CompletedInWindowCount);
        Assert.AreEqual(5m, result.CompletedInWindowPoints);
        Assert.AreEqual(1, result.ExcludedNonDeliveryCount);
        Assert.AreEqual(48.0, result.AverageCycleTimeHours);
        Assert.AreEqual(72.0, result.AverageLeadTimeHours);
        Assert.AreEqual(66.7, result.FlowEfficiencyPercent);
        Assert.AreEqual(48.0, result.CycleTimeSle85Hours);
        Assert.IsTrue(result.ExcludeWeekends);
        Assert.IsTrue(result.WindowRelativeCfd);

        Assert.IsNotNull(result.AgingWip);
        var agedChild = result.AgingWip.First(i => i.CardKey == "FLOW-4");
        Assert.AreEqual(96.0, agedChild.AgeInActiveHours);
        Assert.IsTrue(agedChild.ExceedsSle);
        Assert.IsTrue(agedChild.IsBlocked);
        Assert.IsTrue(agedChild.IsFlagged);

        Assert.IsNotNull(result.EpicBurnup);
        Assert.HasCount(1, result.EpicBurnup);
        var burnup = result.EpicBurnup[0];
        Assert.AreEqual("FLOW-1", burnup.CardKey);
        Assert.AreEqual(2, burnup.TotalChildCards); // Won't Do excluded
        Assert.AreEqual(1, burnup.CompletedChildCards);
        Assert.AreEqual(8m, burnup.TotalStoryPoints);
        Assert.AreEqual(5m, burnup.CompletedStoryPoints);
        Assert.AreEqual(50, burnup.CompletionPercent);
    }
}
