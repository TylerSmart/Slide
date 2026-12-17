using System.Globalization;
using System.Text;
using App.Core.Boards;

namespace App.Core.Calendar;

public static class IcsCalendarFormatter
{
    public static string Format(
        IReadOnlyList<CalendarFeedCardItem> items,
        string calendarName = "Slide Tasks",
        DateTimeOffset? nowOverride = null
    )
    {
        var stamp = (nowOverride ?? DateTimeOffset.UtcNow).UtcDateTime.ToString(
            "yyyyMMdd'T'HHmmss'Z'",
            CultureInfo.InvariantCulture
        );

        var sb = new StringBuilder();
        AppendFolded(sb, "BEGIN:VCALENDAR");
        AppendFolded(sb, "VERSION:2.0");
        AppendFolded(sb, "PRODID:-//Slide Kanban//Calendar Feed//EN");
        AppendFolded(sb, "CALSCALE:GREGORIAN");
        AppendFolded(sb, "METHOD:PUBLISH");
        AppendFolded(sb, $"X-WR-CALNAME:{EscapeText(calendarName)}");

        foreach (
            var item in items.OrderBy(i => i.DueDate).ThenBy(i => i.CardKey, StringComparer.Ordinal)
        )
        {
            var summary = EscapeText($"[{item.CardKey}] {item.Title}");
            var description = EscapeText($"Board: {item.BoardTitle}\nColumn: {item.ColumnTitle}");
            var startDay = (item.StartDate ?? item.DueDate).UtcDateTime.Date;
            var endDay = item.DueDate.UtcDateTime.Date;
            if (endDay < startDay)
            {
                endDay = startDay;
            }

            var modified = item.ModifiedAt.UtcDateTime.ToString(
                "yyyyMMdd'T'HHmmss'Z'",
                CultureInfo.InvariantCulture
            );

            AppendFolded(sb, "BEGIN:VEVENT");
            AppendFolded(sb, $"UID:{item.CardId:N}-event@slide.app");
            AppendFolded(sb, $"DTSTAMP:{stamp}");
            AppendFolded(
                sb,
                $"DTSTART;VALUE=DATE:{startDay.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}"
            );
            AppendFolded(
                sb,
                $"DTEND;VALUE=DATE:{endDay.AddDays(1).ToString("yyyyMMdd", CultureInfo.InvariantCulture)}"
            );
            AppendFolded(sb, $"SUMMARY:{summary}");
            AppendFolded(sb, $"DESCRIPTION:{description}");
            AppendFolded(
                sb,
                $"STATUS:{(item.Stage == ColumnStage.Done ? "CONFIRMED" : "TENTATIVE")}"
            );
            AppendFolded(sb, $"LAST-MODIFIED:{modified}");
            AppendFolded(sb, "END:VEVENT");

            AppendFolded(sb, "BEGIN:VTODO");
            AppendFolded(sb, $"UID:{item.CardId:N}-todo@slide.app");
            AppendFolded(sb, $"DTSTAMP:{stamp}");
            AppendFolded(
                sb,
                $"DUE;VALUE=DATE:{endDay.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}"
            );
            AppendFolded(sb, $"SUMMARY:{summary}");
            AppendFolded(sb, $"DESCRIPTION:{description}");
            AppendFolded(
                sb,
                $"STATUS:{(item.Stage == ColumnStage.Done ? "COMPLETED" : "NEEDS-ACTION")}"
            );
            AppendFolded(sb, $"PRIORITY:{MapPriority(item.Priority)}");
            if (item.CompletedAt.HasValue)
            {
                AppendFolded(
                    sb,
                    $"COMPLETED:{item.CompletedAt.Value.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture)}"
                );
            }
            AppendFolded(sb, $"LAST-MODIFIED:{modified}");
            AppendFolded(sb, "END:VTODO");
        }

        AppendFolded(sb, "END:VCALENDAR");
        return sb.ToString();
    }

    public static string EscapeText(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\r", "\n", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace(";", "\\;", StringComparison.Ordinal)
            .Replace(",", "\\,", StringComparison.Ordinal);
    }

    public static IReadOnlyList<string> FoldLine(string line)
    {
        const int maxOctets = 75;
        if (Encoding.UTF8.GetByteCount(line) <= maxOctets)
        {
            return [line];
        }

        var parts = new List<string>();
        var current = new StringBuilder();
        var currentBytes = 0;

        foreach (var rune in line.EnumerateRunes())
        {
            var runeBytes = rune.Utf8SequenceLength;
            var limit = parts.Count == 0 ? maxOctets : maxOctets - 1;
            if (currentBytes + runeBytes > limit && current.Length > 0)
            {
                parts.Add(parts.Count == 0 ? current.ToString() : " " + current.ToString());
                current.Clear();
                currentBytes = 0;
            }

            current.Append(rune);
            currentBytes += runeBytes;
        }

        if (current.Length > 0)
        {
            parts.Add(parts.Count == 0 ? current.ToString() : " " + current.ToString());
        }

        return parts;
    }

    private static void AppendFolded(StringBuilder sb, string line)
    {
        foreach (var folded in FoldLine(line))
        {
            sb.Append(folded).Append("\r\n");
        }
    }

    private static int MapPriority(CardPriority priority) =>
        priority switch
        {
            CardPriority.Urgent => 1,
            CardPriority.High => 3,
            CardPriority.Medium => 5,
            CardPriority.Low => 7,
            _ => 0,
        };
}
