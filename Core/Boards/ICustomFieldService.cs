namespace App.Core.Boards;

public interface ICustomFieldService
{
    Task<IReadOnlyList<BoardCustomFieldDto>> ListFieldsAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<BoardCustomFieldDto> CreateFieldAsync(
        Guid userId,
        Guid boardId,
        CreateBoardCustomFieldRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardCustomFieldDto> UpdateFieldAsync(
        Guid userId,
        Guid boardId,
        Guid fieldId,
        UpdateBoardCustomFieldRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteFieldAsync(
        Guid userId,
        Guid boardId,
        Guid fieldId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<CardCustomFieldValueDto>> SetCardValuesAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        SetCardCustomFieldValuesRequest request,
        CancellationToken cancellationToken = default
    );
}
