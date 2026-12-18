using App.Core.Boards;

namespace App.Core.UnitTests;

[TestClass]
public sealed class BoardCardSortTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void NormalizeFieldAndDirection_HandleCaseAndDefaults()
    {
        Assert.AreEqual(BoardCardSort.Manual, BoardCardSort.NormalizeField(null));
        Assert.AreEqual(BoardCardSort.Manual, BoardCardSort.NormalizeField("  unknown "));
        Assert.AreEqual(BoardCardSort.CreatedAt, BoardCardSort.NormalizeField("CREATEDAT"));
        Assert.AreEqual(BoardCardSort.DueDate, BoardCardSort.NormalizeField(" dueDate "));
        Assert.AreEqual(BoardCardSort.InColumn, BoardCardSort.NormalizeField("InColumn"));

        Assert.AreEqual(
            BoardCardSort.Desc,
            BoardCardSort.DefaultDirectionFor(BoardCardSort.CreatedAt)
        );
        Assert.AreEqual(
            BoardCardSort.Desc,
            BoardCardSort.DefaultDirectionFor(BoardCardSort.ModifiedAt)
        );
        Assert.AreEqual(
            BoardCardSort.Desc,
            BoardCardSort.DefaultDirectionFor(BoardCardSort.Priority)
        );
        Assert.AreEqual(
            BoardCardSort.Desc,
            BoardCardSort.DefaultDirectionFor(BoardCardSort.InColumn)
        );
        Assert.AreEqual(
            BoardCardSort.Desc,
            BoardCardSort.DefaultDirectionFor(BoardCardSort.StoryPoints)
        );
        Assert.AreEqual(
            BoardCardSort.Asc,
            BoardCardSort.DefaultDirectionFor(BoardCardSort.DueDate)
        );
        Assert.AreEqual(BoardCardSort.Asc, BoardCardSort.DefaultDirectionFor(BoardCardSort.Title));
        Assert.AreEqual(
            BoardCardSort.Asc,
            BoardCardSort.DefaultDirectionFor(BoardCardSort.CardKey)
        );

        Assert.AreEqual(
            BoardCardSort.Asc,
            BoardCardSort.NormalizeDirection(BoardCardSort.Manual, "desc")
        );
        Assert.AreEqual(
            BoardCardSort.Desc,
            BoardCardSort.NormalizeDirection(BoardCardSort.CreatedAt, null)
        );
        Assert.AreEqual(
            BoardCardSort.Asc,
            BoardCardSort.NormalizeDirection(BoardCardSort.CreatedAt, "ASC")
        );
    }

    [TestMethod]
    public void BoardFeatureSettingsSerializer_NormalizesAndRoundTripsDefaultCardSort()
    {
        var manualSettings = BoardFeatureSettingsDto.FullDefault with
        {
            DefaultCardSortField = "manual",
            DefaultCardSortDirection = "desc",
        };
        var manualJson = BoardFeatureSettingsSerializer.Serialize(manualSettings);
        var manualParsed = BoardFeatureSettingsSerializer.Deserialize(manualJson);
        Assert.IsNull(manualParsed.DefaultCardSortField);
        Assert.IsNull(manualParsed.DefaultCardSortDirection);

        var dueSettings = BoardFeatureSettingsDto.FullDefault with
        {
            DefaultCardSortField = "DUEDATE",
            DefaultCardSortDirection = "unexpected",
        };
        var dueJson = BoardFeatureSettingsSerializer.Serialize(dueSettings);
        var dueParsed = BoardFeatureSettingsSerializer.Deserialize(dueJson);
        Assert.AreEqual(BoardCardSort.DueDate, dueParsed.DefaultCardSortField);
        Assert.AreEqual(BoardCardSort.Asc, dueParsed.DefaultCardSortDirection);
    }

    [TestMethod]
    public void OrderCards_SortsAcrossAllNineModesWithDeterministicTieBreaks()
    {
        var colId = Guid.NewGuid();
        var cards = new[]
        {
            MakeKey(
                colId,
                cardNumber: 3,
                position: "V",
                title: "zebra",
                priority: CardPriority.None,
                dueDate: null,
                storyPoints: null,
                createdAt: BaseTime.AddHours(1),
                modifiedAt: BaseTime.AddDays(3),
                columnEnteredAt: BaseTime.AddDays(1)
            ),
            MakeKey(
                colId,
                cardNumber: 1,
                position: "Z",
                title: "Alpha",
                priority: CardPriority.Urgent,
                dueDate: BaseTime.AddDays(2),
                storyPoints: 8m,
                createdAt: BaseTime.AddHours(3),
                modifiedAt: BaseTime.AddDays(1),
                columnEnteredAt: BaseTime.AddDays(4)
            ),
            MakeKey(
                colId,
                cardNumber: 2,
                position: "A",
                title: "beta",
                priority: CardPriority.Low,
                dueDate: BaseTime.AddDays(5),
                storyPoints: 2m,
                createdAt: BaseTime.AddHours(2),
                modifiedAt: BaseTime.AddDays(2),
                columnEnteredAt: BaseTime.AddDays(2)
            ),
        };

        // Manual preserves ordinal Position
        CollectionAssert.AreEqual(
            new[] { 2, 3, 1 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.Manual, BoardCardSort.Asc)
                .Select(c => c.CardNumber)
                .ToArray()
        );

        // CreatedAt desc (newest first) & asc (oldest first)
        CollectionAssert.AreEqual(
            new[] { 1, 2, 3 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.CreatedAt, BoardCardSort.Desc)
                .Select(c => c.CardNumber)
                .ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { 3, 2, 1 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.CreatedAt, BoardCardSort.Asc)
                .Select(c => c.CardNumber)
                .ToArray()
        );

        // DueDate keeps null last in both asc & desc
        CollectionAssert.AreEqual(
            new[] { 1, 2, 3 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.DueDate, BoardCardSort.Asc)
                .Select(c => c.CardNumber)
                .ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { 2, 1, 3 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.DueDate, BoardCardSort.Desc)
                .Select(c => c.CardNumber)
                .ToArray()
        );

        // ModifiedAt desc
        CollectionAssert.AreEqual(
            new[] { 3, 2, 1 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.ModifiedAt, BoardCardSort.Desc)
                .Select(c => c.CardNumber)
                .ToArray()
        );

        // Priority keeps None last in both desc & asc
        CollectionAssert.AreEqual(
            new[] { 1, 2, 3 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.Priority, BoardCardSort.Desc)
                .Select(c => c.CardNumber)
                .ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { 2, 1, 3 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.Priority, BoardCardSort.Asc)
                .Select(c => c.CardNumber)
                .ToArray()
        );

        // Title case-insensitive asc & desc
        CollectionAssert.AreEqual(
            new[] { 1, 2, 3 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.Title, BoardCardSort.Asc)
                .Select(c => c.CardNumber)
                .ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { 3, 2, 1 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.Title, BoardCardSort.Desc)
                .Select(c => c.CardNumber)
                .ToArray()
        );

        // CardKey numeric asc & desc
        CollectionAssert.AreEqual(
            new[] { 1, 2, 3 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.CardKey, BoardCardSort.Asc)
                .Select(c => c.CardNumber)
                .ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { 3, 2, 1 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.CardKey, BoardCardSort.Desc)
                .Select(c => c.CardNumber)
                .ToArray()
        );

        // InColumn: desc = longest time in column (earliest ColumnEnteredAt) first
        CollectionAssert.AreEqual(
            new[] { 3, 2, 1 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.InColumn, BoardCardSort.Desc)
                .Select(c => c.CardNumber)
                .ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { 1, 2, 3 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.InColumn, BoardCardSort.Asc)
                .Select(c => c.CardNumber)
                .ToArray()
        );

        // StoryPoints keeps null last in both desc & asc
        CollectionAssert.AreEqual(
            new[] { 1, 2, 3 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.StoryPoints, BoardCardSort.Desc)
                .Select(c => c.CardNumber)
                .ToArray()
        );
        CollectionAssert.AreEqual(
            new[] { 2, 1, 3 },
            BoardCardSort
                .OrderCards(cards, c => c, BoardCardSort.StoryPoints, BoardCardSort.Asc)
                .Select(c => c.CardNumber)
                .ToArray()
        );

        // Equal primary values fall back to Position ordinal
        var ties = new[]
        {
            MakeKey(
                colId,
                cardNumber: 10,
                position: "Z",
                title: "Same",
                priority: CardPriority.High
            ),
            MakeKey(
                colId,
                cardNumber: 11,
                position: "A",
                title: "Same",
                priority: CardPriority.High
            ),
        };
        CollectionAssert.AreEqual(
            new[] { 11, 10 },
            BoardCardSort
                .OrderCards(ties, c => c, BoardCardSort.Title, BoardCardSort.Asc)
                .Select(c => c.CardNumber)
                .ToArray()
        );
    }

    private static CardSortKey MakeKey(
        Guid columnId,
        int cardNumber,
        string position,
        string title,
        CardPriority priority = CardPriority.None,
        DateTimeOffset? dueDate = null,
        decimal? storyPoints = null,
        DateTimeOffset? createdAt = null,
        DateTimeOffset? modifiedAt = null,
        DateTimeOffset? columnEnteredAt = null
    ) =>
        new(
            Guid.NewGuid(),
            columnId,
            null,
            position,
            cardNumber,
            title,
            priority,
            dueDate,
            storyPoints,
            createdAt ?? BaseTime,
            modifiedAt ?? BaseTime,
            columnEnteredAt ?? (createdAt ?? BaseTime),
            false
        );
}
