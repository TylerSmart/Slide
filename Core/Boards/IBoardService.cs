namespace App.Core.Boards;

public interface IBoardService
{
    Task<BoardHubSummaryDto> GetHubAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    );

    Task<BoardHubSummaryDto> GetHubAsync(
        Guid userId,
        int timezoneOffsetMinutes,
        CancellationToken cancellationToken = default
    );

    Task<BoardFolderDto> CreateFolderAsync(
        Guid userId,
        CreateBoardFolderRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardFolderDto> UpdateFolderAsync(
        Guid userId,
        Guid folderId,
        UpdateBoardFolderRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteFolderAsync(
        Guid userId,
        Guid folderId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<BoardSummaryDto>> ListBoardsAsync(
        Guid userId,
        bool includeArchived = false,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<BoardSummaryDto>> ListBoardsAsync(
        Guid userId,
        bool includeArchived,
        int timezoneOffsetMinutes,
        CancellationToken cancellationToken = default
    );

    Task<BoardDetailDto> GetBoardAsync(
        Guid userId,
        Guid boardId,
        bool includeArchivedCards = false,
        CancellationToken cancellationToken = default
    );

    Task<BoardDetailDto> GetBoardAsync(
        Guid userId,
        Guid boardId,
        bool includeArchivedCards,
        bool applyStageCardLimit,
        int? stageCardLimitOverride = null,
        CancellationToken cancellationToken = default
    );

    Task<BoardDetailDto> GetBoardAsync(
        Guid userId,
        Guid boardId,
        bool includeArchivedCards,
        bool applyStageCardLimit,
        int? stageCardLimitOverride,
        string? sortBy,
        string? sortDir,
        CancellationToken cancellationToken = default
    );

    Task<BoardDetailDto> CreateBoardAsync(
        Guid userId,
        CreateBoardRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardSummaryDto> UpdateBoardAsync(
        Guid userId,
        Guid boardId,
        UpdateBoardRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardSummaryDto> UpdateBoardPreferencesAsync(
        Guid userId,
        Guid boardId,
        UpdateBoardMembershipPreferencesRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardSummaryDto> ArchiveBoardAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<BoardSummaryDto> RestoreBoardAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task DeleteBoardPermanentlyAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<BoardColumnDto> CreateColumnAsync(
        Guid userId,
        Guid boardId,
        CreateBoardColumnRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardColumnDto> UpdateColumnAsync(
        Guid userId,
        Guid boardId,
        Guid columnId,
        UpdateBoardColumnRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardColumnDto> MoveColumnAsync(
        Guid userId,
        Guid boardId,
        Guid columnId,
        MoveBoardColumnRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardColumnDto> ArchiveColumnAsync(
        Guid userId,
        Guid boardId,
        Guid columnId,
        CancellationToken cancellationToken = default
    );

    Task<BoardColumnDto> RestoreColumnAsync(
        Guid userId,
        Guid boardId,
        Guid columnId,
        CancellationToken cancellationToken = default
    );

    Task DeleteColumnPermanentlyAsync(
        Guid userId,
        Guid boardId,
        Guid columnId,
        CancellationToken cancellationToken = default
    );

    Task<BoardSwimlaneDto> CreateSwimlaneAsync(
        Guid userId,
        Guid boardId,
        CreateBoardSwimlaneRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardSwimlaneDto> UpdateSwimlaneAsync(
        Guid userId,
        Guid boardId,
        Guid swimlaneId,
        UpdateBoardSwimlaneRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardSwimlaneDto> MoveSwimlaneAsync(
        Guid userId,
        Guid boardId,
        Guid swimlaneId,
        MoveBoardSwimlaneRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardSwimlaneDto> ArchiveSwimlaneAsync(
        Guid userId,
        Guid boardId,
        Guid swimlaneId,
        CancellationToken cancellationToken = default
    );

    Task<BoardSwimlaneDto> RestoreSwimlaneAsync(
        Guid userId,
        Guid boardId,
        Guid swimlaneId,
        CancellationToken cancellationToken = default
    );

    Task DeleteSwimlanePermanentlyAsync(
        Guid userId,
        Guid boardId,
        Guid swimlaneId,
        CancellationToken cancellationToken = default
    );

    Task<BoardLabelDto> CreateLabelAsync(
        Guid userId,
        Guid boardId,
        CreateBoardLabelRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardLabelDto> UpdateLabelAsync(
        Guid userId,
        Guid boardId,
        Guid labelId,
        UpdateBoardLabelRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteLabelAsync(
        Guid userId,
        Guid boardId,
        Guid labelId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<BoardLabelDto>> ReorderLabelsAsync(
        Guid userId,
        Guid boardId,
        ReorderBoardLabelsRequest request,
        CancellationToken cancellationToken = default
    );
}
