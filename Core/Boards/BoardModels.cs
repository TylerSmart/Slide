using System.ComponentModel.DataAnnotations;
using App.Core.Cards;

namespace App.Core.Boards;

public sealed record BoardFolderDto(
    Guid Id,
    string Name,
    string? Color,
    int SortOrder,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt
);

public sealed record CreateBoardFolderRequest(
    [Required, MaxLength(100)] string Name,
    [MaxLength(32)] string? Color = null,
    int? SortOrder = null
);

public sealed record UpdateBoardFolderRequest(
    [Required, MaxLength(100)] string Name,
    [MaxLength(32)] string? Color = null,
    int SortOrder = 0
);

public sealed record BoardMemberSummaryDto(
    Guid UserId,
    string Username,
    BoardRole Role,
    bool IsFavorite,
    Guid? FolderId
);

public sealed record BoardDueCardPreviewDto(
    Guid CardId,
    string CardKey,
    string Title,
    string ColumnTitle,
    DateTimeOffset DueDate
);

public sealed record BoardSummaryDto(
    Guid Id,
    string Title,
    string? Description,
    string KeyPrefix,
    string Icon,
    string AccentColor,
    BoardBackgroundType BackgroundType,
    string? BackgroundValue,
    CardDensity DefaultCardDensity,
    BoardRole Role,
    bool IsSharedWithMe,
    int MemberCount,
    bool IsFavorite,
    Guid? FolderId,
    bool IsArchived,
    DateTimeOffset? ArchivedAt,
    int ActiveCardCount,
    int OverdueCardCount,
    int ColumnCount,
    DateTimeOffset UpdatedAt,
    int SubBoardCount = 1,
    BoardFeatureSettingsDto? FeatureSettings = null,
    int DueTodayCardCount = 0,
    IReadOnlyList<BoardDueCardPreviewDto>? OverdueCards = null,
    IReadOnlyList<BoardDueCardPreviewDto>? DueTodayCards = null,
    string? TimeZoneId = null
);

public sealed record BoardColumnDto(
    Guid Id,
    Guid BoardId,
    string Title,
    string Position,
    string? Color,
    string? Icon,
    int? WipLimit,
    bool EnforceWipLimit,
    ColumnStage Stage,
    bool IsCollapsed,
    bool IsArchived,
    DateTimeOffset? ArchivedAt
);

public sealed record BoardSwimlaneDto(
    Guid Id,
    Guid BoardId,
    string Title,
    string Position,
    string? Color,
    bool IsCollapsed,
    bool IsArchived,
    DateTimeOffset? ArchivedAt
);

public sealed record BoardLabelDto(
    Guid Id,
    Guid BoardId,
    string Name,
    string Color,
    int Position = 0
);

public sealed record BoardDetailDto(
    Guid Id,
    string Title,
    string? Description,
    string KeyPrefix,
    string Icon,
    string AccentColor,
    BoardBackgroundType BackgroundType,
    string? BackgroundValue,
    CardDensity DefaultCardDensity,
    BoardRole Role,
    bool IsFavorite,
    Guid? FolderId,
    bool IsArchived,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt,
    IReadOnlyList<BoardMemberSummaryDto> Members,
    IReadOnlyList<BoardColumnDto> Columns,
    IReadOnlyList<BoardSwimlaneDto> Swimlanes,
    IReadOnlyList<BoardLabelDto> Labels,
    IReadOnlyList<CardSummaryDto> Cards,
    IReadOnlyList<BoardCustomFieldDto> CustomFields,
    IReadOnlyList<SavedBoardViewDto> SavedViews,
    IReadOnlyList<WorkItemTypeDto>? WorkItemTypes = null,
    IReadOnlyList<ProjectBoardDto>? ProjectBoards = null,
    BoardFeatureSettingsDto? FeatureSettings = null,
    IReadOnlyDictionary<Guid, int>? ColumnCardCounts = null,
    IReadOnlyDictionary<Guid, int>? HiddenDoneColumnCardCounts = null,
    string? TimeZoneId = null,
    IReadOnlyList<BoardDependencyEdgeDto>? DependencyEdges = null
);

