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
            new DateTimeOffset(2026, 1, 16, 0, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateNextRequeueAt(CardRecurrenceFrequency.Daily, 7, start)
        );
        Assert.AreEqual(
            new DateTimeOffset(2026, 1, 22, 0, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateNextRequeueAt(CardRecurrenceFrequency.Weekly, 7, start)
        );
        Assert.AreEqual(
            new DateTimeOffset(2026, 1, 29, 0, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateNextRequeueAt(CardRecurrenceFrequency.Biweekly, 7, start)
        );
        Assert.AreEqual(
            new DateTimeOffset(2026, 2, 15, 0, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateNextRequeueAt(CardRecurrenceFrequency.Monthly, 7, start)
        );
        Assert.AreEqual(
            new DateTimeOffset(2026, 1, 20, 0, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateNextRequeueAt(
                CardRecurrenceFrequency.CustomDays,
                5,
                start
            )
        );
        Assert.AreEqual(
            new DateTimeOffset(2026, 1, 16, 0, 0, 0, TimeSpan.Zero),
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

        // Jan 1 + 7 = Jan 8, +7 = Jan 15, +7 = Jan 22 (> Jan 20) at start of day UTC
        Assert.AreEqual(new DateTimeOffset(2026, 1, 22, 0, 0, 0, TimeSpan.Zero), next);
        Assert.IsNull(
            CardRecurrenceHelper.AdvanceSchedulePast(CardRecurrenceFrequency.None, 7, anchor, now)
        );
    }

    [TestMethod]
    public void CalculateNextRequeueAt_UsesBoardTimeZoneStartOfDay_RespectingDstAndPositiveOffsets()
    {
        var denver = CardRecurrenceHelper.ResolveTimeZone("America/Denver");
        var tokyo = CardRecurrenceHelper.ResolveTimeZone("Asia/Tokyo");

        // Dec 22, 2026 1:00 PM MST (UTC-7) = 2026-12-22T20:00:00Z -> next week Dec 29 00:00 MST = 07:00Z
        var winterNow = new DateTimeOffset(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
        var winterDue = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        var nextWinter = CardRecurrenceHelper.CalculateNextRequeueAt(
            CardRecurrenceFrequency.Weekly,
            7,
            RecurrenceIntervalUnit.Weeks,
            1,
            0,
            null,
            winterNow,
            winterDue,
            CardRecurrenceMode.FixedSchedule,
            denver
        );
        Assert.AreEqual(new DateTimeOffset(2026, 12, 29, 7, 0, 0, TimeSpan.Zero), nextWinter);

        // July 22, 2026 1:00 PM MDT (UTC-6) = 2026-07-22T19:00:00Z -> next week July 29 00:00 MDT = 06:00Z
        var summerNow = new DateTimeOffset(2026, 7, 22, 19, 0, 0, TimeSpan.Zero);
        var summerDue = new DateTimeOffset(2026, 7, 22, 12, 0, 0, TimeSpan.Zero);
        var nextSummer = CardRecurrenceHelper.CalculateNextRequeueAt(
            CardRecurrenceFrequency.Weekly,
            7,
            RecurrenceIntervalUnit.Weeks,
            1,
            0,
            null,
            summerNow,
            summerDue,
            CardRecurrenceMode.FixedSchedule,
            denver
        );
        Assert.AreEqual(new DateTimeOffset(2026, 7, 29, 6, 0, 0, TimeSpan.Zero), nextSummer);

        // Positive offset: Asia/Tokyo (UTC+9). 2026-12-22T16:00:00Z = 2026-12-23 01:00 JST.
        // Daily AfterCompletion -> 2026-12-24 00:00 JST = 2026-12-23T15:00:00Z,
        // and immediate due date must be 2026-12-24T12:00:00Z (NOT Dec 23!).
        var tokyoLateUtc = new DateTimeOffset(2026, 12, 22, 16, 0, 0, TimeSpan.Zero);
        var nextTokyo = CardRecurrenceHelper.CalculateNextRequeueAt(
            CardRecurrenceFrequency.Daily,
            1,
            tokyoLateUtc,
            tokyo
        );
        Assert.AreEqual(new DateTimeOffset(2026, 12, 23, 15, 0, 0, TimeSpan.Zero), nextTokyo);

        var nextTokyoDue = CardRecurrenceHelper.CalculateAdvanceDueDate(
            CardRecurrenceFrequency.Daily,
            1,
            tokyoLateUtc,
            tokyo
        );
        Assert.AreEqual(new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero), nextTokyoDue);

        // Fallback order check
        Assert.AreEqual(tokyo, CardRecurrenceHelper.ResolveTimeZone("Invalid/Zone", "Asia/Tokyo"));
        Assert.AreEqual(TimeZoneInfo.Utc, CardRecurrenceHelper.ResolveTimeZone(null, "Bad/Zone"));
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
        Assert.IsFalse(BoardFeatureSettingsDto.FullDefault.IncludeUnassignedInFocus);
        Assert.IsTrue(BoardFeatureSettingsDto.MinimalChores.Dates);
        Assert.IsTrue(BoardFeatureSettingsDto.MinimalChores.Labels);
        Assert.IsTrue(BoardFeatureSettingsDto.MinimalChores.Assignees);
        Assert.IsFalse(BoardFeatureSettingsDto.MinimalChores.PromptForResolutionOnDone);
        Assert.IsTrue(BoardFeatureSettingsDto.MinimalChores.IncludeUnassignedInFocus);

        var legacyJson = BoardFeatureSettingsSerializer.Deserialize("{\"priority\":true}");
        Assert.IsFalse(legacyJson.IncludeUnassignedInFocus);
        Assert.IsTrue(legacyJson.TimelineView);

        var withTimelineDisabled = BoardFeatureSettingsDto.FullDefault with
        {
            TimelineView = false,
            DefaultViewMode = "timeline",
        };
        var withTimelineDisabledJson = BoardFeatureSettingsSerializer.Serialize(
            withTimelineDisabled
        );
        var roundTrippedDisabledTimeline = BoardFeatureSettingsSerializer.Deserialize(
            withTimelineDisabledJson
        );
        Assert.IsFalse(roundTrippedDisabledTimeline.TimelineView);
        Assert.IsNull(roundTrippedDisabledTimeline.DefaultViewMode);

        var withTimelineDefault = BoardFeatureSettingsDto.FullDefault with
        {
            TimelineView = true,
            DefaultViewMode = "timeline",
        };
        var withTimelineDefaultJson = BoardFeatureSettingsSerializer.Serialize(withTimelineDefault);
        var roundTrippedTimelineDefault = BoardFeatureSettingsSerializer.Deserialize(
            withTimelineDefaultJson
        );
        Assert.IsTrue(roundTrippedTimelineDefault.TimelineView);
        Assert.AreEqual("timeline", roundTrippedTimelineDefault.DefaultViewMode);

        var withFocusSharing = BoardFeatureSettingsDto.FullDefault with
        {
            IncludeUnassignedInFocus = true,
        };
        var withFocusSharingJson = BoardFeatureSettingsSerializer.Serialize(withFocusSharing);
        Assert.IsTrue(
            BoardFeatureSettingsSerializer
                .Deserialize(withFocusSharingJson)
                .IncludeUnassignedInFocus
        );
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

        // Early completion (due Tue Dec 22, completed Mon Dec 21) -> FixedSchedule preserves Tue Jan 5
        Assert.AreEqual(
            new DateOnly(2027, 1, 5),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                schedule,
                CardRecurrenceMode.FixedSchedule,
                explicitAnchorDate: new DateOnly(2026, 12, 22),
                referenceDate: new DateOnly(2026, 12, 21)
            )
        );

        // On-time completion (due Tue Dec 22, completed Tue Dec 22) -> FixedSchedule preserves Tue Jan 5
        Assert.AreEqual(
            new DateOnly(2027, 1, 5),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                schedule,
                CardRecurrenceMode.FixedSchedule,
                explicitAnchorDate: new DateOnly(2026, 12, 22),
                referenceDate: new DateOnly(2026, 12, 22)
            )
        );

        // Late completion (due Tue Dec 8, completed Wed Dec 23) -> FixedSchedule preserves parity -> Tue Jan 5
        Assert.AreEqual(
            new DateOnly(2027, 1, 5),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                schedule,
                CardRecurrenceMode.FixedSchedule,
                explicitAnchorDate: new DateOnly(2026, 12, 8),
                referenceDate: new DateOnly(2026, 12, 23)
            )
        );

        // AfterCompletion ignores explicit due date and anchors from completion date (Mon Dec 21 -> Tue Dec 22)
        Assert.AreEqual(
            new DateOnly(2026, 12, 22),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                schedule,
                CardRecurrenceMode.AfterCompletion,
                explicitAnchorDate: new DateOnly(2026, 12, 22),
                referenceDate: new DateOnly(2026, 12, 21)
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

        // Pure relative (every 10 days):
        var rel10 = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Custom,
            10,
            RecurrenceIntervalUnit.Days,
            10,
            0,
            null
        );
        // AfterCompletion ignores due Dec 1 and advances from completion date Dec 15 -> Dec 25
        Assert.AreEqual(
            new DateOnly(2026, 12, 25),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                rel10,
                CardRecurrenceMode.AfterCompletion,
                explicitAnchorDate: new DateOnly(2026, 12, 1),
                referenceDate: new DateOnly(2026, 12, 15)
            )
        );
        // FixedSchedule keeps cadence from due Dec 1 -> Dec 11 (<=15) -> Dec 21
        Assert.AreEqual(
            new DateOnly(2026, 12, 21),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                rel10,
                CardRecurrenceMode.FixedSchedule,
                explicitAnchorDate: new DateOnly(2026, 12, 1),
                referenceDate: new DateOnly(2026, 12, 15)
            )
        );

        // Early completion on non-pinned schedule:
        var biweeklyNoDay = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Biweekly,
            14,
            RecurrenceIntervalUnit.Weeks,
            2,
            0,
            null
        );
        // FixedSchedule anchors from future due date Dec 29 -> Jan 12
        Assert.AreEqual(
            new DateOnly(2027, 1, 12),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                biweeklyNoDay,
                CardRecurrenceMode.FixedSchedule,
                explicitAnchorDate: new DateOnly(2026, 12, 29),
                referenceDate: new DateOnly(2026, 12, 18)
            )
        );
        // AfterCompletion anchors from completion date Dec 18 -> Jan 1
        Assert.AreEqual(
            new DateOnly(2027, 1, 1),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                biweeklyNoDay,
                CardRecurrenceMode.AfterCompletion,
                explicitAnchorDate: new DateOnly(2026, 12, 29),
                referenceDate: new DateOnly(2026, 12, 18)
            )
        );
        Assert.AreEqual(
            new DateOnly(2026, 12, 28),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                rel10,
                CardRecurrenceMode.FixedSchedule,
                explicitAnchorDate: new DateOnly(2026, 12, 18),
                referenceDate: new DateOnly(2026, 12, 18)
            )
        );
    }

    [TestMethod]
    public void CalculateAdvanceDueDate_DistinguishesAfterCompletionFromFixedSchedule()
    {
        // Completed Fri Dec 18; card due Mon Dec 28 (10 days out), Weekly cadence
        var completedAt = new DateTimeOffset(2026, 12, 18, 15, 0, 0, TimeSpan.Zero);
        var cardDueDate = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

        var afterDue = CardRecurrenceHelper.CalculateAdvanceDueDate(
            CardRecurrenceFrequency.Weekly,
            7,
            RecurrenceIntervalUnit.Weeks,
            1,
            0,
            null,
            completedAt,
            CardRecurrenceMode.AfterCompletion,
            cardDueDate
        );
        var fixedDue = CardRecurrenceHelper.CalculateAdvanceDueDate(
            CardRecurrenceFrequency.Weekly,
            7,
            RecurrenceIntervalUnit.Weeks,
            1,
            0,
            null,
            completedAt,
            CardRecurrenceMode.FixedSchedule,
            cardDueDate
        );

        Assert.AreEqual(new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero), afterDue);
        Assert.AreEqual(new DateTimeOffset(2027, 1, 4, 12, 0, 0, TimeSpan.Zero), fixedDue);

        // Late completion (completed Dec 31, due Dec 28):
        // AfterCompletion -> Jan 7; FixedSchedule -> preserves Monday Jan 4
        var lateCompleted = new DateTimeOffset(2026, 12, 31, 15, 0, 0, TimeSpan.Zero);
        Assert.AreEqual(
            new DateTimeOffset(2027, 1, 7, 12, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateAdvanceDueDate(
                CardRecurrenceFrequency.Weekly,
                7,
                RecurrenceIntervalUnit.Weeks,
                1,
                0,
                null,
                lateCompleted,
                CardRecurrenceMode.AfterCompletion,
                cardDueDate
            )
        );
        Assert.AreEqual(
            new DateTimeOffset(2027, 1, 4, 12, 0, 0, TimeSpan.Zero),
            CardRecurrenceHelper.CalculateAdvanceDueDate(
                CardRecurrenceFrequency.Weekly,
                7,
                RecurrenceIntervalUnit.Weeks,
                1,
                0,
                null,
                lateCompleted,
                CardRecurrenceMode.FixedSchedule,
                cardDueDate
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
        Assert.AreEqual(
            "timeline",
            BoardFeatureSettingsDto.NormalizeDefaultViewMode("timeline", true, true, true, true)
        );
        Assert.IsNull(
            BoardFeatureSettingsDto.NormalizeDefaultViewMode("timeline", true, true, true, false)
        );
    }

    [TestMethod]
    public void MonthlyPatterns_OrdinalWeekdayAndLastDayOfMonth_CalculateAndFormatAccurately()
    {
        // 1st Sunday of the month: Jan 3 -> Feb 7 -> Mar 7 -> Apr 4 -> May 2, 2027
        var firstSunday = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            dayOfMonth: null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.First,
            RecurrenceMonthlyDayType.Sunday
        );
        Assert.IsTrue(CardRecurrenceHelper.IsCalendarPinned(firstSunday));
        Assert.AreEqual(
            "Monthly on the 1st Sunday",
            CardRecurrenceHelper.FormatCadenceLabel(
                CardRecurrenceFrequency.Monthly,
                30,
                RecurrenceIntervalUnit.Months,
                1,
                0,
                null,
                RecurrenceMonthlyPattern.OrdinalWeekday,
                RecurrenceMonthlyOrdinal.First,
                RecurrenceMonthlyDayType.Sunday
            )
        );
        Assert.AreEqual(
            new DateOnly(2027, 2, 7),
            CardRecurrenceHelper.CalculateNextOccurrence(firstSunday, new DateOnly(2027, 1, 3))
        );
        Assert.AreEqual(
            new DateOnly(2027, 3, 7),
            CardRecurrenceHelper.CalculateNextOccurrence(firstSunday, new DateOnly(2027, 2, 7))
        );
        Assert.AreEqual(
            new DateOnly(2027, 4, 4),
            CardRecurrenceHelper.CalculateNextOccurrence(firstSunday, new DateOnly(2027, 3, 7))
        );
        Assert.AreEqual(
            new DateOnly(2027, 5, 2),
            CardRecurrenceHelper.CalculateNextOccurrence(firstSunday, new DateOnly(2027, 4, 4))
        );
        // Same-month upcoming: Jan 1, 2027 -> Jan 3, 2027
        Assert.AreEqual(
            new DateOnly(2027, 1, 3),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                firstSunday,
                CardRecurrenceMode.AfterCompletion,
                explicitAnchorDate: null,
                referenceDate: new DateOnly(2027, 1, 1)
            )
        );

        // 2nd Tuesday, 3rd Wednesday, 4th Thursday
        var secondTue = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.Second,
            RecurrenceMonthlyDayType.Tuesday
        );
        Assert.AreEqual(
            new DateOnly(2027, 2, 9),
            CardRecurrenceHelper.CalculateNextOccurrence(secondTue, new DateOnly(2027, 1, 12))
        );
        var thirdWed = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.Third,
            RecurrenceMonthlyDayType.Wednesday
        );
        Assert.AreEqual(
            new DateOnly(2027, 2, 17),
            CardRecurrenceHelper.CalculateNextOccurrence(thirdWed, new DateOnly(2027, 1, 20))
        );
        var fourthThu = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.Fourth,
            RecurrenceMonthlyDayType.Thursday
        );
        Assert.AreEqual(
            new DateOnly(2027, 2, 25),
            CardRecurrenceHelper.CalculateNextOccurrence(fourthThu, new DateOnly(2027, 1, 28))
        );

        // Last Sunday in 5-Sunday month (Jan 2027 has Sundays 3, 10, 17, 24, 31)
        var lastSunday = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.Last,
            RecurrenceMonthlyDayType.Sunday
        );
        Assert.AreEqual(
            new DateOnly(2027, 1, 31),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                lastSunday,
                CardRecurrenceMode.FixedSchedule,
                explicitAnchorDate: null,
                referenceDate: new DateOnly(2027, 1, 10)
            )
        );
        // Last Friday of Jan 2027 (Jan 29) -> Feb 2027 (Feb 26)
        var lastFriday = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.Last,
            RecurrenceMonthlyDayType.Friday
        );
        Assert.AreEqual(
            new DateOnly(2027, 2, 26),
            CardRecurrenceHelper.CalculateNextOccurrence(lastFriday, new DateOnly(2027, 1, 29))
        );
        Assert.AreEqual(
            "Monthly on the last Friday",
            CardRecurrenceHelper.FormatCadenceLabel(
                CardRecurrenceFrequency.Monthly,
                30,
                RecurrenceIntervalUnit.Months,
                1,
                0,
                null,
                RecurrenceMonthlyPattern.OrdinalWeekday,
                RecurrenceMonthlyOrdinal.Last,
                RecurrenceMonthlyDayType.Friday
            )
        );

        // Last day of month across 31 / 28 / 29 (leap year) / 30 day months
        var lastDay = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.LastDayOfMonth
        );
        Assert.AreEqual(
            "Monthly on the last day",
            CardRecurrenceHelper.FormatCadenceLabel(
                CardRecurrenceFrequency.Monthly,
                30,
                RecurrenceIntervalUnit.Months,
                1,
                0,
                null,
                RecurrenceMonthlyPattern.LastDayOfMonth
            )
        );
        Assert.AreEqual(
            new DateOnly(2027, 2, 28),
            CardRecurrenceHelper.CalculateNextOccurrence(lastDay, new DateOnly(2027, 1, 31))
        );
        Assert.AreEqual(
            new DateOnly(2027, 3, 31),
            CardRecurrenceHelper.CalculateNextOccurrence(lastDay, new DateOnly(2027, 2, 28))
        );
        Assert.AreEqual(
            new DateOnly(2027, 4, 30),
            CardRecurrenceHelper.CalculateNextOccurrence(lastDay, new DateOnly(2027, 3, 31))
        );
        Assert.AreEqual(
            new DateOnly(2028, 2, 29),
            CardRecurrenceHelper.CalculateNextOccurrence(lastDay, new DateOnly(2028, 1, 31))
        );

        // First & last Weekday (Mon-Fri)
        var firstWeekday = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.First,
            RecurrenceMonthlyDayType.Weekday
        );
        // May 1, 2027 is Saturday -> 1st weekday is Mon May 3
        Assert.AreEqual(
            new DateOnly(2027, 5, 3),
            CardRecurrenceHelper.CalculateNextOccurrence(firstWeekday, new DateOnly(2027, 4, 1))
        );
        Assert.AreEqual(
            "Monthly on the 1st weekday",
            CardRecurrenceHelper.FormatCadenceLabel(
                CardRecurrenceFrequency.Monthly,
                30,
                RecurrenceIntervalUnit.Months,
                1,
                0,
                null,
                RecurrenceMonthlyPattern.OrdinalWeekday,
                RecurrenceMonthlyOrdinal.First,
                RecurrenceMonthlyDayType.Weekday
            )
        );
        var lastWeekday = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.Last,
            RecurrenceMonthlyDayType.Weekday
        );
        // Jan 31, 2027 is Sunday -> last weekday is Fri Jan 29
        Assert.AreEqual(
            new DateOnly(2027, 1, 29),
            CardRecurrenceHelper.CalculateNextOccurrence(lastWeekday, new DateOnly(2026, 12, 31))
        );

        // First & last WeekendDay (Sat-Sun)
        var firstWeekend = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.First,
            RecurrenceMonthlyDayType.WeekendDay
        );
        // Feb 1, 2027 is Monday -> 1st weekend day is Sat Feb 6
        Assert.AreEqual(
            new DateOnly(2027, 2, 6),
            CardRecurrenceHelper.CalculateNextOccurrence(firstWeekend, new DateOnly(2027, 1, 2))
        );
        var lastWeekend = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.Last,
            RecurrenceMonthlyDayType.WeekendDay
        );
        // Feb 28, 2027 is Sunday -> last weekend day is Feb 28
        Assert.AreEqual(
            new DateOnly(2027, 2, 28),
            CardRecurrenceHelper.CalculateNextOccurrence(lastWeekend, new DateOnly(2027, 1, 31))
        );

        // Every 2 months on 1st Sunday:
        var biMonthly = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Custom,
            60,
            RecurrenceIntervalUnit.Months,
            2,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.First,
            RecurrenceMonthlyDayType.Sunday
        );
        Assert.AreEqual(
            "Every 2 months on the 1st Sunday",
            CardRecurrenceHelper.FormatCadenceLabel(
                CardRecurrenceFrequency.Custom,
                60,
                RecurrenceIntervalUnit.Months,
                2,
                0,
                null,
                RecurrenceMonthlyPattern.OrdinalWeekday,
                RecurrenceMonthlyOrdinal.First,
                RecurrenceMonthlyDayType.Sunday
            )
        );
        // AfterCompletion with interval > 1 does NOT collapse to same month
        Assert.AreEqual(
            new DateOnly(2027, 3, 7),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                biMonthly,
                CardRecurrenceMode.AfterCompletion,
                explicitAnchorDate: null,
                referenceDate: new DateOnly(2027, 1, 1)
            )
        );
        // FixedSchedule with explicit anchor preserves parity across early & late completions
        Assert.AreEqual(
            new DateOnly(2027, 3, 7),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                biMonthly,
                CardRecurrenceMode.FixedSchedule,
                explicitAnchorDate: new DateOnly(2027, 1, 3),
                referenceDate: new DateOnly(2027, 1, 1)
            )
        );
        Assert.AreEqual(
            new DateOnly(2027, 5, 2),
            CardRecurrenceHelper.CalculateNextOccurrenceAfter(
                biMonthly,
                CardRecurrenceMode.FixedSchedule,
                explicitAnchorDate: new DateOnly(2027, 1, 3),
                referenceDate: new DateOnly(2027, 3, 10)
            )
        );

        // Yearly OrdinalWeekday (4th Thursday of Nov: Nov 26, 2026 -> Nov 25, 2027)
        var thanksgiving = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Yearly,
            365,
            RecurrenceIntervalUnit.Years,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.Fourth,
            RecurrenceMonthlyDayType.Thursday
        );
        Assert.AreEqual(
            new DateOnly(2027, 11, 25),
            CardRecurrenceHelper.CalculateNextOccurrence(thanksgiving, new DateOnly(2026, 11, 26))
        );
        Assert.AreEqual(
            "Yearly on the 4th Thursday",
            CardRecurrenceHelper.FormatCadenceLabel(
                CardRecurrenceFrequency.Yearly,
                365,
                RecurrenceIntervalUnit.Years,
                1,
                0,
                null,
                RecurrenceMonthlyPattern.OrdinalWeekday,
                RecurrenceMonthlyOrdinal.Fourth,
                RecurrenceMonthlyDayType.Thursday
            )
        );

        // Yearly LastDayOfMonth in February (2024-02-29 -> 2025-02-28 -> 2028-02-29)
        var yearlyLastDay = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Yearly,
            365,
            RecurrenceIntervalUnit.Years,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.LastDayOfMonth
        );
        Assert.AreEqual(
            new DateOnly(2025, 2, 28),
            CardRecurrenceHelper.CalculateNextOccurrence(yearlyLastDay, new DateOnly(2024, 2, 29))
        );
        Assert.AreEqual(
            new DateOnly(2028, 2, 29),
            CardRecurrenceHelper.CalculateNextOccurrence(yearlyLastDay, new DateOnly(2027, 2, 28))
        );
    }

    [TestMethod]
    public void EveryWeekdayMask62_FormatsAndAdvancesAcrossWeekends_AndFourthVsLastSundayDistinguishes()
    {
        const int weekdaysMask = 62; // Mon|Tue|Wed|Thu|Fri
        var weekdays = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Weekly,
            7,
            RecurrenceIntervalUnit.Weeks,
            1,
            daysOfWeekMask: weekdaysMask,
            dayOfMonth: null
        );
        Assert.AreEqual(
            "Every weekday (Mon - Fri)",
            CardRecurrenceHelper.FormatCadenceLabel(
                CardRecurrenceFrequency.Weekly,
                7,
                RecurrenceIntervalUnit.Weeks,
                1,
                weekdaysMask,
                null
            )
        );
        // Mon Dec 21 -> Tue Dec 22
        Assert.AreEqual(
            new DateOnly(2026, 12, 22),
            CardRecurrenceHelper.CalculateNextOccurrence(weekdays, new DateOnly(2026, 12, 21))
        );
        // Fri Dec 25 -> Mon Dec 28
        Assert.AreEqual(
            new DateOnly(2026, 12, 28),
            CardRecurrenceHelper.CalculateNextOccurrence(weekdays, new DateOnly(2026, 12, 25))
        );
        // Sat Dec 26 -> Mon Dec 28
        Assert.AreEqual(
            new DateOnly(2026, 12, 28),
            CardRecurrenceHelper.CalculateNextOccurrence(weekdays, new DateOnly(2026, 12, 26))
        );
        // Sun Dec 27 -> Mon Dec 28
        Assert.AreEqual(
            new DateOnly(2026, 12, 28),
            CardRecurrenceHelper.CalculateNextOccurrence(weekdays, new DateOnly(2026, 12, 27))
        );

        // 4th Sunday vs Last Sunday in Jan 2027 (Sundays: 3, 10, 17, 24, 31)
        var fourthSunday = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.Fourth,
            RecurrenceMonthlyDayType.Sunday
        );
        var lastSunday = CardRecurrenceHelper.NormalizeSchedule(
            CardRecurrenceFrequency.Monthly,
            30,
            RecurrenceIntervalUnit.Months,
            1,
            0,
            null,
            RecurrenceMonthlyPattern.OrdinalWeekday,
            RecurrenceMonthlyOrdinal.Last,
            RecurrenceMonthlyDayType.Sunday
        );
        Assert.AreEqual(
            new DateOnly(2027, 1, 24),
            CardRecurrenceHelper.ResolveDateInMonth(2027, 1, fourthSunday, 1)
        );
        Assert.AreEqual(
            new DateOnly(2027, 1, 31),
            CardRecurrenceHelper.ResolveDateInMonth(2027, 1, lastSunday, 1)
        );
    }
}
