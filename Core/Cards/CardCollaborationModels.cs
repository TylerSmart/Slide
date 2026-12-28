using System.ComponentModel.DataAnnotations;
using App.Core.Boards;

namespace App.Core.Cards;

public sealed record CardAttachmentDto(
    Guid Id,
    Guid CardId,
    Guid BoardId,
    Guid UploadedByUserId,
    string UploadedByUsername,
    string OriginalFileName,
    string ContentType,
    long ByteSize,
    bool IsImage,
    bool HasThumbnail,
    bool IsCover,
    DateTimeOffset CreatedAt
);

public sealed record CardAttachmentStreamDto(
    string FileName,
    string ContentType,
    long ByteSize,
    Stream Content
);

public sealed record CardLinkViewDto(
    Guid Id,
    Guid OtherCardId,
    string OtherCardKey,
    string OtherCardTitle,
    ColumnStage OtherCardStage,
    bool OtherCardIsArchived,
    CardLinkDirection Direction,
    DateTimeOffset CreatedAt,
    Guid? OtherBoardId = null,
    string? OtherBoardTitle = null,
    bool IsRestricted = false
);

public sealed record CreateCardLinkRequest(
    [Required] Guid TargetCardId,
    CardLinkDirection Direction = CardLinkDirection.Blocks
);
