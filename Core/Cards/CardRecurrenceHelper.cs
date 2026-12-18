using App.Core.Boards;

namespace App.Core.Cards;

public static class CardRecurrenceHelper
{
    public static int NormalizeIntervalDays(CardRecurrenceFrequency frequency, int intervalDays) =>
        frequency switch
        {
            CardRecurrenceFrequency.Daily => 1,
            CardRecurrenceFrequency.Weekly => 7,
            CardRecurrenceFrequency.Biweekly => 14,
            CardRecurrenceFrequency.Monthly => 30,
            CardRecurrenceFrequency.CustomDays => Math.Clamp(intervalDays, 1, 3650),
            _ => 7,
        };

    public static DateTimeOffset? CalculateNextRequeueAt(
        CardRecurrenceFrequency frequency,
        int intervalDays,
        DateTimeOffset from
    ) =>
        frequency switch
        {
            CardRecurrenceFrequency.None => null,
            CardRecurrenceFrequency.Daily => from.AddDays(1),
            CardRecurrenceFrequency.Weekly => from.AddDays(7),
            CardRecurrenceFrequency.Biweekly => from.AddDays(14),
            CardRecurrenceFrequency.Monthly => from.AddMonths(1),
            CardRecurrenceFrequency.CustomDays => from.AddDays(Math.Clamp(intervalDays, 1, 3650)),
            _ => null,
        };

    public static DateTimeOffset? AdvanceSchedulePast(
        CardRecurrenceFrequency frequency,
        int intervalDays,
        DateTimeOffset anchor,
        DateTimeOffset now
    )
    {
        if (frequency == CardRecurrenceFrequency.None)
        {
            return null;
        }

        var next = CalculateNextRequeueAt(frequency, intervalDays, anchor);
        if (!next.HasValue)
        {
            return null;
        }

        var guard = 0;
        while (next.Value <= now && guard++ < 4000)
        {
            next = CalculateNextRequeueAt(frequency, intervalDays, next.Value);
            if (!next.HasValue)
            {
                return null;
            }
        }

        return next.Value <= now ? CalculateNextRequeueAt(frequency, intervalDays, now) : next;
    }

    public static DateTimeOffset CalculateRequeuedDueDate(DateTimeOffset requeuedAt)
    {
        var utcDate = requeuedAt.UtcDateTime.Date;
        return new DateTimeOffset(
            utcDate.Year,
            utcDate.Month,
            utcDate.Day,
            12,
            0,
            0,
            TimeSpan.Zero
        );
    }

    public static DateTimeOffset CalculateAdvanceDueDate(
        CardRecurrenceFrequency frequency,
        int intervalDays,
        DateTimeOffset completedAt
    )
    {
        var targetInstant =
            CalculateNextRequeueAt(frequency, intervalDays, completedAt) ?? completedAt;
        return CalculateRequeuedDueDate(targetInstant);
    }

    public static string FormatCadenceLabel(CardRecurrenceFrequency frequency, int intervalDays) =>
        frequency switch
        {
            CardRecurrenceFrequency.Daily => "Daily",
            CardRecurrenceFrequency.Weekly => "Weekly",
            CardRecurrenceFrequency.Biweekly => "Every 2 weeks",
            CardRecurrenceFrequency.Monthly => "Monthly",
            CardRecurrenceFrequency.CustomDays => Math.Clamp(intervalDays, 1, 3650) == 1
                ? "Daily"
                : $"Every {Math.Clamp(intervalDays, 1, 3650)} days",
            _ => "One-time",
        };
}
