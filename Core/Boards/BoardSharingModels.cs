using System.ComponentModel.DataAnnotations;

namespace App.Core.Boards;

public sealed record BoardMemberDetailDto(
    Guid UserId,
    string Username,
    string? Email,
    BoardRole Role,
    bool IsOwnerCreator,
    DateTimeOffset JoinedAt
);

public sealed record AddBoardMemberRequest(
    [Required, MaxLength(256)] string Identifier,
    BoardRole Role = BoardRole.Editor
);

public sealed record UpdateBoardMemberRoleRequest(BoardRole Role);

public sealed record BoardShareLinkDto(
    Guid Id,
    Guid BoardId,
    string Token,
    bool IsActive,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt
);

public sealed record UpsertBoardShareLinkRequest(
    bool IsActive = true,
    DateTimeOffset? ExpiresAt = null
);

public sealed record PublicColumnDto(
    Guid Id,
    string Title,
    string Position,
    string? Color,
    string? Icon,
    int? WipLimit,
    bool EnforceWipLimit,
    ColumnStage Stage,
    bool IsCollapsed
);

public sealed record PublicSwimlaneDto(
    Guid Id,
    string Title,
    string Position,
    string? Color,
    bool IsCollapsed
);

public sealed record PublicLabelDto(Guid Id, string Name, string Color);

public sealed record PublicCardSummaryDto(
    Guid Id,
    Guid ColumnId,
    Guid? SwimlaneId,
    int CardNumber,
    string CardKey,
    string Title,
    string? DescriptionMarkdown,
    string Position,
    CardPriority Priority,
    DateTimeOffset? StartDate,
    DateTimeOffset? DueDate,
    DateTimeOffset? CompletedAt,
    decimal? StoryPoints,
    string? CoverColor,
    Guid? CoverAttachmentId,
    IReadOnlyList<Guid> LabelIds,
    IReadOnlyList<string> AssigneeUsernames,
    int ChecklistItemCount,
    int CompletedChecklistItemCount,
    int AttachmentCount,
    int LinkCount,
    bool IsBlocked,
    int ActiveBlockerCount,
    DateTimeOffset? CreatedAt = null,
    DateTimeOffset? ColumnEnteredAt = null
);

public sealed record PublicBoardDto(
    Guid Id,
    string Title,
    string? Description,
    string KeyPrefix,
    string Icon,
    string AccentColor,
    BoardBackgroundType BackgroundType,
    string? BackgroundValue,
    CardDensity DefaultCardDensity,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<PublicColumnDto> Columns,
    IReadOnlyList<PublicSwimlaneDto> Swimlanes,
    IReadOnlyList<PublicLabelDto> Labels,
    IReadOnlyList<PublicCardSummaryDto> Cards
);
