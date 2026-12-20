using App.Core.Boards;
using App.Core.Cards;

namespace App.Core.UnitTests;

[TestClass]
public sealed class CardDueDateHelperTests
{
    [TestMethod]
    public void ResolveLocalToday_IsOverdue_And_IsDueToday_UseCalendarDayBoundaries()
    {
        // 2026-12-20T15:39:31Z in UTC-7 (tzOffsetMinutes=420) is 2026-12-20 08:39:31 local
        var utcNow = new DateTimeOffset(2026, 12, 20, 15, 39, 31, TimeSpan.Zero);
        var localToday = CardDueDateHelper.ResolveLocalToday(utcNow, timezoneOffsetMinutes: 420);
        Assert.AreEqual(new DateOnly(2026, 12, 20), localToday);

        var dueTodayMiddayUtc = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var dueYesterdayMiddayUtc = new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);
        var dueTomorrowMiddayUtc = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

        // Item due today at 12:00Z is NOT overdue at 15:39Z; it IS due today
        Assert.IsFalse(CardDueDateHelper.IsOverdue(dueTodayMiddayUtc, localToday));
        Assert.IsTrue(CardDueDateHelper.IsDueToday(dueTodayMiddayUtc, localToday));

        // Item due yesterday IS overdue and NOT due today
        Assert.IsTrue(CardDueDateHelper.IsOverdue(dueYesterdayMiddayUtc, localToday));
        Assert.IsFalse(CardDueDateHelper.IsDueToday(dueYesterdayMiddayUtc, localToday));

        // Item due tomorrow is neither
        Assert.IsFalse(CardDueDateHelper.IsOverdue(dueTomorrowMiddayUtc, localToday));
        Assert.IsFalse(CardDueDateHelper.IsDueToday(dueTomorrowMiddayUtc, localToday));

        // Null due date is neither
        Assert.IsFalse(CardDueDateHelper.IsOverdue(null, localToday));
        Assert.IsFalse(CardDueDateHelper.IsDueToday(null, localToday));
    }

    [TestMethod]
    public void BoardFeatureSettings_DoneCardRetentionDays_NormalizesAndRoundTrips()
    {
        Assert.AreEqual(0, BoardFeatureSettingsDto.NormalizeDoneCardRetentionDays(null));
        Assert.AreEqual(0, BoardFeatureSettingsDto.NormalizeDoneCardRetentionDays(-5));
        Assert.AreEqual(0, BoardFeatureSettingsDto.NormalizeDoneCardRetentionDays(0));
        Assert.AreEqual(14, BoardFeatureSettingsDto.NormalizeDoneCardRetentionDays(14));
        Assert.AreEqual(3650, BoardFeatureSettingsDto.NormalizeDoneCardRetentionDays(9999));

        var custom = BoardFeatureSettingsDto.FullDefault with { DoneCardRetentionDays = 14 };
        var json = BoardFeatureSettingsSerializer.Serialize(custom);
        var roundTripped = BoardFeatureSettingsSerializer.Deserialize(json);
        Assert.AreEqual(14, roundTripped.DoneCardRetentionDays);

        var legacy = BoardFeatureSettingsSerializer.Deserialize("{\"priority\":true}");
        Assert.AreEqual(0, legacy.DoneCardRetentionDays);
    }
}
