using App.Core.Boards;
using App.Core.Cards;

namespace App.Core.UnitTests;

[TestClass]
public sealed class CardRecurrenceHelperTests
{
    [TestMethod]
    public void NormalizeIntervalDays_NormalizesFixedAndCustomFrequencies()
    {
        Assert.AreEqual(
            1,
            CardRecurrenceHelper.NormalizeIntervalDays(CardRecurrenceFrequency.Daily, 99)
        );
        Assert.AreEqual(
            7,
            CardRecurrenceHelper.NormalizeIntervalDays(CardRecurrenceFrequency.Weekly, 2)
        );
        Assert.AreEqual(
            14,
            CardRecurrenceHelper.NormalizeIntervalDays(CardRecurrenceFrequency.Biweekly, 3)
        );
        Assert.AreEqual(
            30,
            CardRecurrenceHelper.NormalizeIntervalDays(CardRecurrenceFrequency.Monthly, 10)
        );
        Assert.AreEqual(
            1,
            CardRecurrenceHelper.NormalizeIntervalDays(CardRecurrenceFrequency.CustomDays, 0)
        );
        Assert.AreEqual(
            3650,
            CardRecurrenceHelper.NormalizeIntervalDays(CardRecurrenceFrequency.CustomDays, 9999)
        );
        Assert.AreEqual(
            10,
            CardRecurrenceHelper.NormalizeIntervalDays(CardRecurrenceFrequency.CustomDays, 10)
        );
        Assert.AreEqual(
            7,
            CardRecurrenceHelper.NormalizeIntervalDays(CardRecurrenceFrequency.None, 3)
        );
    }

    [TestMethod]
    public void CalculateNextRequeueAt_ComputesExpectedDatesAcrossFrequencies()
    {
        var start = new DateTimeOffset(2026, 1, 15, 9, 30, 0, TimeSpan.Zero);

        Assert.IsNull(
            CardRecurrenceHelper.CalculateNextRequeueAt(CardRecurrenceFrequency.None, 7, start)
        );
        Assert.AreEqual(
            start.AddDays(1),
            CardRecurrenceHelper.CalculateNextRequeueAt(CardRecurrenceFrequency.Daily, 7, start)
        );
        Assert.AreEqual(
            start.AddDays(7),
            CardRecurrenceHelper.CalculateNextRequeueAt(CardRecurrenceFrequency.Weekly, 7, start)
        );
        Assert.AreEqual(
            start.AddDays(14),
            CardRecurrenceHelper.CalculateNextRequeueAt(CardRecurrenceFrequency.Biweekly, 7, start)
        );
        Assert.AreEqual(
            start.AddMonths(1),
            CardRecurrenceHelper.CalculateNextRequeueAt(CardRecurrenceFrequency.Monthly, 7, start)
        );
        Assert.AreEqual(
            start.AddDays(5),
            CardRecurrenceHelper.CalculateNextRequeueAt(
                CardRecurrenceFrequency.CustomDays,
                5,
                start
            )
        );
        Assert.AreEqual(
            start.AddDays(1),
            CardRecurrenceHelper.CalculateNextRequeueAt(
                CardRecurrenceFrequency.CustomDays,
                0,
                start
            )
        );
    }

    [TestMethod]
    public void AdvanceSchedulePast_SkipsOverdueStepsCleanly()
    {
        var anchor = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);
        var now = new DateTimeOffset(2026, 1, 20, 12, 0, 0, TimeSpan.Zero);

        var next = CardRecurrenceHelper.AdvanceSchedulePast(
            CardRecurrenceFrequency.Weekly,
            7,
            anchor,
            now
        );

