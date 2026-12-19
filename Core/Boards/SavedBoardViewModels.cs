using System.ComponentModel.DataAnnotations;

namespace App.Core.Boards;

public sealed record SavedBoardViewDto(
    Guid Id,
    Guid BoardId,
    Guid CreatedByUserId,
    string CreatedByUsername,
    string Name,
    string ViewMode,
    string FilterJson,
    bool IsShared,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt,
    bool IsDefault = false
);

public sealed record CreateSavedBoardViewRequest(
    [Required, MaxLength(100)] string Name,
    [Required, MaxLength(24)] string ViewMode,
    [Required, MaxLength(4000)] string FilterJson,
    bool IsShared = false,
    bool IsDefault = false
);

public sealed record UpdateSavedBoardViewRequest(
    [Required, MaxLength(100)] string Name,
    [Required, MaxLength(24)] string ViewMode,
    [Required, MaxLength(4000)] string FilterJson,
    bool IsShared = false,
    bool IsDefault = false
);
