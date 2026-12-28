using App.Core.Exceptions;
using App.Core.Ordering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.Core.UnitTests;

[TestClass]
public sealed class FractionalIndexTests
{
    [TestMethod]
    public void GenerateKeyBetween_WithNullBounds_ReturnsValidMiddleKey()
    {
        var key = FractionalIndex.GenerateKeyBetween(null, null);

        Assert.AreEqual("V", key);
        AssertValidKey(key);
    }

    [TestMethod]
    public void GenerateKeyBetween_RepeatedPrepends_MaintainStrictOrdinalOrder()
    {
        var keys = new List<string> { FractionalIndex.GenerateKeyBetween(null, null) };
        for (var i = 0; i < 120; i++)
        {
            var next = FractionalIndex.GenerateKeyBetween(null, keys[0]);
            AssertValidKey(next);
            Assert.IsLessThan(
                0,
                string.CompareOrdinal(next, keys[0]),
                $"Expected '{next}' < '{keys[0]}' at iteration {i}."
            );
            keys.Insert(0, next);
        }

        AssertStrictlyOrdered(keys);
    }

    [TestMethod]
    public void GenerateKeyBetween_RepeatedMidpointInsertions_MaintainStrictOrdinalOrder()
    {
        var left = "7";
        var right = "8";

        for (var i = 0; i < 120; i++)
        {
            var mid = FractionalIndex.GenerateKeyBetween(left, right);
            AssertValidKey(mid);
            Assert.IsLessThan(
                0,
                string.CompareOrdinal(left, mid),
                $"Expected '{left}' < '{mid}' at iteration {i}."
            );
            Assert.IsLessThan(
                0,
                string.CompareOrdinal(mid, right),
                $"Expected '{mid}' < '{right}' at iteration {i}."
            );

            if (i % 2 == 0)
            {
                right = mid;
            }
            else
            {
                left = mid;
            }
        }
    }

    [TestMethod]
    public void GenerateNKeysBetween_ProducesBalancedStrictlySortedKeys()
    {
        Assert.IsEmpty(FractionalIndex.GenerateNKeysBetween(null, null, 0));

        var four = FractionalIndex.GenerateNKeysBetween(null, null, 4);
        Assert.HasCount(4, four);
        AssertStrictlyOrdered(four);
        foreach (var k in four)
        {
            AssertValidKey(k);
        }

        var twentyFive = FractionalIndex.GenerateNKeysBetween("7", "z", 25);
        Assert.HasCount(25, twentyFive);
        AssertStrictlyOrdered(twentyFive);
        Assert.IsLessThan(0, string.CompareOrdinal("7", twentyFive[0]));
        Assert.IsLessThan(0, string.CompareOrdinal(twentyFive[^1], "z"));
    }

    [TestMethod]
    public void GenerateKeyBetween_WithInvalidBoundsOrTrailingZero_ThrowsDomainValidation()
    {
        Assert.Throws<DomainValidationException>(() =>
            FractionalIndex.GenerateKeyBetween("V", "V")
        );
        Assert.Throws<DomainValidationException>(() =>
            FractionalIndex.GenerateKeyBetween("W", "V")
        );
        Assert.Throws<DomainValidationException>(() => FractionalIndex.GenerateKeyBetween("", "V"));
        Assert.Throws<DomainValidationException>(() =>
            FractionalIndex.GenerateKeyBetween("V0", "W")
        );
        Assert.Throws<DomainValidationException>(() =>
            FractionalIndex.GenerateKeyBetween("V!", "W")
        );
        Assert.Throws<DomainValidationException>(() =>
            FractionalIndex.GenerateNKeysBetween(null, null, -1)
        );
    }

    [TestMethod]
    public void NeedsRebalance_DetectsKeysExceedingThreshold()
    {
        Assert.IsFalse(FractionalIndex.NeedsRebalance(null));
        Assert.IsFalse(FractionalIndex.NeedsRebalance("V"));
        Assert.IsFalse(
            FractionalIndex.NeedsRebalance(new string('a', FractionalIndex.RebalanceThreshold))
        );
        Assert.IsTrue(
            FractionalIndex.NeedsRebalance(new string('a', FractionalIndex.RebalanceThreshold + 1))
        );
    }

    private static void AssertStrictlyOrdered(IReadOnlyList<string> keys)
    {
        for (var i = 1; i < keys.Count; i++)
        {
            Assert.IsLessThan(
                0,
                string.CompareOrdinal(keys[i - 1], keys[i]),
                $"Expected '{keys[i - 1]}' < '{keys[i]}' at index {i}."
            );
        }
    }

    private static void AssertValidKey(string key)
    {
        Assert.IsFalse(string.IsNullOrEmpty(key));
        Assert.AreNotEqual('0', key[^1], $"Key '{key}' must not end with '0'.");
        foreach (var ch in key)
        {
            Assert.IsGreaterThanOrEqualTo(
                0,
                FractionalIndex.Digits.IndexOf(ch),
                $"Invalid digit '{ch}' in key '{key}'."
            );
        }
    }
}
