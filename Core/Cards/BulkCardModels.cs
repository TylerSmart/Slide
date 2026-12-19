using System.ComponentModel.DataAnnotations;
using App.Core.Boards;

namespace App.Core.Cards;

public sealed record BulkCardActionRequest(
    [Required] IReadOnlyList<Guid> CardIds,
    BulkCardActionType Action,
    Guid? TargetColumnId = null,
    Guid? TargetSwimlaneId = null,
    CardPriority? Priority = null,
    Guid? LabelId = null,
    Guid? AssigneeUserId = null,
    [MaxLength(80)] string? Resolution = null,
    [MaxLength(10000)] string? ClosingCommentMarkdown = null,
    DateTimeOffset? DueDate = null
);

public sealed record BulkCardActionResultDto(
    int AffectedCount,
    IReadOnlyList<Guid> AffectedCardIds
);
