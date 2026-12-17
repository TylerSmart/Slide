namespace App.Core.Cards;

public interface ICardCollaborationService
{
    Task<CardAttachmentDto> UploadAttachmentAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        string originalFileName,
        string? contentType,
        Stream content,
        CancellationToken cancellationToken = default
    );

    Task<CardAttachmentStreamDto> DownloadAttachmentAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
        CancellationToken cancellationToken = default
    );

    Task<CardAttachmentStreamDto> GetAttachmentThumbnailAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
        CancellationToken cancellationToken = default
    );

    Task<CardAttachmentStreamDto> GetPublicCoverThumbnailAsync(
        string shareToken,
        Guid cardId,
        Guid attachmentId,
        CancellationToken cancellationToken = default
    );

    Task<CardSummaryDto> SetCardCoverAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
        CancellationToken cancellationToken = default
    );

    Task<CardSummaryDto> ClearCardCoverAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken = default
    );

    Task DeleteAttachmentAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
        CancellationToken cancellationToken = default
    );

    Task<CardLinkViewDto> CreateLinkAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CreateCardLinkRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteLinkAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid linkId,
        CancellationToken cancellationToken = default
    );
}
