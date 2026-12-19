using System.Globalization;
using App.Core.Exceptions;

namespace App.Core.Notifications;

public static class DueTodayReminderTimeHelper
{
    public const string DefaultTime = "08:00";
    public const int MaxReminderTimes = 12;

    public static bool TryNormalizeTime(string? raw, out string normalized, out TimeSpan parsed)
    {
        normalized = string.Empty;
        parsed = default;

        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var trimmed = raw.Trim();
        if (
            !TimeSpan.TryParseExact(trimmed, @"hh\:mm", CultureInfo.InvariantCulture, out parsed)
            || parsed < TimeSpan.Zero
            || parsed >= TimeSpan.FromHours(24)
        )
        {
            return false;
        }

        normalized = parsed.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        return true;
    }

    public static IReadOnlyList<string> ParseStoredTimes(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return [DefaultTime];
        }

        var unique = new SortedSet<TimeSpan>();
        foreach (
            var token in stored.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            )
        )
        {
            if (TryNormalizeTime(token, out _, out var parsed))
            {
                unique.Add(parsed);
            }
        }

        if (unique.Count == 0)
        {
            return [DefaultTime];
        }

        return unique
            .Take(MaxReminderTimes)
            .Select(t => t.ToString(@"hh\:mm", CultureInfo.InvariantCulture))
            .ToList();
    }

    public static string SerializeTimes(IEnumerable<string> normalizedTimes) =>
        string.Join(',', normalizedTimes);

    public static IReadOnlyList<string> ValidateAndNormalizeRequest(
        IReadOnlyList<string>? reminderTimes,
        string? legacyReminderTime,
        bool notifyOnDueToday
    )
    {
        IEnumerable<string> candidates;
        if (reminderTimes is not null)
        {
            candidates = reminderTimes;
        }
        else if (!string.IsNullOrWhiteSpace(legacyReminderTime))
        {
            candidates = legacyReminderTime.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );
        }
        else
        {
            return [DefaultTime];
        }

        var parsed = new SortedSet<TimeSpan>();
        foreach (var entry in candidates)
        {
            if (!TryNormalizeTime(entry, out _, out var time))
            {
                throw new DomainValidationException(
                    "Due-today reminder times must be in 24-hour HH:mm format (00:00 to 23:59).",
                    "Invalid reminder time"
                );
            }

            parsed.Add(time);
        }

        if (parsed.Count == 0)
        {
            if (notifyOnDueToday)
            {
                throw new DomainValidationException(
                    "Configure at least one daily reminder time.",
                    "Invalid reminder time"
                );
            }

            return [DefaultTime];
        }

        if (parsed.Count > MaxReminderTimes)
        {
            throw new DomainValidationException(
                $"You can configure at most {MaxReminderTimes} daily reminder times.",
                "Too many reminder times"
            );
        }

        return parsed.Select(t => t.ToString(@"hh\:mm", CultureInfo.InvariantCulture)).ToList();
    }

    public static string? ResolveLatestDueSlot(string? stored, TimeSpan localTimeOfDay)
    {
        string? latest = null;
        foreach (var slot in ParseStoredTimes(stored))
        {
            if (
                TryNormalizeTime(slot, out var normalized, out var parsed)
                && parsed <= localTimeOfDay
            )
            {
                latest = normalized;
            }
        }

        return latest;
    }
}
