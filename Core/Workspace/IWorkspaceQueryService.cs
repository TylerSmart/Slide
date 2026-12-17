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

    Task<MyFocusResponseDto> GetMyFocusAsync(
        Guid userId,
        int timezoneOffsetMinutes = 0,
        CancellationToken cancellationToken = default
    );
}
