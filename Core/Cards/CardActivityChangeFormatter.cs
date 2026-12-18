using System.Globalization;
using System.Text;
using App.Core.Boards;

namespace App.Core.Cards;

/// <summary>
/// Builds concise, human-readable field diff lines and bounded summaries for card update activities.
/// </summary>
public static class CardActivityChangeFormatter
{
    public const int MaxSummaryLength = 500;
    private const int InlineValueMaxLength = 60;
    private const int CustomFieldValueMaxLength = 80;

    public static string? FormatTitleChange(string? oldTitle, string? newTitle)
    {
        var oldNormalized = NormalizeInline(oldTitle);
        var newNormalized = NormalizeInline(newTitle);
        if (string.Equals(oldNormalized, newNormalized, StringComparison.Ordinal))
        {
            return null;
        }

        return $"Title: \"{TruncateInline(oldNormalized, InlineValueMaxLength)}\" -> \"{TruncateInline(newNormalized, InlineValueMaxLength)}\"";
    }

    public static string? FormatDescriptionChange(string? oldDescription, string? newDescription)
    {
        var oldNormalized = NormalizeNullable(oldDescription);
        var newNormalized = NormalizeNullable(newDescription);
        if (string.Equals(oldNormalized, newNormalized, StringComparison.Ordinal))
        {
            return null;
        }

        if (oldNormalized is null)
        {
            return "Description added";
        }

        return newNormalized is null ? "Description cleared" : "Description updated";
    }

    public static string? FormatPriorityChange(CardPriority oldPriority, CardPriority newPriority)
    {
        if (oldPriority == newPriority)
        {
            return null;
        }

        return $"Priority: {oldPriority} -> {newPriority}";
    }

    public static string? FormatDateChange(
        string label,
        DateTimeOffset? oldDate,
        DateTimeOffset? newDate
    )
    {
        var oldDay = oldDate?.UtcDateTime.Date;
        var newDay = newDate?.UtcDateTime.Date;
        if (oldDay == newDay)
        {
            return null;
        }

        if (oldDay is null)
        {
            return $"{label}: set to {FormatDate(newDay!.Value)}";
        }

        if (newDay is null)
        {
            return $"{label}: cleared (was {FormatDate(oldDay.Value)})";
        }

        return $"{label}: {FormatDate(oldDay.Value)} -> {FormatDate(newDay.Value)}";
    }

    public static string? FormatStoryPointsChange(decimal? oldPoints, decimal? newPoints)
    {
        if (oldPoints == newPoints)
        {
            return null;
        }

        if (oldPoints is null)
        {
            return $"Story points: set to {FormatDecimal(newPoints!.Value)}";
        }

        if (newPoints is null)
        {
            return $"Story points: cleared (was {FormatDecimal(oldPoints.Value)})";
        }

        return $"Story points: {FormatDecimal(oldPoints.Value)} -> {FormatDecimal(newPoints.Value)}";
    }

    public static string? FormatOptionalTextChange(string label, string? oldValue, string? newValue)
    {
        var oldNormalized = NormalizeNullable(oldValue);
        var newNormalized = NormalizeNullable(newValue);
        if (string.Equals(oldNormalized, newNormalized, StringComparison.Ordinal))
        {
            return null;
        }

        if (oldNormalized is null)
        {
            return $"{label}: set to {TruncateInline(newNormalized!, InlineValueMaxLength)}";
        }

        if (newNormalized is null)
        {
            return $"{label}: cleared (was {TruncateInline(oldNormalized, InlineValueMaxLength)})";
        }

        return $"{label}: {TruncateInline(oldNormalized, InlineValueMaxLength)} -> {TruncateInline(newNormalized, InlineValueMaxLength)}";
    }

    public static string? FormatRecurrenceChange(
        CardRecurrenceFrequency oldFrequency,
        int oldIntervalDays,
        CardRecurrenceMode oldMode,
        Guid? oldTargetColumnId,
        bool oldResetChecklists,
        CardRecurrenceFrequency newFrequency,
        int newIntervalDays,
        CardRecurrenceMode newMode,
        Guid? newTargetColumnId,
        bool newResetChecklists
    )
    {
        if (
            oldFrequency == CardRecurrenceFrequency.None
            && newFrequency == CardRecurrenceFrequency.None
        )
        {
            return null;
        }

        var normalizedOldInterval = CardRecurrenceHelper.NormalizeIntervalDays(
            oldFrequency,
            oldIntervalDays
        );
        var normalizedNewInterval = CardRecurrenceHelper.NormalizeIntervalDays(
            newFrequency,
            newIntervalDays
        );

        if (
            oldFrequency == newFrequency
            && normalizedOldInterval == normalizedNewInterval
            && oldMode == newMode
            && oldTargetColumnId == newTargetColumnId
            && oldResetChecklists == newResetChecklists
        )
        {
            return null;
        }

        if (oldFrequency == CardRecurrenceFrequency.None)
        {
            var cadence = CardRecurrenceHelper.FormatCadenceLabel(
                newFrequency,
                normalizedNewInterval
            );
            return $"Recurrence: enabled ({cadence})";
        }

        if (newFrequency == CardRecurrenceFrequency.None)
        {
            return "Recurrence: disabled";
        }

        if (oldFrequency != newFrequency || normalizedOldInterval != normalizedNewInterval)
        {
            var oldCadence = CardRecurrenceHelper.FormatCadenceLabel(
                oldFrequency,
                normalizedOldInterval
            );
            var newCadence = CardRecurrenceHelper.FormatCadenceLabel(
                newFrequency,
                normalizedNewInterval
            );
            return $"Recurrence: {oldCadence} -> {newCadence}";
        }

        return "Recurrence settings updated";
    }

