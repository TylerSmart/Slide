using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using App.Core.Boards;

namespace App.Core.Cards;

/// <summary>
/// Builds concise, human-readable field diff lines and bounded summaries for card update activities.
/// </summary>
public static class CardActivityChangeFormatter
{
    public const int MaxSummaryLength = 500;
    public const int MaxTextSnapshotLength = 1500;
    private const int InlineValueMaxLength = 60;
    private const int StructuredValueMaxLength = 160;
    private const int CustomFieldValueMaxLength = 80;

    private static readonly JsonSerializerOptions StructuredJsonOptions = new(
        JsonSerializerDefaults.Web
    )
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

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
        bool newResetChecklists,
        bool oldRequeueImmediately = false,
        bool newRequeueImmediately = false
    ) =>
        FormatRecurrenceChange(
            oldFrequency,
            oldIntervalDays,
            RecurrenceIntervalUnit.Days,
            1,
            0,
            null,
            oldMode,
            oldRequeueImmediately,
            oldTargetColumnId,
            oldResetChecklists,
            newFrequency,
            newIntervalDays,
            RecurrenceIntervalUnit.Days,
            1,
            0,
            null,
            newMode,
            newRequeueImmediately,
            newTargetColumnId,
            newResetChecklists
        );

    public static string? FormatRecurrenceChange(
        CardRecurrenceFrequency oldFrequency,
        int oldIntervalDays,
        RecurrenceIntervalUnit oldUnit,
        int oldIntervalValue,
        int oldDaysOfWeek,
        int? oldDayOfMonth,
        CardRecurrenceMode oldMode,
        bool oldRequeueImmediately,
        Guid? oldTargetColumnId,
        bool oldResetChecklists,
        CardRecurrenceFrequency newFrequency,
        int newIntervalDays,
        RecurrenceIntervalUnit newUnit,
        int newIntervalValue,
        int newDaysOfWeek,
        int? newDayOfMonth,
        CardRecurrenceMode newMode,
        bool newRequeueImmediately,
        Guid? newTargetColumnId,
        bool newResetChecklists,
        RecurrenceMonthlyPattern oldMonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
        RecurrenceMonthlyOrdinal? oldMonthlyOrdinal = null,
        RecurrenceMonthlyDayType? oldMonthlyDayType = null,
        RecurrenceMonthlyPattern newMonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
        RecurrenceMonthlyOrdinal? newMonthlyOrdinal = null,
        RecurrenceMonthlyDayType? newMonthlyDayType = null
    )
    {
        if (
            oldFrequency == CardRecurrenceFrequency.None
            && newFrequency == CardRecurrenceFrequency.None
        )
        {
            return null;
        }

        var oldSchedule = CardRecurrenceHelper.NormalizeSchedule(
            oldFrequency,
            oldIntervalDays,
            oldUnit,
            oldIntervalValue,
            oldDaysOfWeek,
            oldDayOfMonth,
            oldMonthlyPattern,
            oldMonthlyOrdinal,
            oldMonthlyDayType
        );
        var newSchedule = CardRecurrenceHelper.NormalizeSchedule(
            newFrequency,
            newIntervalDays,
            newUnit,
            newIntervalValue,
            newDaysOfWeek,
            newDayOfMonth,
            newMonthlyPattern,
            newMonthlyOrdinal,
            newMonthlyDayType
        );

        if (
            oldFrequency == newFrequency
            && oldSchedule == newSchedule
            && oldMode == newMode
            && oldRequeueImmediately == newRequeueImmediately
            && oldTargetColumnId == newTargetColumnId
            && oldResetChecklists == newResetChecklists
        )
        {
            return null;
        }

        var oldCadence = CardRecurrenceHelper.FormatCadenceLabel(
            oldFrequency,
            oldIntervalDays,
            oldUnit,
            oldIntervalValue,
            oldDaysOfWeek,
            oldDayOfMonth,
            oldMonthlyPattern,
            oldMonthlyOrdinal,
            oldMonthlyDayType
        );
        var newCadence = CardRecurrenceHelper.FormatCadenceLabel(
            newFrequency,
            newIntervalDays,
            newUnit,
            newIntervalValue,
            newDaysOfWeek,
            newDayOfMonth,
            newMonthlyPattern,
            newMonthlyOrdinal,
            newMonthlyDayType
        );

        if (oldFrequency == CardRecurrenceFrequency.None)
        {
            return $"Recurrence: enabled ({newCadence})";
        }

        if (newFrequency == CardRecurrenceFrequency.None)
        {
            return "Recurrence: disabled";
        }

        if (!string.Equals(oldCadence, newCadence, StringComparison.Ordinal))
        {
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

    public static string? SerializeChanges(IReadOnlyList<CardActivityChangeDto>? changes)
    {
        if (changes is null || changes.Count == 0)
        {
            return null;
        }

        return JsonSerializer.Serialize(changes, StructuredJsonOptions);
    }

    public static IReadOnlyList<CardActivityChangeDto>? DeserializeChanges(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            var items = JsonSerializer.Deserialize<List<CardActivityChangeDto>>(
                json,
                StructuredJsonOptions
            );
            return items is { Count: > 0 } ? items : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static CardActivityChangeDto? CreateTitleChange(string? oldTitle, string? newTitle)
    {
        var oldNormalized = NormalizeInline(oldTitle);
        var newNormalized = NormalizeInline(newTitle);
        if (string.Equals(oldNormalized, newNormalized, StringComparison.Ordinal))
        {
            return null;
        }

        return new CardActivityChangeDto(
            "Title",
            string.IsNullOrEmpty(oldNormalized)
                ? null
                : TruncateInline(oldNormalized, StructuredValueMaxLength),
            string.IsNullOrEmpty(newNormalized)
                ? null
                : TruncateInline(newNormalized, StructuredValueMaxLength),
            "field"
        );
    }

    public static CardActivityChangeDto? CreateDescriptionChange(
        string? oldDescription,
        string? newDescription
    )
    {
        var oldNormalized = NormalizeNullable(oldDescription);
        var newNormalized = NormalizeNullable(newDescription);
        if (string.Equals(oldNormalized, newNormalized, StringComparison.Ordinal))
        {
            return null;
        }

        return new CardActivityChangeDto(
            "Description",
            oldNormalized is null
                ? null
                : TruncateMultiline(NormalizeLineEndings(oldNormalized), MaxTextSnapshotLength),
            newNormalized is null
                ? null
                : TruncateMultiline(NormalizeLineEndings(newNormalized), MaxTextSnapshotLength),
            "text"
        );
    }

    public static CardActivityChangeDto? CreatePriorityChange(
        CardPriority oldPriority,
        CardPriority newPriority
    )
    {
        if (oldPriority == newPriority)
        {
            return null;
        }

        return new CardActivityChangeDto(
            "Priority",
            oldPriority.ToString(),
            newPriority.ToString(),
            "field"
        );
    }

    public static CardActivityChangeDto? CreateDateChange(
        string field,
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

        return new CardActivityChangeDto(
            field,
            oldDay.HasValue ? FormatDate(oldDay.Value) : null,
            newDay.HasValue ? FormatDate(newDay.Value) : null,
            "field"
        );
    }

    public static CardActivityChangeDto? CreateStoryPointsChange(
        decimal? oldPoints,
        decimal? newPoints
    )
    {
        if (oldPoints == newPoints)
        {
            return null;
        }

        return new CardActivityChangeDto(
            "Story points",
            oldPoints.HasValue ? FormatDecimal(oldPoints.Value) : null,
            newPoints.HasValue ? FormatDecimal(newPoints.Value) : null,
            "field"
        );
    }

    public static CardActivityChangeDto? CreateOptionalTextChange(
        string field,
        string? oldValue,
        string? newValue,
        string kind = "field"
    )
    {
        var oldNormalized = NormalizeNullable(oldValue);
        var newNormalized = NormalizeNullable(newValue);
        if (string.Equals(oldNormalized, newNormalized, StringComparison.Ordinal))
        {
            return null;
        }

        return new CardActivityChangeDto(
            field,
            oldNormalized is null
                ? null
                : TruncateInline(NormalizeInline(oldNormalized), StructuredValueMaxLength),
            newNormalized is null
                ? null
                : TruncateInline(NormalizeInline(newNormalized), StructuredValueMaxLength),
            kind
        );
    }

    public static CardActivityChangeDto? CreateRecurrenceChange(
        CardRecurrenceFrequency oldFrequency,
        int oldIntervalDays,
        CardRecurrenceMode oldMode,
        Guid? oldTargetColumnId,
        bool oldResetChecklists,
        CardRecurrenceFrequency newFrequency,
        int newIntervalDays,
        CardRecurrenceMode newMode,
        Guid? newTargetColumnId,
        bool newResetChecklists,
        bool oldRequeueImmediately = false,
        bool newRequeueImmediately = false
    ) =>
        CreateRecurrenceChange(
            oldFrequency,
            oldIntervalDays,
            RecurrenceIntervalUnit.Days,
            1,
            0,
            null,
            oldMode,
            oldRequeueImmediately,
            oldTargetColumnId,
            oldResetChecklists,
            newFrequency,
            newIntervalDays,
            RecurrenceIntervalUnit.Days,
            1,
            0,
            null,
            newMode,
            newRequeueImmediately,
            newTargetColumnId,
            newResetChecklists
        );

    public static CardActivityChangeDto? CreateRecurrenceChange(
        CardRecurrenceFrequency oldFrequency,
        int oldIntervalDays,
        RecurrenceIntervalUnit oldUnit,
        int oldIntervalValue,
        int oldDaysOfWeek,
        int? oldDayOfMonth,
        CardRecurrenceMode oldMode,
        bool oldRequeueImmediately,
        Guid? oldTargetColumnId,
        bool oldResetChecklists,
        CardRecurrenceFrequency newFrequency,
        int newIntervalDays,
        RecurrenceIntervalUnit newUnit,
        int newIntervalValue,
        int newDaysOfWeek,
        int? newDayOfMonth,
        CardRecurrenceMode newMode,
        bool newRequeueImmediately,
        Guid? newTargetColumnId,
        bool newResetChecklists,
        RecurrenceMonthlyPattern oldMonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
        RecurrenceMonthlyOrdinal? oldMonthlyOrdinal = null,
        RecurrenceMonthlyDayType? oldMonthlyDayType = null,
        RecurrenceMonthlyPattern newMonthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
        RecurrenceMonthlyOrdinal? newMonthlyOrdinal = null,
        RecurrenceMonthlyDayType? newMonthlyDayType = null
    )
    {
        if (
            oldFrequency == CardRecurrenceFrequency.None
            && newFrequency == CardRecurrenceFrequency.None
        )
        {
            return null;
        }

        var oldSchedule = CardRecurrenceHelper.NormalizeSchedule(
            oldFrequency,
            oldIntervalDays,
            oldUnit,
            oldIntervalValue,
            oldDaysOfWeek,
            oldDayOfMonth,
            oldMonthlyPattern,
            oldMonthlyOrdinal,
            oldMonthlyDayType
        );
        var newSchedule = CardRecurrenceHelper.NormalizeSchedule(
            newFrequency,
            newIntervalDays,
            newUnit,
            newIntervalValue,
            newDaysOfWeek,
            newDayOfMonth,
            newMonthlyPattern,
            newMonthlyOrdinal,
            newMonthlyDayType
        );

        if (
            oldFrequency == newFrequency
            && oldSchedule == newSchedule
            && oldMode == newMode
            && oldRequeueImmediately == newRequeueImmediately
            && oldTargetColumnId == newTargetColumnId
            && oldResetChecklists == newResetChecklists
        )
        {
            return null;
        }

        var oldDescriptor = FormatRecurrenceDescriptor(
            oldFrequency,
            oldIntervalDays,
            oldUnit,
            oldIntervalValue,
            oldDaysOfWeek,
            oldDayOfMonth,
            oldMode,
            oldRequeueImmediately,
            oldMonthlyPattern,
            oldMonthlyOrdinal,
            oldMonthlyDayType
        );
        var newDescriptor = FormatRecurrenceDescriptor(
            newFrequency,
            newIntervalDays,
            newUnit,
            newIntervalValue,
            newDaysOfWeek,
            newDayOfMonth,
            newMode,
            newRequeueImmediately,
            newMonthlyPattern,
            newMonthlyOrdinal,
            newMonthlyDayType
        );

        if (
            oldDescriptor is not null
            && string.Equals(oldDescriptor, newDescriptor, StringComparison.Ordinal)
        )
        {
            if (oldResetChecklists != newResetChecklists)
            {
                oldDescriptor += oldResetChecklists ? " · Reset checklists" : " · Keep checklists";
                newDescriptor += newResetChecklists ? " · Reset checklists" : " · Keep checklists";
            }
            else if (oldTargetColumnId != newTargetColumnId)
            {
                newDescriptor += " (requeue target updated)";
            }
        }

        return new CardActivityChangeDto("Recurrence", oldDescriptor, newDescriptor, "field");
    }

    public static CardActivityChangeDto? CreateListChange(
        string field,
        IReadOnlyList<string> added,
        IReadOnlyList<string> removed
    )
    {
        var cleanedAdded = added
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => TruncateInline(NormalizeInline(x), InlineValueMaxLength))
            .ToList();
        var cleanedRemoved = removed
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => TruncateInline(NormalizeInline(x), InlineValueMaxLength))
            .ToList();

        if (cleanedAdded.Count == 0 && cleanedRemoved.Count == 0)
        {
            return null;
        }

        return new CardActivityChangeDto(
            field,
            null,
            null,
            "list",
            cleanedAdded.Count > 0 ? cleanedAdded : null,
            cleanedRemoved.Count > 0 ? cleanedRemoved : null
        );
    }

    private static string? FormatRecurrenceDescriptor(
        CardRecurrenceFrequency frequency,
        int legacyIntervalDays,
        RecurrenceIntervalUnit unit,
        int intervalValue,
        int daysOfWeekMask,
        int? dayOfMonth,
        CardRecurrenceMode mode,
        bool requeueImmediately,
        RecurrenceMonthlyPattern monthlyPattern = RecurrenceMonthlyPattern.DayOfMonth,
        RecurrenceMonthlyOrdinal? monthlyOrdinal = null,
        RecurrenceMonthlyDayType? monthlyDayType = null
    )
    {
        if (frequency == CardRecurrenceFrequency.None)
        {
            return null;
        }

        var cadence = CardRecurrenceHelper.FormatCadenceLabel(
            frequency,
            legacyIntervalDays,
            unit,
            intervalValue,
            daysOfWeekMask,
            dayOfMonth,
            monthlyPattern,
            monthlyOrdinal,
            monthlyDayType
        );
        var modeLabel = mode switch
        {
            CardRecurrenceMode.FixedSchedule => "Fixed schedule",
            _ => "After completion",
        };
        return requeueImmediately
            ? $"{cadence} · {modeLabel} · Immediate on Done"
            : $"{cadence} · {modeLabel}";
    }

    private static string FormatDate(DateTime date) =>
        date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    private static string FormatDecimal(decimal value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string? NormalizeNullable(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string NormalizeLineEndings(string value) =>
        value.Replace("\r\n", "\n").Replace('\r', '\n');

    private static string TruncateMultiline(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        return maxLength <= 3 ? value[..maxLength] : $"{value[..(maxLength - 3)].TrimEnd()}...";
    }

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
