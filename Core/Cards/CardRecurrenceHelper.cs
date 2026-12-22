using App.Core.Boards;

namespace App.Core.Cards;

public readonly record struct CardRecurrenceSchedule(
    RecurrenceIntervalUnit Unit,
    int Interval,
    int DaysOfWeekMask,
    int? DayOfMonth
);

public static class CardRecurrenceHelper
{
    private static readonly string[] WeekdayShortNames =
    [
        "Sun",
        "Mon",
        "Tue",
        "Wed",
        "Thu",
        "Fri",
        "Sat",
    ];

    public static int NormalizeIntervalDays(CardRecurrenceFrequency frequency, int intervalDays) =>
        frequency switch
        {
            CardRecurrenceFrequency.Daily => 1,
            CardRecurrenceFrequency.Weekly => 7,
            CardRecurrenceFrequency.Biweekly => 14,
            CardRecurrenceFrequency.Monthly => 30,
            CardRecurrenceFrequency.Yearly => 365,
            CardRecurrenceFrequency.CustomDays => Math.Clamp(intervalDays, 1, 3650),
            _ => 7,
        };

    public static CardRecurrenceSchedule NormalizeSchedule(
        CardRecurrenceFrequency frequency,
        int legacyIntervalDays,
        RecurrenceIntervalUnit unit = RecurrenceIntervalUnit.Days,
        int intervalValue = 1,
        int daysOfWeekMask = 0,
        int? dayOfMonth = null
    )
    {
        var maskedDays = daysOfWeekMask & 127;
        int? clampedDay = dayOfMonth.HasValue ? Math.Clamp(dayOfMonth.Value, 1, 31) : null;

        return frequency switch
        {
            CardRecurrenceFrequency.Daily => new(RecurrenceIntervalUnit.Days, 1, 0, null),
            CardRecurrenceFrequency.Weekly => new(
                RecurrenceIntervalUnit.Weeks,
                1,
                maskedDays,
                null
            ),
            CardRecurrenceFrequency.Biweekly => new(
                RecurrenceIntervalUnit.Weeks,
                2,
                maskedDays,
                null
            ),
            CardRecurrenceFrequency.Monthly => new(RecurrenceIntervalUnit.Months, 1, 0, clampedDay),
            CardRecurrenceFrequency.Yearly => new(RecurrenceIntervalUnit.Years, 1, 0, clampedDay),
            CardRecurrenceFrequency.CustomDays => new(
                RecurrenceIntervalUnit.Days,
                Math.Clamp(legacyIntervalDays, 1, 3650),
                0,
                null
            ),
            CardRecurrenceFrequency.Custom => new(
                unit,
                Math.Clamp(intervalValue, 1, 3650),
                unit == RecurrenceIntervalUnit.Weeks ? maskedDays : 0,
                unit is RecurrenceIntervalUnit.Months or RecurrenceIntervalUnit.Years
                    ? clampedDay
                    : null
            ),
            _ => new(RecurrenceIntervalUnit.Days, 1, 0, null),
        };
    }

    public static int EstimateIntervalDays(
        CardRecurrenceFrequency frequency,
        int legacyIntervalDays,
        RecurrenceIntervalUnit unit,
        int intervalValue,
        int daysOfWeekMask,
        int? dayOfMonth
    )
    {
        if (
            frequency != CardRecurrenceFrequency.Custom
            && frequency != CardRecurrenceFrequency.Yearly
        )
        {
            return NormalizeIntervalDays(frequency, legacyIntervalDays);
        }

        var schedule = NormalizeSchedule(
            frequency,
            legacyIntervalDays,
            unit,
            intervalValue,
            daysOfWeekMask,
            dayOfMonth
        );
        var approx = schedule.Unit switch
        {
            RecurrenceIntervalUnit.Weeks => (long)schedule.Interval * 7,
            RecurrenceIntervalUnit.Months => (long)schedule.Interval * 30,
            RecurrenceIntervalUnit.Years => (long)schedule.Interval * 365,
            _ => schedule.Interval,
        };
        return (int)Math.Clamp(approx, 1, 3650);
    }

