using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Ordering;
using App.Core.Realtime;
using App.Core.Storage;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class BoardService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier,
    IFileStorageService fileStorage
) : IBoardService
{
    public Task<BoardHubSummaryDto> GetHubAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    ) => GetHubAsync(userId, timezoneOffsetMinutes: 0, cancellationToken);

    public async Task<BoardHubSummaryDto> GetHubAsync(
        Guid userId,
        int timezoneOffsetMinutes,
        CancellationToken cancellationToken = default
    )
    {
        var folders = await dbContext
            .BoardFolders.AsNoTracking()
            .Where(f => f.OwnerId == userId)
            .OrderBy(f => f.SortOrder)
            .ThenBy(f => f.Name)
            .Select(f => MapFolder(f))
            .ToListAsync(cancellationToken);

        var boards = await ListBoardsAsync(
            userId,
            includeArchived: false,
            timezoneOffsetMinutes,
            cancellationToken
        );

        var now = DateTimeOffset.UtcNow;
        var localToday = CardDueDateHelper.ResolveLocalToday(now, timezoneOffsetMinutes);
        var memberBoardIds = boards.Select(b => b.Id).ToHashSet();
        var includeUnassignedBoardIds = boards
            .Where(b => b.FeatureSettings?.IncludeUnassignedInFocus == true)
            .Select(b => b.Id)
            .ToHashSet();

        var boardTitleById = boards.ToDictionary(b => b.Id, b => (b.Title, b.AccentColor));

        var candidateCards =
            memberBoardIds.Count == 0
                ? []
                : await dbContext
                    .Cards.AsNoTracking()
                    .Where(c =>
                        memberBoardIds.Contains(c.BoardId)
                        && !c.IsArchived
                        && !c.Board.IsArchived
                        && !c.Column.IsArchived
                        && c.Column.Stage != ColumnStage.Done
                        && (
                            c.Assignees.Any(a => a.UserId == userId)
                            || c.Board.Members.Count == 1
                            || (includeUnassignedBoardIds.Contains(c.BoardId) && !c.Assignees.Any())
                        )
                    )
                    .Select(c => new
                    {
                        c.Id,
                        c.BoardId,
                        c.CardKey,
                        c.Title,
                        c.Priority,
                        c.DueDate,
                        c.ModifiedAt,
                        ColumnTitle = c.Column.Title,
                    })
                    .ToListAsync(cancellationToken);

        var focusCards = candidateCards
            .Select(c => new
            {
                Card = c,
                IsOverdue = CardDueDateHelper.IsOverdue(c.DueDate, localToday),
            })
            .OrderByDescending(x => x.IsOverdue)
            .ThenBy(x => x.Card.DueDate is null)
            .ThenBy(x => x.Card.DueDate)
            .ThenByDescending(x => x.Card.Priority)
            .ThenByDescending(x => x.Card.ModifiedAt)
            .Take(10)
            .Select(x =>
            {
                var boardMeta = boardTitleById.GetValueOrDefault(x.Card.BoardId);
                return new FocusCardPreviewDto(
                    x.Card.Id,
                    x.Card.BoardId,
                    boardMeta.Title ?? string.Empty,
                    boardMeta.AccentColor ?? "#2563eb",
                    x.Card.CardKey,
                    x.Card.Title,
                    x.Card.Priority,
                    x.Card.DueDate,
                    x.Card.ColumnTitle,
                    x.IsOverdue
                );
            })
            .ToList();

        return new BoardHubSummaryDto(folders, boards, focusCards);
    }

    public async Task<BoardFolderDto> CreateFolderAsync(
        Guid userId,
        CreateBoardFolderRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Folder name cannot be empty.",
                "Invalid folder name"
            );
        }

        var nextOrder =
            request.SortOrder
            ?? (
                await dbContext
                    .BoardFolders.Where(f => f.OwnerId == userId)
                    .Select(f => (int?)f.SortOrder)
                    .MaxAsync(cancellationToken)
                ?? -1
            ) + 1;

        var folder = new BoardFolder
        {
            Id = Guid.NewGuid(),
            OwnerId = userId,
            Name = request.Name.Trim(),
            Color = NormalizeOptional(request.Color),
            SortOrder = nextOrder,
        };

        dbContext.BoardFolders.Add(folder);
        await dbContext.SaveChangesAsync(cancellationToken);

        return MapFolder(folder);
    }

    public async Task<BoardFolderDto> UpdateFolderAsync(
        Guid userId,
        Guid folderId,
        UpdateBoardFolderRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Folder name cannot be empty.",
                "Invalid folder name"
            );
        }

        var folder =
            await dbContext.BoardFolders.FirstOrDefaultAsync(
                f => f.Id == folderId,
                cancellationToken
            ) ?? throw new NotFoundException($"Folder '{folderId}' was not found.");

        if (folder.OwnerId != userId)
        {
            throw new ForbiddenException("You do not have permission to update this folder.");
        }

        folder.Name = request.Name.Trim();
        folder.Color = NormalizeOptional(request.Color);
        folder.SortOrder = request.SortOrder;

        await dbContext.SaveChangesAsync(cancellationToken);

        return MapFolder(folder);
    }

    public async Task DeleteFolderAsync(
        Guid userId,
        Guid folderId,
        CancellationToken cancellationToken = default
    )
    {
        var folder =
            await dbContext.BoardFolders.FirstOrDefaultAsync(
                f => f.Id == folderId,
                cancellationToken
            ) ?? throw new NotFoundException($"Folder '{folderId}' was not found.");

        if (folder.OwnerId != userId)
        {
            throw new ForbiddenException("You do not have permission to delete this folder.");
        }

        var memberships = await dbContext
            .BoardMembers.Where(m => m.FolderId == folderId)
            .ToListAsync(cancellationToken);

        foreach (var membership in memberships)
        {
            membership.FolderId = null;
        }

        dbContext.BoardFolders.Remove(folder);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<IReadOnlyList<BoardSummaryDto>> ListBoardsAsync(
        Guid userId,
        bool includeArchived = false,
        CancellationToken cancellationToken = default
    ) => ListBoardsAsync(userId, includeArchived, timezoneOffsetMinutes: 0, cancellationToken);

    public async Task<IReadOnlyList<BoardSummaryDto>> ListBoardsAsync(
        Guid userId,
        bool includeArchived,
        int timezoneOffsetMinutes,
        CancellationToken cancellationToken = default
    )
    {
        var projectedMemberships = await dbContext
            .BoardMembers.AsNoTracking()
            .Where(m => m.UserId == userId && (includeArchived || !m.Board.IsArchived))
            .Select(m => new ProjectedBoardRow(
                m.BoardId,
                m.Board.Title,
                m.Board.Description,
                m.Board.KeyPrefix,
                m.Board.Icon,
                m.Board.AccentColor,
                m.Board.BackgroundType,
                m.Board.BackgroundValue,
                m.Board.DefaultCardDensity,
                m.Role,
                m.Board.OwnerId != m.UserId,
                m.IsFavorite,
                m.FolderId,
                m.Board.IsArchived,
                m.Board.ArchivedAt,
                m.Board.ModifiedAt,
                m.Board.FeatureSettingsJson,
                m.Board.TimeZoneId
            ))
            .ToListAsync(cancellationToken);

        var boardIds = projectedMemberships.Select(m => m.BoardId).Distinct().ToList();
        if (boardIds.Count == 0)
        {
            return [];
        }

        var memberCounts = await dbContext
            .BoardMembers.AsNoTracking()
            .Where(m => boardIds.Contains(m.BoardId))
            .GroupBy(m => m.BoardId)
            .Select(g => new { BoardId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BoardId, x => x.Count, cancellationToken);

        var columnCounts = await dbContext
            .BoardColumns.AsNoTracking()
            .Where(c => boardIds.Contains(c.BoardId) && !c.IsArchived)
            .GroupBy(c => c.BoardId)
            .Select(g => new { BoardId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BoardId, x => x.Count, cancellationToken);

        var projectBoardCounts = await dbContext
            .ProjectBoards.AsNoTracking()
            .Where(pb => boardIds.Contains(pb.BoardId))
            .GroupBy(pb => pb.BoardId)
            .Select(g => new { BoardId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BoardId, x => x.Count, cancellationToken);

        var cardProjections = await dbContext
            .Cards.AsNoTracking()
            .Where(c => boardIds.Contains(c.BoardId) && !c.IsArchived && !c.Column.IsArchived)
            .Select(c => new ProjectedBoardCardRow(
                c.BoardId,
                c.Id,
                c.CardNumber,
                c.CardKey,
                c.Title,
                c.Priority,
                c.DueDate,
                c.Column.Stage,
                c.Column.Title
            ))
            .ToListAsync(cancellationToken);

        var cardsByBoard = cardProjections
            .GroupBy(c => c.BoardId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var now = DateTimeOffset.UtcNow;
        var localToday = CardDueDateHelper.ResolveLocalToday(now, timezoneOffsetMinutes);

        return projectedMemberships
            .Select(m =>
                BuildProjectedBoardSummary(
                    m,
                    memberCounts.GetValueOrDefault(m.BoardId, 1),
                    columnCounts.GetValueOrDefault(m.BoardId, 0),
                    projectBoardCounts.GetValueOrDefault(m.BoardId, 1),
                    cardsByBoard.GetValueOrDefault(m.BoardId, []),
                    localToday
                )
            )
            .OrderBy(b => b.IsArchived)
            .ThenByDescending(b => b.IsFavorite)
            .ThenByDescending(b => b.UpdatedAt)
            .ToList();
    }

    public Task<BoardDetailDto> GetBoardAsync(
        Guid userId,
        Guid boardId,
        bool includeArchivedCards = false,
        CancellationToken cancellationToken = default
    ) =>
        GetBoardAsync(
            userId,
            boardId,
            includeArchivedCards,
            applyStageCardLimit: false,
            stageCardLimitOverride: null,
            cancellationToken
        );

    public Task<BoardDetailDto> GetBoardAsync(
        Guid userId,
        Guid boardId,
        bool includeArchivedCards,
        bool applyStageCardLimit,
        int? stageCardLimitOverride = null,
        CancellationToken cancellationToken = default
    ) =>
        GetBoardAsync(
            userId,
            boardId,
            includeArchivedCards,
            applyStageCardLimit,
            stageCardLimitOverride,
            sortBy: null,
            sortDir: null,
            cancellationToken
        );

    public Task<BoardDetailDto> GetBoardAsync(
        Guid userId,
        Guid boardId,
        bool includeArchivedCards,
        bool applyStageCardLimit,
        int? stageCardLimitOverride,
        string? sortBy,
        string? sortDir,
        CancellationToken cancellationToken = default
    ) =>
        KanbanAccessHelper.LoadBoardDetailAsync(
            dbContext,
            userId,
            boardId,
            includeArchivedCards,
            applyStageCardLimit,
            stageCardLimitOverride,
            sortBy,
            sortDir,
            cancellationToken
        );

    public async Task<BoardDetailDto> CreateBoardAsync(
        Guid userId,
        CreateBoardRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Board title cannot be empty.",
                "Invalid board title"
            );
        }

        if (request.FolderId.HasValue)
        {
            var folder =
                await dbContext
                    .BoardFolders.AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == request.FolderId.Value, cancellationToken)
                ?? throw new DomainValidationException(
                    $"Folder '{request.FolderId.Value}' was not found.",
                    "Invalid folder"
                );

            if (folder.OwnerId != userId)
            {
                throw new ForbiddenException("You do not own the target folder.");
            }
        }

        var trimmedTitle = request.Title.Trim();
        var keyPrefix = KanbanAccessHelper.NormalizeOrDeriveKeyPrefix(
            request.KeyPrefix,
            trimmedTitle
        );

        var timeZoneId = await KanbanAccessHelper.ResolveInitialBoardTimeZoneIdAsync(
            dbContext,
            userId,
            request.TimeZoneId,
            cancellationToken
        );

        var board = new Board
        {
            Id = Guid.NewGuid(),
            Title = trimmedTitle,
            Description = NormalizeOptional(request.Description),
            KeyPrefix = keyPrefix,
            NextCardNumber = 1,
            Icon = string.IsNullOrWhiteSpace(request.Icon) ? "view_kanban" : request.Icon.Trim(),
            AccentColor = string.IsNullOrWhiteSpace(request.AccentColor)
                ? "#2563eb"
                : request.AccentColor.Trim(),
            BackgroundType = request.BackgroundType,
            BackgroundValue = NormalizeOptional(request.BackgroundValue),
            DefaultCardDensity = request.DefaultCardDensity,
            FeatureSettingsJson = BoardFeatureSettingsSerializer.Serialize(request.FeatureSettings),
            TimeZoneId = timeZoneId,
            OwnerId = userId,
        };

        var membership = new BoardMember
        {
            Id = Guid.NewGuid(),
            BoardId = board.Id,
            UserId = userId,
            Role = BoardRole.Owner,
            IsFavorite = false,
            FolderId = request.FolderId,
        };

        dbContext.Boards.Add(board);
        dbContext.BoardMembers.Add(membership);

        if (request.CreateDefaultColumns)
        {
            var keys = FractionalIndex.GenerateNKeysBetween(null, null, 4);
            var defaultColumns = new[]
            {
                new BoardColumn
                {
                    Id = Guid.NewGuid(),
                    BoardId = board.Id,
                    Title = "Backlog",
                    Position = keys[0],
                    Stage = ColumnStage.Backlog,
                    Color = "#64748b",
                    Icon = "inbox",
                },
                new BoardColumn
                {
                    Id = Guid.NewGuid(),
                    BoardId = board.Id,
                    Title = "To Do",
                    Position = keys[1],
                    Stage = ColumnStage.Active,
                    Color = "#2563eb",
                    Icon = "checklist",
                },
                new BoardColumn
                {
                    Id = Guid.NewGuid(),
                    BoardId = board.Id,
                    Title = "In Progress",
                    Position = keys[2],
                    Stage = ColumnStage.Active,
                    Color = "#d97706",
                    Icon = "pending",
                },
                new BoardColumn
                {
                    Id = Guid.NewGuid(),
                    BoardId = board.Id,
                    Title = "Done",
                    Position = keys[3],
                    Stage = ColumnStage.Done,
                    Color = "#16a34a",
                    Icon = "check_circle",
                },
            };

            var defaultLabels = new[]
            {
                new BoardLabel
                {
                    Id = Guid.NewGuid(),
                    BoardId = board.Id,
                    Name = "Bug",
                    Color = "#dc2626",
                    Position = 0,
                },
                new BoardLabel
                {
                    Id = Guid.NewGuid(),
                    BoardId = board.Id,
                    Name = "Feature",
                    Color = "#2563eb",
                    Position = 1,
                },
                new BoardLabel
                {
                    Id = Guid.NewGuid(),
                    BoardId = board.Id,
                    Name = "Urgent",
                    Color = "#ea580c",
                    Position = 2,
                },
                new BoardLabel
                {
                    Id = Guid.NewGuid(),
                    BoardId = board.Id,
                    Name = "Chore",
                    Color = "#64748b",
                    Position = 3,
                },
            };

            dbContext.BoardColumns.AddRange(defaultColumns);
            dbContext.BoardLabels.AddRange(defaultLabels);

            dbContext.WorkItemTypes.AddRange(
                ProjectWorkflowDefaultsHelper.BuildDefaultWorkItemTypes(board.Id)
            );
            dbContext.ProjectBoards.Add(
                ProjectWorkflowDefaultsHelper.BuildDefaultProjectBoard(board.Id, defaultColumns)
            );
        }
        else
        {
            dbContext.WorkItemTypes.AddRange(
                ProjectWorkflowDefaultsHelper.BuildDefaultWorkItemTypes(board.Id)
            );
            dbContext.ProjectBoards.Add(
                ProjectWorkflowDefaultsHelper.BuildDefaultProjectBoard(board.Id, [])
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return await GetBoardAsync(
            userId,
            board.Id,
            includeArchivedCards: false,
            cancellationToken
        );
    }

    public async Task<BoardSummaryDto> UpdateBoardAsync(
        Guid userId,
        Guid boardId,
        UpdateBoardRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Board title cannot be empty.",
                "Invalid board title"
            );
        }

        var (board, membership) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: false,
            cancellationToken
        );

        board.Title = request.Title.Trim();
        board.Description = NormalizeOptional(request.Description);
        if (!string.IsNullOrWhiteSpace(request.KeyPrefix))
        {
            board.KeyPrefix = KanbanAccessHelper.NormalizeOrDeriveKeyPrefix(
                request.KeyPrefix,
                board.Title
            );
        }
        board.Icon = string.IsNullOrWhiteSpace(request.Icon) ? board.Icon : request.Icon.Trim();
        board.AccentColor = string.IsNullOrWhiteSpace(request.AccentColor)
            ? board.AccentColor
            : request.AccentColor.Trim();
        board.BackgroundType = request.BackgroundType;
        board.BackgroundValue = NormalizeOptional(request.BackgroundValue);
        board.DefaultCardDensity = request.DefaultCardDensity;
        if (request.FeatureSettings is not null)
        {
            board.FeatureSettingsJson = BoardFeatureSettingsSerializer.Serialize(
                request.FeatureSettings
            );
        }

        if (request.TimeZoneId is not null)
        {
            var oldTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                dbContext,
                board,
                cancellationToken
            );
            var nextTimeZoneId = KanbanAccessHelper.ValidateOptionalTimeZoneId(request.TimeZoneId);
            if (!string.Equals(board.TimeZoneId, nextTimeZoneId, StringComparison.Ordinal))
            {
                board.TimeZoneId = nextTimeZoneId;
                var newTimeZone = await KanbanAccessHelper.ResolveBoardTimeZoneAsync(
                    dbContext,
                    board,
                    cancellationToken
                );
                if (!Equals(oldTimeZone, newTimeZone))
                {
                    var scheduledCards = await dbContext
                        .Cards.Where(c =>
                            c.BoardId == boardId
                            && !c.IsArchived
                            && c.RecurrenceFrequency != CardRecurrenceFrequency.None
                            && !c.RecurrenceRequeueImmediately
                            && c.NextRequeueAt != null
                        )
                        .ToListAsync(cancellationToken);
                    foreach (var scheduledCard in scheduledCards)
                    {
                        var localDate = DateOnly.FromDateTime(
                            TimeZoneInfo
                                .ConvertTime(scheduledCard.NextRequeueAt!.Value, oldTimeZone)
                                .DateTime
                        );
                        scheduledCard.NextRequeueAt = CardRecurrenceHelper.ToStartOfDayUtc(
                            localDate,
                            newTimeZone
                        );
                    }
                }
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            boardId,
            userId,
            includePublicShare: true,
            detail: board.Title,
            cancellationToken
        );

        return await LoadBoardSummaryAsync(boardId, membership, cancellationToken);
    }

    public async Task<BoardSummaryDto> UpdateBoardPreferencesAsync(
        Guid userId,
        Guid boardId,
        UpdateBoardMembershipPreferencesRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var (_, membership) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: false,
            cancellationToken
        );

        if (request.IsFavorite.HasValue)
        {
            membership.IsFavorite = request.IsFavorite.Value;
        }

        if (request.ClearFolder)
        {
            membership.FolderId = null;
        }
        else if (request.FolderId.HasValue)
        {
            var folder =
                await dbContext
                    .BoardFolders.AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == request.FolderId.Value, cancellationToken)
                ?? throw new DomainValidationException(
                    $"Folder '{request.FolderId.Value}' was not found.",
                    "Invalid folder"
                );

            if (folder.OwnerId != userId)
            {
                throw new ForbiddenException("You do not own the target folder.");
            }

            membership.FolderId = folder.Id;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return await LoadBoardSummaryAsync(boardId, membership, cancellationToken);
    }

    public async Task<BoardSummaryDto> ArchiveBoardAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    )
    {
        var (board, membership) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: false,
            cancellationToken
        );

        if (!board.IsArchived)
        {
            board.IsArchived = true;
            board.ArchivedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);

            var shareToken = await dbContext
                .BoardShareLinks.AsNoTracking()
                .Where(s => s.BoardId == boardId && s.IsActive)
                .Select(s => s.Token)
                .FirstOrDefaultAsync(cancellationToken);
            if (!string.IsNullOrEmpty(shareToken))
            {
                await realtimeNotifier.NotifyShareRevokedAsync(shareToken, cancellationToken);
            }

            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.BoardUpdated,
                boardId,
                userId,
                includePublicShare: false,
                detail: "Archived board",
                cancellationToken
            );
        }

        return await LoadBoardSummaryAsync(boardId, membership, cancellationToken);
    }

    public async Task<BoardSummaryDto> RestoreBoardAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    )
    {
        var (board, membership) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: false,
            cancellationToken
        );

        if (board.IsArchived)
        {
            board.IsArchived = false;
            board.ArchivedAt = null;
            await dbContext.SaveChangesAsync(cancellationToken);

            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.BoardUpdated,
                boardId,
                userId,
                includePublicShare: true,
                detail: "Restored board",
                cancellationToken
            );
        }

        return await LoadBoardSummaryAsync(boardId, membership, cancellationToken);
    }

    public async Task DeleteBoardPermanentlyAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    )
    {
        var (board, _) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: false,
            cancellationToken
        );

        var (fileKeysToDelete, revokedShareTokens) =
            await KanbanAccessHelper.StageBoardDeletionAsync(dbContext, board, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var fileKey in fileKeysToDelete)
        {
            await fileStorage.DeleteAsync(
                fileKey.StorageKey,
                fileKey.ThumbnailStorageKey,
                CancellationToken.None
            );
        }

        foreach (var shareToken in revokedShareTokens)
        {
            await realtimeNotifier.NotifyShareRevokedAsync(shareToken, CancellationToken.None);
        }
    }

    public async Task<BoardColumnDto> CreateColumnAsync(
        Guid userId,
        Guid boardId,
        CreateBoardColumnRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Column title cannot be empty.",
                "Invalid column title"
            );
        }

        if (request.EnforceWipLimit && !request.WipLimit.HasValue)
        {
            throw new DomainValidationException(
                "WIP limit must be set when strict WIP enforcement is enabled.",
                "Invalid WIP settings"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var existingPositions = await dbContext
            .BoardColumns.AsNoTracking()
            .Where(c => c.BoardId == boardId && !c.IsArchived)
            .Select(c => c.Position)
            .ToListAsync(cancellationToken);

        var lastPos = existingPositions.OrderBy(p => p, StringComparer.Ordinal).LastOrDefault();

        var column = new BoardColumn
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Title = request.Title.Trim(),
            Position = FractionalIndex.GenerateKeyBetween(lastPos, null),
            Color = NormalizeOptional(request.Color),
            Icon = NormalizeOptional(request.Icon),
            WipLimit = request.WipLimit,
            EnforceWipLimit = request.EnforceWipLimit,
            Stage = request.Stage,
        };

        dbContext.BoardColumns.Add(column);
        await dbContext.SaveChangesAsync(cancellationToken);

        await ProjectWorkflowDefaultsHelper.AppendStatusColumnToDefaultBoardAsync(
            dbContext,
            boardId,
            column,
            cancellationToken
        );

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.ColumnChanged,
            column.Id,
            userId,
            includePublicShare: true,
            detail: column.Title,
            cancellationToken
        );

        return MapColumn(column);
    }

    public async Task<BoardColumnDto> UpdateColumnAsync(
        Guid userId,
        Guid boardId,
        Guid columnId,
        UpdateBoardColumnRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Column title cannot be empty.",
                "Invalid column title"
            );
        }

        if (request.EnforceWipLimit && !request.WipLimit.HasValue)
        {
            throw new DomainValidationException(
                "WIP limit must be set when strict WIP enforcement is enabled.",
                "Invalid WIP settings"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var column =
            await dbContext.BoardColumns.FirstOrDefaultAsync(
                c => c.Id == columnId && c.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Column '{columnId}' was not found.");

        column.Title = request.Title.Trim();
        column.Stage = request.Stage;
        column.Color = NormalizeOptional(request.Color);
        column.Icon = NormalizeOptional(request.Icon);
        column.WipLimit = request.WipLimit;
        column.EnforceWipLimit = request.EnforceWipLimit;
        column.IsCollapsed = request.IsCollapsed;

        await dbContext.SaveChangesAsync(cancellationToken);

        await ProjectWorkflowDefaultsHelper.SyncStatusColumnMetadataToDefaultBoardAsync(
            dbContext,
            column,
            cancellationToken
        );

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.ColumnChanged,
            column.Id,
            userId,
            includePublicShare: true,
            detail: column.Title,
            cancellationToken
        );

        return MapColumn(column);
    }

    public async Task<BoardColumnDto> MoveColumnAsync(
        Guid userId,
        Guid boardId,
        Guid columnId,
        MoveBoardColumnRequest request,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var column =
            await dbContext.BoardColumns.FirstOrDefaultAsync(
                c => c.Id == columnId && c.BoardId == boardId && !c.IsArchived,
                cancellationToken
            ) ?? throw new NotFoundException($"Column '{columnId}' was not found.");

        var siblings = await dbContext
            .BoardColumns.AsNoTracking()
            .Where(c => c.BoardId == boardId && !c.IsArchived && c.Id != columnId)
            .Select(c => new { c.Id, c.Position })
            .ToListAsync(cancellationToken);

        var ordered = siblings
            .OrderBy(s => s.Position, StringComparer.Ordinal)
            .Select(s => (s.Id, s.Position))
            .ToList();

        column.Position = KanbanAccessHelper.ResolvePositionBetween(
            ordered,
            request.BeforeColumnId,
            request.AfterColumnId,
            "column"
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        await ProjectWorkflowDefaultsHelper.SyncStatusColumnOrderToDefaultBoardAsync(
            dbContext,
            boardId,
            cancellationToken
        );

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.ColumnChanged,
            column.Id,
            userId,
            includePublicShare: true,
            detail: "Reordered column",
            cancellationToken
        );

        return MapColumn(column);
    }

    public async Task<BoardColumnDto> ArchiveColumnAsync(
        Guid userId,
        Guid boardId,
        Guid columnId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var column =
            await dbContext.BoardColumns.FirstOrDefaultAsync(
                c => c.Id == columnId && c.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Column '{columnId}' was not found.");

        if (!column.IsArchived)
        {
            column.IsArchived = true;
            column.ArchivedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);

            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.ColumnChanged,
                column.Id,
                userId,
                includePublicShare: true,
                detail: "Archived column",
                cancellationToken
            );
        }

        return MapColumn(column);
    }

    public async Task<BoardColumnDto> RestoreColumnAsync(
        Guid userId,
        Guid boardId,
        Guid columnId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var column =
            await dbContext.BoardColumns.FirstOrDefaultAsync(
                c => c.Id == columnId && c.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Column '{columnId}' was not found.");

        if (column.IsArchived)
        {
            var lastPos = (
                await dbContext
                    .BoardColumns.AsNoTracking()
                    .Where(c => c.BoardId == boardId && !c.IsArchived)
                    .Select(c => c.Position)
                    .ToListAsync(cancellationToken)
            )
                .OrderBy(p => p, StringComparer.Ordinal)
                .LastOrDefault();

            column.IsArchived = false;
            column.ArchivedAt = null;
            column.Position = FractionalIndex.GenerateKeyBetween(lastPos, null);
            await dbContext.SaveChangesAsync(cancellationToken);

            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.ColumnChanged,
                column.Id,
                userId,
                includePublicShare: true,
                detail: "Restored column",
                cancellationToken
            );
        }

        return MapColumn(column);
    }

    public async Task DeleteColumnPermanentlyAsync(
        Guid userId,
        Guid boardId,
        Guid columnId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var column =
            await dbContext.BoardColumns.FirstOrDefaultAsync(
                c => c.Id == columnId && c.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Column '{columnId}' was not found.");

        var hasCards = await dbContext.Cards.AnyAsync(
            c => c.ColumnId == columnId,
            cancellationToken
        );
        if (hasCards)
        {
            throw new DomainValidationException(
                "Move or permanently delete all cards in this column before deleting the column.",
                "Column is not empty"
            );
        }

        var columnRecurringRules = await dbContext
            .RecurringCardRules.Where(r => r.TargetColumnId == columnId)
            .ToListAsync(cancellationToken);
        dbContext.RecurringCardRules.RemoveRange(columnRecurringRules);

        var columnAutomationRules = await dbContext
            .BoardAutomationRules.Where(a =>
                a.TriggerColumnId == columnId || a.ActionColumnId == columnId
            )
            .ToListAsync(cancellationToken);
        foreach (var rule in columnAutomationRules)
        {
            if (rule.TriggerColumnId == columnId)
            {
                rule.TriggerColumnId = null;
            }
            if (rule.ActionColumnId == columnId)
            {
                rule.ActionColumnId = null;
            }
            rule.IsEnabled = false;
        }

        await ProjectWorkflowDefaultsHelper.RemoveStatusColumnLinksAsync(
            dbContext,
            boardId,
            columnId,
            cancellationToken
        );

        dbContext.BoardColumns.Remove(column);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.ColumnChanged,
            column.Id,
            userId,
            includePublicShare: true,
            detail: "Deleted column",
            cancellationToken
        );
    }

    public async Task<BoardSwimlaneDto> CreateSwimlaneAsync(
        Guid userId,
        Guid boardId,
        CreateBoardSwimlaneRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Swimlane title cannot be empty.",
                "Invalid swimlane title"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var lastPos = (
            await dbContext
                .BoardSwimlanes.AsNoTracking()
                .Where(s => s.BoardId == boardId && !s.IsArchived)
                .Select(s => s.Position)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(p => p, StringComparer.Ordinal)
            .LastOrDefault();

        var swimlane = new BoardSwimlane
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Title = request.Title.Trim(),
            Position = FractionalIndex.GenerateKeyBetween(lastPos, null),
            Color = NormalizeOptional(request.Color),
        };

        dbContext.BoardSwimlanes.Add(swimlane);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.SwimlaneChanged,
            swimlane.Id,
            userId,
            includePublicShare: true,
            detail: swimlane.Title,
            cancellationToken
        );

        return MapSwimlane(swimlane);
    }

    public async Task<BoardSwimlaneDto> UpdateSwimlaneAsync(
        Guid userId,
        Guid boardId,
        Guid swimlaneId,
        UpdateBoardSwimlaneRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainValidationException(
                "Swimlane title cannot be empty.",
                "Invalid swimlane title"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var swimlane =
            await dbContext.BoardSwimlanes.FirstOrDefaultAsync(
                s => s.Id == swimlaneId && s.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Swimlane '{swimlaneId}' was not found.");

        swimlane.Title = request.Title.Trim();
        swimlane.Color = NormalizeOptional(request.Color);
        swimlane.IsCollapsed = request.IsCollapsed;

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.SwimlaneChanged,
            swimlane.Id,
            userId,
            includePublicShare: true,
            detail: swimlane.Title,
            cancellationToken
        );

        return MapSwimlane(swimlane);
    }

    public async Task<BoardSwimlaneDto> MoveSwimlaneAsync(
        Guid userId,
        Guid boardId,
        Guid swimlaneId,
        MoveBoardSwimlaneRequest request,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var swimlane =
            await dbContext.BoardSwimlanes.FirstOrDefaultAsync(
                s => s.Id == swimlaneId && s.BoardId == boardId && !s.IsArchived,
                cancellationToken
            ) ?? throw new NotFoundException($"Swimlane '{swimlaneId}' was not found.");

        var siblings = await dbContext
            .BoardSwimlanes.AsNoTracking()
            .Where(s => s.BoardId == boardId && !s.IsArchived && s.Id != swimlaneId)
            .Select(s => new { s.Id, s.Position })
            .ToListAsync(cancellationToken);

        var ordered = siblings
            .OrderBy(s => s.Position, StringComparer.Ordinal)
            .Select(s => (s.Id, s.Position))
            .ToList();

        swimlane.Position = KanbanAccessHelper.ResolvePositionBetween(
            ordered,
            request.BeforeSwimlaneId,
            request.AfterSwimlaneId,
            "swimlane"
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.SwimlaneChanged,
            swimlane.Id,
            userId,
            includePublicShare: true,
            detail: "Reordered swimlane",
            cancellationToken
        );

        return MapSwimlane(swimlane);
    }

    public async Task<BoardSwimlaneDto> ArchiveSwimlaneAsync(
        Guid userId,
        Guid boardId,
        Guid swimlaneId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var swimlane =
            await dbContext.BoardSwimlanes.FirstOrDefaultAsync(
                s => s.Id == swimlaneId && s.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Swimlane '{swimlaneId}' was not found.");

        if (!swimlane.IsArchived)
        {
            swimlane.IsArchived = true;
            swimlane.ArchivedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);

            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.SwimlaneChanged,
                swimlane.Id,
                userId,
                includePublicShare: true,
                detail: "Archived swimlane",
                cancellationToken
            );
        }

        return MapSwimlane(swimlane);
    }

    public async Task<BoardSwimlaneDto> RestoreSwimlaneAsync(
        Guid userId,
        Guid boardId,
        Guid swimlaneId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var swimlane =
            await dbContext.BoardSwimlanes.FirstOrDefaultAsync(
                s => s.Id == swimlaneId && s.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Swimlane '{swimlaneId}' was not found.");

        if (swimlane.IsArchived)
        {
            var lastPos = (
                await dbContext
                    .BoardSwimlanes.AsNoTracking()
                    .Where(s => s.BoardId == boardId && !s.IsArchived)
                    .Select(s => s.Position)
                    .ToListAsync(cancellationToken)
            )
                .OrderBy(p => p, StringComparer.Ordinal)
                .LastOrDefault();

            swimlane.IsArchived = false;
            swimlane.ArchivedAt = null;
            swimlane.Position = FractionalIndex.GenerateKeyBetween(lastPos, null);
            await dbContext.SaveChangesAsync(cancellationToken);

            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.SwimlaneChanged,
                swimlane.Id,
                userId,
                includePublicShare: true,
                detail: "Restored swimlane",
                cancellationToken
            );
        }

        return MapSwimlane(swimlane);
    }

    public async Task DeleteSwimlanePermanentlyAsync(
        Guid userId,
        Guid boardId,
        Guid swimlaneId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var swimlane =
            await dbContext.BoardSwimlanes.FirstOrDefaultAsync(
                s => s.Id == swimlaneId && s.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Swimlane '{swimlaneId}' was not found.");

        var cardsInLane = await dbContext
            .Cards.Where(c => c.SwimlaneId == swimlaneId)
            .ToListAsync(cancellationToken);

        foreach (var card in cardsInLane)
        {
            card.SwimlaneId = null;
        }

        var laneRecurringRules = await dbContext
            .RecurringCardRules.Where(r => r.TargetSwimlaneId == swimlaneId)
            .ToListAsync(cancellationToken);
        foreach (var rule in laneRecurringRules)
        {
            rule.TargetSwimlaneId = null;
        }

        dbContext.BoardSwimlanes.Remove(swimlane);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.SwimlaneChanged,
            swimlane.Id,
            userId,
            includePublicShare: true,
            detail: "Deleted swimlane",
            cancellationToken
        );
    }

    public async Task<BoardLabelDto> CreateLabelAsync(
        Guid userId,
        Guid boardId,
        CreateBoardLabelRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Label name cannot be empty.",
                "Invalid label name"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var trimmedName = request.Name.Trim();
        var existingNames = await dbContext
            .BoardLabels.AsNoTracking()
            .Where(l => l.BoardId == boardId)
            .Select(l => l.Name)
            .ToListAsync(cancellationToken);

        if (
            existingNames.Any(n =>
                string.Equals(n, trimmedName, StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            throw new ConflictException(
                $"A label named '{trimmedName}' already exists on this board.",
                "Duplicate label"
            );
        }

        var existingMaxPosition =
            await dbContext
                .BoardLabels.AsNoTracking()
                .Where(l => l.BoardId == boardId)
                .Select(l => (int?)l.Position)
                .MaxAsync(cancellationToken)
            ?? -1;

        var label = new BoardLabel
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Name = trimmedName,
            Color = request.Color.Trim(),
            Position = existingMaxPosition + 1,
        };

        dbContext.BoardLabels.Add(label);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.LabelChanged,
            label.Id,
            userId,
            includePublicShare: true,
            detail: label.Name,
            cancellationToken
        );

        return MapLabel(label);
    }

    public async Task<BoardLabelDto> UpdateLabelAsync(
        Guid userId,
        Guid boardId,
        Guid labelId,
        UpdateBoardLabelRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Label name cannot be empty.",
                "Invalid label name"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var label =
            await dbContext.BoardLabels.FirstOrDefaultAsync(
                l => l.Id == labelId && l.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Label '{labelId}' was not found.");

        var trimmedName = request.Name.Trim();
        var otherNames = await dbContext
            .BoardLabels.AsNoTracking()
            .Where(l => l.BoardId == boardId && l.Id != labelId)
            .Select(l => l.Name)
            .ToListAsync(cancellationToken);

        if (otherNames.Any(n => string.Equals(n, trimmedName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ConflictException(
                $"A label named '{trimmedName}' already exists on this board.",
                "Duplicate label"
            );
        }

        label.Name = trimmedName;
        label.Color = request.Color.Trim();

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.LabelChanged,
            label.Id,
            userId,
            includePublicShare: true,
            detail: label.Name,
            cancellationToken
        );

        return MapLabel(label);
    }

    public async Task DeleteLabelAsync(
        Guid userId,
        Guid boardId,
        Guid labelId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var label =
            await dbContext.BoardLabels.FirstOrDefaultAsync(
                l => l.Id == labelId && l.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Label '{labelId}' was not found.");

        var cardLabels = await dbContext
            .CardLabels.Where(cl => cl.LabelId == labelId)
            .ToListAsync(cancellationToken);
        dbContext.CardLabels.RemoveRange(cardLabels);

        var labelAutomationRules = await dbContext
            .BoardAutomationRules.Where(a => a.ActionLabelId == labelId)
            .ToListAsync(cancellationToken);
        foreach (var rule in labelAutomationRules)
        {
            rule.ActionLabelId = null;
            rule.IsEnabled = false;
        }

        dbContext.BoardLabels.Remove(label);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.LabelChanged,
            label.Id,
            userId,
            includePublicShare: true,
            detail: "Deleted label",
            cancellationToken
        );
    }

    public async Task<IReadOnlyList<BoardLabelDto>> ReorderLabelsAsync(
        Guid userId,
        Guid boardId,
        ReorderBoardLabelsRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (request.LabelIds is null || request.LabelIds.Count == 0)
        {
            throw new DomainValidationException(
                "At least one label ID is required to reorder labels.",
                "Invalid label order"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Editor,
            asNoTracking: true,
            cancellationToken
        );

        var existing = await dbContext
            .BoardLabels.Where(l => l.BoardId == boardId)
            .OrderBy(l => l.Position)
            .ThenBy(l => l.Name)
            .ToListAsync(cancellationToken);

        var byId = existing.ToDictionary(l => l.Id);
        var ordered = new List<BoardLabel>(existing.Count);
        var seen = new HashSet<Guid>();

        foreach (var id in request.LabelIds)
        {
            if (!byId.TryGetValue(id, out var label))
            {
                throw new DomainValidationException(
                    $"Label '{id}' was not found on this board.",
                    "Invalid label ID"
                );
            }

            if (seen.Add(id))
            {
                ordered.Add(label);
            }
        }

        foreach (var label in existing)
        {
            if (seen.Add(label.Id))
            {
                ordered.Add(label);
            }
        }

        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].Position = i;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.LabelChanged,
            null,
            userId,
            includePublicShare: true,
            detail: "Reordered labels",
            cancellationToken
        );

        return ordered.Select(MapLabel).ToList();
    }

    private async Task<BoardSummaryDto> LoadBoardSummaryAsync(
        Guid boardId,
        BoardMember membership,
        CancellationToken cancellationToken
    )
    {
        var row = await dbContext
            .Boards.AsNoTracking()
            .Where(b => b.Id == boardId)
            .Select(b => new ProjectedBoardRow(
                b.Id,
                b.Title,
                b.Description,
                b.KeyPrefix,
                b.Icon,
                b.AccentColor,
                b.BackgroundType,
                b.BackgroundValue,
                b.DefaultCardDensity,
                membership.Role,
                b.OwnerId != membership.UserId,
                membership.IsFavorite,
                membership.FolderId,
                b.IsArchived,
                b.ArchivedAt,
                b.ModifiedAt,
                b.FeatureSettingsJson,
                b.TimeZoneId
            ))
            .FirstAsync(cancellationToken);

        var memberCount = await dbContext
            .BoardMembers.AsNoTracking()
            .CountAsync(m => m.BoardId == boardId, cancellationToken);

        var columnCount = await dbContext
            .BoardColumns.AsNoTracking()
            .CountAsync(c => c.BoardId == boardId && !c.IsArchived, cancellationToken);

        var projectBoardCount = await dbContext
            .ProjectBoards.AsNoTracking()
            .CountAsync(pb => pb.BoardId == boardId, cancellationToken);

        var cards = await dbContext
            .Cards.AsNoTracking()
            .Where(c => c.BoardId == boardId && !c.IsArchived && !c.Column.IsArchived)
            .Select(c => new ProjectedBoardCardRow(
                c.BoardId,
                c.Id,
                c.CardNumber,
                c.CardKey,
                c.Title,
                c.Priority,
                c.DueDate,
                c.Column.Stage,
                c.Column.Title
            ))
            .ToListAsync(cancellationToken);

        return BuildProjectedBoardSummary(
            row,
            memberCount,
            columnCount,
            projectBoardCount,
            cards,
            DateOnly.FromDateTime(DateTimeOffset.UtcNow.UtcDateTime)
        );
    }

    private sealed record ProjectedBoardRow(
        Guid BoardId,
        string Title,
        string? Description,
        string KeyPrefix,
        string Icon,
        string AccentColor,
        BoardBackgroundType BackgroundType,
        string? BackgroundValue,
        CardDensity DefaultCardDensity,
        BoardRole Role,
        bool IsShared,
        bool IsFavorite,
        Guid? FolderId,
        bool IsArchived,
        DateTimeOffset? ArchivedAt,
        DateTimeOffset ModifiedAt,
        string? FeatureSettingsJson,
        string? TimeZoneId
    );

    private sealed record ProjectedBoardCardRow(
        Guid BoardId,
        Guid CardId,
        int CardNumber,
        string CardKey,
        string Title,
        CardPriority Priority,
        DateTimeOffset? DueDate,
        ColumnStage Stage,
        string ColumnTitle
    );

    private static BoardFolderDto MapFolder(BoardFolder folder) =>
        new(
            folder.Id,
            folder.Name,
            folder.Color,
            folder.SortOrder,
            folder.CreatedAt,
            folder.ModifiedAt
        );

    private static BoardSummaryDto BuildProjectedBoardSummary(
        ProjectedBoardRow board,
        int memberCount,
        int columnCount,
        int projectBoardCount,
        List<ProjectedBoardCardRow> activeCards,
        DateOnly localToday
    )
    {
        var overdueList = activeCards
            .Where(c =>
                c.Stage != ColumnStage.Done && CardDueDateHelper.IsOverdue(c.DueDate, localToday)
            )
            .OrderBy(c => c.DueDate)
            .ThenBy(c => c.CardNumber)
            .ToList();
        var dueTodayList = activeCards
            .Where(c =>
                c.Stage != ColumnStage.Done && CardDueDateHelper.IsDueToday(c.DueDate, localToday)
            )
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.CardNumber)
            .ToList();

        return new BoardSummaryDto(
            board.BoardId,
            board.Title,
            board.Description,
            board.KeyPrefix,
            board.Icon,
            board.AccentColor,
            board.BackgroundType,
            board.BackgroundValue,
            board.DefaultCardDensity,
            board.Role,
            board.IsShared,
            memberCount,
            board.IsFavorite,
            board.FolderId,
            board.IsArchived,
            board.ArchivedAt,
            activeCards.Count,
            overdueList.Count,
            columnCount,
            board.ModifiedAt,
            Math.Max(1, projectBoardCount),
            BoardFeatureSettingsSerializer.Deserialize(board.FeatureSettingsJson),
            dueTodayList.Count,
            overdueList
                .Take(5)
                .Select(c => new BoardDueCardPreviewDto(
                    c.CardId,
                    c.CardKey,
                    c.Title,
                    c.ColumnTitle,
                    c.DueDate!.Value
                ))
                .ToList(),
            dueTodayList
                .Take(5)
                .Select(c => new BoardDueCardPreviewDto(
                    c.CardId,
                    c.CardKey,
                    c.Title,
                    c.ColumnTitle,
                    c.DueDate!.Value
                ))
                .ToList(),
            board.TimeZoneId
        );
    }

    private static BoardColumnDto MapColumn(BoardColumn col) =>
        new(
            col.Id,
            col.BoardId,
            col.Title,
            col.Position,
            col.Color,
            col.Icon,
            col.WipLimit,
            col.EnforceWipLimit,
            col.Stage,
            col.IsCollapsed,
            col.IsArchived,
            col.ArchivedAt
        );

    private static BoardSwimlaneDto MapSwimlane(BoardSwimlane lane) =>
        new(
            lane.Id,
            lane.BoardId,
            lane.Title,
            lane.Position,
            lane.Color,
            lane.IsCollapsed,
            lane.IsArchived,
            lane.ArchivedAt
        );

    private static BoardLabelDto MapLabel(BoardLabel label) =>
        new(label.Id, label.BoardId, label.Name, label.Color, label.Position);

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
