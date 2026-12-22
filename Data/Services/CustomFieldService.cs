using System.Text.Json;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Ordering;
using App.Core.Realtime;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class CustomFieldService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier
) : ICustomFieldService
{
    public async Task<IReadOnlyList<BoardCustomFieldDto>> ListFieldsAsync(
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

        var fields = await dbContext
            .BoardCustomFields.AsNoTracking()
            .Where(f => f.BoardId == boardId)
            .ToListAsync(cancellationToken);

        return fields.OrderBy(f => f.Position, StringComparer.Ordinal).Select(MapField).ToList();
    }

    public async Task<BoardCustomFieldDto> CreateFieldAsync(
        Guid userId,
        Guid boardId,
        CreateBoardCustomFieldRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Custom field name cannot be empty.",
                "Invalid field name"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: true,
            cancellationToken
        );

        var trimmedName = request.Name.Trim();
        var duplicate = await dbContext.BoardCustomFields.AnyAsync(
            f => f.BoardId == boardId && f.Name.ToLower() == trimmedName.ToLower(),
            cancellationToken
        );
        if (duplicate)
        {
            throw new DomainValidationException(
                $"A custom field named '{trimmedName}' already exists on this board.",
                "Duplicate field name"
            );
        }

        var normalizedOptions = ValidateAndNormalizeOptions(request.FieldType, request.Options);
        var lastPosition = (
            await dbContext
                .BoardCustomFields.AsNoTracking()
                .Where(f => f.BoardId == boardId)
                .Select(f => f.Position)
                .ToListAsync(cancellationToken)
        )
            .OrderBy(p => p, StringComparer.Ordinal)
            .LastOrDefault();

        var field = new BoardCustomField
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Name = trimmedName,
            FieldType = request.FieldType,
            OptionsJson = JsonSerializer.Serialize(normalizedOptions),
            ShowOnCardFace = request.ShowOnCardFace,
            Position = FractionalIndex.GenerateKeyBetween(lastPosition, null),
        };

        dbContext.BoardCustomFields.Add(field);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            field.Id,
            userId,
            includePublicShare: true,
            detail: $"Added field {field.Name}",
            cancellationToken
        );

        return MapField(field);
    }

    public async Task<BoardCustomFieldDto> UpdateFieldAsync(
        Guid userId,
        Guid boardId,
        Guid fieldId,
        UpdateBoardCustomFieldRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException(
                "Custom field name cannot be empty.",
                "Invalid field name"
            );
        }

        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: true,
            cancellationToken
        );

        var field =
            await dbContext.BoardCustomFields.FirstOrDefaultAsync(
                f => f.Id == fieldId && f.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Custom field '{fieldId}' was not found.");

        var trimmedName = request.Name.Trim();
        var duplicate = await dbContext.BoardCustomFields.AnyAsync(
            f =>
                f.BoardId == boardId
                && f.Id != fieldId
                && f.Name.ToLower() == trimmedName.ToLower(),
            cancellationToken
        );
        if (duplicate)
        {
            throw new DomainValidationException(
                $"A custom field named '{trimmedName}' already exists on this board.",
                "Duplicate field name"
            );
        }

        var normalizedOptions = ValidateAndNormalizeOptions(field.FieldType, request.Options);

        field.Name = trimmedName;
        field.OptionsJson = JsonSerializer.Serialize(normalizedOptions);
        field.ShowOnCardFace = request.ShowOnCardFace;

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            field.Id,
            userId,
            includePublicShare: true,
            detail: $"Updated field {field.Name}",
            cancellationToken
        );

        return MapField(field);
    }

    public async Task DeleteFieldAsync(
        Guid userId,
        Guid boardId,
        Guid fieldId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: true,
            cancellationToken
        );

        var field =
            await dbContext.BoardCustomFields.FirstOrDefaultAsync(
                f => f.Id == fieldId && f.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Custom field '{fieldId}' was not found.");

        var values = await dbContext
            .CardCustomFieldValues.Where(v => v.BoardId == boardId && v.CustomFieldId == fieldId)
            .ToListAsync(cancellationToken);
        dbContext.CardCustomFieldValues.RemoveRange(values);
        dbContext.BoardCustomFields.Remove(field);

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            fieldId,
            userId,
            includePublicShare: true,
            detail: $"Deleted field {field.Name}",
            cancellationToken
        );
    }

    public async Task<IReadOnlyList<CardCustomFieldValueDto>> SetCardValuesAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        SetCardCustomFieldValuesRequest request,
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

        var card =
            await dbContext
                .Cards.Include(c => c.CustomFieldValues)
                .FirstOrDefaultAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        if (request.Values is null)
        {
            throw new DomainValidationException(
                "Custom field values collection cannot be null.",
                "Invalid values"
            );
        }

        var fieldsById = await dbContext
            .BoardCustomFields.AsNoTracking()
            .Where(f => f.BoardId == boardId)
            .ToDictionaryAsync(f => f.Id, cancellationToken);

        var existingByFieldId = card.CustomFieldValues.ToDictionary(v => v.CustomFieldId);
        var changes = new List<string>();
        var structuredChanges = new List<CardActivityChangeDto>();

        foreach (var item in request.Values)
        {
            if (!fieldsById.TryGetValue(item.CustomFieldId, out var fieldDef))
            {
                throw new DomainValidationException(
                    $"Custom field '{item.CustomFieldId}' does not belong to this board.",
                    "Invalid custom field"
                );
            }

            existingByFieldId.TryGetValue(item.CustomFieldId, out var existing);
            var oldDisplay = existing is null
                ? null
                : CardActivityChangeFormatter.FormatCustomFieldValue(
                    fieldDef.FieldType,
                    existing.TextValue,
                    existing.NumberValue,
                    existing.DateValue,
                    existing.BoolValue
                );

            var normalized = ValidateAndNormalizeValue(fieldDef, item);
            var newDisplay = normalized is null
                ? null
                : CardActivityChangeFormatter.FormatCustomFieldValue(
                    fieldDef.FieldType,
                    normalized.Value.TextValue,
                    normalized.Value.NumberValue,
                    normalized.Value.DateValue,
                    normalized.Value.BoolValue
                );

            var change = CardActivityChangeFormatter.FormatOptionalTextChange(
                fieldDef.Name,
                oldDisplay,
                newDisplay
            );
            if (!string.IsNullOrWhiteSpace(change))
            {
                changes.Add(change);
            }

            if (
                CardActivityChangeFormatter.CreateOptionalTextChange(
                    fieldDef.Name,
                    oldDisplay,
                    newDisplay
                ) is
                { } structuredChange
            )
            {
                structuredChanges.Add(structuredChange);
            }

            if (normalized is null)
            {
                if (existing is not null)
                {
                    dbContext.CardCustomFieldValues.Remove(existing);
                    existingByFieldId.Remove(item.CustomFieldId);
                }

                continue;
            }

            if (existing is null)
            {
                var entity = new CardCustomFieldValue
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    CardId = cardId,
                    CustomFieldId = fieldDef.Id,
                    TextValue = normalized.Value.TextValue,
                    NumberValue = normalized.Value.NumberValue,
                    DateValue = normalized.Value.DateValue,
                    BoolValue = normalized.Value.BoolValue,
                };
                dbContext.CardCustomFieldValues.Add(entity);
                existingByFieldId[fieldDef.Id] = entity;
            }
            else
            {
                existing.TextValue = normalized.Value.TextValue;
                existing.NumberValue = normalized.Value.NumberValue;
                existing.DateValue = normalized.Value.DateValue;
                existing.BoolValue = normalized.Value.BoolValue;
            }
        }

        var activitySummary = CardActivityChangeFormatter.BuildSummary(changes);
        if (!string.IsNullOrEmpty(activitySummary))
        {
            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    CardId = cardId,
                    ActorUserId = userId,
                    EventType = CardActivityType.CustomFieldUpdated,
                    Summary = activitySummary,
                    ChangesJson = CardActivityChangeFormatter.SerializeChanges(structuredChanges),
                    OccurredAt = DateTimeOffset.UtcNow,
                }
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardUpdated,
            cardId,
            userId,
            includePublicShare: true,
            detail: card.CardKey,
            cancellationToken
        );

        return existingByFieldId
            .Values.OrderBy(v => v.CustomFieldId)
            .Select(v => new CardCustomFieldValueDto(
                v.CustomFieldId,
                v.TextValue,
                v.NumberValue,
                v.DateValue,
                v.BoolValue
            ))
            .ToList();
    }

    private static IReadOnlyList<string> ValidateAndNormalizeOptions(
        CustomFieldType fieldType,
        IReadOnlyList<string>? options
    )
    {
        if (fieldType != CustomFieldType.Dropdown)
        {
            return [];
        }

        var cleaned = (options ?? [])
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Select(o => o.Trim())
            .Where(o => o.Length <= 80)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (cleaned.Count == 0)
        {
            throw new DomainValidationException(
                "Dropdown custom fields require at least one non-empty option.",
                "Missing dropdown options"
            );
        }

        if (cleaned.Count > 50)
        {
            throw new DomainValidationException(
                "Dropdown custom fields support at most 50 options.",
                "Too many options"
            );
        }

        return cleaned;
    }

    internal static (
        string? TextValue,
        decimal? NumberValue,
        DateTimeOffset? DateValue,
        bool? BoolValue
    )? ValidateAndNormalizeValue(BoardCustomField fieldDef, SetCardCustomFieldValueItem item)
    {
        switch (fieldDef.FieldType)
        {
            case CustomFieldType.Text:
            {
                var trimmed = string.IsNullOrWhiteSpace(item.TextValue)
                    ? null
                    : item.TextValue.Trim();
                return trimmed is null ? null : (trimmed, null, null, null);
            }
            case CustomFieldType.Number:
                return item.NumberValue.HasValue
                    ? (null, item.NumberValue.Value, null, null)
                    : null;
            case CustomFieldType.Dropdown:
            {
                var trimmed = string.IsNullOrWhiteSpace(item.TextValue)
                    ? null
                    : item.TextValue.Trim();
                if (trimmed is null)
                {
                    return null;
                }

                var allowed = KanbanAccessHelper.DeserializeFieldOptions(fieldDef.OptionsJson);
                var matched = allowed.FirstOrDefault(o =>
                    string.Equals(o, trimmed, StringComparison.OrdinalIgnoreCase)
                );
                if (matched is null)
                {
                    throw new DomainValidationException(
                        $"Value '{trimmed}' is not a valid option for '{fieldDef.Name}'.",
                        "Invalid dropdown option"
                    );
                }

                return (matched, null, null, null);
            }
            case CustomFieldType.Date:
                return item.DateValue.HasValue ? (null, null, item.DateValue.Value, null) : null;
            case CustomFieldType.Checkbox:
                return item.BoolValue.HasValue ? (null, null, null, item.BoolValue.Value) : null;
            case CustomFieldType.Url:
            {
                var trimmed = string.IsNullOrWhiteSpace(item.TextValue)
                    ? null
                    : item.TextValue.Trim();
                if (trimmed is null)
                {
                    return null;
                }

                if (
                    !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
                    || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                )
                {
                    throw new DomainValidationException(
                        $"Field '{fieldDef.Name}' must be a valid http:// or https:// URL.",
                        "Invalid URL"
                    );
                }

                return (trimmed, null, null, null);
            }
            default:
                throw new DomainValidationException(
                    $"Unsupported custom field type '{fieldDef.FieldType}'.",
                    "Unsupported custom field"
                );
        }
    }

    private static BoardCustomFieldDto MapField(BoardCustomField field) =>
        new(
            field.Id,
            field.BoardId,
            field.Name,
            field.FieldType,
            KanbanAccessHelper.DeserializeFieldOptions(field.OptionsJson),
            field.ShowOnCardFace,
            field.Position,
            field.CreatedAt,
            field.ModifiedAt
        );
}