        // Jan 1 + 7 = Jan 8, +7 = Jan 15, +7 = Jan 22 (> Jan 20)
        Assert.AreEqual(new DateTimeOffset(2026, 1, 22, 8, 0, 0, TimeSpan.Zero), next);
        Assert.IsNull(
            CardRecurrenceHelper.AdvanceSchedulePast(CardRecurrenceFrequency.None, 7, anchor, now)
        );
    }

    [TestMethod]
    public void FormatCadenceLabel_ReturnsReadableLabels()
    {
        Assert.AreEqual(
            "One-time",
            CardRecurrenceHelper.FormatCadenceLabel(CardRecurrenceFrequency.None, 7)
        );
        Assert.AreEqual(
            "Daily",
            CardRecurrenceHelper.FormatCadenceLabel(CardRecurrenceFrequency.Daily, 7)
        );
        Assert.AreEqual(
            "Weekly",
            CardRecurrenceHelper.FormatCadenceLabel(CardRecurrenceFrequency.Weekly, 7)
        );
        Assert.AreEqual(
            "Every 2 weeks",
            CardRecurrenceHelper.FormatCadenceLabel(CardRecurrenceFrequency.Biweekly, 7)
        );
        Assert.AreEqual(
            "Monthly",
            CardRecurrenceHelper.FormatCadenceLabel(CardRecurrenceFrequency.Monthly, 7)
        );
        Assert.AreEqual(
            "Daily",
            CardRecurrenceHelper.FormatCadenceLabel(CardRecurrenceFrequency.CustomDays, 1)
        );
        Assert.AreEqual(
            "Every 4 days",
            CardRecurrenceHelper.FormatCadenceLabel(CardRecurrenceFrequency.CustomDays, 4)
        );
    }

    [TestMethod]
    public void BoardFeatureSettingsSerializer_RoundTripsAndFallsBackSafely()
    {
        Assert.IsNull(BoardFeatureSettingsSerializer.Serialize(null));
        Assert.AreEqual(
            BoardFeatureSettingsDto.FullDefault,
            BoardFeatureSettingsSerializer.Deserialize(null)
        );
        Assert.AreEqual(
            BoardFeatureSettingsDto.FullDefault,
            BoardFeatureSettingsSerializer.Deserialize("   ")
        );
        Assert.AreEqual(
            BoardFeatureSettingsDto.FullDefault,
            BoardFeatureSettingsSerializer.Deserialize("{not-valid-json")
        );

        var choresJson = BoardFeatureSettingsSerializer.Serialize(
            BoardFeatureSettingsDto.MinimalChores
        );
        Assert.IsNotNull(choresJson);
        Assert.AreEqual(
            BoardFeatureSettingsDto.MinimalChores,
            BoardFeatureSettingsSerializer.Deserialize(choresJson)
        );

        var fullJson = BoardFeatureSettingsSerializer.Serialize(
            BoardFeatureSettingsDto.FullDefault
        );
        Assert.IsNotNull(fullJson);
        Assert.AreEqual(
            BoardFeatureSettingsDto.FullDefault,
            BoardFeatureSettingsSerializer.Deserialize(fullJson)
        );
        Assert.IsTrue(BoardFeatureSettingsDto.FullDefault.PromptForResolutionOnDone);
        Assert.IsTrue(BoardFeatureSettingsDto.MinimalChores.Dates);
        Assert.IsTrue(BoardFeatureSettingsDto.MinimalChores.Labels);
        Assert.IsTrue(BoardFeatureSettingsDto.MinimalChores.Assignees);
        Assert.IsFalse(BoardFeatureSettingsDto.MinimalChores.PromptForResolutionOnDone);
    }

    [TestMethod]
    public void BoardFeatureSettings_ResolutionOptionsNormalizeAndSerializeCleanly()
    {
        var normalized = BoardFeatureSettingsDto.NormalizeResolutionOptions([
            "  Fixed ",
            "fixed",
            "",
            new string('x', 100),
        ]);
        Assert.HasCount(2, normalized);
        Assert.AreEqual("Fixed", normalized[0]);
        Assert.AreEqual(80, normalized[1].Length);

        var fallback = BoardFeatureSettingsDto.NormalizeResolutionOptions(["  ", ""]);
        CollectionAssert.AreEqual(
            BoardFeatureSettingsDto.DefaultResolutionOptions.ToArray(),
            fallback.ToArray()
        );

        var withRes = BoardFeatureSettingsDto.FullDefault with
        {
            PromptForResolutionOnDone = true,
            ResolutionOptions = ["Resolved", "Duplicate", "resolved"],
        };
        var json = BoardFeatureSettingsSerializer.Serialize(withRes);
        var roundTripped = BoardFeatureSettingsSerializer.Deserialize(json);
        Assert.IsTrue(roundTripped.PromptForResolutionOnDone);
        Assert.IsNotNull(roundTripped.ResolutionOptions);
        CollectionAssert.AreEqual(
            new[] { "Resolved", "Duplicate" },
            roundTripped.ResolutionOptions.ToArray()
        );
    }

    [TestMethod]
    public void BoardFeatureSettings_InitialColumnCardLimitNormalizesAndSerializes()
    {
        Assert.AreEqual(15, BoardFeatureSettingsDto.NormalizeInitialColumnCardLimit(null));
        Assert.AreEqual(0, BoardFeatureSettingsDto.NormalizeInitialColumnCardLimit(0));
        Assert.AreEqual(0, BoardFeatureSettingsDto.NormalizeInitialColumnCardLimit(-5));
        Assert.AreEqual(1, BoardFeatureSettingsDto.NormalizeInitialColumnCardLimit(1));
        Assert.AreEqual(500, BoardFeatureSettingsDto.NormalizeInitialColumnCardLimit(999));
        Assert.AreEqual(25, BoardFeatureSettingsDto.NormalizeInitialColumnCardLimit(25));

        var custom = BoardFeatureSettingsDto.FullDefault with { InitialColumnCardLimit = 5 };
        var json = BoardFeatureSettingsSerializer.Serialize(custom);
        var roundTripped = BoardFeatureSettingsSerializer.Deserialize(json);
        Assert.AreEqual(5, roundTripped.InitialColumnCardLimit);

        var legacy = BoardFeatureSettingsSerializer.Deserialize("{\"priority\":true}");
        Assert.AreEqual(15, legacy.InitialColumnCardLimit);
    }

    [TestMethod]
    public void CalculateRequeuedDueDate_SetsMiddayUtcForRequeueCalendarDay()
    {
        var utcRequeue = new DateTimeOffset(2026, 12, 18, 8, 15, 0, TimeSpan.Zero);
        var expected = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
        Assert.AreEqual(expected, CardRecurrenceHelper.CalculateRequeuedDueDate(utcRequeue));

        // 19:00 UTC-07:00 on Dec 18 equals 02:00 UTC on Dec 19; helper anchors to the UTC calendar day at 12:00Z.
        var offsetTimestamp = new DateTimeOffset(2026, 12, 18, 19, 0, 0, TimeSpan.FromHours(-7));
        Assert.AreEqual(
            new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateRequeuedDueDate(offsetTimestamp)
        );
    }

    [TestMethod]
    public void CalculateAdvanceDueDate_AdvancesByCadenceAtMiddayUtc()
    {
        var completedAt = new DateTimeOffset(2026, 12, 18, 22, 30, 0, TimeSpan.Zero);

        Assert.AreEqual(
            new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateAdvanceDueDate(
                CardRecurrenceFrequency.Daily,
                1,
                completedAt
            )
        );
        Assert.AreEqual(
            new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateAdvanceDueDate(
                CardRecurrenceFrequency.Weekly,
                7,
                completedAt
            )
        );
        Assert.AreEqual(
            new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateAdvanceDueDate(
                CardRecurrenceFrequency.Biweekly,
                14,
                completedAt
            )
        );
        Assert.AreEqual(
            new DateTimeOffset(2027, 1, 18, 12, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateAdvanceDueDate(
                CardRecurrenceFrequency.Monthly,
                30,
                completedAt
            )
        );
        Assert.AreEqual(
            new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateAdvanceDueDate(
                CardRecurrenceFrequency.CustomDays,
                10,
                completedAt
            )
        );
    }

    [TestMethod]
    public void GoogleCalendarRecurrence_BiweeklyTuesday_PreservesParityAcrossCompletionTimings()
    {
        // Bitmask: Sun=1, Mon=2, Tue=4, Wed=8, Thu=16, Fri=32, Sat=64
        const int tuesdayMask = 4;
        var schedule = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Custom,
            legacyIntervalDays: 7,
            RecurrenceIntervalUnit.Weeks,
            intervalValue: 2,
            daysOfWeekMask: tuesdayMask,
            dayOfMonth: null
        );

        Assert.AreEqual(
            "Every 2 weeks on Tue",
            CardRecurrenceHelper.FormatCadenceLabel(
                CardRecurrenceFrequency.Custom,
                7,
                RecurrenceIntervalUnit.Weeks,
                2,
                tuesdayMask,
                null
            )
        );

        // Early completion (due Tue Dec 22, completed Mon Dec 21) -> Tue Jan 5
        Assert.AreEqual(
            new DateOnly(2027, 1, 5),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                schedule,
                explicitAnchorDate: new DateOnly(2026, 12, 22),
                referenceDate: new DateOnly(2026, 12, 21)
            )
        );

        // On-time completion (due Tue Dec 22, completed Tue Dec 22) -> Tue Jan 5
        Assert.AreEqual(
            new DateOnly(2027, 1, 5),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                schedule,
                explicitAnchorDate: new DateOnly(2026, 12, 22),
                referenceDate: new DateOnly(2026, 12, 22)
            )
        );

        // Late completion (due Tue Dec 8, completed Wed Dec 23) -> preserves parity -> Tue Jan 5
        Assert.AreEqual(
            new DateOnly(2027, 1, 5),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                schedule,
                explicitAnchorDate: new DateOnly(2026, 12, 8),
                referenceDate: new DateOnly(2026, 12, 23)
            )
        );
    }

    [TestMethod]
    public void GoogleCalendarRecurrence_MultiWeekdayMonthlyClampingYearlyAndRelative()
    {
        // Weekly on Mon, Wed, Fri (2 + 8 + 32 = 42)
        var mwf = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Weekly,
            7,
            RecurrenceIntervalUnit.Weeks,
            1,
            daysOfWeekMask: 42,
            null
        );
        Assert.AreEqual(
            "Weekly on Mon, Wed, Fri",
            CardRecurrenceHelper.FormatCadenceLabel(
                CardRecurrenceFrequency.Weekly,
                7,
                RecurrenceIntervalUnit.Weeks,
                1,
                42,
                null
            )
        );
        // Mon Dec 21 -> Wed Dec 23
        Assert.AreEqual(
            new DateOnly(2026, 12, 23),
            CardRecurrenceHelper.CalculateNextOccurrence(mwf, new DateOnly(2026, 12, 21))
        );
        // Fri Dec 25 -> Mon Dec 28
        Assert.AreEqual(
            new DateOnly(2026, 12, 28),
            CardRecurrenceHelper.CalculateNextOccurrence(mwf, new DateOnly(2026, 12, 25))
        );

        // Monthly on day 31 clamps to Feb 28 (non-leap) and snaps back to Mar 31
        var monthly31 = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            dayOfMonth: 31
        );
        Assert.AreEqual(
            new DateOnly(2027, 2, 28),
            CardRecurrenceHelper.CalculateNextOccurrence(monthly31, new DateOnly(2027, 1, 31))
        );
        Assert.AreEqual(
            new DateOnly(2027, 3, 31),
            CardRecurrenceHelper.CalculateNextOccurrence(monthly31, new DateOnly(2027, 2, 28))
        );
        Assert.AreEqual(
            "Monthly on day 31",
            CardRecurrenceHelper.FormatCadenceLabel(
                CardRecurrenceFrequency.Monthly,
                30,
                RecurrenceIntervalUnit.Months,
                1,
                0,
                31
            )
        );

        // Yearly Feb 29 (leap year 2024 -> 2025 Feb 28)
        var yearlyLeap = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Yearly,
            365,
            RecurrenceIntervalUnit.Years,
            1,
            0,
            dayOfMonth: 29
        );
        Assert.AreEqual(
            new DateOnly(2025, 2, 28),
            CardRecurrenceHelper.CalculateNextOccurrence(yearlyLeap, new DateOnly(2024, 2, 29))
        );

        // Pure relative (every 10 days, not calendar-pinned): due Dec 1, completed late Dec 15 -> Dec 25
        var rel10 = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Custom,
            10,
            RecurrenceIntervalUnit.Days,
            10,
            0,
            null
        );
        Assert.AreEqual(
            new DateOnly(2026, 12, 25),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                rel10,
                explicitAnchorDate: new DateOnly(2026, 12, 1),
                referenceDate: new DateOnly(2026, 12, 15)
            )
        );

        // Non-pinned schedule with a future explicit due date anchors from the future due date
        var biweeklyNoDay = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Biweekly,
            14,
            RecurrenceIntervalUnit.Weeks,
            2,
            0,
            null
        );
        Assert.AreEqual(
            new DateOnly(2027, 1, 12),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                biweeklyNoDay,
                explicitAnchorDate: new DateOnly(2026, 12, 29),
                referenceDate: new DateOnly(2026, 12, 18)
            )
        );
        Assert.AreEqual(
            new DateOnly(2026, 12, 28),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                rel10,
                explicitAnchorDate: new DateOnly(2026, 12, 18),
                referenceDate: new DateOnly(2026, 12, 18)
            )
        );
    }

    [TestMethod]
    public void BoardFeatureSettings_NormalizesDefaultViewModeAgainstEnabledFlags()
    {
        Assert.IsNull(BoardFeatureSettingsDto.NormalizeDefaultViewMode("board", true, true, true));
        Assert.AreEqual(
            "list",
            BoardFeatureSettingsDto.NormalizeDefaultViewMode("LIST", false, false, false)
        );
        Assert.AreEqual(
            "calendar",
            BoardFeatureSettingsDto.NormalizeDefaultViewMode("calendar", false, true, false)
        );
        Assert.IsNull(
            BoardFeatureSettingsDto.NormalizeDefaultViewMode("calendar", true, false, true)
        );
        Assert.IsNull(BoardFeatureSettingsDto.NormalizeDefaultViewMode("tree", false, true, true));
        Assert.IsNull(
            BoardFeatureSettingsDto.NormalizeDefaultViewMode("analytics", true, true, false)
        );
    }
}
