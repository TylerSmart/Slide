namespace App.Core.Boards;

public sealed record CardSortKey(
    Guid Id,
    Guid ColumnId,
    Guid? SwimlaneId,
    string Position,
    int CardNumber,
    string Title,
    CardPriority Priority,
    DateTimeOffset? DueDate,
    decimal? StoryPoints,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt,
    DateTimeOffset ColumnEnteredAt,
    bool IsArchived
);

public static class BoardCardSort
{
    public const string Manual = "manual";
    public const string CreatedAt = "createdAt";
    public const string DueDate = "dueDate";
    public const string ModifiedAt = "modifiedAt";
    public const string Priority = "priority";
    public const string Title = "title";
    public const string CardKey = "cardKey";
    public const string InColumn = "inColumn";
    public const string StoryPoints = "storyPoints";

    public const string Asc = "asc";
    public const string Desc = "desc";

    public static IReadOnlyList<string> ValidFields { get; } =
    [Manual, CreatedAt, DueDate, ModifiedAt, Priority, Title, CardKey, InColumn, StoryPoints];

    public static string NormalizeField(string? field)
    {
        if (string.IsNullOrWhiteSpace(field))
        {
            return Manual;
        }

        var trimmed = field.Trim();
        foreach (var valid in ValidFields)
        {
            if (string.Equals(trimmed, valid, StringComparison.OrdinalIgnoreCase))
            {
                return valid;
            }
        }

        return Manual;
    }

    public static string DefaultDirectionFor(string normalizedField) =>
        normalizedField switch
        {
            CreatedAt or ModifiedAt or Priority or InColumn or StoryPoints => Desc,
            _ => Asc,
        };

    public static string NormalizeDirection(string normalizedField, string? direction)
    {
        if (normalizedField == Manual)
        {
            return Asc;
        }

        if (string.Equals(direction?.Trim(), Asc, StringComparison.OrdinalIgnoreCase))
        {
            return Asc;
        }

        if (string.Equals(direction?.Trim(), Desc, StringComparison.OrdinalIgnoreCase))
        {
            return Desc;
        }

        return DefaultDirectionFor(normalizedField);
    }

    public static int Compare(
        CardSortKey a,
        CardSortKey b,
        string normalizedField,
        string normalizedDir
    )
    {
        var dirSign = normalizedDir == Desc ? -1 : 1;
        var primary = normalizedField switch
        {
            Manual => StringComparer.Ordinal.Compare(a.Position, b.Position),
            CreatedAt => dirSign * a.CreatedAt.CompareTo(b.CreatedAt),
            ModifiedAt => dirSign * a.ModifiedAt.CompareTo(b.ModifiedAt),
            DueDate => CompareNullable(a.DueDate, b.DueDate, dirSign),
            Priority => ComparePriority(a.Priority, b.Priority, dirSign),
            Title => dirSign * StringComparer.OrdinalIgnoreCase.Compare(a.Title, b.Title),
            CardKey => dirSign * a.CardNumber.CompareTo(b.CardNumber),
            InColumn => CompareInColumn(a, b, normalizedDir),
            StoryPoints => CompareNullable(a.StoryPoints, b.StoryPoints, dirSign),
            _ => StringComparer.Ordinal.Compare(a.Position, b.Position),
        };

        if (primary != 0)
        {
            return primary;
        }

        var posCmp = StringComparer.Ordinal.Compare(a.Position, b.Position);
        if (posCmp != 0)
        {
            return posCmp;
        }

        var numCmp = a.CardNumber.CompareTo(b.CardNumber);
        return numCmp != 0 ? numCmp : a.Id.CompareTo(b.Id);
    }

    public static List<T> OrderCards<T>(
        IEnumerable<T> items,
        Func<T, CardSortKey> keySelector,
        string? sortField,
        string? sortDirection
    )
    {
        var normField = NormalizeField(sortField);
        var normDir = NormalizeDirection(normField, sortDirection);
        var list = items.ToList();
        list.Sort((x, y) => Compare(keySelector(x), keySelector(y), normField, normDir));
        return list;
    }

    private static int CompareNullable<TValue>(TValue? a, TValue? b, int dirSign)
        where TValue : struct, IComparable<TValue>
    {
        if (!a.HasValue && !b.HasValue)
        {
            return 0;
        }

        if (!a.HasValue)
        {
            return 1;
        }

        if (!b.HasValue)
        {
            return -1;
        }

        return dirSign * a.Value.CompareTo(b.Value);
    }

    private static int ComparePriority(CardPriority a, CardPriority b, int dirSign)
    {
        var aNone = a == CardPriority.None;
        var bNone = b == CardPriority.None;
        if (aNone && bNone)
        {
            return 0;
        }

        if (aNone)
        {
            return 1;
        }

        if (bNone)
        {
            return -1;
        }

        return dirSign * ((int)a).CompareTo((int)b);
    }

    private static int CompareInColumn(CardSortKey a, CardSortKey b, string normalizedDir)
    {
        var aEntered = a.ColumnEnteredAt != default ? a.ColumnEnteredAt : a.CreatedAt;
        var bEntered = b.ColumnEnteredAt != default ? b.ColumnEnteredAt : b.CreatedAt;
        return normalizedDir == Desc ? aEntered.CompareTo(bEntered) : bEntered.CompareTo(aEntered);
    }
}
