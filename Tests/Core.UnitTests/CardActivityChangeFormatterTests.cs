using App.Core.Boards;
using App.Core.Cards;

namespace App.Core.UnitTests;

[TestClass]
public sealed class CardActivityChangeFormatterTests
{
    [TestMethod]
    public void FormatTitleChange_DetectsChangesAndIgnoresWhitespaceOnlyDifferences()
    {
        Assert.IsNull(CardActivityChangeFormatter.FormatTitleChange("Fix login", "  Fix login  "));
        Assert.AreEqual(
            "Title: \"Fix login\" -> \"Fix SSO login\"",
            CardActivityChangeFormatter.FormatTitleChange("Fix login", " Fix SSO login ")
        );
    }

    [TestMethod]
    public void FormatDescriptionChange_DetectsAddedUpdatedClearedAndNoOp()
    {
        Assert.IsNull(CardActivityChangeFormatter.FormatDescriptionChange(null, "   "));
        Assert.IsNull(CardActivityChangeFormatter.FormatDescriptionChange("hello", " hello "));
        Assert.AreEqual(
            "Description added",
            CardActivityChangeFormatter.FormatDescriptionChange(null, "Initial details")
        );
        Assert.AreEqual(
            "Description updated",
            CardActivityChangeFormatter.FormatDescriptionChange("Initial", "Revised")
        );
        Assert.AreEqual(
            "Description cleared",
            CardActivityChangeFormatter.FormatDescriptionChange("Initial", "")
        );
    }

    [TestMethod]
    public void FormatPriorityAndStoryPointsAndOptionalText_FormatCleanly()
    {
        Assert.IsNull(
            CardActivityChangeFormatter.FormatPriorityChange(CardPriority.High, CardPriority.High)
        );
        Assert.AreEqual(
            "Priority: Medium -> Urgent",
            CardActivityChangeFormatter.FormatPriorityChange(
                CardPriority.Medium,
                CardPriority.Urgent
            )
        );

        Assert.IsNull(CardActivityChangeFormatter.FormatStoryPointsChange(3.0m, 3m));
        Assert.AreEqual(
            "Story points: set to 5",
            CardActivityChangeFormatter.FormatStoryPointsChange(null, 5m)
        );
        Assert.AreEqual(
            "Story points: cleared (was 1.5)",
            CardActivityChangeFormatter.FormatStoryPointsChange(1.5m, null)
        );
        Assert.AreEqual(
            "Story points: 3 -> 8",
            CardActivityChangeFormatter.FormatStoryPointsChange(3m, 8m)
        );

        Assert.IsNull(
            CardActivityChangeFormatter.FormatOptionalTextChange("Resolution", "Done", " Done ")
        );
        Assert.AreEqual(
            "Resolution: set to Done",
            CardActivityChangeFormatter.FormatOptionalTextChange("Resolution", null, "Done")
        );
        Assert.AreEqual(
            "Resolution: cleared (was Done)",
            CardActivityChangeFormatter.FormatOptionalTextChange("Resolution", "Done", null)
        );
        Assert.AreEqual(
            "Work item type: Task -> Bug",
            CardActivityChangeFormatter.FormatOptionalTextChange("Work item type", "Task", "Bug")
        );
    }

    [TestMethod]
    public void FormatDateChange_ComparesUtcCalendarDaysAndFormatsTransitions()
    {
        var dayMorning = new DateTimeOffset(2026, 6, 10, 0, 0, 0, TimeSpan.Zero);
        var dayMidday = new DateTimeOffset(2026, 6, 10, 12, 0, 0, TimeSpan.Zero);
        var laterDay = new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

        Assert.IsNull(
            CardActivityChangeFormatter.FormatDateChange("Due date", dayMorning, dayMidday)
        );
        Assert.AreEqual(
            "Due date: set to Jun 10, 2026",
            CardActivityChangeFormatter.FormatDateChange("Due date", null, dayMidday)
        );
        Assert.AreEqual(
            "Due date: cleared (was Jun 10, 2026)",
            CardActivityChangeFormatter.FormatDateChange("Due date", dayMorning, null)
        );
        Assert.AreEqual(
            "Due date: Jun 10, 2026 -> Jun 15, 2026",
            CardActivityChangeFormatter.FormatDateChange("Due date", dayMorning, laterDay)
        );
    }