    public static bool IsCalendarPinned(CardRecurrenceSchedule schedule) =>
        schedule.DaysOfWeekMask != 0 || schedule.DayOfMonth.HasValue;

    public static DateOnly CalculateNextOccurrence(
        CardRecurrenceSchedule schedule,
        DateOnly anchorDate
    )
    {
        var interval = Math.Clamp(schedule.Interval, 1, 3650);
        switch (schedule.Unit)
        {
            case RecurrenceIntervalUnit.Weeks:
            {
                var mask = schedule.DaysOfWeekMask & 127;
                if (mask == 0)
                {
                    return anchorDate.AddDays(7 * interval);
                }

                var anchorDow = (int)anchorDate.DayOfWeek;
                for (var d = anchorDow + 1; d <= 6; d++)
                {
                    if ((mask & (1 << d)) != 0)
                    {
                        return anchorDate.AddDays(d - anchorDow);
                    }
                }

                var weekStart = anchorDate.AddDays(-anchorDow);
                var nextWeekStart = weekStart.AddDays(7 * interval);
                for (var d = 0; d <= 6; d++)
                {
                    if ((mask & (1 << d)) != 0)
                    {
                        return nextWeekStart.AddDays(d);
                    }
                }

                return anchorDate.AddDays(7 * interval);
            }

            case RecurrenceIntervalUnit.Months:
            {
                var targetMonth = new DateOnly(anchorDate.Year, anchorDate.Month, 1).AddMonths(
                    interval
                );
                var desiredDay = schedule.DayOfMonth ?? anchorDate.Day;
                var clampedDay = Math.Min(
                    Math.Clamp(desiredDay, 1, 31),
                    DateTime.DaysInMonth(targetMonth.Year, targetMonth.Month)
                );
                return new DateOnly(targetMonth.Year, targetMonth.Month, clampedDay);
            }

            case RecurrenceIntervalUnit.Years:
            {
                var targetYear = anchorDate.Year + interval;
                var desiredDay = schedule.DayOfMonth ?? anchorDate.Day;
                var clampedDay = Math.Min(
                    Math.Clamp(desiredDay, 1, 31),
                    DateTime.DaysInMonth(targetYear, anchorDate.Month)
                );
                return new DateOnly(targetYear, anchorDate.Month, clampedDay);
            }

            default:
                return anchorDate.AddDays(interval);
        }
    }

    public static DateOnly AdvanceOccurrencePast(
        CardRecurrenceSchedule schedule,
        DateOnly anchorDate,
        DateOnly strictlyAfterDate
    )
    {
        var next = CalculateNextOccurrence(schedule, anchorDate);
        var guard = 0;
        while (next <= strictlyAfterDate && guard++ < 4000)
        {
            next = CalculateNextOccurrence(schedule, next);
        }

        return next <= strictlyAfterDate
            ? CalculateNextOccurrence(schedule, strictlyAfterDate)
            : next;
    }

    private static DateOnly CalculateNextOccurrenceFromReference(
        CardRecurrenceSchedule schedule,
        DateOnly referenceDate
    )
    {
        if (schedule.Unit == RecurrenceIntervalUnit.Months && schedule.DayOfMonth.HasValue)
        {
            var clampedThisMonth = Math.Min(
                Math.Clamp(schedule.DayOfMonth.Value, 1, 31),
                DateTime.DaysInMonth(referenceDate.Year, referenceDate.Month)
            );
            if (referenceDate.Day < clampedThisMonth)
            {
                return new DateOnly(referenceDate.Year, referenceDate.Month, clampedThisMonth);
            }
        }

        return CalculateNextOccurrence(schedule, referenceDate);
    }

