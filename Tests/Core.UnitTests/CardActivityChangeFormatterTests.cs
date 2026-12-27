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
        Assert.IsLessThanOrEqualTo(
            CardActivityChangeFormatter.MaxSummaryLength,
            summary.Length,
            $"Summary length {summary.Length} exceeded {CardActivityChangeFormatter.MaxSummaryLength}."
        );
        Assert.Contains("more change", summary, $"Expected overflow footer in: {summary}");
    }

    [TestMethod]
    public void CreateStructuredChanges_CapturesBeforeAfterValuesAndPreservesMultilineText()
    {
        Assert.IsNull(CardActivityChangeFormatter.CreateTitleChange("Fix login", "  Fix login  "));
        var title = CardActivityChangeFormatter.CreateTitleChange("Old title", "New title");
        Assert.IsNotNull(title);
        Assert.AreEqual("Title", title.Field);
        Assert.AreEqual("Old title", title.OldValue);
        Assert.AreEqual("New title", title.NewValue);
        Assert.AreEqual("field", title.Kind);

        Assert.IsNull(CardActivityChangeFormatter.CreateDescriptionChange(null, "   "));
        var desc = CardActivityChangeFormatter.CreateDescriptionChange(
            "Line 1\r\nLine 2",
            "Updated 1\nUpdated 2"
        );
        Assert.IsNotNull(desc);
        Assert.AreEqual("Description", desc.Field);
        Assert.AreEqual("text", desc.Kind);
        Assert.AreEqual("Line 1\nLine 2", desc.OldValue);
        Assert.AreEqual("Updated 1\nUpdated 2", desc.NewValue);

        var longDesc = CardActivityChangeFormatter.CreateDescriptionChange(
            null,
            new string('a', CardActivityChangeFormatter.MaxTextSnapshotLength + 100)
        );
        Assert.IsNotNull(longDesc?.NewValue);
        Assert.AreEqual(
            CardActivityChangeFormatter.MaxTextSnapshotLength,
            longDesc.NewValue.Length
        );
        Assert.EndsWith("...", longDesc.NewValue);

        var prio = CardActivityChangeFormatter.CreatePriorityChange(
            CardPriority.Low,
            CardPriority.Urgent
        );
        Assert.IsNotNull(prio);
        Assert.AreEqual("Low", prio.OldValue);
        Assert.AreEqual("Urgent", prio.NewValue);

        var sameDay = CardActivityChangeFormatter.CreateDateChange(
            "Due date",
            new DateTimeOffset(2026, 6, 10, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 6, 10, 12, 0, 0, TimeSpan.Zero)
        );
        Assert.IsNull(sameDay);

        var due = CardActivityChangeFormatter.CreateDateChange(
            "Due date",
            null,
            new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero)
        );
        Assert.IsNotNull(due);
        Assert.IsNull(due.OldValue);
        Assert.AreEqual("Jun 15, 2026", due.NewValue);

        var pts = CardActivityChangeFormatter.CreateStoryPointsChange(3.0m, 8m);
        Assert.IsNotNull(pts);
        Assert.AreEqual("3", pts.OldValue);
        Assert.AreEqual("8", pts.NewValue);

        var color = CardActivityChangeFormatter.CreateOptionalTextChange(
            "Cover color",
            "#2563eb",
            "#16a34a",
            "color"
        );
        Assert.IsNotNull(color);
        Assert.AreEqual("color", color.Kind);
        Assert.AreEqual("#2563eb", color.OldValue);
        Assert.AreEqual("#16a34a", color.NewValue);

        var recurrenceCadence = CardActivityChangeFormatter.CreateRecurrenceChange(
            CardRecurrenceFrequency.Weekly,
            7,
            CardRecurrenceMode.AfterCompletion,
            null,
            true,
            CardRecurrenceFrequency.Monthly,
            30,
            CardRecurrenceMode.FixedSchedule,
            null,
            true
        );
        Assert.IsNotNull(recurrenceCadence);
        Assert.AreEqual("Weekly · After completion", recurrenceCadence.OldValue);
        Assert.AreEqual("Monthly · Fixed schedule", recurrenceCadence.NewValue);

        var immediateAfter = CardActivityChangeFormatter.CreateRecurrenceChange(
            CardRecurrenceFrequency.Weekly,
            7,
            CardRecurrenceMode.AfterCompletion,
            null,
            true,
            CardRecurrenceFrequency.Weekly,
            7,
            CardRecurrenceMode.AfterCompletion,
            null,
            true,
            oldRequeueImmediately: false,
            newRequeueImmediately: true
        );
        Assert.IsNotNull(immediateAfter);
        Assert.AreEqual("Weekly · After completion", immediateAfter.OldValue);
        Assert.AreEqual("Weekly · After completion · Immediate on Done", immediateAfter.NewValue);

        var immediateFixed = CardActivityChangeFormatter.CreateRecurrenceChange(
            CardRecurrenceFrequency.Weekly,
            7,
            CardRecurrenceMode.FixedSchedule,
            null,
            true,
            CardRecurrenceFrequency.Weekly,
            7,
            CardRecurrenceMode.FixedSchedule,
            null,
            true,
            oldRequeueImmediately: false,
            newRequeueImmediately: true
        );
        Assert.IsNotNull(immediateFixed);
        Assert.AreEqual("Weekly · Fixed schedule · Immediate on Done", immediateFixed.NewValue);

        var recurrenceTargetOnly = CardActivityChangeFormatter.CreateRecurrenceChange(
            CardRecurrenceFrequency.Weekly,
            7,
            CardRecurrenceMode.AfterCompletion,
            Guid.NewGuid(),
            true,
            CardRecurrenceFrequency.Weekly,
            7,
            CardRecurrenceMode.AfterCompletion,
            Guid.NewGuid(),
            true
        );
        Assert.IsNotNull(recurrenceTargetOnly);
        Assert.AreNotEqual(recurrenceTargetOnly.OldValue, recurrenceTargetOnly.NewValue);

        var listDiff = CardActivityChangeFormatter.CreateListChange(
            "Labels",
            ["Frontend", "Urgent"],
            ["Backlog"]
        );
        Assert.IsNotNull(listDiff);
        Assert.AreEqual("list", listDiff.Kind);
        CollectionAssert.AreEqual(new[] { "Frontend", "Urgent" }, listDiff.Added!.ToArray());
        CollectionAssert.AreEqual(new[] { "Backlog" }, listDiff.Removed!.ToArray());

        var json = CardActivityChangeFormatter.SerializeChanges([title, desc, color, listDiff]);
        Assert.IsNotNull(json);
        var roundTripped = CardActivityChangeFormatter.DeserializeChanges(json);
        Assert.IsNotNull(roundTripped);
        Assert.HasCount(4, roundTripped);
        Assert.AreEqual("Updated 1\nUpdated 2", roundTripped[1].NewValue);
        Assert.AreEqual("color", roundTripped[2].Kind);
        CollectionAssert.AreEqual(new[] { "Backlog" }, roundTripped[3].Removed!.ToArray());

        Assert.IsNull(CardActivityChangeFormatter.DeserializeChanges(null));
        Assert.IsNull(CardActivityChangeFormatter.DeserializeChanges("{bad-json"));
        Assert.IsNull(CardActivityChangeFormatter.SerializeChanges([]));
    }

    [TestMethod]
    public void FormatRecurrenceChange_DetectsMonthlyPatternTransitions()
    {
        var dayToOrdinal = CardActivityChangeFormatter.FormatRecurrenceChange(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            15,
            CardRecurrenceMode.FixedSchedule,
            false,
            null,
            true,
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            CardRecurrenceMode.FixedSchedule,
            false,
            null,
            true,
            oldMonthlyPattern: RecurrenceMonthlyPattern.DayOfMonth,
            newMonthlyPattern: RecurrenceMonthlyPattern.OrdinalWeekday,
            newMonthlyOrdinal: RecurrenceMonthlyOrdinal.First,
            newMonthlyDayType: RecurrenceMonthlyDayType.Sunday
        );
        Assert.AreEqual("Recurrence: Monthly on day 15 -> Monthly on the 1st Sunday", dayToOrdinal);

        var ordinalToLastDay = CardActivityChangeFormatter.CreateRecurrenceChange(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            CardRecurrenceMode.FixedSchedule,
            false,
            null,
            true,
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            CardRecurrenceMode.FixedSchedule,
            false,
            null,
            true,
            oldMonthlyPattern: RecurrenceMonthlyPattern.OrdinalWeekday,
            oldMonthlyOrdinal: RecurrenceMonthlyOrdinal.First,
            oldMonthlyDayType: RecurrenceMonthlyDayType.Sunday,
            newMonthlyPattern: RecurrenceMonthlyPattern.LastDayOfMonth
        );
        Assert.IsNotNull(ordinalToLastDay);
        Assert.AreEqual("Monthly on the 1st Sunday · Fixed schedule", ordinalToLastDay.OldValue);
        Assert.AreEqual("Monthly on the last day · Fixed schedule", ordinalToLastDay.NewValue);
    }
}
