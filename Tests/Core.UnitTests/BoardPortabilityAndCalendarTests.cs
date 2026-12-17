using System.Text;
using App.Core.Boards;
using App.Core.Calendar;
using App.Core.Portability;

namespace App.Core.UnitTests;

[TestClass]
public sealed class BoardPortabilityAndCalendarTests
{
    [TestMethod]
    public void CsvCodec_RoundTripsCommasQuotesAndMultilineCells()
    {
        IReadOnlyList<string> headers = ["Title", "Description", "Labels"];
        IReadOnlyList<IReadOnlyList<string?>> rows =
        [
            ["Fix \"quoted\" item, urgent", "Line 1\nLine 2, details", "Bug,Backend"],
            ["Simple row", null, "Docs"],
        ];

        var csv = CsvCodec.WriteCsv(headers, rows);
        var (parsedHeaders, parsedRows) = CsvCodec.ParseCsv("\uFEFF" + csv);

        Assert.HasCount(3, parsedHeaders);
        Assert.AreEqual("Title", parsedHeaders[0]);
        Assert.HasCount(2, parsedRows);
        Assert.AreEqual("Fix \"quoted\" item, urgent", parsedRows[0][0]);
        Assert.AreEqual("Line 1\nLine 2, details", parsedRows[0][1]);
        Assert.AreEqual("Bug,Backend", parsedRows[0][2]);
        Assert.AreEqual("Simple row", parsedRows[1][0]);
        Assert.AreEqual(string.Empty, parsedRows[1][1]);
    }

    [TestMethod]
    public void BoardMarkdownExporter_RendersColumnsCardsAndChecklists()
    {
        var colId = Guid.NewGuid();
        var labelId = Guid.NewGuid();
        var backup = new SlideBoardBackupDto(
            "1.0",
            new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero),
            "Product Launch",
            "Q1 launch plan",
            "LNCH",
            2,
            "rocket",
            "#2563eb",
            BoardBackgroundType.Default,
            null,
            CardDensity.Comfortable,
            [
                new BackupColumnDto(
                    colId,
                    "To Do",
                    "V",
                    null,
                    null,
                    null,
                    false,
                    ColumnStage.Active,
                    false,
                    false
                ),
            ],
            [],
            [new BackupLabelDto(labelId, "Backend", "#2563eb")],
            [],
            [
                new BackupCardDto(
                    Guid.NewGuid(),
                    colId,
                    null,
                    1,
                    "LNCH-1",
                    "Deploy API",
                    "Check TLS certs",
                    "V",
                    CardPriority.High,
                    null,
                    new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero),
                    null,
                    5m,
                    null,
                    false,
                    null,
                    [labelId],
                    [
                        new BackupChecklistDto(
                            "Release",
                            "V",
                            [
                                new BackupChecklistItemDto("Run tests", true, "7", null),
                                new BackupChecklistItemDto("Tag release", false, "V", null),
                            ]
                        ),
                    ],
                    [],
                    [],
                    []
                ),
            ],
            [],
            [],
            [],
            []
        );

        var md = BoardMarkdownExporter.Render(backup);

        Assert.Contains("# Product Launch (`LNCH`)", md);
        Assert.Contains("## To Do (Active) — 1 card(s)", md);
        Assert.Contains("### `LNCH-1` Deploy API", md);
        Assert.Contains("Labels: Backend", md);
        Assert.Contains("- [x] Run tests", md);
        Assert.Contains("- [ ] Tag release", md);
    }

    [TestMethod]
    public void IcsCalendarFormatter_EmitsRfc5545EventsTodosEscapingAndLineFolding()
    {
        var longTitle =
            "Implement comprehensive; comma, and\\slash handling for very long event summary lines exceeding seventy-five UTF-8 octets easily";
        var now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
        var items = new List<CalendarFeedCardItem>
        {
            new(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "Roadmap, Core",
                "RDM-7",
                longTitle,
                "In Progress",
                ColumnStage.Active,
                CardPriority.Urgent,
                new DateTimeOffset(2026, 12, 18, 0, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero),
                null,
                now
            ),
        };

        var ics = IcsCalendarFormatter.Format(items, "Slide Feed", now);

        Assert.Contains("BEGIN:VCALENDAR\r\n", ics);
        Assert.Contains("BEGIN:VEVENT\r\n", ics);
        Assert.Contains("DTSTART;VALUE=DATE:20261218\r\n", ics);
        Assert.Contains("DTEND;VALUE=DATE:20261221\r\n", ics);
        Assert.Contains("BEGIN:VTODO\r\n", ics);
        Assert.Contains("DUE;VALUE=DATE:20261220\r\n", ics);
        Assert.Contains("PRIORITY:1\r\n", ics);
        Assert.Contains("END:VCALENDAR\r\n", ics);

        foreach (var rawLine in ics.Split("\r\n", StringSplitOptions.RemoveEmptyEntries))
        {
            Assert.IsLessThanOrEqualTo(
                75,
                Encoding.UTF8.GetByteCount(rawLine),
                $"Line exceeded 75 UTF-8 octets: {rawLine}"
            );
        }
    }
}
