namespace App.Core.Cards;

public interface ICardService
{
    Task<CardDetailDto> GetCardAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken = default
    );

    Task<CardDetailDto> GetCardByKeyAsync(
        Guid userId,
        Guid boardId,
        string cardKey,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<CardSummaryDto>> ListArchivedCardsAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<ArchivedCardsPageDto> ListArchivedCardsPageAsync(
        Guid userId,
        Guid boardId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default
    );

    Task<CardActivitiesPageDto> ListCardActivitiesPageAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default
    );

    Task<ColumnCardsPageDto> ListColumnCardsPageAsync(
        Guid userId,
        Guid boardId,
        IReadOnlyList<Guid> columnIds,
        int skip = 0,
        int take = 20,
        CancellationToken cancellationToken = default
    );

    Task<ColumnCardsPageDto> ListColumnCardsPageAsync(
        Guid userId,
        Guid boardId,
        IReadOnlyList<Guid> columnIds,
        int skip,
        int take,
        string? sortBy,
        string? sortDir,
        CancellationToken cancellationToken = default
    );

    Task<ColumnCardsPageDto> ListColumnCardsPageAsync(
        Guid userId,
        Guid boardId,
        IReadOnlyList<Guid> columnIds,
        int skip,
        int take,
        string? sortBy,
        string? sortDir,
        bool excludeExpiredDone,
        CancellationToken cancellationToken = default
    );

    Task<ApplyBoardSortOrderResultDto> ApplyBoardSortOrderAsync(
        Guid userId,
        Guid boardId,
        ApplyBoardSortOrderRequest request,
        CancellationToken cancellationToken = default
    );

    Task<CardDetailDto> CreateCardAsync(
        Guid userId,
        Guid boardId,
        CreateCardRequest request,
        CancellationToken cancellationToken = default
    );

    Task<CardDetailDto> UpdateCardAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        UpdateCardRequest request,
        CancellationToken cancellationToken = default
    );

    Task<CardSummaryDto> MoveCardAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        MoveCardRequest request,
        CancellationToken cancellationToken = default
    );

    Task<CardSummaryDto> ArchiveCardAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken = default
    );

    Task<CardDetailDto> SetCardFlagAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        SetCardFlagRequest request,
        CancellationToken cancellationToken = default
    );

    Task<CardSummaryDto> RestoreCardAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken = default
    );

    Task DeleteCardPermanentlyAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken = default
    );

    Task<CardChecklistDto> CreateChecklistAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CreateChecklistRequest request,
        CancellationToken cancellationToken = default
    );

    Task<CardChecklistDto> UpdateChecklistAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        UpdateChecklistRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteChecklistAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        CancellationToken cancellationToken = default
    );

    Task<CardChecklistItemDto> CreateChecklistItemAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        CreateChecklistItemRequest request,
        CancellationToken cancellationToken = default
    );

    Task<CardChecklistItemDto> UpdateChecklistItemAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        Guid itemId,
        UpdateChecklistItemRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteChecklistItemAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid checklistId,
        Guid itemId,
        CancellationToken cancellationToken = default
    );

    Task<CardCommentDto> CreateCommentAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CreateCommentRequest request,
        CancellationToken cancellationToken = default
    );

    Task<CardCommentDto> UpdateCommentAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid commentId,
        UpdateCommentRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteCommentAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid commentId,
        CancellationToken cancellationToken = default
    );

    Task<BulkCardActionResultDto> BulkActionAsync(
        Guid userId,
        Guid boardId,
        BulkCardActionRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BulkCardActionResultDto> BulkEditCardsAsync(
        Guid userId,
        Guid boardId,
        BulkEditCardsRequest request,
        CancellationToken cancellationToken = default
    );

    Task<CardDetailDto> RequeueCardNowAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken = default
    );

    Task<int> ProcessDueCardRequeuesAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    );
}
