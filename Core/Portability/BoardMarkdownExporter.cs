using System.Globalization;
using System.Text;
using App.Core.Boards;

namespace App.Core.Portability;

public static class BoardMarkdownExporter
{
    public static string Render(SlideBoardBackupDto backup)
    {
        var sb = new StringBuilder();
        sb.Append("# ")
            .Append(backup.Title)
            .Append(" (`")
            .Append(backup.KeyPrefix)
            .AppendLine("`)");
        sb.AppendLine();

        if (!string.IsNullOrWhiteSpace(backup.Description))
        {
            sb.AppendLine(backup.Description.Trim());
            sb.AppendLine();
        }

        sb.Append("_Exported at ")
            .Append(
                backup.ExportedAt.UtcDateTime.ToString(
                    "yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture
                )
            )
            .AppendLine(" UTC_");
        sb.AppendLine();

        var labelLookup = backup.Labels.ToDictionary(l => l.Id, l => l.Name);

        foreach (var col in backup.Columns.Where(c => !c.IsArchived))
        {
            var colCards = backup
                .Cards.Where(c => c.ColumnId == col.Id && !c.IsArchived)
                .OrderBy(c => c.Position, StringComparer.Ordinal)
                .ToList();

            sb.Append("## ")
                .Append(col.Title)
                .Append(" (")
                .Append(col.Stage)
                .Append(") — ")
                .Append(colCards.Count)
                .AppendLine(" card(s)");
            sb.AppendLine();

            foreach (var card in colCards)
            {
                sb.Append("### `").Append(card.CardKey).Append("` ").AppendLine(card.Title);
                var meta = new List<string>();
                if (card.Priority != CardPriority.None)
                {
                    meta.Add($"Priority: {card.Priority}");
                }
                if (card.StoryPoints.HasValue)
                {
                    meta.Add(
                        $"Points: {card.StoryPoints.Value.ToString(CultureInfo.InvariantCulture)}"
                    );
                }
                if (card.DueDate.HasValue)
                {
                    meta.Add(
                        $"Due: {card.DueDate.Value.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"
                    );
                }
                var labelNames = card
                    .LabelIds.Select(id => labelLookup.GetValueOrDefault(id))
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .ToList();
                if (labelNames.Count > 0)
                {
                    meta.Add($"Labels: {string.Join(", ", labelNames)}");
                }

                if (meta.Count > 0)
                {
                    sb.AppendLine(string.Join(" | ", meta));
                }

                if (!string.IsNullOrWhiteSpace(card.DescriptionMarkdown))
                {
                    sb.AppendLine();
                    sb.AppendLine(card.DescriptionMarkdown.Trim());
                }

                foreach (
                    var checklist in card.Checklists.OrderBy(
                        cl => cl.Position,
                        StringComparer.Ordinal
                    )
                )
                {
                    sb.AppendLine();
                    sb.Append("**").Append(checklist.Title).AppendLine("**");
                    foreach (
                        var item in checklist.Items.OrderBy(i => i.Position, StringComparer.Ordinal)
                    )
                    {
                        sb.Append(item.IsCompleted ? "- [x] " : "- [ ] ").AppendLine(item.Title);
                    }
                }

                sb.AppendLine();
            }
        }

        return sb.ToString();
    }
}
