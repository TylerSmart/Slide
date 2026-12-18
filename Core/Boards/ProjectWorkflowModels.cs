using System.ComponentModel.DataAnnotations;

namespace App.Core.Boards;

public sealed record WorkItemTypeDto(
    Guid Id,
    Guid BoardId,
    string Name,
    string Icon,
    string Color,
    string? Description,
    int HierarchyLevel,
    bool IsDefault,
    string Position,
    IReadOnlyList<Guid> AllowedStatusIds
);

public sealed record CreateWorkItemTypeRequest(
    [Required, MaxLength(80)] string Name,
    [MaxLength(64)] string Icon = "check_box",
    [MaxLength(32)] string Color = "#2563eb",
    [MaxLength(500)] string? Description = null,
    [Range(0, 2)] int HierarchyLevel = 0,
    IReadOnlyList<Guid>? AllowedStatusIds = null
);

public sealed record UpdateWorkItemTypeRequest(
    [Required, MaxLength(80)] string Name,
    [MaxLength(64)] string Icon = "check_box",
    [MaxLength(32)] string Color = "#2563eb",
    [MaxLength(500)] string? Description = null,
    [Range(0, 2)] int HierarchyLevel = 0,
    bool IsDefault = false,
    IReadOnlyList<Guid>? AllowedStatusIds = null
);

public sealed record ProjectBoardColumnDto(
    Guid Id,
    Guid ProjectBoardId,
    string Title,
    string Position,
    int? WipLimit,
    bool EnforceWipLimit,
    bool IsCollapsed,
    IReadOnlyList<Guid> MappedStatusIds
);

public sealed record ProjectBoardColumnInput(
    [Required, MaxLength(120)] string Title,
    [Required] IReadOnlyList<Guid> MappedStatusIds,
    [Range(1, 9999)] int? WipLimit = null,
    bool EnforceWipLimit = false,
    bool IsCollapsed = false
);

public sealed record ProjectBoardDto(
    Guid Id,
    Guid BoardId,
    string Name,
    string? Description,
    string Icon,
    bool IsDefault,
    string Position,
    IReadOnlyList<Guid> FilteredWorkItemTypeIds,
    IReadOnlyList<ProjectBoardColumnDto> Columns
);

public sealed record CreateProjectBoardRequest(
    [Required, MaxLength(120)] string Name,
    [MaxLength(500)] string? Description = null,
    [MaxLength(64)] string Icon = "view_kanban",
    IReadOnlyList<Guid>? FilteredWorkItemTypeIds = null,
    IReadOnlyList<ProjectBoardColumnInput>? Columns = null
);

public sealed record UpdateProjectBoardRequest(
    [Required, MaxLength(120)] string Name,
    [MaxLength(500)] string? Description = null,
    [MaxLength(64)] string Icon = "view_kanban",
    IReadOnlyList<Guid>? FilteredWorkItemTypeIds = null,
    IReadOnlyList<ProjectBoardColumnInput>? Columns = null
);
