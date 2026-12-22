using System.ComponentModel.DataAnnotations;
using App.Core.Automations;
using App.Core.Boards;

namespace App.Core.Templates;

public sealed record BoardTemplateColumnDef(
    [Required, MaxLength(120)] string Title,
    ColumnStage Stage = ColumnStage.Active,
    [MaxLength(32)] string? Color = null,
    [Range(1, 9999)] int? WipLimit = null,
    bool EnforceWipLimit = false
);

public sealed record BoardTemplateLabelDef(
    [Required, MaxLength(60)] string Name,
    [Required, MaxLength(32)] string Color
);

public sealed record BoardTemplateCustomFieldDef(
    [Required, MaxLength(80)] string Name,
    CustomFieldType FieldType,
    IReadOnlyList<string> Options,
    bool ShowOnCardFace = false
);

public sealed record BoardTemplateWorkItemTypeDef(
    [Required, MaxLength(80)] string Name,
    [MaxLength(64)] string Icon = "check_box",
    [MaxLength(32)] string Color = "#2563eb",
    int HierarchyLevel = 0,
    bool IsDefault = true
);

public sealed record BoardTemplateAutomationDef(
    [Required, MaxLength(120)] string Name,
    AutomationTriggerType TriggerType,
    ColumnStage? TriggerStage,
    AutomationActionType ActionType,
    CardPriority? ActionPriority = null,
    [MaxLength(500)] string? ActionMessage = null
);

public sealed record BoardTemplateDto(
    string TemplateKey,
    Guid? Id,
    bool IsBuiltIn,
    string Name,
    string? Description,
    string Icon,
    string AccentColor,
    BoardBackgroundType BackgroundType,
    CardDensity DefaultCardDensity,
    IReadOnlyList<BoardTemplateColumnDef> Columns,
    IReadOnlyList<BoardTemplateLabelDef> Labels,
    IReadOnlyList<BoardTemplateCustomFieldDef> CustomFields,
    DateTimeOffset? CreatedAt,
    BoardFeatureSettingsDto? FeatureSettings = null,
    IReadOnlyList<BoardTemplateWorkItemTypeDef>? WorkItemTypes = null,
    IReadOnlyList<BoardTemplateAutomationDef>? Automations = null
);

public sealed record SaveBoardAsTemplateRequest(
    [Required, MaxLength(100)] string Name,
    [MaxLength(500)] string? Description = null
);

public sealed record CreateBoardFromTemplateRequest(
    [Required, MaxLength(80)] string TemplateKey,
    [Required, MaxLength(160)] string Title,
    [MaxLength(10)] string? KeyPrefix = null,
    Guid? FolderId = null,
    [MaxLength(100)] string? TimeZoneId = null
);

public sealed record CardTemplateChecklistDef(
    [Required, MaxLength(160)] string Title,
    IReadOnlyList<string> Items
);

public sealed record CardTemplateDto(
    Guid Id,
    Guid BoardId,
    string Name,
    string TitlePattern,
    string? DescriptionMarkdown,
    CardPriority Priority,
    decimal? StoryPoints,
    string? CoverColor,
    IReadOnlyList<Guid> LabelIds,
    IReadOnlyList<CardTemplateChecklistDef> Checklists,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt
);

public sealed record CreateCardTemplateRequest(
    [Required, MaxLength(100)] string Name,
    [Required, MaxLength(300)] string TitlePattern,
    [MaxLength(20000)] string? DescriptionMarkdown = null,
    CardPriority Priority = CardPriority.None,
    [Range(0, 9999)] decimal? StoryPoints = null,
    [MaxLength(32)] string? CoverColor = null,
    IReadOnlyList<Guid>? LabelIds = null,
    IReadOnlyList<CardTemplateChecklistDef>? Checklists = null
);

public sealed record UpdateCardTemplateRequest(
    [Required, MaxLength(100)] string Name,
    [Required, MaxLength(300)] string TitlePattern,
    [MaxLength(20000)] string? DescriptionMarkdown = null,
    CardPriority Priority = CardPriority.None,
    [Range(0, 9999)] decimal? StoryPoints = null,
    [MaxLength(32)] string? CoverColor = null,
    IReadOnlyList<Guid>? LabelIds = null,
    IReadOnlyList<CardTemplateChecklistDef>? Checklists = null
);

public sealed record InstantiateCardTemplateRequest(
    [Required] Guid ColumnId,
    Guid? SwimlaneId = null,
    [MaxLength(300)] string? TitleOverride = null
);
