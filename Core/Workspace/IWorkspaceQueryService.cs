namespace App.Core.Workspace;

public interface IWorkspaceQueryService
{
    Task<GlobalSearchResultDto> SearchAsync(
        Guid userId,
        string? query,
        Guid? boardId = null,
        int limit = 30,
        CancellationToken cancellationToken = default
    );

    Task<GlobalSearchResultDto> SearchAsync(
        Guid userId,
        string? query,
        Guid? boardId,
        SearchCardsFilter? filter,
        int skip = 0,
        int limit = 30,
        CancellationToken cancellationToken = default
    ) => SearchAsync(userId, query, boardId, limit, cancellationToken);

    Task<MyFocusResponseDto> GetMyFocusAsync(
        Guid userId,
        int timezoneOffsetMinutes = 0,
        CancellationToken cancellationToken = default
    );

    Task<MyFocusResponseDto> PinFocusCardAsync(
        Guid userId,
        PinFocusCardRequest request,
        CancellationToken cancellationToken = default
    );

    Task<MyFocusResponseDto> UnpinFocusCardAsync(
        Guid userId,
        Guid cardId,
        int timezoneOffsetMinutes = 0,
        CancellationToken cancellationToken = default
    );

    Task<MyFocusResponseDto> ReorderFocusPinsAsync(
        Guid userId,
        ReorderFocusPinsRequest request,
        CancellationToken cancellationToken = default
    );
}