    [TestMethod]
    public void FormatRecurrenceChange_HandlesNoneAndCadenceOrSettingChanges()
    {
        Assert.IsNull(
            CardActivityChangeFormatter.FormatRecurrenceChange(
                CardRecurrenceFrequency.None,
                7,
                CardRecurrenceMode.AfterCompletion,
                null,
                true,
                CardRecurrenceFrequency.None,
                14,
                CardRecurrenceMode.FixedSchedule,
                Guid.NewGuid(),
                false
            )
        );

        Assert.AreEqual(
            "Recurrence: enabled (Weekly)",
            CardActivityChangeFormatter.FormatRecurrenceChange(
                CardRecurrenceFrequency.None,
                7,
                CardRecurrenceMode.AfterCompletion,
                null,
                true,
                CardRecurrenceFrequency.Weekly,
                7,
                CardRecurrenceMode.AfterCompletion,
                null,
                true
            )
        );

        Assert.AreEqual(
            "Recurrence: disabled",
            CardActivityChangeFormatter.FormatRecurrenceChange(
                CardRecurrenceFrequency.Monthly,
                30,
                CardRecurrenceMode.FixedSchedule,
                null,
                true,
                CardRecurrenceFrequency.None,
                7,
                CardRecurrenceMode.AfterCompletion,
                null,
                true
            )
        );

        Assert.AreEqual(
            "Recurrence: Weekly -> Monthly",
            CardActivityChangeFormatter.FormatRecurrenceChange(
                CardRecurrenceFrequency.Weekly,
                7,
                CardRecurrenceMode.AfterCompletion,
                null,
                true,
                CardRecurrenceFrequency.Monthly,
                30,
                CardRecurrenceMode.AfterCompletion,
                null,
                true
            )
        );

        Assert.AreEqual(
            "Recurrence settings updated",
            CardActivityChangeFormatter.FormatRecurrenceChange(
                CardRecurrenceFrequency.Weekly,
                7,
                CardRecurrenceMode.AfterCompletion,
                null,
                true,
                CardRecurrenceFrequency.Weekly,
                7,
                CardRecurrenceMode.FixedSchedule,
                null,
                true
            )
        );
    }

    [TestMethod]
    public void FormatAddedRemovedList_HandlesSingularAndPlural()
    {
        var singleLabel = CardActivityChangeFormatter.FormatAddedRemovedList(
            "Added label",
            "Added labels:",
            "Removed label",
            "Removed labels:",
            ["Bug"],
            ["Chore", "Blocked"]
        );
        CollectionAssert.AreEqual(
            new[] { "Added label Bug", "Removed labels: Chore, Blocked" },
            singleLabel.ToList()
        );

        var assignees = CardActivityChangeFormatter.FormatAddedRemovedList(
            "Assigned",
            "Assigned",
            "Unassigned",
            "Unassigned",
            ["alex.rivera", "maya.chen"],
            ["sam.lee"]
        );
        CollectionAssert.AreEqual(
            new[] { "Assigned alex.rivera, maya.chen", "Unassigned sam.lee" },
            assignees.ToList()
        );
    }

    [TestMethod]
    public void BuildSummary_CapsAtMaxLengthWithOverflowFooter()
    {
        Assert.AreEqual(string.Empty, CardActivityChangeFormatter.BuildSummary([]));
        Assert.AreEqual(
            "Priority: Low -> High",
            CardActivityChangeFormatter.BuildSummary(["Priority: Low -> High"])
        );

        var manyLines = Enumerable
            .Range(1, 15)
            .Select(i => $"Field {i}: previous value -> updated value for item {i}")
            .ToList();

        var summary = CardActivityChangeFormatter.BuildSummary(manyLines);
        Assert.IsTrue(
            summary.Length <= CardActivityChangeFormatter.MaxSummaryLength,
            $"Summary length {summary.Length} exceeded {CardActivityChangeFormatter.MaxSummaryLength}."
        );
        Assert.IsTrue(summary.Contains("more change"), $"Expected overflow footer in: {summary}");
    }
}
