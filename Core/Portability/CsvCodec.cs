using System.Text;

namespace App.Core.Portability;

public static class CsvCodec
{
    public static string WriteCsv(
        IReadOnlyList<string> headers,
        IEnumerable<IReadOnlyList<string?>> rows
    )
    {
        var sb = new StringBuilder();
        AppendRow(sb, headers);
        foreach (var row in rows)
        {
            AppendRow(sb, row);
        }

        return sb.ToString();
    }

    public static string EscapeCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var needsQuotes = value.IndexOfAny([',', '"', '\r', '\n']) >= 0;
        if (!needsQuotes)
        {
            return value;
        }

        return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    public static (
        IReadOnlyList<string> Headers,
        IReadOnlyList<IReadOnlyList<string>> Rows
    ) ParseCsv(string csvContent)
    {
        if (string.IsNullOrWhiteSpace(csvContent))
        {
            return ([], []);
        }

        var text = csvContent.StartsWith('\uFEFF') ? csvContent[1..] : csvContent;
        var parsedRows = new List<List<string>>();
        var currentRow = new List<string>();
        var currentCell = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        currentCell.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    currentCell.Append(ch);
                }
            }
            else if (ch == '"')
            {
                inQuotes = true;
            }
            else if (ch == ',')
            {
                currentRow.Add(currentCell.ToString());
                currentCell.Clear();
            }
            else if (ch == '\r' || ch == '\n')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                currentRow.Add(currentCell.ToString());
                currentCell.Clear();
                if (!IsEmptyRow(currentRow))
                {
                    parsedRows.Add(currentRow);
                }

                currentRow = [];
            }
            else
            {
                currentCell.Append(ch);
            }
        }

        if (currentCell.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(currentCell.ToString());
            if (!IsEmptyRow(currentRow))
            {
                parsedRows.Add(currentRow);
            }
        }

        if (parsedRows.Count == 0)
        {
            return ([], []);
        }

        var headers = parsedRows[0].Select(h => h.Trim()).ToList();
        var rows = parsedRows.Skip(1).Select(r => (IReadOnlyList<string>)r).ToList();
        return (headers, rows);
    }

    private static bool IsEmptyRow(IReadOnlyList<string> cells) =>
        cells.Count == 1 && string.IsNullOrWhiteSpace(cells[0]);

    private static void AppendRow(StringBuilder sb, IReadOnlyList<string?> cells)
    {
        for (var i = 0; i < cells.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(',');
            }

            sb.Append(EscapeCell(cells[i]));
        }

        sb.AppendLine();
    }
}
