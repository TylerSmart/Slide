using App.Core.Notifications;

namespace App.Core.UnitTests;

[TestClass]
public sealed class NotificationGroupingHelperTests
{
    private static readonly Guid BoardA = Guid.NewGuid();
    private static readonly Guid BoardB = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();

    [TestMethod]
    public void BuildDueSummary_SingleCard_FormatsAllDueTypesWithoutUtc()
    {
        var item = new DueCardSummaryItem(
            Guid.NewGuid(),
            BoardA,
            "Chores",
            "CHR-1",
            "Wash dishes",
            new DateOnly(2026, 12, 26)
        );

        var dueSoon = NotificationGroupingHelper.BuildDueSummary(
            NotificationType.DueSoon,
            [item],
            new DateOnly(2026, 12, 26)
        );
        Assert.AreEqual(1, dueSoon.GroupCount);
        Assert.AreEqual("Due soon: CHR-1 — Wash dishes", dueSoon.Title);
        Assert.AreEqual("Chores · Due tomorrow (Dec 26)", dueSoon.Body);
        Assert.AreEqual($"/boards/{BoardA}/cards/CHR-1", dueSoon.ActionUrl);
        Assert.AreEqual(BoardA, dueSoon.BoardId);
        Assert.AreEqual(item.CardId, dueSoon.CardId);

        var dueToday = NotificationGroupingHelper.BuildDueSummary(
            NotificationType.DueToday,
            [item],
            new DateOnly(2026, 12, 26)
        );
        Assert.AreEqual("Due today: CHR-1 — Wash dishes", dueToday.Title);
        Assert.AreEqual("Chores · Due today", dueToday.Body);

        var overdue = NotificationGroupingHelper.BuildDueSummary(
            NotificationType.Overdue,
            [item],
            new DateOnly(2026, 12, 27)
        );
        Assert.AreEqual("Overdue: CHR-1 — Wash dishes", overdue.Title);
        Assert.AreEqual("Chores · Was due Dec 26", overdue.Body);

        foreach (var summary in new[] { dueSoon, dueToday, overdue })
        {
            Assert.IsFalse(summary.Title.Contains("UTC", StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(summary.Body.Contains("UTC", StringComparison.OrdinalIgnoreCase));
        }
    }

    [TestMethod]
    public void BuildDueSummary_MultipleCardsSingleBoard_SummarizesCountsAndOverflow()
    {
        var items2 = Enumerable
            .Range(1, 2)
            .Select(i => new DueCardSummaryItem(
                Guid.NewGuid(),
                BoardA,
                "Chores",
                $"CHR-{i}",
                $"Chore {i}",
                new DateOnly(2026, 12, 26)
            ))
            .ToList();
        var summary2 = NotificationGroupingHelper.BuildDueSummary(
            NotificationType.DueSoon,
            items2,
            new DateOnly(2026, 12, 26)
        );
        Assert.AreEqual(2, summary2.GroupCount);
        Assert.AreEqual("2 items due tomorrow", summary2.Title);
        Assert.AreEqual("Chores (Dec 26) · CHR-1 Chore 1, CHR-2 Chore 2", summary2.Body);
        Assert.AreEqual($"/boards/{BoardA}", summary2.ActionUrl);
        Assert.AreEqual(BoardA, summary2.BoardId);
        Assert.IsNull(summary2.CardId);

        var items3 = Enumerable
            .Range(1, 3)
            .Select(i => new DueCardSummaryItem(
                Guid.NewGuid(),
                BoardA,
                "Chores",
                $"CHR-{i}",
                $"Chore {i}",
                new DateOnly(2026, 12, 26)
            ))
            .ToList();
        var summary3 = NotificationGroupingHelper.BuildDueSummary(
            NotificationType.DueToday,
            items3,
            new DateOnly(2026, 12, 26)
        );
        Assert.AreEqual("3 items due today", summary3.Title);
        Assert.IsFalse(summary3.Body.Contains("more", StringComparison.Ordinal));

        var items20 = Enumerable
            .Range(1, 20)
            .Select(i => new DueCardSummaryItem(
                Guid.NewGuid(),
                BoardA,
                "Chores",
                $"CHR-{i}",
                $"Chore {i}",
                new DateOnly(2026, 12, 26)
            ))
            .ToList();
        var summary20 = NotificationGroupingHelper.BuildDueSummary(
            NotificationType.DueSoon,
            items20,
            new DateOnly(2026, 12, 26)
        );
        Assert.AreEqual(20, summary20.GroupCount);
        Assert.AreEqual("20 items due tomorrow", summary20.Title);
        Assert.AreEqual(
            "Chores (Dec 26) · CHR-1 Chore 1, CHR-2 Chore 2, CHR-3 Chore 3, +17 more",
            summary20.Body
        );
        Assert.IsFalse(summary20.Body.Contains("UTC", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void BuildDueSummary_MultipleBoards_UsesFocusUrlAndProjectCount()
    {
        var items = new List<DueCardSummaryItem>
        {
            new(Guid.NewGuid(), BoardA, "Chores", "CHR-1", "Vacuum", new DateOnly(2026, 12, 24)),
            new(Guid.NewGuid(), BoardB, "Work", "WRK-2", "Review PR", new DateOnly(2026, 12, 25)),
        };

        var summary = NotificationGroupingHelper.BuildDueSummary(
            NotificationType.Overdue,
            items,
            new DateOnly(2026, 12, 26)
        );
        Assert.AreEqual(2, summary.GroupCount);
        Assert.AreEqual("2 overdue items", summary.Title);
        Assert.AreEqual("2 projects · CHR-1 Vacuum, WRK-2 Review PR", summary.Body);
        Assert.AreEqual("/focus", summary.ActionUrl);
        Assert.IsNull(summary.BoardId);
        Assert.IsNull(summary.CardId);
    }

    [TestMethod]
    public void MergeBatch_SingleAndMultipleTypes_FormatsCorrectly()
    {
        var single = new CreateNotificationInput(
            UserId,
            NotificationType.CardAssigned,
            "Assigned to CHR-1",
            "You were assigned to Vacuum.",
            $"/boards/{BoardA}/cards/CHR-1",
            BoardA,
            Guid.NewGuid(),
            "dedup-1",
            GroupKey: $"assign:{BoardA}",
            GroupContextLabel: "Chores",
            GroupItemLabel: "CHR-1 Vacuum",
            GroupActionUrl: $"/boards/{BoardA}"
        );
        Assert.AreSame(single, NotificationGroupingHelper.MergeBatch([single]));

        var assignBatch = Enumerable
            .Range(1, 5)
            .Select(i => new CreateNotificationInput(
                UserId,
                NotificationType.CardAssigned,
                $"Assigned to CHR-{i}",
                $"You were assigned to Chore {i}.",
                $"/boards/{BoardA}/cards/CHR-{i}",
                BoardA,
                Guid.NewGuid(),
                $"dedup-{i}",
                GroupKey: $"assign:{BoardA}",
                GroupContextLabel: "Chores",
                GroupItemLabel: $"CHR-{i} Chore {i}",
                GroupActionUrl: $"/boards/{BoardA}"
            ))
            .ToList();
        var mergedAssign = NotificationGroupingHelper.MergeBatch(assignBatch);
        Assert.AreEqual(5, mergedAssign.GroupCount);
        Assert.AreEqual("Assigned to 5 items", mergedAssign.Title);
        Assert.AreEqual(
            "Chores · CHR-1 Chore 1, CHR-2 Chore 2, CHR-3 Chore 3, +2 more",
            mergedAssign.Body
        );
        Assert.AreEqual($"/boards/{BoardA}", mergedAssign.ActionUrl);
        Assert.AreEqual(BoardA, mergedAssign.BoardId);
        Assert.IsNull(mergedAssign.CardId);
        Assert.IsNull(mergedAssign.DeduplicationKey);
        Assert.AreEqual("CHR-5 Chore 5", mergedAssign.GroupItemLabel);

        var autoBatch = Enumerable
            .Range(1, 4)
            .Select(i => new CreateNotificationInput(
                UserId,
                NotificationType.AutomationTriggered,
                "Automation: Alert Due",
                $"CHR-{i}: Check it",
                $"/boards/{BoardA}/cards/CHR-{i}",
                BoardA,
                Guid.NewGuid(),
                GroupKey: "auto:rule-1",
                GroupContextLabel: "Alert Due",
                GroupItemLabel: $"CHR-{i} Task {i}",
                GroupActionUrl: $"/boards/{BoardA}"
            ))
            .ToList();
        var mergedAuto = NotificationGroupingHelper.MergeBatch(autoBatch);
        Assert.AreEqual(4, mergedAuto.GroupCount);
        Assert.AreEqual("Automation: Alert Due (4 items)", mergedAuto.Title);
        Assert.AreEqual("CHR-1 Task 1, CHR-2 Task 2, CHR-3 Task 3, +1 more", mergedAuto.Body);

        var sharedCardId = Guid.NewGuid();
        var commentBatch = new[]
        {
            new CreateNotificationInput(
                UserId,
                NotificationType.CommentAdded,
                "New comment on CHR-1",
                "alice: First comment",
                $"/boards/{BoardA}/cards/CHR-1",
                BoardA,
                sharedCardId,
                GroupKey: $"comment:{sharedCardId}",
                GroupContextLabel: "CHR-1",
                GroupItemLabel: "alice: First comment"
            ),
            new CreateNotificationInput(
                UserId,
                NotificationType.CommentAdded,
                "New comment on CHR-1",
                "Latest · bob: Second comment",
                $"/boards/{BoardA}/cards/CHR-1",
                BoardA,
                sharedCardId,
                GroupKey: $"comment:{sharedCardId}",
                GroupContextLabel: "CHR-1",
                GroupItemLabel: "bob: Second comment"
            ),
        };
        var mergedComments = NotificationGroupingHelper.MergeBatch(commentBatch);
        Assert.AreEqual(2, mergedComments.GroupCount);
        Assert.AreEqual("2 new comments on CHR-1", mergedComments.Title);
        Assert.AreEqual("Latest · bob: Second comment", mergedComments.Body);
        Assert.AreEqual(sharedCardId, mergedComments.CardId);

        var mentionBatch = new[]
        {
            new CreateNotificationInput(
                UserId,
                NotificationType.Mentioned,
                "alice mentioned you on CHR-1",
                "Hey @bob first",
                $"/boards/{BoardA}/cards/CHR-1",
                BoardA,
                sharedCardId,
                GroupKey: $"mention:{sharedCardId}",
                GroupContextLabel: "CHR-1",
                GroupItemLabel: "alice: Hey @bob first"
            ),
            new CreateNotificationInput(
                UserId,
                NotificationType.Mentioned,
                "alice mentioned you on CHR-1",
                "Hey @bob second",
                $"/boards/{BoardA}/cards/CHR-1",
                BoardA,
                sharedCardId,
                GroupKey: $"mention:{sharedCardId}",
                GroupContextLabel: "CHR-1",
                GroupItemLabel: "Latest · alice: Hey @bob second"
            ),
        };
        var mergedMentions = NotificationGroupingHelper.MergeBatch(mentionBatch);
        Assert.AreEqual(2, mergedMentions.GroupCount);
        Assert.AreEqual("2 mentions on CHR-1", mergedMentions.Title);
        Assert.AreEqual("Latest · alice: Hey @bob second", mergedMentions.Body);
    }

    [TestMethod]
    public void BuildCoalescedUpdate_HandlesIncrementalBatchesAndAvoidsDuplicateLatestPrefix()
    {
        var card1 = Guid.NewGuid();
        var card2 = Guid.NewGuid();

        var assignUpdate = NotificationGroupingHelper.BuildCoalescedUpdate(
            NotificationType.CardAssigned,
            existingGroupCount: 5,
            existingBoardId: BoardA,
            existingCardId: null,
            existingActionUrl: $"/boards/{BoardA}",
            new CreateNotificationInput(
                UserId,
                NotificationType.CardAssigned,
                "Assigned to CHR-6",
                "You were assigned to Mop.",
                $"/boards/{BoardA}/cards/CHR-6",
                BoardA,
                card2,
                GroupKey: $"assign:{BoardA}",
                GroupContextLabel: "Chores",
                GroupItemLabel: "CHR-6 Mop",
                GroupActionUrl: $"/boards/{BoardA}",
                GroupCount: 2
            )
        );
        Assert.AreEqual(7, assignUpdate.GroupCount);
        Assert.AreEqual("Assigned to 7 items", assignUpdate.Title);
        Assert.AreEqual("Chores · CHR-6 Mop and 6 other items", assignUpdate.Body);
        Assert.AreEqual($"/boards/{BoardA}", assignUpdate.ActionUrl);

        var autoSameCard = NotificationGroupingHelper.BuildCoalescedUpdate(
            NotificationType.AutomationTriggered,
            existingGroupCount: 1,
            existingBoardId: BoardA,
            existingCardId: card1,
            existingActionUrl: $"/boards/{BoardA}/cards/CHR-1",
            new CreateNotificationInput(
                UserId,
                NotificationType.AutomationTriggered,
                "Automation: Ping",
                "Latest · CHR-1: Updated",
                $"/boards/{BoardA}/cards/CHR-1",
                BoardA,
                card1,
                GroupKey: "auto:r1",
                GroupContextLabel: "Ping",
                GroupItemLabel: "CHR-1 Wash",
                GroupActionUrl: $"/boards/{BoardA}"
            )
        );
        Assert.AreEqual(2, autoSameCard.GroupCount);
        Assert.AreEqual("Automation: Ping (2 items)", autoSameCard.Title);
        Assert.AreEqual("Latest · CHR-1: Updated", autoSameCard.Body);
        Assert.AreEqual(card1, autoSameCard.CardId);

        var commentUpdate = NotificationGroupingHelper.BuildCoalescedUpdate(
            NotificationType.CommentAdded,
            existingGroupCount: 2,
            existingBoardId: BoardA,
            existingCardId: card1,
            existingActionUrl: $"/boards/{BoardA}/cards/CHR-1",
            new CreateNotificationInput(
                UserId,
                NotificationType.CommentAdded,
                "New comment on CHR-1",
                "Latest · alice: Third note",
                $"/boards/{BoardA}/cards/CHR-1",
                BoardA,
                card1,
                GroupKey: $"comment:{card1}",
                GroupContextLabel: "CHR-1",
                GroupItemLabel: "alice: Third note"
            )
        );
        Assert.AreEqual(3, commentUpdate.GroupCount);
        Assert.AreEqual("3 new comments on CHR-1", commentUpdate.Title);
        Assert.AreEqual("Latest · alice: Third note", commentUpdate.Body);

        var mentionUpdate = NotificationGroupingHelper.BuildCoalescedUpdate(
            NotificationType.Mentioned,
            existingGroupCount: 1,
            existingBoardId: BoardA,
            existingCardId: card1,
            existingActionUrl: $"/boards/{BoardA}/cards/CHR-1",
            new CreateNotificationInput(
                UserId,
                NotificationType.Mentioned,
                "alice mentioned you on CHR-1",
                "Ping @bob",
                $"/boards/{BoardA}/cards/CHR-1",
                BoardA,
                card1,
                GroupKey: $"mention:{card1}",
                GroupContextLabel: "CHR-1",
                GroupItemLabel: "Latest · alice: Ping @bob"
            )
        );
        Assert.AreEqual(2, mentionUpdate.GroupCount);
        Assert.AreEqual("2 mentions on CHR-1", mentionUpdate.Title);
        Assert.AreEqual("Latest · alice: Ping @bob", mentionUpdate.Body);
    }

    [TestMethod]
    public void BuildDueSummary_DeduplicatesRepeatedCardIds()
    {
        var sharedCardId = Guid.NewGuid();
        var item = new DueCardSummaryItem(
            sharedCardId,
            BoardA,
            "Chores",
            "CHR-9",
            "Clean filter",
            new DateOnly(2026, 12, 24)
        );
        var duplicate = item with { };

        var summary = NotificationGroupingHelper.BuildDueSummary(
            NotificationType.Overdue,
            [item, duplicate],
            new DateOnly(2026, 12, 26)
        );

        Assert.AreEqual(1, summary.GroupCount);
        Assert.AreEqual(sharedCardId, summary.CardId);
        Assert.AreEqual("Overdue: CHR-9 — Clean filter", summary.Title);
    }
}
