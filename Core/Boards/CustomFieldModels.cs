using System.ComponentModel.DataAnnotations;

namespace App.Core.Boards;

public sealed record BoardCustomFieldDto(
    Guid Id,
    Guid BoardId,
    string Name,
    CustomFieldType FieldType,
    IReadOnlyList<string> Options,
    bool ShowOnCardFace,
    string Position,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt
);

public sealed record CreateBoardCustomFieldRequest(
    [Required, MaxLength(80)] string Name,
    CustomFieldType FieldType,
    IReadOnlyList<string>? Options = null,
    bool ShowOnCardFace = false
);

public sealed record UpdateBoardCustomFieldRequest(
    [Required, MaxLength(80)] string Name,
    IReadOnlyList<string>? Options = null,
    bool ShowOnCardFace = false
);

public sealed record CardCustomFieldValueDto(
    Guid CustomFieldId,
    string? TextValue,
    decimal? NumberValue,
    DateTimeOffset? DateValue,
    bool? BoolValue
);

public sealed record SetCardCustomFieldValueItem(
    [Required] Guid CustomFieldId,
    [MaxLength(2000)] string? TextValue = null,
    decimal? NumberValue = null,
    DateTimeOffset? DateValue = null,
    bool? BoolValue = null
);

public sealed record SetCardCustomFieldValuesRequest(
    [Required] IReadOnlyList<SetCardCustomFieldValueItem> Values
);