    public static IReadOnlyList<string> FormatAddedRemovedList(
        string singularAddedPrefix,
        string pluralAddedPrefix,
        string singularRemovedPrefix,
        string pluralRemovedPrefix,
        IReadOnlyList<string> added,
        IReadOnlyList<string> removed
    )
    {
        var results = new List<string>(2);

        var cleanedAdded = added
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => TruncateInline(NormalizeInline(x), InlineValueMaxLength))
            .ToList();
        if (cleanedAdded.Count == 1)
        {
            results.Add($"{singularAddedPrefix} {cleanedAdded[0]}");
        }
        else if (cleanedAdded.Count > 1)
        {
            results.Add($"{pluralAddedPrefix} {string.Join(", ", cleanedAdded)}");
        }

        var cleanedRemoved = removed
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => TruncateInline(NormalizeInline(x), InlineValueMaxLength))
            .ToList();
        if (cleanedRemoved.Count == 1)
        {
            results.Add($"{singularRemovedPrefix} {cleanedRemoved[0]}");
        }
        else if (cleanedRemoved.Count > 1)
        {
            results.Add($"{pluralRemovedPrefix} {string.Join(", ", cleanedRemoved)}");
        }

        return results;
    }

    public static string? FormatCustomFieldValue(
        CustomFieldType fieldType,
        string? textValue,
        decimal? numberValue,
        DateTimeOffset? dateValue,
        bool? boolValue
    ) =>
        fieldType switch
        {
            CustomFieldType.Number => numberValue.HasValue
                ? FormatDecimal(numberValue.Value)
                : null,
            CustomFieldType.Date => dateValue.HasValue
                ? FormatDate(dateValue.Value.UtcDateTime.Date)
                : null,
            CustomFieldType.Checkbox => boolValue.HasValue
                ? (boolValue.Value ? "Checked" : "Unchecked")
                : null,
            _ => string.IsNullOrWhiteSpace(textValue)
                ? null
                : TruncateInline(NormalizeInline(textValue), CustomFieldValueMaxLength),
        };

    public static string BuildSummary(IReadOnlyList<string> changes)
    {
        if (changes.Count == 0)
        {
            return string.Empty;
        }

        var lines = changes
            .Select(NormalizeInline)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .ToList();
        if (lines.Count == 0)
        {
            return string.Empty;
        }

        if (lines.Count == 1)
        {
            return TruncateInline(lines[0], MaxSummaryLength);
        }

        var sb = new StringBuilder();
        for (var i = 0; i < lines.Count; i++)
        {
            var remainingAfter = lines.Count - i - 1;
            var footerReserve =
                remainingAfter > 0
                    ? $"\n+{remainingAfter} more {(remainingAfter == 1 ? "change" : "changes")}".Length
                    : 0;

            if (sb.Length == 0)
            {
                var firstLimit = Math.Max(20, MaxSummaryLength - footerReserve);
                sb.Append(TruncateInline(lines[i], firstLimit));
                continue;
            }

            if (sb.Length + 1 + lines[i].Length + footerReserve <= MaxSummaryLength)
            {
                sb.Append('\n').Append(lines[i]);
            }
            else
            {
                var remainingCount = lines.Count - i;
                var footer =
                    $"\n+{remainingCount} more {(remainingCount == 1 ? "change" : "changes")}";
                if (sb.Length + footer.Length <= MaxSummaryLength)
                {
                    sb.Append(footer);
                }
                break;
            }
        }

        return sb.ToString();
    }

    private static string FormatDate(DateTime date) =>
        date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    private static string FormatDecimal(decimal value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string? NormalizeNullable(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string NormalizeInline(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Trim();
    }

    private static string TruncateInline(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        return maxLength <= 3 ? value[..maxLength] : $"{value[..(maxLength - 3)].TrimEnd()}...";
    }
}
