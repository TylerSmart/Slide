using System.Text;
using App.Core.Exceptions;

namespace App.Core.Ordering;

/// <summary>
/// Deterministic ordinal Base-62 fractional index generator for collision-free column,
/// swimlane, card, and checklist ordering.
/// </summary>
public static class FractionalIndex
{
    public const string Digits = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    public const int RebalanceThreshold = 64;

    private const int AlphabetLength = 62;

    public static bool NeedsRebalance(string? position) =>
        !string.IsNullOrEmpty(position) && position.Length > RebalanceThreshold;

    public static string GenerateKeyBetween(string? before, string? after)
    {
        ValidateKey(before, nameof(before));
        ValidateKey(after, nameof(after));

        if (before is not null && after is not null && string.CompareOrdinal(before, after) >= 0)
        {
            throw new DomainValidationException(
                $"Invalid fractional index bounds: '{before}' must precede '{after}'.",
                "Invalid ordering bounds"
            );
        }

        var result = new StringBuilder();
        var index = 0;
        var currentAfter = after;

        while (true)
        {
            var ca = before is not null && index < before.Length ? IndexOfDigit(before[index]) : 0;
            var cb =
                currentAfter is not null && index < currentAfter.Length
                    ? IndexOfDigit(currentAfter[index])
                    : AlphabetLength;

            if (ca == cb)
            {
                result.Append(Digits[ca]);
                index++;
                continue;
            }

            if (cb - ca > 1)
            {
                var mid = (ca + cb) / 2;
                result.Append(Digits[mid]);
                return result.ToString();
            }

            // cb - ca == 1: keep ca and drop the upper bound for remaining digits.
            result.Append(Digits[ca]);
            currentAfter = null;
            index++;
        }
    }

    public static IReadOnlyList<string> GenerateNKeysBetween(
        string? before,
        string? after,
        int count
    )
    {
        if (count < 0)
        {
            throw new DomainValidationException(
                "Key count cannot be negative.",
                "Invalid key count"
            );
        }

        if (count == 0)
        {
            return [];
        }

        ValidateKey(before, nameof(before));
        ValidateKey(after, nameof(after));

        if (before is not null && after is not null && string.CompareOrdinal(before, after) >= 0)
        {
            throw new DomainValidationException(
                $"Invalid fractional index bounds: '{before}' must precede '{after}'.",
                "Invalid ordering bounds"
            );
        }

        var keys = new List<string>(count);
        FillKeysBalanced(before, after, count, keys);
        return keys;
    }

    private static void FillKeysBalanced(
        string? before,
        string? after,
        int count,
        List<string> destination
    )
    {
        if (count <= 0)
        {
            return;
        }

        if (count == 1)
        {
            destination.Add(GenerateKeyBetween(before, after));
            return;
        }

        var midCount = count / 2;
        var midKey = GenerateKeyBetween(before, after);
        FillKeysBalanced(before, midKey, midCount, destination);
        destination.Add(midKey);
        FillKeysBalanced(midKey, after, count - midCount - 1, destination);
    }

    private static void ValidateKey(string? key, string paramName)
    {
        if (key is null)
        {
            return;
        }

        if (key.Length == 0)
        {
            throw new DomainValidationException(
                $"Fractional index '{paramName}' cannot be empty.",
                "Invalid ordering key"
            );
        }

        if (key[^1] == Digits[0])
        {
            throw new DomainValidationException(
                $"Fractional index '{paramName}' cannot end with '{Digits[0]}'.",
                "Invalid ordering key"
            );
        }

        foreach (var ch in key)
        {
            _ = IndexOfDigit(ch);
        }
    }

    private static int IndexOfDigit(char ch)
    {
        var idx = Digits.IndexOf(ch);
        if (idx < 0)
        {
            throw new DomainValidationException(
                $"Invalid fractional index character '{ch}'.",
                "Invalid ordering key"
            );
        }

        return idx;
    }
}