    public static DateOnly CalculateNextOccurrenceAfter(
        CardRecurrenceSchedule schedule,
        CardRecurrenceMode mode,
        DateOnly? explicitAnchorDate,
        DateOnly referenceDate
    )
    {
        if (mode == CardRecurrenceMode.AfterCompletion || !explicitAnchorDate.HasValue)
        {
            return CalculateNextOccurrenceFromReference(schedule, referenceDate);
        }

        var strictlyAfter =
            explicitAnchorDate.Value > referenceDate ? explicitAnchorDate.Value : referenceDate;
        return AdvanceOccurrencePast(schedule, explicitAnchorDate.Value, strictlyAfter);
    }

    public static DateTimeOffset? CalculateNextRequeueAt(
        CardRecurrenceFrequency frequency,
        int intervalDays,
        DateTimeOffset from
    ) =>
        CalculateNextRequeueAt(
            frequency,
            intervalDays,
            RecurrenceIntervalUnit.Days,
            1,
            0,
            null,
            from,
            explicitAnchor: null,
            mode: CardRecurrenceMode.AfterCompletion
        );

    public static DateTimeOffset? CalculateNextRequeueAt(
        CardRecurrenceFrequency frequency,
        int legacyIntervalDays,
        RecurrenceIntervalUnit unit,
        int intervalValue,
        int daysOfWeekMask,
        int? dayOfMonth,
        DateTimeOffset from,
        DateTimeOffset? explicitAnchor = null,
        CardRecurrenceMode mode = CardRecurrenceMode.FixedSchedule
    )
    {
        if (frequency == CardRecurrenceFrequency.None)
        {
            return null;
        }

        var schedule = NormalizeSchedule(
            frequency,
            legacyIntervalDays,
            unit,
            intervalValue,
            daysOfWeekMask,
            dayOfMonth
        );
        var fromDate = DateOnly.FromDateTime(from.UtcDateTime);
        var anchorDate = explicitAnchor.HasValue
            ? DateOnly.FromDateTime(explicitAnchor.Value.UtcDateTime)
            : (DateOnly?)null;
        var nextDate = CalculateNextOccurrenceAfter(schedule, mode, anchorDate, fromDate);
        var utcTime = from.UtcDateTime.TimeOfDay;
        return new DateTimeOffset(
            nextDate.Year,
            nextDate.Month,
            nextDate.Day,
            utcTime.Hours,
            utcTime.Minutes,
            utcTime.Seconds,
            TimeSpan.Zero
        );
    }

    public static DateTimeOffset? AdvanceSchedulePast(
        CardRecurrenceFrequency frequency,
        int intervalDays,
        DateTimeOffset anchor,
        DateTimeOffset now
    ) =>
        AdvanceSchedulePast(
            frequency,
            intervalDays,
            RecurrenceIntervalUnit.Days,
            1,
            0,
            null,
            anchor,
            now
        );

    public static DateTimeOffset? AdvanceSchedulePast(
        CardRecurrenceFrequency frequency,
        int legacyIntervalDays,
        RecurrenceIntervalUnit unit,
        int intervalValue,
        int daysOfWeekMask,
        int? dayOfMonth,
        DateTimeOffset anchor,
        DateTimeOffset now
    )
    {
        if (frequency == CardRecurrenceFrequency.None)
        {
            return null;
        }

        var schedule = NormalizeSchedule(
            frequency,
            legacyIntervalDays,
            unit,
            intervalValue,
            daysOfWeekMask,
            dayOfMonth
        );
        var anchorDate = DateOnly.FromDateTime(anchor.UtcDateTime);
        var nowDate = DateOnly.FromDateTime(now.UtcDateTime);
        var strictlyAfter = anchorDate > nowDate ? anchorDate : nowDate;
        var nextDate = AdvanceOccurrencePast(schedule, anchorDate, strictlyAfter);
        var utcTime = anchor.UtcDateTime.TimeOfDay;
        return new DateTimeOffset(
            nextDate.Year,
            nextDate.Month,
            nextDate.Day,
            utcTime.Hours,
            utcTime.Minutes,
            utcTime.Seconds,
            TimeSpan.Zero
        );
    }

