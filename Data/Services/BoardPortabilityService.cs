using System.Globalization;
using System.Text;
using System.Text.Json;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Ordering;
using App.Core.Portability;
using App.Core.Realtime;
using App.Core.Templates;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class BoardPortabilityService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier
) : IBoardPortabilityService
{
    private static readonly JsonSerializerOptions BackupJsonOptions = new(
        JsonSerializerDefaults.Web
    )
    {
        WriteIndented = true,
    };

    private static readonly string[] LabelPalette =
    [
        "#2563eb",
        "#16a34a",
        "#d97706",
        "#dc2626",
        "#7c3aed",
        "#0891b2",
    ];

    public async Task<BoardExportFileDto> ExportJsonAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var backup = await BuildBackupSnapshotAsync(boardId, cancellationToken);
        var json = JsonSerializer.Serialize(backup, BackupJsonOptions);
        var fileName =
            $"{SanitizeFileName(backup.KeyPrefix)}-{SanitizeFileName(backup.Title)}.slide.json";
        return new BoardExportFileDto(fileName, "application/json", json);
    }

    public async Task<BoardExportFileDto> ExportCsvAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var board =
            await dbContext
                .Boards.AsNoTracking()
                .AsSplitQuery()
                .Include(b => b.Columns)
                .Include(b => b.Swimlanes)
                .Include(b => b.Labels)
                .FirstOrDefaultAsync(b => b.Id == boardId, cancellationToken)
            ?? throw new NotFoundException($"Board '{boardId}' was not found.");

        var cards = await dbContext
            .Cards.AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Labels)
            .Include(c => c.Assignees)
                .ThenInclude(a => a.User)
            .Where(c => c.BoardId == boardId && !c.IsArchived)
            .ToListAsync(cancellationToken);

        var columnMap = board.Columns.ToDictionary(c => c.Id);
        var swimlaneMap = board.Swimlanes.ToDictionary(s => s.Id);
        var labelMap = board.Labels.ToDictionary(l => l.Id, l => l.Name);

        IReadOnlyList<string> headers =
        [
            "CardKey",
            "Title",
            "Column",
            "Stage",
            "Swimlane",
            "Priority",
            "Labels",
            "Assignees",
            "StoryPoints",
            "StartDate",
            "DueDate",
            "CompletedAt",
            "Description",
        ];

        var rows = cards
            .Where(c => columnMap.TryGetValue(c.ColumnId, out var col) && !col.IsArchived)
            .OrderBy(c => columnMap[c.ColumnId].Position, StringComparer.Ordinal)
            .ThenBy(c => c.Position, StringComparer.Ordinal)
            .Select(card =>
            {
                var col = columnMap[card.ColumnId];
                var laneTitle =
                    card.SwimlaneId.HasValue
                    && swimlaneMap.TryGetValue(card.SwimlaneId.Value, out var lane)
                        ? lane.Title
                        : string.Empty;
                var labels = string.Join(
                    "; ",
                    card.Labels.Select(cl => labelMap.GetValueOrDefault(cl.LabelId))
                        .Where(n => !string.IsNullOrWhiteSpace(n))
                );
                var assignees = string.Join(
                    "; ",
                    card.Assignees.Select(a => a.User?.Username)
                        .Where(n => !string.IsNullOrWhiteSpace(n))
                );

                return (IReadOnlyList<string?>)
                    [
                        card.CardKey,
                        card.Title,
                        col.Title,
                        col.Stage.ToString(),
                        laneTitle,
                        card.Priority.ToString(),
                        labels,
                        assignees,
                        card.StoryPoints?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                        card.StartDate?.UtcDateTime.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture
                        ) ?? string.Empty,
                        card.DueDate?.UtcDateTime.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture
                        ) ?? string.Empty,
                        card.CompletedAt?.UtcDateTime.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture
                        ) ?? string.Empty,
                        card.DescriptionMarkdown ?? string.Empty,
                    ];
            })
            .ToList();

        var csv = CsvCodec.WriteCsv(headers, rows);
        var fileName = $"{SanitizeFileName(board.KeyPrefix)}-{SanitizeFileName(board.Title)}.csv";
        return new BoardExportFileDto(fileName, "text/csv; charset=utf-8", csv);
    }

    public async Task<BoardExportFileDto> ExportMarkdownAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var backup = await BuildBackupSnapshotAsync(boardId, cancellationToken);
        var md = BoardMarkdownExporter.Render(backup);
        var fileName = $"{SanitizeFileName(backup.KeyPrefix)}-{SanitizeFileName(backup.Title)}.md";
        return new BoardExportFileDto(fileName, "text/markdown; charset=utf-8", md);
    }

    public async Task<BoardDetailDto> ImportJsonAsync(
        Guid userId,
        ImportBoardJsonRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var backup =
            request.Backup
            ?? throw new DomainValidationException(
                "Backup payload is required.",
                "Invalid JSON backup"
            );

        if (backup.Columns is null || backup.Columns.Count == 0)
        {
            throw new DomainValidationException(
                "Board backup must contain at least one column.",
                "Invalid JSON backup"
            );
        }

        if (backup.Cards.Count > 2000)
        {
            throw new DomainValidationException(
                "JSON board import supports at most 2,000 cards per board.",
                "Backup too large"
            );
        }

        if (request.FolderId.HasValue)
        {
            var folderOwned = await dbContext
                .BoardFolders.AsNoTracking()
                .AnyAsync(
                    f => f.Id == request.FolderId.Value && f.OwnerId == userId,
                    cancellationToken
                );
            if (!folderOwned)
            {
                throw new NotFoundException($"Folder '{request.FolderId.Value}' was not found.");
            }
        }

        var title = string.IsNullOrWhiteSpace(request.TitleOverride)
            ? backup.Title.Trim()
            : request.TitleOverride.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            title = "Imported Board";
        }
        if (title.Length > 160)
        {
            title = title[..160];
        }

        var keyPrefix = KanbanAccessHelper.NormalizeOrDeriveKeyPrefix(
            string.IsNullOrWhiteSpace(request.KeyPrefixOverride)
                ? backup.KeyPrefix
                : request.KeyPrefixOverride,
            title
        );

        var board = new Board
        {
            Id = Guid.NewGuid(),
            Title = title,
            Description = backup.Description,
            KeyPrefix = keyPrefix,
            NextCardNumber = Math.Max(1, backup.NextCardNumber),
            Icon = string.IsNullOrWhiteSpace(backup.Icon) ? "view_kanban" : backup.Icon.Trim(),
            AccentColor = string.IsNullOrWhiteSpace(backup.AccentColor)
                ? "#2563eb"
                : backup.AccentColor.Trim(),
            BackgroundType = backup.BackgroundType,
            BackgroundValue = backup.BackgroundValue,
            DefaultCardDensity = backup.DefaultCardDensity,
            OwnerId = userId,
        };

        dbContext.Boards.Add(board);
        dbContext.BoardMembers.Add(
            new BoardMember
            {
                Id = Guid.NewGuid(),
                BoardId = board.Id,
                UserId = userId,
                Role = BoardRole.Owner,
                FolderId = request.FolderId,
            }
        );

        var columnMap = new Dictionary<Guid, Guid>();
        foreach (var col in backup.Columns)
        {
            var newId = Guid.NewGuid();
            columnMap[col.Id] = newId;
            dbContext.BoardColumns.Add(
                new BoardColumn
                {
                    Id = newId,
                    BoardId = board.Id,
                    Title = col.Title.Trim(),
                    Position = string.IsNullOrWhiteSpace(col.Position) ? "V" : col.Position,
                    Color = col.Color,
                    Icon = col.Icon,
                    WipLimit = col.WipLimit,
                    EnforceWipLimit = col.EnforceWipLimit,
                    Stage = col.Stage,
                    IsCollapsed = col.IsCollapsed,
                    IsArchived = col.IsArchived,
                }
            );
        }

        var fallbackColumnId = columnMap.Values.First();

        var swimlaneMap = new Dictionary<Guid, Guid>();
        foreach (var lane in backup.Swimlanes)
        {
            var newId = Guid.NewGuid();
            swimlaneMap[lane.Id] = newId;
            dbContext.BoardSwimlanes.Add(
                new BoardSwimlane
                {
                    Id = newId,
                    BoardId = board.Id,
                    Title = lane.Title.Trim(),
                    Position = string.IsNullOrWhiteSpace(lane.Position) ? "V" : lane.Position,
                    Color = lane.Color,
                    IsCollapsed = lane.IsCollapsed,
                    IsArchived = lane.IsArchived,
                }
            );
        }

        var labelMap = new Dictionary<Guid, Guid>();
        foreach (var label in backup.Labels)
        {
            var newId = Guid.NewGuid();
            labelMap[label.Id] = newId;
            dbContext.BoardLabels.Add(
                new BoardLabel
                {
                    Id = newId,
                    BoardId = board.Id,
                    Name = label.Name.Trim(),
                    Color = label.Color,
                    Position = labelMap.Count - 1,
                }
            );
        }

        var fieldMap = new Dictionary<Guid, Guid>();
        foreach (var field in backup.CustomFields)
        {
            var newId = Guid.NewGuid();
            fieldMap[field.Id] = newId;
            dbContext.BoardCustomFields.Add(
                new BoardCustomField
                {
                    Id = newId,
                    BoardId = board.Id,
                    Name = field.Name.Trim(),
                    FieldType = field.FieldType,
                    OptionsJson = JsonSerializer.Serialize(field.Options ?? []),
                    ShowOnCardFace = field.ShowOnCardFace,
                    Position = string.IsNullOrWhiteSpace(field.Position) ? "V" : field.Position,
                }
            );
        }

        var cardByOldKey = new Dictionary<string, Card>(StringComparer.OrdinalIgnoreCase);
        var cardByOldId = new Dictionary<Guid, Card>();
        var usedNumbers = new HashSet<int>();
        var nextSequential = 1;

        foreach (var src in backup.Cards)
        {
            var number = src.CardNumber > 0 && usedNumbers.Add(src.CardNumber) ? src.CardNumber : 0;
            if (number == 0)
            {
                while (!usedNumbers.Add(nextSequential))
                {
                    nextSequential++;
                }
                number = nextSequential;
            }

            if (number >= board.NextCardNumber)
            {
                board.NextCardNumber = number + 1;
            }

            var targetColId = columnMap.GetValueOrDefault(src.ColumnId, fallbackColumnId);
            Guid? targetLaneId =
                src.SwimlaneId.HasValue
                && swimlaneMap.TryGetValue(src.SwimlaneId.Value, out var mappedLane)
                    ? mappedLane
                    : null;

            var card = new Card
            {
                Id = Guid.NewGuid(),
                BoardId = board.Id,
                ColumnId = targetColId,
                SwimlaneId = targetLaneId,
                CardNumber = number,
                CardKey = $"{keyPrefix}-{number}",
                Title = src.Title.Trim(),
                DescriptionMarkdown = src.DescriptionMarkdown,
                Position = string.IsNullOrWhiteSpace(src.Position) ? "V" : src.Position,
                Priority = src.Priority,
                StartDate = src.StartDate,
                DueDate = src.DueDate,
                CompletedAt = src.CompletedAt,
                ColumnEnteredAt = DateTimeOffset.UtcNow,
                StoryPoints = src.StoryPoints,
                CoverColor = src.CoverColor,
                IsArchived = src.IsArchived,
                ArchivedAt = src.ArchivedAt,
            };

            dbContext.Cards.Add(card);
            cardByOldId[src.Id] = card;
            if (!string.IsNullOrWhiteSpace(src.CardKey))
            {
                cardByOldKey[src.CardKey] = card;
            }

            foreach (var oldLabelId in src.LabelIds.Distinct())
            {
                if (labelMap.TryGetValue(oldLabelId, out var mappedLabelId))
                {
                    dbContext.CardLabels.Add(
                        new CardLabel { CardId = card.Id, LabelId = mappedLabelId }
                    );
                }
            }

            foreach (var checklistDef in src.Checklists)
            {
                var checklist = new CardChecklist
                {
                    Id = Guid.NewGuid(),
                    CardId = card.Id,
                    Title = checklistDef.Title,
                    Position = string.IsNullOrWhiteSpace(checklistDef.Position)
                        ? "V"
                        : checklistDef.Position,
                };
                dbContext.CardChecklists.Add(checklist);

                foreach (var itemDef in checklistDef.Items)
                {
                    dbContext.CardChecklistItems.Add(
                        new CardChecklistItem
                        {
                            Id = Guid.NewGuid(),
                            ChecklistId = checklist.Id,
                            Title = itemDef.Title,
                            IsCompleted = itemDef.IsCompleted,
                            Position = string.IsNullOrWhiteSpace(itemDef.Position)
                                ? "V"
                                : itemDef.Position,
                            DueDate = itemDef.DueDate,
                        }
                    );
                }
            }

            foreach (var commentDef in src.Comments)
            {
                dbContext.CardComments.Add(
                    new CardComment
                    {
                        Id = Guid.NewGuid(),
                        CardId = card.Id,
                        AuthorId = userId,
                        BodyMarkdown = commentDef.BodyMarkdown,
                        IsEdited = commentDef.IsEdited,
                    }
                );
            }

            foreach (var cfVal in src.CustomFieldValues)
            {
                if (fieldMap.TryGetValue(cfVal.CustomFieldId, out var mappedFieldId))
                {
                    dbContext.CardCustomFieldValues.Add(
                        new CardCustomFieldValue
                        {
                            Id = Guid.NewGuid(),
                            BoardId = board.Id,
                            CardId = card.Id,
                            CustomFieldId = mappedFieldId,
                            TextValue = cfVal.TextValue,
                            NumberValue = cfVal.NumberValue,
                            DateValue = cfVal.DateValue,
                            BoolValue = cfVal.BoolValue,
                        }
                    );
                }
            }

            foreach (var timeEntry in src.TimeEntries)
            {
                dbContext.CardTimeEntries.Add(
                    new CardTimeEntry
                    {
                        Id = Guid.NewGuid(),
                        BoardId = board.Id,
                        CardId = card.Id,
                        UserId = userId,
                        StartedAt = timeEntry.StartedAt,
                        EndedAt = timeEntry.EndedAt ?? timeEntry.StartedAt,
                        DurationSeconds = Math.Max(0, timeEntry.DurationSeconds),
                        Note = timeEntry.Note,
                        IsManual = timeEntry.IsManual,
                    }
                );
            }
        }

        foreach (var linkDef in backup.Links)
        {
            if (
                cardByOldKey.TryGetValue(linkDef.SourceCardKey, out var srcCard)
                && cardByOldKey.TryGetValue(linkDef.TargetCardKey, out var tgtCard)
                && srcCard.Id != tgtCard.Id
            )
            {
                dbContext.CardLinks.Add(
                    new CardLink
                    {
                        Id = Guid.NewGuid(),
                        BoardId = board.Id,
                        SourceCardId = srcCard.Id,
                        TargetCardId = tgtCard.Id,
                        LinkType = linkDef.LinkType,
                        CreatedByUserId = userId,
                    }
                );
            }
        }

        var cardTemplateMap = new Dictionary<Guid, Guid>();
        foreach (var ct in backup.CardTemplates)
        {
            var newCtId = Guid.NewGuid();
            cardTemplateMap[ct.Id] = newCtId;
            var mappedLabels = ct
                .LabelIds.Where(labelMap.ContainsKey)
                .Select(id => labelMap[id])
                .ToList();

            dbContext.CardTemplates.Add(
                new CardTemplate
                {
                    Id = newCtId,
                    BoardId = board.Id,
                    Name = ct.Name,
                    TitlePattern = ct.TitlePattern,
                    DescriptionMarkdown = ct.DescriptionMarkdown,
                    Priority = ct.Priority,
                    StoryPoints = ct.StoryPoints,
                    CoverColor = ct.CoverColor,
                    LabelIdsJson = JsonSerializer.Serialize(mappedLabels),
                    ChecklistsJson = JsonSerializer.Serialize(ct.Checklists ?? []),
                }
            );
        }

        foreach (var rec in backup.RecurringRules)
        {
            var targetColId = columnMap.GetValueOrDefault(rec.TargetColumnId, fallbackColumnId);
            Guid? targetLaneId =
                rec.TargetSwimlaneId.HasValue
                && swimlaneMap.TryGetValue(rec.TargetSwimlaneId.Value, out var mappedLane)
                    ? mappedLane
                    : null;
            Guid? mappedCt =
                rec.CardTemplateId.HasValue
                && cardTemplateMap.TryGetValue(rec.CardTemplateId.Value, out var ctId)
                    ? ctId
                    : null;
            Guid? mappedSourceCard =
                rec.SourceCardId.HasValue
                && cardByOldId.TryGetValue(rec.SourceCardId.Value, out var srcCard)
                    ? srcCard.Id
                    : null;

            var normalizedSchedule = RecurringCardService.NormalizeRuleSchedule(
                rec.Frequency,
                rec.IntervalDays,
                rec.IntervalUnit,
                rec.IntervalValue,
                rec.DaysOfWeek,
                rec.DayOfMonth,
                rec.MonthlyPattern,
                rec.MonthlyOrdinal,
                rec.MonthlyDayType
            );

            dbContext.RecurringCardRules.Add(
                new RecurringCardRule
                {
                    Id = Guid.NewGuid(),
                    BoardId = board.Id,
                    Name = rec.Name,
                    TitlePattern = rec.TitlePattern,
                    DescriptionMarkdown = rec.DescriptionMarkdown,
                    Priority = rec.Priority,
                    TargetColumnId = targetColId,
                    TargetSwimlaneId = targetLaneId,
                    CardTemplateId = mappedCt,
                    SourceCardId = mappedSourceCard,
                    CreatedByUserId = userId,
                    Frequency = rec.Frequency,
                    IntervalDays = Math.Clamp(rec.IntervalDays, 1, 3650),
                    IntervalUnit = normalizedSchedule.Unit,
                    IntervalValue = normalizedSchedule.Interval,
                    DaysOfWeek = normalizedSchedule.DaysOfWeekMask,
                    DayOfMonth = normalizedSchedule.DayOfMonth,
                    MonthlyPattern = normalizedSchedule.MonthlyPattern,
                    MonthlyOrdinal = normalizedSchedule.MonthlyOrdinal,
                    MonthlyDayType = normalizedSchedule.MonthlyDayType,
                    NextRunAt = rec.NextRunAt,
                    IsEnabled = rec.IsEnabled,
                }
            );
        }

        foreach (var rule in backup.AutomationRules)
        {
            Guid? trigCol =
                rule.TriggerColumnId.HasValue
                && columnMap.TryGetValue(rule.TriggerColumnId.Value, out var tCol)
                    ? tCol
                    : null;
            Guid? actCol =
                rule.ActionColumnId.HasValue
                && columnMap.TryGetValue(rule.ActionColumnId.Value, out var aCol)
                    ? aCol
                    : null;
            Guid? actLabel =
                rule.ActionLabelId.HasValue
                && labelMap.TryGetValue(rule.ActionLabelId.Value, out var aLbl)
                    ? aLbl
                    : null;

            dbContext.BoardAutomationRules.Add(
                new BoardAutomationRule
                {
                    Id = Guid.NewGuid(),
                    BoardId = board.Id,
                    Name = rule.Name,
                    IsEnabled = rule.IsEnabled,
                    TriggerType = rule.TriggerType,
                    TriggerColumnId = trigCol,
                    TriggerStage = rule.TriggerStage,
                    ActionType = rule.ActionType,
                    ActionColumnId = actCol,
                    ActionLabelId = actLabel,
                    ActionPriority = rule.ActionPriority,
                    ActionMessage = rule.ActionMessage,
                }
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return await KanbanAccessHelper.LoadBoardDetailAsync(
            dbContext,
            userId,
            board.Id,
            includeArchivedCards: false,
            cancellationToken
        );
    }

    public async Task<CsvImportResultDto> ImportCsvAsync(
        Guid userId,
        Guid boardId,
        ImportBoardCsvRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.CsvContent))
        {
            throw new DomainValidationException(
                "CSV content cannot be empty.",
                "Invalid CSV import"
            );
        }

        if (request.CsvContent.Length > 2_000_000)
        {
            throw new DomainValidationException(
                "CSV payload exceeds the 2 MB limit.",
                "CSV too large"
            );
        }

        var (board, _) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: false,
            cancellationToken
        );

        var (headers, rows) = CsvCodec.ParseCsv(request.CsvContent);
        if (headers.Count == 0 || rows.Count == 0)
        {
            throw new DomainValidationException(
                "CSV must contain a header row and at least one data row.",
                "Invalid CSV import"
            );
        }

        if (rows.Count > 1000)
        {
            throw new DomainValidationException(
                "CSV bulk import supports at most 1,000 rows per batch.",
                "Too many rows"
            );
        }

        var titleIndex = FindHeaderIndex(headers, request.Mapping.TitleColumn);
        if (titleIndex < 0)
        {
            throw new DomainValidationException(
                $"Mapped title column '{request.Mapping.TitleColumn}' was not found in CSV headers.",
                "Invalid column mapping"
            );
        }

        var descIndex = FindHeaderIndex(headers, request.Mapping.DescriptionColumn);
        var colIndex = FindHeaderIndex(headers, request.Mapping.ColumnNameColumn);
        var priorityIndex = FindHeaderIndex(headers, request.Mapping.PriorityColumn);
        var dueIndex = FindHeaderIndex(headers, request.Mapping.DueDateColumn);
        var startIndex = FindHeaderIndex(headers, request.Mapping.StartDateColumn);
        var pointsIndex = FindHeaderIndex(headers, request.Mapping.StoryPointsColumn);
        var labelsIndex = FindHeaderIndex(headers, request.Mapping.LabelsColumn);

        var existingColumns = await dbContext
            .BoardColumns.Where(c => c.BoardId == boardId && !c.IsArchived)
            .ToListAsync(cancellationToken);
        var orderedCols = existingColumns.OrderBy(c => c.Position, StringComparer.Ordinal).ToList();
        if (orderedCols.Count == 0)
        {
            throw new DomainValidationException(
                "Board must have at least one active column before importing cards.",
                "No columns available"
            );
        }

        var defaultColumn = request.DefaultColumnId.HasValue
            ? orderedCols.FirstOrDefault(c => c.Id == request.DefaultColumnId.Value)
                ?? throw new DomainValidationException(
                    "Default target column was not found on this board.",
                    "Invalid column"
                )
            : orderedCols[0];

        var colByName = new Dictionary<string, BoardColumn>(StringComparer.OrdinalIgnoreCase);
        foreach (var col in orderedCols)
        {
            colByName.TryAdd(col.Title, col);
        }

        var existingLabels = await dbContext
            .BoardLabels.Where(l => l.BoardId == boardId)
            .ToListAsync(cancellationToken);
        var labelByName = new Dictionary<string, BoardLabel>(StringComparer.OrdinalIgnoreCase);
        foreach (var lbl in existingLabels)
        {
            labelByName.TryAdd(lbl.Name, lbl);
        }

        var existingCardPositionsByCol = new Dictionary<Guid, string?>();
        var rawCardPositions = await dbContext
            .Cards.AsNoTracking()
            .Where(c => c.BoardId == boardId && !c.IsArchived)
            .Select(c => new { c.ColumnId, c.Position })
            .ToListAsync(cancellationToken);
        foreach (var grp in rawCardPositions.GroupBy(x => x.ColumnId))
        {
            existingCardPositionsByCol[grp.Key] = grp.Select(x => x.Position)
                .OrderBy(p => p, StringComparer.Ordinal)
                .LastOrDefault();
        }

        var warnings = new List<string>();
        var importedCount = 0;
        var createdColsCount = 0;
        var createdLabelsCount = 0;
        var skippedCount = 0;
        var now = DateTimeOffset.UtcNow;

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var rowNum = i + 2;
            var rawTitle = GetCell(row, titleIndex).Trim();
            if (string.IsNullOrWhiteSpace(rawTitle))
            {
                skippedCount++;
                warnings.Add($"Row {rowNum} skipped: missing title.");
                continue;
            }

            if (rawTitle.Length > 300)
            {
                rawTitle = rawTitle[..300];
            }

            var targetCol = defaultColumn;
            if (colIndex >= 0)
            {
                var rawColName = GetCell(row, colIndex).Trim();
                if (!string.IsNullOrWhiteSpace(rawColName))
                {
                    if (colByName.TryGetValue(rawColName, out var foundCol))
                    {
                        targetCol = foundCol;
                    }
                    else if (request.CreateMissingColumns)
                    {
                        var lastColPos = orderedCols.LastOrDefault()?.Position;
                        var newCol = new BoardColumn
                        {
                            Id = Guid.NewGuid(),
                            BoardId = boardId,
                            Title = rawColName.Length > 120 ? rawColName[..120] : rawColName,
                            Position = FractionalIndex.GenerateKeyBetween(lastColPos, null),
                            Stage = rawColName.Equals("Done", StringComparison.OrdinalIgnoreCase)
                                ? ColumnStage.Done
                                : ColumnStage.Active,
                        };
                        dbContext.BoardColumns.Add(newCol);
                        orderedCols.Add(newCol);
                        colByName[newCol.Title] = newCol;
                        targetCol = newCol;
                        createdColsCount++;
                        await ProjectWorkflowDefaultsHelper.AppendStatusColumnToDefaultBoardAsync(
                            dbContext,
                            boardId,
                            newCol,
                            cancellationToken
                        );
                    }
                    else
                    {
                        warnings.Add(
                            $"Row {rowNum}: unknown column '{rawColName}', placed in '{defaultColumn.Title}'."
                        );
                    }
                }
            }

            var priority = CardPriority.None;
            if (priorityIndex >= 0)
            {
                var rawPrio = GetCell(row, priorityIndex).Trim();
                if (
                    !string.IsNullOrWhiteSpace(rawPrio)
                    && Enum.TryParse<CardPriority>(rawPrio, ignoreCase: true, out var parsedPrio)
                    && Enum.IsDefined(parsedPrio)
                )
                {
                    priority = parsedPrio;
                }
            }

            DateTimeOffset? startDate = null;
            if (
                startIndex >= 0
                && DateTimeOffset.TryParse(
                    GetCell(row, startIndex).Trim(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal,
                    out var parsedStart
                )
            )
            {
                startDate = parsedStart;
            }

            DateTimeOffset? dueDate = null;
            if (
                dueIndex >= 0
                && DateTimeOffset.TryParse(
                    GetCell(row, dueIndex).Trim(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal,
                    out var parsedDue
                )
            )
            {
                dueDate = parsedDue;
            }

            decimal? storyPoints = null;
            if (
                pointsIndex >= 0
                && decimal.TryParse(
                    GetCell(row, pointsIndex).Trim(),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out var parsedPts
                )
                && parsedPts >= 0m
                && parsedPts <= 9999m
            )
            {
                storyPoints = parsedPts;
            }

            var lastPos = existingCardPositionsByCol.GetValueOrDefault(targetCol.Id);
            var nextPos = FractionalIndex.GenerateKeyBetween(lastPos, null);
            existingCardPositionsByCol[targetCol.Id] = nextPos;

            var cardNumber = board.NextCardNumber;
            board.NextCardNumber = cardNumber + 1;
            var cardKey = $"{board.KeyPrefix}-{cardNumber}";

            var card = new Card
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                ColumnId = targetCol.Id,
                CardNumber = cardNumber,
                CardKey = cardKey,
                Title = rawTitle,
                DescriptionMarkdown =
                    descIndex >= 0 && !string.IsNullOrWhiteSpace(GetCell(row, descIndex))
                        ? GetCell(row, descIndex).Trim()
                        : null,
                Position = nextPos,
                Priority = priority,
                StartDate = startDate,
                DueDate = dueDate,
                CompletedAt = targetCol.Stage == ColumnStage.Done ? now : null,
                ColumnEnteredAt = now,
                StoryPoints = storyPoints,
            };

            dbContext.Cards.Add(card);

            if (labelsIndex >= 0)
            {
                var rawLabels = GetCell(row, labelsIndex);
                if (!string.IsNullOrWhiteSpace(rawLabels))
                {
                    var attachedIds = new HashSet<Guid>();
                    foreach (
                        var token in rawLabels.Split(
                            [',', ';'],
                            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                        )
                    )
                    {
                        var lblName = token.Length > 60 ? token[..60] : token;
                        if (!labelByName.TryGetValue(lblName, out var lbl))
                        {
                            if (!request.CreateMissingLabels)
                            {
                                continue;
                            }

                            var color = LabelPalette[
                                (existingLabels.Count + createdLabelsCount) % LabelPalette.Length
                            ];
                            lbl = new BoardLabel
                            {
                                Id = Guid.NewGuid(),
                                BoardId = boardId,
                                Name = lblName,
                                Color = color,
                                Position = existingLabels.Count + createdLabelsCount,
                            };
                            dbContext.BoardLabels.Add(lbl);
                            labelByName[lbl.Name] = lbl;
                            createdLabelsCount++;
                        }

                        if (attachedIds.Add(lbl.Id))
                        {
                            dbContext.CardLabels.Add(
                                new CardLabel { CardId = card.Id, LabelId = lbl.Id }
                            );
                        }
                    }
                }
            }

            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    CardId = card.Id,
                    ActorUserId = userId,
                    EventType = CardActivityType.Created,
                    ToColumnId = targetCol.Id,
                    ToStage = targetCol.Stage,
                    Summary = $"Imported {cardKey} via CSV into {targetCol.Title}",
                    OccurredAt = now,
                }
            );

            importedCount++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        if (importedCount > 0 || createdColsCount > 0 || createdLabelsCount > 0)
        {
            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.BoardUpdated,
                null,
                userId,
                includePublicShare: true,
                detail: $"Imported {importedCount} card(s) via CSV",
                cancellationToken
            );
        }

        return new CsvImportResultDto(
            importedCount,
            createdColsCount,
            createdLabelsCount,
            skippedCount,
            warnings
        );
    }

    private async Task<SlideBoardBackupDto> BuildBackupSnapshotAsync(
        Guid boardId,
        CancellationToken cancellationToken
    )
    {
        var board =
            await dbContext
                .Boards.AsNoTracking()
                .AsSplitQuery()
                .Include(b => b.Columns)
                .Include(b => b.Swimlanes)
                .Include(b => b.Labels)
                .Include(b => b.CustomFields)
                .Include(b => b.CardTemplates)
                .Include(b => b.RecurringCardRules)
                .Include(b => b.AutomationRules)
                .FirstOrDefaultAsync(b => b.Id == boardId, cancellationToken)
            ?? throw new NotFoundException($"Board '{boardId}' was not found.");

        var cards = await dbContext
            .Cards.AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Labels)
            .Include(c => c.Checklists)
                .ThenInclude(cl => cl.Items)
            .Include(c => c.Comments)
                .ThenInclude(cm => cm.Author)
            .Include(c => c.CustomFieldValues)
            .Include(c => c.TimeEntries)
            .Where(c => c.BoardId == boardId)
            .ToListAsync(cancellationToken);

        var links = await dbContext
            .CardLinks.AsNoTracking()
            .Where(l => l.BoardId == boardId)
            .ToListAsync(cancellationToken);

        var cardKeyMap = cards.ToDictionary(c => c.Id, c => c.CardKey);

        var backupColumns = board
            .Columns.OrderBy(c => c.Position, StringComparer.Ordinal)
            .Select(c => new BackupColumnDto(
                c.Id,
                c.Title,
                c.Position,
                c.Color,
                c.Icon,
                c.WipLimit,
                c.EnforceWipLimit,
                c.Stage,
                c.IsCollapsed,
                c.IsArchived
            ))
            .ToList();

        var backupSwimlanes = board
            .Swimlanes.OrderBy(s => s.Position, StringComparer.Ordinal)
            .Select(s => new BackupSwimlaneDto(
                s.Id,
                s.Title,
                s.Position,
                s.Color,
                s.IsCollapsed,
                s.IsArchived
            ))
            .ToList();

        var backupLabels = board
            .Labels.OrderBy(l => l.Position)
            .ThenBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .Select(l => new BackupLabelDto(l.Id, l.Name, l.Color))
            .ToList();

        var backupFields = board
            .CustomFields.OrderBy(f => f.Position, StringComparer.Ordinal)
            .Select(f => new BackupCustomFieldDto(
                f.Id,
                f.Name,
                f.FieldType,
                KanbanAccessHelper.DeserializeFieldOptions(f.OptionsJson),
                f.ShowOnCardFace,
                f.Position
            ))
            .ToList();

        var backupCards = cards
            .OrderBy(c => c.CardNumber)
            .Select(c => new BackupCardDto(
                c.Id,
                c.ColumnId,
                c.SwimlaneId,
                c.CardNumber,
                c.CardKey,
                c.Title,
                c.DescriptionMarkdown,
                c.Position,
                c.Priority,
                c.StartDate,
                c.DueDate,
                c.CompletedAt,
                c.StoryPoints,
                c.CoverColor,
                c.IsArchived,
                c.ArchivedAt,
                c.Labels.Select(l => l.LabelId).ToList(),
                c.Checklists.OrderBy(cl => cl.Position, StringComparer.Ordinal)
                    .Select(cl => new BackupChecklistDto(
                        cl.Title,
                        cl.Position,
                        cl.Items.OrderBy(i => i.Position, StringComparer.Ordinal)
                            .Select(i => new BackupChecklistItemDto(
                                i.Title,
                                i.IsCompleted,
                                i.Position,
                                i.DueDate
                            ))
                            .ToList()
                    ))
                    .ToList(),
                c.Comments.OrderBy(cm => cm.CreatedAt)
                    .Select(cm => new BackupCommentDto(
                        cm.Author?.Username ?? "Unknown",
                        cm.BodyMarkdown,
                        cm.IsEdited,
                        cm.CreatedAt
                    ))
                    .ToList(),
                c.CustomFieldValues.Select(cf => new BackupCardCustomFieldValueDto(
                        cf.CustomFieldId,
                        cf.TextValue,
                        cf.NumberValue,
                        cf.DateValue,
                        cf.BoolValue
                    ))
                    .ToList(),
                c.TimeEntries.OrderBy(t => t.StartedAt)
                    .Select(t => new BackupTimeEntryDto(
                        t.StartedAt,
                        t.EndedAt,
                        t.DurationSeconds,
                        t.Note,
                        t.IsManual
                    ))
                    .ToList()
            ))
            .ToList();

        var backupLinks = links
            .Where(l =>
                cardKeyMap.ContainsKey(l.SourceCardId) && cardKeyMap.ContainsKey(l.TargetCardId)
            )
            .Select(l => new BackupCardLinkDto(
                cardKeyMap[l.SourceCardId],
                cardKeyMap[l.TargetCardId],
                l.LinkType
            ))
            .ToList();

        var backupTemplates = board
            .CardTemplates.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Select(t => new BackupCardTemplateDto(
                t.Id,
                t.Name,
                t.TitlePattern,
                t.DescriptionMarkdown,
                t.Priority,
                t.StoryPoints,
                t.CoverColor,
                DeserializeOrDefault<List<Guid>>(t.LabelIdsJson),
                DeserializeOrDefault<List<CardTemplateChecklistDef>>(t.ChecklistsJson)
            ))
            .ToList();

        var backupRecurring = board
            .RecurringCardRules.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Select(r => new BackupRecurringRuleDto(
                r.Name,
                r.TitlePattern,
                r.DescriptionMarkdown,
                r.Priority,
                r.TargetColumnId,
                r.TargetSwimlaneId,
                r.CardTemplateId,
                r.SourceCardId,
                r.Frequency,
                r.IntervalDays,
                r.NextRunAt,
                r.IsEnabled,
                r.DayOfMonth,
                r.MonthlyPattern,
                r.MonthlyOrdinal,
                r.MonthlyDayType,
                r.IntervalUnit,
                r.IntervalValue,
                r.DaysOfWeek
            ))
            .ToList();

        var backupAutomations = board
            .AutomationRules.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Select(r => new BackupAutomationRuleDto(
                r.Name,
                r.IsEnabled,
                r.TriggerType,
                r.TriggerColumnId,
                r.TriggerStage,
                r.ActionType,
                r.ActionColumnId,
                r.ActionLabelId,
                r.ActionPriority,
                r.ActionMessage
            ))
            .ToList();

        return new SlideBoardBackupDto(
            "1.0",
            DateTimeOffset.UtcNow,
            board.Title,
            board.Description,
            board.KeyPrefix,
            board.NextCardNumber,
            board.Icon,
            board.AccentColor,
            board.BackgroundType,
            board.BackgroundValue,
            board.DefaultCardDensity,
            backupColumns,
            backupSwimlanes,
            backupLabels,
            backupFields,
            backupCards,
            backupLinks,
            backupTemplates,
            backupRecurring,
            backupAutomations
        );
    }

    private static T DeserializeOrDefault<T>(string json)
        where T : new()
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json) ?? new T();
        }
        catch (JsonException)
        {
            return new T();
        }
    }

    private static int FindHeaderIndex(IReadOnlyList<string> headers, string? target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return -1;
        }

        var trimmed = target.Trim();
        for (var i = 0; i < headers.Count; i++)
        {
            if (string.Equals(headers[i], trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static string GetCell(IReadOnlyList<string> row, int index) =>
        index >= 0 && index < row.Count ? row[index] : string.Empty;

    private static string SanitizeFileName(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            if (char.IsLetterOrDigit(ch) || ch is '-' or '_')
            {
                sb.Append(ch);
            }
            else if (char.IsWhiteSpace(ch))
            {
                sb.Append('-');
            }
        }

        var cleaned = sb.ToString().Trim('-');
        return string.IsNullOrWhiteSpace(cleaned) ? "board" : cleaned.ToLowerInvariant();
    }
}
