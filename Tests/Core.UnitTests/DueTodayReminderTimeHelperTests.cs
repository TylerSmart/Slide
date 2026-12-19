using App.Core.Exceptions;
using App.Core.Notifications;

namespace App.Core.UnitTests;

[TestClass]
public sealed class DueTodayReminderTimeHelperTests
{
    [TestMethod]
    public void ParseStoredTimes_HandlesDefaultsDuplicatesSortingAndInvalidTokens()
    {
        CollectionAssert.AreEqual(
            new[] { "08:00" },
            DueTodayReminderTimeHelper.ParseStoredTimes(null).ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "08:00" },
            DueTodayReminderTimeHelper.ParseStoredTimes("   ").ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "09:30" },
            DueTodayReminderTimeHelper.ParseStoredTimes("09:30").ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "08:00", "20:00" },
            DueTodayReminderTimeHelper.ParseStoredTimes("20:00, 08:00, 08:00").ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "07:15", "19:45" },
            DueTodayReminderTimeHelper.ParseStoredTimes("invalid, 19:45, 25:00, 07:15").ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "08:00" },
            DueTodayReminderTimeHelper.ParseStoredTimes("bad, 99:99").ToArray()
        );
    }

    [TestMethod]
    public void ValidateAndNormalizeRequest_DeduplicatesSortsAndValidatesBounds()
    {
        CollectionAssert.AreEqual(
            new[] { "08:00", "20:00" },
            DueTodayReminderTimeHelper
                .ValidateAndNormalizeRequest(["20:00", "08:00", "08:00"], null, true)
                .ToArray()
        );

        // Legacy single and comma-separated fallback when DueTodayReminderTimes is null
        CollectionAssert.AreEqual(
            new[] { "09:15" },
            DueTodayReminderTimeHelper.ValidateAndNormalizeRequest(null, "09:15", true).ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "08:00", "20:00" },
            DueTodayReminderTimeHelper
                .ValidateAndNormalizeRequest(null, "20:00, 08:00", true)
                .ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { "08:00" },
            DueTodayReminderTimeHelper.ValidateAndNormalizeRequest(null, null, true).ToArray()
        );

        // Empty list allowed only when notifyOnDueToday is disabled
        CollectionAssert.AreEqual(
            new[] { "08:00" },
            DueTodayReminderTimeHelper.ValidateAndNormalizeRequest([], null, false).ToArray()
        );

        Assert.ThrowsExactly<DomainValidationException>(() =>
            DueTodayReminderTimeHelper.ValidateAndNormalizeRequest([], null, true)
        );
        Assert.ThrowsExactly<DomainValidationException>(() =>
            DueTodayReminderTimeHelper.ValidateAndNormalizeRequest(["25:00"], null, true)
        );
        Assert.ThrowsExactly<DomainValidationException>(() =>
            DueTodayReminderTimeHelper.ValidateAndNormalizeRequest(["8:00"], null, true)
        );
        Assert.ThrowsExactly<DomainValidationException>(() =>
            DueTodayReminderTimeHelper.ValidateAndNormalizeRequest(["bad"], null, true)
        );

        var thirteenTimes = Enumerable.Range(0, 13).Select(h => $"{h:D2}:00").ToList();
        Assert.ThrowsExactly<DomainValidationException>(() =>
            DueTodayReminderTimeHelper.ValidateAndNormalizeRequest(thirteenTimes, null, true)
        );
    }

    [TestMethod]
    public void ResolveLatestDueSlot_ReturnsMostRecentPassedSlotOrNull()
    {
        const string stored = "08:00,20:00";

        Assert.IsNull(
            DueTodayReminderTimeHelper.ResolveLatestDueSlot(stored, new TimeSpan(7, 59, 0))
        );
        Assert.AreEqual(
            "08:00",
            DueTodayReminderTimeHelper.ResolveLatestDueSlot(stored, new TimeSpan(8, 0, 0))
        );
        Assert.AreEqual(
            "08:00",
            DueTodayReminderTimeHelper.ResolveLatestDueSlot(stored, new TimeSpan(14, 0, 0))
        );
        Assert.AreEqual(
            "20:00",
            DueTodayReminderTimeHelper.ResolveLatestDueSlot(stored, new TimeSpan(20, 0, 0))
        );
        Assert.AreEqual(
            "20:00",
            DueTodayReminderTimeHelper.ResolveLatestDueSlot(stored, new TimeSpan(23, 59, 0))
        );

        // Single/empty fallback defaults to 08:00
        Assert.IsNull(
            DueTodayReminderTimeHelper.ResolveLatestDueSlot(null, new TimeSpan(7, 59, 0))
        );
        Assert.AreEqual(
            "08:00",
            DueTodayReminderTimeHelper.ResolveLatestDueSlot(null, new TimeSpan(8, 0, 0))
        );
    }
}