    public static DateTimeOffset CalculateRequeuedDueDate(DateTimeOffset requeuedAt) =>
        ToMiddayUtc(DateOnly.FromDateTime(requeuedAt.UtcDateTime));

    public static DateTimeOffset CalculateAdvanceDueDate(
        CardRecurrenceFrequency frequency,
        int intervalDays,
        DateTimeOffset completedAt
    ) =>
        CalculateAdvanceDueDate(
            frequency,
            intervalDays,
            RecurrenceIntervalUnit.Days,
            1,
            0,
            null,
            completedAt,
            mode: CardRecurrenceMode.AfterCompletion,
            explicitDueDate: null
        );

    public static DateTimeOffset CalculateAdvanceDueDate(
        CardRecurrenceFrequency frequency,
        int legacyIntervalDays,
        RecurrenceIntervalUnit unit,
        int intervalValue,
        int daysOfWeekMask,
        int? dayOfMonth,
        DateTimeOffset completedAt,
        CardRecurrenceMode mode = CardRecurrenceMode.AfterCompletion,
        DateTimeOffset? explicitDueDate = null
    )
    {
        var anchor = mode == CardRecurrenceMode.FixedSchedule ? explicitDueDate : null;
        var targetInstant =
            CalculateNextRequeueAt(
                frequency,
                legacyIntervalDays,
                unit,
                intervalValue,
                daysOfWeekMask,
                dayOfMonth,
                completedAt,
                anchor,
                mode
            ) ?? completedAt;
        return CalculateRequeuedDueDate(targetInstant);
    }

    public static string FormatCadenceLabel(CardRecurrenceFrequency frequency, int intervalDays) =>
        FormatCadenceLabel(frequency, intervalDays, RecurrenceIntervalUnit.Days, 1, 0, null);

    public static string FormatCadenceLabel(
        CardRecurrenceFrequency frequency,
        int legacyIntervalDays,
        RecurrenceIntervalUnit unit,
        int intervalValue,
        int daysOfWeekMask,
        int? dayOfMonth
    )
    {
        if (frequency == CardRecurrenceFrequency.None)
        {
            return "One-time";
        }

        var schedule = NormalizeSchedule(
            frequency,
            legacyIntervalDays,
            unit,
            intervalValue,
            daysOfWeekMask,
            dayOfMonth
        );

        var baseLabel = schedule.Unit switch
        {
            RecurrenceIntervalUnit.Days => schedule.Interval == 1
                ? "Daily"
                : $"Every {schedule.Interval} days",
            RecurrenceIntervalUnit.Weeks => schedule.Interval == 1
                ? "Weekly"
                : $"Every {schedule.Interval} weeks",
            RecurrenceIntervalUnit.Months => schedule.Interval == 1
                ? "Monthly"
                : $"Every {schedule.Interval} months",
            RecurrenceIntervalUnit.Years => schedule.Interval == 1
                ? "Yearly"
                : $"Every {schedule.Interval} years",
            _ => "Weekly",
        };

        if (schedule.Unit == RecurrenceIntervalUnit.Weeks && schedule.DaysOfWeekMask != 0)
        {
            var days = FormatWeekdayMask(schedule.DaysOfWeekMask);
            if (days.Length > 0)
            {
                return $"{baseLabel} on {days}";
            }
        }

        if (
            schedule.Unit is RecurrenceIntervalUnit.Months or RecurrenceIntervalUnit.Years
            && schedule.DayOfMonth.HasValue
        )
        {
            return $"{baseLabel} on day {schedule.DayOfMonth.Value}";
        }

        return baseLabel;
    }

    public static string FormatWeekdayMask(int mask)
    {
        var names = new List<string>(7);
        for (var i = 0; i < 7; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                names.Add(WeekdayShortNames[i]);
            }
        }

        return string.Join(", ", names);
    }

    private static DateTimeOffset ToMiddayUtc(DateOnly date) =>
        new(date.Year, date.Month, date.Day, 12, 0, 0, TimeSpan.Zero);
}
