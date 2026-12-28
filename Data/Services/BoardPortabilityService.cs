using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Ordering;
using App.Core.Portability;
using App.Core.Realtime;
using App.Core.Storage;
using App.Core.Templates;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class BoardPortabilityService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier,
    IFileStorageService fileStorageService
) : IBoardPortabilityService
{
    private const int ExportCardBatchSize = 500;
    private const int ImportCardBatchSize = 500;
    private const long MaxZipUncompressedBytes = 104_857_600;
    private const string CurrentSchemaVersion = "2.0";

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

        var backup = await BuildBackupSnapshotAsync(boardId, userId, cancellationToken);
        var json = JsonSerializer.Serialize(backup, BackupJsonOptions);
        var fileName =
            $"{SanitizeFileName(backup.KeyPrefix)}-{SanitizeFileName(backup.Title)}.slide.json";
        return new BoardExportFileDto(fileName, "application/json", json);
    }

    public async Task<BoardExportBinaryFileDto> ExportZipAsync(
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

        var (backup, attachmentStorageByEntryPath) = await BuildBackupSnapshotWithAttachmentsAsync(
            boardId,
            userId,
            cancellationToken
        );

        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var jsonEntry = archive.CreateEntry("board.json", CompressionLevel.Optimal);
            await using (var jsonStream = jsonEntry.Open())
            {
                await JsonSerializer.SerializeAsync(
                    jsonStream,
                    backup,
                    BackupJsonOptions,
                    cancellationToken
                );
            }

            foreach (var (entryPath, storageKey) in attachmentStorageByEntryPath)
            {
                await using var fileStream = await fileStorageService.OpenReadAsync(
                    storageKey,
                    cancellationToken
                );
                if (fileStream is null)
                {
                    continue;
                }

                var entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
                await using var entryStream = entry.Open();
                await fileStream.CopyToAsync(entryStream, cancellationToken);
            }
        }

        var fileName =
            $"{SanitizeFileName(backup.KeyPrefix)}-{SanitizeFileName(backup.Title)}.slide.zip";
        return new BoardExportBinaryFileDto(fileName, "application/zip", ms.ToArray());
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

        var backup = await BuildBackupSnapshotAsync(boardId, userId, cancellationToken);
        var md = BoardMarkdownExporter.Render(backup);
        var fileName = $"{SanitizeFileName(backup.KeyPrefix)}-{SanitizeFileName(backup.Title)}.md";
        return new BoardExportFileDto(fileName, "text/markdown; charset=utf-8", md);
    }

    public Task<BoardDetailDto> ImportJsonAsync(
        Guid userId,
        ImportBoardJsonRequest request,
        CancellationToken cancellationToken = default
    ) => ImportBackupInternalAsync(userId, request, archive: null, cancellationToken);

    public async Task<BoardDetailDto> ImportZipAsync(
        Guid userId,
        Stream zipStream,
        string? titleOverride = null,
        string? keyPrefixOverride = null,
        Guid? folderId = null,
        CancellationToken cancellationToken = default
    )
    {
        if (zipStream is null)
        {
            throw new DomainValidationException(
                "A .slide.zip archive file is required.",
                "Invalid archive"
            );
        }

        using var archive = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: true);

        // Enforce uncompressed size guard against zip bombs before reading entries.
        long totalUncompressed = 0;
        foreach (var entry in archive.Entries)
        {
            if (entry.Length > 0)
            {
                totalUncompressed += entry.Length;
                if (totalUncompressed > MaxZipUncompressedBytes)
                {
                    throw new DomainValidationException(
                        "Slide archive exceeds the 100 MB uncompressed size limit.",
                        "Archive too large"
                    );
                }
            }
        }

        var jsonEntry =
            archive.GetEntry("board.json")
            ?? archive.Entries.FirstOrDefault(e =>
                string.Equals(e.Name, "board.json", StringComparison.OrdinalIgnoreCase)
                || e.Name.EndsWith(".slide.json", StringComparison.OrdinalIgnoreCase)
            )
            ?? throw new DomainValidationException(
                "The archive does not contain a board.json manifest.",
                "Invalid archive"
            );

        SlideBoardBackupDto? backup;
        await using (var entryStream = jsonEntry.Open())
        {
            try
            {
                backup = await JsonSerializer.DeserializeAsync<SlideBoardBackupDto>(
                    entryStream,
                    BackupJsonOptions,
                    cancellationToken
                );
            }
            catch (JsonException)
            {
                throw new DomainValidationException(
                    "The archive board.json manifest is not valid JSON.",
                    "Invalid archive"
                );
            }
        }

        if (backup is null)
        {
            throw new DomainValidationException(
                "The archive board.json manifest is empty.",
                "Invalid archive"
            );
        }

        return await ImportBackupInternalAsync(
            userId,
            new ImportBoardJsonRequest(backup, titleOverride, keyPrefixOverride, folderId),
            archive,
            cancellationToken
        );
    }

    private async Task<BoardDetailDto> ImportBackupInternalAsync(
        Guid userId,
        ImportBoardJsonRequest request,
        ZipArchive? archive,
        CancellationToken cancellationToken
    )
    {
        var backup =
            request.Backup
            ?? throw new DomainValidationException(
                "Backup payload is required.",
                "Invalid JSON backup"
            );

        var schema = string.IsNullOrWhiteSpace(backup.SchemaVersion)
            ? "1.0"
            : backup.SchemaVersion.Trim();
        if (schema != "1.0" && schema != "2.0")
        {
            throw new DomainValidationException(
                $"Unsupported backup schema version '{schema}'. Supported versions: 1.0, 2.0.",
                "Unsupported schema"
            );
        }

        if (backup.Columns is null || backup.Columns.Count == 0)
        {
            throw new DomainValidationException(
                "Board backup must contain at least one column.",
                "Invalid JSON backup"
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
            TimeZoneId = KanbanAccessHelper.ValidateOptionalTimeZoneId(backup.TimeZoneId),
            FeatureSettingsJson = BoardFeatureSettingsSerializer.Serialize(backup.FeatureSettings),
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
        var columnIdByTitle = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var col in backup.Columns)
        {
            var newId = Guid.NewGuid();
            var colTitle = col.Title.Trim();
            columnMap[col.Id] = newId;
            columnIdByTitle.TryAdd(colTitle, newId);
            dbContext.BoardColumns.Add(
                new BoardColumn
                {
                    Id = newId,
                    BoardId = board.Id,
                    Title = colTitle,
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

        // Restore WorkItemTypes (or defer to default seeder for v1 backups)
        var workItemTypeIdByName = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        Guid? defaultWorkItemTypeId = null;
        if (backup.WorkItemTypes is { Count: > 0 })
        {
            foreach (var witDef in backup.WorkItemTypes)
            {
                if (string.IsNullOrWhiteSpace(witDef.Name))
                {
                    continue;
                }

                var witId = Guid.NewGuid();
                var witName = witDef.Name.Trim();
                dbContext.WorkItemTypes.Add(
                    new WorkItemType
                    {
                        Id = witId,
                        BoardId = board.Id,
                        Name = witName,
                        Description = witDef.Description,
                        Color = string.IsNullOrWhiteSpace(witDef.Color) ? "#2563eb" : witDef.Color,
                        Icon = string.IsNullOrWhiteSpace(witDef.Icon) ? "check_box" : witDef.Icon,
                        HierarchyLevel = witDef.HierarchyLevel,
                        IsDefault = witDef.IsDefault,
                        Position = string.IsNullOrWhiteSpace(witDef.Position)
                            ? "V"
                            : witDef.Position,
                    }
                );
                workItemTypeIdByName.TryAdd(witName, witId);
                if (witDef.IsDefault || defaultWorkItemTypeId is null)
                {
                    defaultWorkItemTypeId = witId;
                }

                if (witDef.AllowedColumnTitles is { Count: > 0 })
                {
                    foreach (
                        var colTitle in witDef.AllowedColumnTitles.Distinct(
                            StringComparer.OrdinalIgnoreCase
                        )
                    )
                    {
                        if (columnIdByTitle.TryGetValue(colTitle.Trim(), out var mappedStatusId))
                        {
                            dbContext.WorkItemTypeStatuses.Add(
                                new WorkItemTypeStatus
                                {
                                    WorkItemTypeId = witId,
                                    StatusColumnId = mappedStatusId,
                                }
                            );
                        }
                    }
                }
            }
        }

        // Restore ProjectBoards (and their columns + filters)
        var hasImportedProjectBoards = false;
        if (backup.ProjectBoards is { Count: > 0 })
        {
            foreach (var pbDef in backup.ProjectBoards)
            {
                if (string.IsNullOrWhiteSpace(pbDef.Name))
                {
                    continue;
                }

                hasImportedProjectBoards = true;
                var pbId = Guid.NewGuid();
                dbContext.ProjectBoards.Add(
                    new ProjectBoard
                    {
                        Id = pbId,
                        BoardId = board.Id,
                        Name = pbDef.Name.Trim(),
                        Description = pbDef.Description,
                        Icon = string.IsNullOrWhiteSpace(pbDef.Icon) ? "view_kanban" : pbDef.Icon,
                        Position = string.IsNullOrWhiteSpace(pbDef.Position) ? "V" : pbDef.Position,
                        IsDefault = pbDef.IsDefault,
                    }
                );

                if (pbDef.FilteredWorkItemTypeNames is { Count: > 0 })
                {
                    foreach (
                        var typeName in pbDef.FilteredWorkItemTypeNames.Distinct(
                            StringComparer.OrdinalIgnoreCase
                        )
                    )
                    {
                        if (workItemTypeIdByName.TryGetValue(typeName.Trim(), out var wtId))
                        {
                            dbContext.ProjectBoardWorkItemTypes.Add(
                                new ProjectBoardWorkItemType
                                {
                                    ProjectBoardId = pbId,
                                    WorkItemTypeId = wtId,
                                }
                            );
                        }
                    }
                }

                if (pbDef.Columns is { Count: > 0 })
                {
                    foreach (var pbcDef in pbDef.Columns)
                    {
                        var pbcId = Guid.NewGuid();
                        dbContext.ProjectBoardColumns.Add(
                            new ProjectBoardColumn
                            {
                                Id = pbcId,
                                ProjectBoardId = pbId,
                                Title = string.IsNullOrWhiteSpace(pbcDef.Title)
                                    ? "Column"
                                    : pbcDef.Title.Trim(),
                                Position = string.IsNullOrWhiteSpace(pbcDef.Position)
                                    ? "V"
                                    : pbcDef.Position,
                                WipLimit = pbcDef.WipLimit,
                                EnforceWipLimit = pbcDef.EnforceWipLimit,
                                IsCollapsed = pbcDef.IsCollapsed,
                            }
                        );

                        foreach (
                            var mappedTitle in (pbcDef.MappedColumnTitles ?? []).Distinct(
                                StringComparer.OrdinalIgnoreCase
                            )
                        )
                        {
                            if (columnIdByTitle.TryGetValue(mappedTitle.Trim(), out var statusId))
                            {
                                dbContext.ProjectBoardColumnStatuses.Add(
                                    new ProjectBoardColumnStatus
                                    {
                                        ProjectBoardColumnId = pbcId,
                                        StatusColumnId = statusId,
                                    }
                                );
                            }
                        }
                    }
                }
            }
        }

        // Restore SavedBoardViews
        if (backup.SavedViews is { Count: > 0 })
        {
            foreach (var viewDef in backup.SavedViews)
            {
                if (string.IsNullOrWhiteSpace(viewDef.Name))
                {
                    continue;
                }

                dbContext.SavedBoardViews.Add(
                    new SavedBoardView
                    {
                        Id = Guid.NewGuid(),
                        BoardId = board.Id,
                        CreatedByUserId = userId,
                        Name = viewDef.Name.Trim(),
                        ViewMode = string.IsNullOrWhiteSpace(viewDef.ViewMode)
                            ? "board"
                            : viewDef.ViewMode.Trim(),
                        FilterJson = string.IsNullOrWhiteSpace(viewDef.FilterJson)
                            ? "{}"
                            : viewDef.FilterJson,
                        IsShared = viewDef.IsShared,
                        IsDefault = viewDef.IsDefault,
                    }
                );
            }
        }

        // Resolve allowed assignees (only members of the newly imported board: importing user)
        var importingUsername = await dbContext
            .Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.Username)
            .FirstOrDefaultAsync(cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        var cardByOldKey = new Dictionary<string, Card>(StringComparer.OrdinalIgnoreCase);
        var cardByOldId = new Dictionary<Guid, Card>();
        var pendingParentLinks = new List<(Card Card, string ParentKey)>();
        var usedNumbers = new HashSet<int>();
        var nextSequential = 1;
        long extractedBytes = 0;

        for (var i = 0; i < backup.Cards.Count; i++)
        {
            var src = backup.Cards[i];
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

            Guid? mappedWorkItemTypeId =
                !string.IsNullOrWhiteSpace(src.WorkItemTypeName)
                && workItemTypeIdByName.TryGetValue(
                    src.WorkItemTypeName.Trim(),
                    out var matchedTypeId
                )
                    ? matchedTypeId
                    : defaultWorkItemTypeId;

            Guid? recurrenceTargetColId =
                src.Recurrence is not null
                && !string.IsNullOrWhiteSpace(src.Recurrence.TargetColumnTitle)
                && columnIdByTitle.TryGetValue(
                    src.Recurrence.TargetColumnTitle.Trim(),
                    out var recColId
                )
                    ? recColId
                    : null;

            var card = new Card
            {
                Id = Guid.NewGuid(),
                BoardId = board.Id,
                ColumnId = targetColId,
                SwimlaneId = targetLaneId,
                WorkItemTypeId = mappedWorkItemTypeId,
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
                EstimatedMinutes = src.EstimatedMinutes,
                CoverColor = src.CoverColor,
                Resolution = src.Resolution,
                IsFlagged = src.IsFlagged,
                FlagNote = src.FlagNote,
                FlaggedAt = src.IsFlagged ? (src.FlaggedAt ?? DateTimeOffset.UtcNow) : null,
                RecurrenceFrequency = src.Recurrence?.Frequency ?? CardRecurrenceFrequency.None,
                RecurrenceIntervalDays = Math.Clamp(src.Recurrence?.IntervalDays ?? 7, 1, 3650),
                RecurrenceIntervalUnit =
                    src.Recurrence?.IntervalUnit ?? RecurrenceIntervalUnit.Days,
                RecurrenceIntervalValue = Math.Clamp(src.Recurrence?.IntervalValue ?? 1, 1, 365),
                RecurrenceDaysOfWeek = src.Recurrence?.DaysOfWeekMask ?? 0,
                RecurrenceDayOfMonth = src.Recurrence?.DayOfMonth,
                RecurrenceMonthlyPattern =
                    src.Recurrence?.MonthlyPattern ?? RecurrenceMonthlyPattern.DayOfMonth,
                RecurrenceMonthlyOrdinal = src.Recurrence?.Ordinal,
                RecurrenceMonthlyDayType = src.Recurrence?.DayType,
                RecurrenceMode = src.Recurrence?.Mode ?? CardRecurrenceMode.AfterCompletion,
                RecurrenceRequeueImmediately = src.Recurrence?.RequeueImmediately ?? false,
                RecurrenceTargetColumnId = recurrenceTargetColId,
                RecurrenceResetChecklists = src.Recurrence?.ResetChecklists ?? true,
                IsArchived = src.IsArchived,
                ArchivedAt = src.ArchivedAt,
            };

            dbContext.Cards.Add(card);
            cardByOldId[src.Id] = card;
            if (!string.IsNullOrWhiteSpace(src.CardKey))
            {
                cardByOldKey[src.CardKey] = card;
            }
            if (!string.IsNullOrWhiteSpace(src.ParentCardKey))
            {
                pendingParentLinks.Add((card, src.ParentCardKey.Trim()));
            }

            if (
                !string.IsNullOrWhiteSpace(importingUsername)
                && src.AssigneeUsernames is { Count: > 0 }
                && src.AssigneeUsernames.Any(u =>
                    string.Equals(u, importingUsername, StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                dbContext.CardAssignees.Add(
                    new CardAssignee
                    {
                        CardId = card.Id,
                        UserId = userId,
                        AssignedAt = DateTimeOffset.UtcNow,
                    }
                );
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

            if (archive is not null && src.Attachments is { Count: > 0 })
            {
                foreach (var attDef in src.Attachments)
                {
                    if (
                        string.IsNullOrWhiteSpace(attDef.ZipEntryPath)
                        || attDef.ZipEntryPath.Contains("..", StringComparison.Ordinal)
                        || attDef.ZipEntryPath.StartsWith('/')
                        || attDef.ZipEntryPath.StartsWith('\\')
                    )
                    {
                        continue;
                    }

                    var normalizedPath = attDef.ZipEntryPath.Replace('\\', '/');
                    var entry = archive.GetEntry(normalizedPath);
                    if (entry is null)
                    {
                        continue;
                    }

                    if (extractedBytes + Math.Max(0, entry.Length) > MaxZipUncompressedBytes)
                    {
                        throw new DomainValidationException(
                            "Slide archive exceeds the 100 MB uncompressed size limit.",
                            "Archive too large"
                        );
                    }

                    var attachmentId = Guid.NewGuid();
                    await using var entryStream = entry.Open();
                    var stored = await fileStorageService.SaveAsync(
                        board.Id,
                        card.Id,
                        attachmentId,
                        attDef.FileName,
                        attDef.ContentType,
                        entryStream,
                        cancellationToken
                    );
                    extractedBytes += stored.ByteSize;

                    dbContext.CardAttachments.Add(
                        new CardAttachment
                        {
                            Id = attachmentId,
                            BoardId = board.Id,
                            CardId = card.Id,
                            UploadedByUserId = userId,
                            OriginalFileName = attDef.FileName,
                            ContentType = stored.ContentType,
                            ByteSize = stored.ByteSize,
                            StorageKey = stored.StorageKey,
                            ThumbnailStorageKey = stored.ThumbnailStorageKey,
                            IsImage = stored.IsImage,
                        }
                    );

                    if (attDef.IsCover && !card.CoverAttachmentId.HasValue)
                    {
                        card.CoverAttachmentId = attachmentId;
                    }
                }
            }

            if ((i + 1) % ImportCardBatchSize == 0)
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        // Second pass: wire ParentCardId safely (guarding against self-parent & cycles).
        var assignedParentById = new Dictionary<Guid, Guid>();
        foreach (var (childCard, parentKey) in pendingParentLinks)
        {
            if (
                !cardByOldKey.TryGetValue(parentKey, out var parentCard)
                || parentCard.Id == childCard.Id
            )
            {
                continue;
            }

            var cursor = parentCard.Id;
            var createsCycle = false;
            var guard = 0;
            while (assignedParentById.TryGetValue(cursor, out var nextParent) && guard++ < 2048)
            {
                if (nextParent == childCard.Id)
                {
                    createsCycle = true;
                    break;
                }
                cursor = nextParent;
            }

            if (!createsCycle)
            {
                childCard.ParentCardId = parentCard.Id;
                assignedParentById[childCard.Id] = parentCard.Id;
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

        if (workItemTypeIdByName.Count == 0 || !hasImportedProjectBoards)
        {
            await ProjectWorkflowDefaultsHelper.EnsureProjectDefaultsAsync(
                dbContext,
                board.Id,
                cancellationToken
            );
        }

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
        Guid userId,
        CancellationToken cancellationToken
    )
    {
        var (backup, _) = await BuildBackupSnapshotWithAttachmentsAsync(
            boardId,
            userId,
            cancellationToken
        );
        return backup;
    }

    private async Task<(
        SlideBoardBackupDto Backup,
        List<(string EntryPath, string StorageKey)> AttachmentEntries
    )> BuildBackupSnapshotWithAttachmentsAsync(
        Guid boardId,
        Guid userId,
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

        var columnTitleById = board.Columns.ToDictionary(c => c.Id, c => c.Title);

        var workItemTypes = (
            await dbContext
                .WorkItemTypes.AsNoTracking()
                .Include(t => t.AllowedStatuses)
                .Where(t => t.BoardId == boardId)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(t => t.Position, StringComparer.Ordinal)
            .ToList();
        var workItemTypeNameById = workItemTypes.ToDictionary(t => t.Id, t => t.Name);

        var projectBoards = (
            await dbContext
                .ProjectBoards.AsNoTracking()
                .AsSplitQuery()
                .Include(pb => pb.FilteredWorkItemTypes)
                .Include(pb => pb.Columns)
                    .ThenInclude(c => c.MappedStatuses)
                .Where(pb => pb.BoardId == boardId)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(pb => pb.Position, StringComparer.Ordinal)
            .ToList();

        var savedViews = (
            await dbContext
                .SavedBoardViews.AsNoTracking()
                .Where(v => v.BoardId == boardId && (v.IsShared || v.CreatedByUserId == userId))
                .ToListAsync(cancellationToken)
        )
            .OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Fetch ordered card IDs & keys first so large boards (>2,000 cards) export in bounded batches.
        var cardHeaders = await dbContext
            .Cards.AsNoTracking()
            .Where(c => c.BoardId == boardId)
            .OrderBy(c => c.CardNumber)
            .Select(c => new { c.Id, c.CardKey })
            .ToListAsync(cancellationToken);

        var cardKeyMap = cardHeaders.ToDictionary(c => c.Id, c => c.CardKey);
        var orderedCardIds = cardHeaders.Select(c => c.Id).ToList();

        var backupCards = new List<BackupCardDto>(orderedCardIds.Count);
        var attachmentEntries = new List<(string EntryPath, string StorageKey)>();

        for (var offset = 0; offset < orderedCardIds.Count; offset += ExportCardBatchSize)
        {
            var batchIds = orderedCardIds.Skip(offset).Take(ExportCardBatchSize).ToList();
            var cards = await dbContext
                .Cards.AsNoTracking()
                .AsSplitQuery()
                .Include(c => c.Labels)
                .Include(c => c.Assignees)
                    .ThenInclude(a => a.User)
                .Include(c => c.Attachments)
                .Include(c => c.Checklists)
                    .ThenInclude(cl => cl.Items)
                .Include(c => c.Comments)
                    .ThenInclude(cm => cm.Author)
                .Include(c => c.CustomFieldValues)
                .Include(c => c.TimeEntries)
                .Where(c => batchIds.Contains(c.Id))
                .ToListAsync(cancellationToken);

            foreach (var c in cards.OrderBy(x => x.CardNumber))
            {
                var cardAttachments = c
                    .Attachments.OrderBy(a => a.CreatedAt)
                    .Select(a =>
                    {
                        var safeName = SanitizeAttachmentFileName(a.OriginalFileName);
                        var entryPath = $"attachments/{c.CardKey}/{a.Id:N}_{safeName}";
                        attachmentEntries.Add((entryPath, a.StorageKey));
                        return new BackupAttachmentDto(
                            a.OriginalFileName,
                            a.ContentType,
                            a.ByteSize,
                            c.CoverAttachmentId == a.Id,
                            entryPath
                        );
                    })
                    .ToList();

                BackupCardRecurrenceDto? recurrenceDto =
                    c.RecurrenceFrequency != CardRecurrenceFrequency.None
                        ? new BackupCardRecurrenceDto(
                            Frequency: c.RecurrenceFrequency,
                            IntervalValue: c.RecurrenceIntervalValue,
                            IntervalUnit: c.RecurrenceIntervalUnit,
                            DaysOfWeekMask: c.RecurrenceDaysOfWeek,
                            DayOfMonth: c.RecurrenceDayOfMonth,
                            MonthlyPattern: c.RecurrenceMonthlyPattern,
                            Ordinal: c.RecurrenceMonthlyOrdinal,
                            DayType: c.RecurrenceMonthlyDayType,
                            Mode: c.RecurrenceMode,
                            RequeueImmediately: c.RecurrenceRequeueImmediately,
                            TargetColumnTitle: c.RecurrenceTargetColumnId.HasValue
                                ? columnTitleById.GetValueOrDefault(
                                    c.RecurrenceTargetColumnId.Value
                                )
                                : null,
                            ResetChecklists: c.RecurrenceResetChecklists,
                            IntervalDays: c.RecurrenceIntervalDays
                        )
                        : null;

                backupCards.Add(
                    new BackupCardDto(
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
                            .ToList(),
                        WorkItemTypeName: c.WorkItemTypeId.HasValue
                            ? workItemTypeNameById.GetValueOrDefault(c.WorkItemTypeId.Value)
                            : null,
                        ParentCardKey: c.ParentCardId.HasValue
                            ? cardKeyMap.GetValueOrDefault(c.ParentCardId.Value)
                            : null,
                        IsFlagged: c.IsFlagged,
                        FlagNote: c.FlagNote,
                        FlaggedAt: c.FlaggedAt,
                        Resolution: c.Resolution,
                        EstimatedMinutes: c.EstimatedMinutes,
                        Recurrence: recurrenceDto,
                        AssigneeUsernames: c.Assignees.Select(a => a.User?.Username)
                            .Where(u => !string.IsNullOrWhiteSpace(u))
                            .Select(u => u!)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToList(),
                        Attachments: cardAttachments
                    )
                );
            }
        }

        var links = await dbContext
            .CardLinks.AsNoTracking()
            .Where(l => l.BoardId == boardId)
            .ToListAsync(cancellationToken);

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

        var backupWorkItemTypes = workItemTypes
            .Select(t => new BackupWorkItemTypeDto(
                t.Name,
                t.Description,
                t.Color,
                t.Icon,
                t.HierarchyLevel,
                t.IsDefault,
                t.Position,
                t.AllowedStatuses.Select(s => columnTitleById.GetValueOrDefault(s.StatusColumnId))
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Select(n => n!)
                    .ToList()
            ))
            .ToList();

        var backupProjectBoards = projectBoards
            .Select(pb => new BackupProjectBoardDto(
                pb.Name,
                pb.Description,
                pb.Position,
                pb.IsDefault,
                pb.Icon,
                pb.FilteredWorkItemTypes.Select(f =>
                        workItemTypeNameById.GetValueOrDefault(f.WorkItemTypeId)
                    )
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Select(n => n!)
                    .ToList(),
                pb.Columns.OrderBy(c => c.Position, StringComparer.Ordinal)
                    .Select(c => new BackupProjectBoardColumnDto(
                        c.Title,
                        c.Position,
                        c.WipLimit,
                        c.EnforceWipLimit,
                        c.IsCollapsed,
                        c.MappedStatuses.Select(s =>
                                columnTitleById.GetValueOrDefault(s.StatusColumnId)
                            )
                            .Where(n => !string.IsNullOrWhiteSpace(n))
                            .Select(n => n!)
                            .ToList()
                    ))
                    .ToList()
            ))
            .ToList();

        var backupSavedViews = savedViews
            .Select(v => new BackupSavedViewDto(
                v.Name,
                v.ViewMode,
                v.FilterJson,
                v.IsShared,
                v.IsDefault
            ))
            .ToList();

        var backup = new SlideBoardBackupDto(
            CurrentSchemaVersion,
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
            backupAutomations,
            TimeZoneId: board.TimeZoneId,
            FeatureSettings: BoardFeatureSettingsSerializer.Deserialize(board.FeatureSettingsJson),
            WorkItemTypes: backupWorkItemTypes,
            ProjectBoards: backupProjectBoards,
            SavedViews: backupSavedViews
        );

        return (backup, attachmentEntries);
    }

    private static string SanitizeAttachmentFileName(string value)
    {
        var baseName = Path.GetFileName(value ?? string.Empty);
        var sb = new StringBuilder(baseName.Length);
        foreach (var ch in baseName)
        {
            if (char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.')
            {
                sb.Append(ch);
            }
            else if (char.IsWhiteSpace(ch))
            {
                sb.Append('_');
            }
        }

        var cleaned = sb.ToString().Trim('.');
        return string.IsNullOrWhiteSpace(cleaned) ? "file" : cleaned;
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
