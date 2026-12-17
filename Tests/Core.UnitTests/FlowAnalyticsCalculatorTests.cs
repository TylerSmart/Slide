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
        Assert.AreEqual(4, result.ActiveCardCount);
        Assert.AreEqual(11m, result.ActiveStoryPoints);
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
    }
}
