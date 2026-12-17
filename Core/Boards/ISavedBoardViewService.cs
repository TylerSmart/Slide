namespace App.Core.Boards;

public interface ISavedBoardViewService
{
    Task<IReadOnlyList<SavedBoardViewDto>> ListViewsAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<SavedBoardViewDto> CreateViewAsync(
        Guid userId,
        Guid boardId,
        CreateSavedBoardViewRequest request,
        CancellationToken cancellationToken = default
    );

    Task<SavedBoardViewDto> UpdateViewAsync(
        Guid userId,
        Guid boardId,
        Guid viewId,
        UpdateSavedBoardViewRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteViewAsync(
        Guid userId,
        Guid boardId,
        Guid viewId,
        CancellationToken cancellationToken = default
    );
}