public sealed record BoardDependencyEdgeDto(Guid LinkId, Guid SourceCardId, Guid TargetCardId);

public sealed record FocusCardPreviewDto(
    Guid CardId,
    Guid BoardId,
    string BoardTitle,
    string BoardAccentColor,
    string CardKey,
    string Title,
    CardPriority Priority,
    DateTimeOffset? DueDate,
    string ColumnTitle,
    bool IsOverdue
);

public sealed record BoardHubSummaryDto(
    IReadOnlyList<BoardFolderDto> Folders,
    IReadOnlyList<BoardSummaryDto> Boards,
    IReadOnlyList<FocusCardPreviewDto> FocusCards
);

public sealed record CreateBoardRequest(
    [Required, MaxLength(160)] string Title,
    [MaxLength(2000)] string? Description = null,
    [MaxLength(10)] string? KeyPrefix = null,
    [MaxLength(64)] string? Icon = null,
    [MaxLength(32)] string? AccentColor = null,
    BoardBackgroundType BackgroundType = BoardBackgroundType.Default,
    [MaxLength(500)] string? BackgroundValue = null,
    CardDensity DefaultCardDensity = CardDensity.Comfortable,
    Guid? FolderId = null,
    bool CreateDefaultColumns = true,
    BoardFeatureSettingsDto? FeatureSettings = null,
    [MaxLength(100)] string? TimeZoneId = null
);

public sealed record UpdateBoardRequest(
    [Required, MaxLength(160)] string Title,
    [MaxLength(2000)] string? Description = null,
    [MaxLength(10)] string? KeyPrefix = null,
    [MaxLength(64)] string? Icon = null,
    [MaxLength(32)] string? AccentColor = null,
    BoardBackgroundType BackgroundType = BoardBackgroundType.Default,
    [MaxLength(500)] string? BackgroundValue = null,
    CardDensity DefaultCardDensity = CardDensity.Comfortable,
    BoardFeatureSettingsDto? FeatureSettings = null,
    [MaxLength(100)] string? TimeZoneId = null
);

public sealed record UpdateBoardMembershipPreferencesRequest(
    bool? IsFavorite = null,
    Guid? FolderId = null,
    bool ClearFolder = false
);

public sealed record CreateBoardColumnRequest(
    [Required, MaxLength(120)] string Title,
    ColumnStage Stage = ColumnStage.Active,
    [MaxLength(32)] string? Color = null,
    [MaxLength(64)] string? Icon = null,
    [Range(1, 9999)] int? WipLimit = null,
    bool EnforceWipLimit = false
);

public sealed record UpdateBoardColumnRequest(
    [Required, MaxLength(120)] string Title,
    ColumnStage Stage = ColumnStage.Active,
    [MaxLength(32)] string? Color = null,
    [MaxLength(64)] string? Icon = null,
    [Range(1, 9999)] int? WipLimit = null,
    bool EnforceWipLimit = false,
    bool IsCollapsed = false
);

public sealed record MoveBoardColumnRequest(
    Guid? BeforeColumnId = null,
    Guid? AfterColumnId = null
);

public sealed record CreateBoardSwimlaneRequest(
    [Required, MaxLength(120)] string Title,
    [MaxLength(32)] string? Color = null
);

public sealed record UpdateBoardSwimlaneRequest(
    [Required, MaxLength(120)] string Title,
    [MaxLength(32)] string? Color = null,
    bool IsCollapsed = false
);

public sealed record MoveBoardSwimlaneRequest(
    Guid? BeforeSwimlaneId = null,
    Guid? AfterSwimlaneId = null
);

public sealed record CreateBoardLabelRequest(
    [Required, MaxLength(60)] string Name,
    [Required, MaxLength(32)] string Color
);

public sealed record UpdateBoardLabelRequest(
    [Required, MaxLength(60)] string Name,
    [Required, MaxLength(32)] string Color
);

public sealed record ReorderBoardLabelsRequest([Required] IReadOnlyList<Guid> LabelIds);
