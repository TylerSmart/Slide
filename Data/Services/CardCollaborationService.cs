using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Core.Realtime;
using App.Core.Storage;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class CardCollaborationService(
    AppDbContext dbContext,
    IFileStorageService fileStorage,
    IBoardRealtimeNotifier realtimeNotifier
) : ICardCollaborationService
{
    public async Task<CardAttachmentDto> UploadAttachmentAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        string originalFileName,
        string? contentType,
        Stream content,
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
            await dbContext.Cards.FirstOrDefaultAsync(
                c => c.Id == cardId && c.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        var user =
            await dbContext
                .Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        var cleanFileName = SanitizeDisplayFileName(originalFileName);
        var attachmentId = Guid.NewGuid();
        var stored = await fileStorage.SaveAsync(
            boardId,
            cardId,
            attachmentId,
            cleanFileName,
            contentType,
            content,
            cancellationToken
        );

        try
        {
            var attachment = new CardAttachment
            {
                Id = attachmentId,
                BoardId = boardId,
                CardId = cardId,
                UploadedByUserId = userId,
                OriginalFileName = cleanFileName,
                ContentType = stored.ContentType,
                ByteSize = stored.ByteSize,
                StorageKey = stored.StorageKey,
                ThumbnailStorageKey = stored.ThumbnailStorageKey,
                IsImage = stored.IsImage,
            };

            dbContext.CardAttachments.Add(attachment);
            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    CardId = cardId,
                    ActorUserId = userId,
                    EventType = CardActivityType.AttachmentAdded,
                    Summary = $"Uploaded attachment \"{cleanFileName}\"",
                    OccurredAt = DateTimeOffset.UtcNow,
                }
            );

            await dbContext.SaveChangesAsync(cancellationToken);

            await KanbanAccessHelper.NotifyBoardEventAsync(
                dbContext,
                realtimeNotifier,
                boardId,
                BoardRealtimeEvents.AttachmentChanged,
                cardId,
                userId,
                includePublicShare: true,
                detail: cleanFileName,
                cancellationToken
            );

            return new CardAttachmentDto(
                attachment.Id,
                attachment.CardId,
                attachment.BoardId,
                attachment.UploadedByUserId,
                user.Username,
                attachment.OriginalFileName,
                attachment.ContentType,
                attachment.ByteSize,
                attachment.IsImage,
                !string.IsNullOrEmpty(attachment.ThumbnailStorageKey),
                card.CoverAttachmentId == attachment.Id,
                attachment.CreatedAt
            );
        }
        catch
        {
            await fileStorage.DeleteAsync(
                stored.StorageKey,
                stored.ThumbnailStorageKey,
                CancellationToken.None
            );
            throw;
        }
    }

    public async Task<CardAttachmentStreamDto> DownloadAttachmentAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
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

        var attachment =
            await dbContext
                .CardAttachments.AsNoTracking()
                .FirstOrDefaultAsync(
                    a => a.Id == attachmentId && a.BoardId == boardId && a.CardId == cardId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Attachment '{attachmentId}' was not found.");

        var stream =
            await fileStorage.OpenReadAsync(attachment.StorageKey, cancellationToken)
            ?? throw new NotFoundException("Attachment file content is unavailable.");

        return new CardAttachmentStreamDto(
            attachment.OriginalFileName,
            attachment.ContentType,
            attachment.ByteSize,
            stream
        );
    }

    public async Task<CardAttachmentStreamDto> GetAttachmentThumbnailAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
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

        var attachment =
            await dbContext
                .CardAttachments.AsNoTracking()
                .FirstOrDefaultAsync(
                    a => a.Id == attachmentId && a.BoardId == boardId && a.CardId == cardId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Attachment '{attachmentId}' was not found.");

        return await OpenThumbnailOrImageAsync(attachment, cancellationToken);
    }

    public async Task<CardAttachmentStreamDto> GetPublicCoverThumbnailAsync(
        string shareToken,
        Guid cardId,
        Guid attachmentId,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(shareToken))
        {
            throw new NotFoundException("Public share link was not found.");
        }

        var now = DateTimeOffset.UtcNow;
        var share = await dbContext
            .BoardShareLinks.AsNoTracking()
            .Include(s => s.Board)
            .FirstOrDefaultAsync(s => s.Token == shareToken.Trim(), cancellationToken);

        if (
            share is null
            || !share.IsActive
            || (share.ExpiresAt.HasValue && share.ExpiresAt.Value <= now)
            || share.Board.IsArchived
        )
        {
            throw new NotFoundException("Public share link is invalid, expired, or revoked.");
        }

        var card =
            await dbContext
                .Cards.AsNoTracking()
                .FirstOrDefaultAsync(
                    c => c.Id == cardId && c.BoardId == share.BoardId && !c.IsArchived,
                    cancellationToken
                )
            ?? throw new NotFoundException("Shared card was not found.");

        if (card.CoverAttachmentId != attachmentId)
        {
            throw new NotFoundException("Attachment is not a public cover for this card.");
        }

        var attachment =
            await dbContext
                .CardAttachments.AsNoTracking()
                .FirstOrDefaultAsync(
                    a => a.Id == attachmentId && a.BoardId == share.BoardId && a.CardId == cardId,
                    cancellationToken
                )
            ?? throw new NotFoundException("Cover attachment was not found.");

        return await OpenThumbnailOrImageAsync(attachment, cancellationToken);
    }

    public async Task<CardSummaryDto> SetCardCoverAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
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
            await LoadSummaryCardAsync(boardId, cardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        var attachment =
            await dbContext
                .CardAttachments.AsNoTracking()
                .FirstOrDefaultAsync(
                    a => a.Id == attachmentId && a.BoardId == boardId && a.CardId == cardId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Attachment '{attachmentId}' was not found.");

        if (!attachment.IsImage)
        {
            throw new DomainValidationException(
                "Only raster image attachments can be set as a card cover.",
                "Invalid card cover"
            );
        }

        card.CoverAttachmentId = attachmentId;
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardUpdated,
            cardId,
            userId,
            includePublicShare: true,
            detail: "Updated card cover",
            cancellationToken
        );

        return KanbanAccessHelper.MapCardSummary(card);
    }

    public async Task<CardSummaryDto> ClearCardCoverAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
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
            await LoadSummaryCardAsync(boardId, cardId, cancellationToken)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        card.CoverAttachmentId = null;
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.CardUpdated,
            cardId,
            userId,
            includePublicShare: true,
            detail: "Cleared card cover",
            cancellationToken
        );

        return KanbanAccessHelper.MapCardSummary(card);
    }

    public async Task DeleteAttachmentAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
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
            await dbContext.Cards.FirstOrDefaultAsync(
                c => c.Id == cardId && c.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Card '{cardId}' was not found.");

        var attachment =
            await dbContext.CardAttachments.FirstOrDefaultAsync(
                a => a.Id == attachmentId && a.BoardId == boardId && a.CardId == cardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Attachment '{attachmentId}' was not found.");

        if (card.CoverAttachmentId == attachmentId)
        {
            card.CoverAttachmentId = null;
        }

        dbContext.CardActivities.Add(
            new CardActivity
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                CardId = cardId,
                ActorUserId = userId,
                EventType = CardActivityType.AttachmentDeleted,
                Summary = $"Deleted attachment \"{attachment.OriginalFileName}\"",
                OccurredAt = DateTimeOffset.UtcNow,
            }
        );

        var storageKey = attachment.StorageKey;
        var thumbKey = attachment.ThumbnailStorageKey;
        dbContext.CardAttachments.Remove(attachment);
        await dbContext.SaveChangesAsync(cancellationToken);

        await fileStorage.DeleteAsync(storageKey, thumbKey, cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.AttachmentChanged,
            cardId,
            userId,
            includePublicShare: true,
            detail: attachment.OriginalFileName,
            cancellationToken
        );
    }

    public async Task<CardLinkViewDto> CreateLinkAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CreateCardLinkRequest request,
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

        if (cardId == request.TargetCardId)
        {
            throw new DomainValidationException(
                "A card cannot be linked to itself.",
                "Invalid card link"
            );
        }

        var cards = await dbContext
            .Cards.AsNoTracking()
            .Include(c => c.Column)
            .Include(c => c.Board)
            .Where(c => c.Id == cardId || c.Id == request.TargetCardId)
            .ToListAsync(cancellationToken);

        var currentCard =
            cards.FirstOrDefault(c => c.Id == cardId && c.BoardId == boardId)
            ?? throw new NotFoundException($"Card '{cardId}' was not found.");
        var otherCard =
            cards.FirstOrDefault(c => c.Id == request.TargetCardId)
            ?? throw new NotFoundException($"Target card '{request.TargetCardId}' was not found.");

        if (otherCard.IsArchived || otherCard.Board.IsArchived)
        {
            throw new NotFoundException($"Target card '{request.TargetCardId}' was not found.");
        }

        var (sourceId, targetId, linkType) = request.Direction switch
        {
            CardLinkDirection.Blocks => (cardId, otherCard.Id, CardLinkType.Blocks),
            CardLinkDirection.BlockedBy => (otherCard.Id, cardId, CardLinkType.Blocks),
            CardLinkDirection.RelatedTo => cardId.CompareTo(otherCard.Id) < 0
                ? (cardId, otherCard.Id, CardLinkType.RelatedTo)
                : (otherCard.Id, cardId, CardLinkType.RelatedTo),
            CardLinkDirection.ParentOf => (cardId, otherCard.Id, CardLinkType.ParentOf),
            CardLinkDirection.SubCardOf => (otherCard.Id, cardId, CardLinkType.ParentOf),
            CardLinkDirection.Duplicates => (cardId, otherCard.Id, CardLinkType.Duplicates),
            CardLinkDirection.DuplicatedBy => (otherCard.Id, cardId, CardLinkType.Duplicates),
            _ => throw new DomainValidationException(
                "Unsupported card link direction.",
                "Invalid link direction"
            ),
        };

        if (linkType == CardLinkType.ParentOf)
        {
            if (otherCard.BoardId != boardId)
            {
                throw new DomainValidationException(
                    "Parent-child relationships must stay within the same project board.",
                    "Invalid cross-board parent"
                );
            }
        }
        else if (otherCard.BoardId != boardId)
        {
            await KanbanAccessHelper.RequireBoardAccessAsync(
                dbContext,
                userId,
                otherCard.BoardId,
                BoardRole.Viewer,
                asNoTracking: true,
                cancellationToken
            );
        }

        var duplicateExists = await dbContext.CardLinks.AnyAsync(
            l => l.SourceCardId == sourceId && l.TargetCardId == targetId && l.LinkType == linkType,
            cancellationToken
        );
        if (duplicateExists)
        {
            throw new ConflictException("This relationship already exists between these cards.");
        }

        if (linkType == CardLinkType.Blocks)
        {
            var existingEdges = await dbContext
                .CardLinks.AsNoTracking()
                .Where(l => l.LinkType == CardLinkType.Blocks)
                .Select(l => new { l.SourceCardId, l.TargetCardId })
                .ToListAsync(cancellationToken);

            var adjacency = new Dictionary<Guid, List<Guid>>();
            foreach (var edge in existingEdges)
            {
                if (!adjacency.TryGetValue(edge.SourceCardId, out var targets))
                {
                    targets = [];
                    adjacency[edge.SourceCardId] = targets;
                }
                targets.Add(edge.TargetCardId);
            }

            if (CanReach(adjacency, targetId, sourceId))
            {
                throw new DomainValidationException(
                    "Adding this blocking link would create a circular cycle.",
                    "Circular dependency"
                );
            }
        }
        else if (linkType == CardLinkType.ParentOf)
        {
            var parentCard = sourceId == currentCard.Id ? currentCard : otherCard;
            var childCard = targetId == currentCard.Id ? currentCard : otherCard;
            var featureJson = await dbContext
                .Boards.AsNoTracking()
                .Where(b => b.Id == boardId)
                .Select(b => b.FeatureSettingsJson)
                .FirstOrDefaultAsync(cancellationToken);
            var features = BoardFeatureSettingsSerializer.Deserialize(featureJson);

            await KanbanAccessHelper.ValidateParentAssignmentAsync(
                dbContext,
                boardId,
                [childCard.Id],
                parentCard.Id,
                [childCard.WorkItemTypeId],
                features,
                cancellationToken
            );

            var childTracked = await dbContext.Cards.FirstAsync(
                c => c.Id == childCard.Id,
                cancellationToken
            );
            childTracked.ParentCardId = parentCard.Id;

            var oldParentLinks = await dbContext
                .CardLinks.Where(l =>
                    l.LinkType == CardLinkType.ParentOf
                    && l.TargetCardId == childCard.Id
                    && l.SourceCardId != parentCard.Id
                )
                .ToListAsync(cancellationToken);
            if (oldParentLinks.Count > 0)
            {
                dbContext.CardLinks.RemoveRange(oldParentLinks);
            }
        }

        var link = new CardLink
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            SourceCardId = sourceId,
            TargetCardId = targetId,
            LinkType = linkType,
            CreatedByUserId = userId,
        };

        dbContext.CardLinks.Add(link);
        dbContext.CardActivities.Add(
            new CardActivity
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                CardId = cardId,
                ActorUserId = userId,
                EventType = CardActivityType.LinkAdded,
                Summary = $"Linked {currentCard.CardKey} ({request.Direction}) {otherCard.CardKey}",
                OccurredAt = DateTimeOffset.UtcNow,
            }
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.LinkChanged,
            cardId,
            userId,
            includePublicShare: true,
            detail: otherCard.CardKey,
            cancellationToken
        );

        return new CardLinkViewDto(
            link.Id,
            otherCard.Id,
            otherCard.CardKey,
            otherCard.Title,
            otherCard.Column.Stage,
            otherCard.IsArchived,
            request.Direction,
            link.CreatedAt,
            OtherBoardId: otherCard.BoardId,
            OtherBoardTitle: otherCard.BoardId != boardId ? otherCard.Board.Title : null,
            IsRestricted: false
        );
    }

    public async Task DeleteLinkAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid linkId,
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

        var link =
            await dbContext
                .CardLinks.Include(l => l.SourceCard)
                .Include(l => l.TargetCard)
                .FirstOrDefaultAsync(
                    l =>
                        l.Id == linkId
                        && (l.SourceCardId == cardId || l.TargetCardId == cardId)
                        && (
                            (l.SourceCardId == cardId && l.SourceCard.BoardId == boardId)
                            || (l.TargetCardId == cardId && l.TargetCard.BoardId == boardId)
                        ),
                    cancellationToken
                )
            ?? throw new NotFoundException($"Card link '{linkId}' was not found.");

        if (
            link.LinkType == CardLinkType.ParentOf
            && link.TargetCard is not null
            && link.TargetCard.ParentCardId == link.SourceCardId
        )
        {
            link.TargetCard.ParentCardId = null;
        }

        dbContext.CardActivities.Add(
            new CardActivity
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                CardId = cardId,
                ActorUserId = userId,
                EventType = CardActivityType.LinkRemoved,
                Summary = "Removed card relationship",
                OccurredAt = DateTimeOffset.UtcNow,
            }
        );

        dbContext.CardLinks.Remove(link);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.LinkChanged,
            cardId,
            userId,
            includePublicShare: true,
            detail: "Removed link",
            cancellationToken
        );
    }

    private async Task<CardAttachmentStreamDto> OpenThumbnailOrImageAsync(
        CardAttachment attachment,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(attachment.ThumbnailStorageKey))
        {
            var thumbStream = await fileStorage.OpenReadAsync(
                attachment.ThumbnailStorageKey,
                cancellationToken
            );
            if (thumbStream is not null)
            {
                return new CardAttachmentStreamDto(
                    $"{Path.GetFileNameWithoutExtension(attachment.OriginalFileName)}.webp",
                    "image/webp",
                    thumbStream.CanSeek ? thumbStream.Length : attachment.ByteSize,
                    thumbStream
                );
            }
        }

        if (attachment.IsImage)
        {
            var original = await fileStorage.OpenReadAsync(
                attachment.StorageKey,
                cancellationToken
            );
            if (original is not null)
            {
                return new CardAttachmentStreamDto(
                    attachment.OriginalFileName,
                    attachment.ContentType,
                    attachment.ByteSize,
                    original
                );
            }
        }

        throw new NotFoundException("Thumbnail is not available for this attachment.");
    }

    private Task<Card?> LoadSummaryCardAsync(
        Guid boardId,
        Guid cardId,
        CancellationToken cancellationToken
    ) =>
        dbContext
            .Cards.AsSplitQuery()
            .Include(c => c.Labels)
            .Include(c => c.Assignees)
                .ThenInclude(a => a.User)
            .Include(c => c.Checklists)
                .ThenInclude(cl => cl.Items)
            .Include(c => c.Comments)
            .Include(c => c.Attachments)
            .Include(c => c.OutgoingLinks)
            .Include(c => c.IncomingLinks)
                .ThenInclude(l => l.SourceCard)
                    .ThenInclude(sc => sc.Column)
            .FirstOrDefaultAsync(c => c.Id == cardId && c.BoardId == boardId, cancellationToken);

    private static bool CanReach(
        IReadOnlyDictionary<Guid, List<Guid>> adjacency,
        Guid start,
        Guid goal
    )
    {
        var visited = new HashSet<Guid>();
        var stack = new Stack<Guid>();
        stack.Push(start);

        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node == goal)
            {
                return true;
            }

            if (!visited.Add(node))
            {
                continue;
            }

            if (adjacency.TryGetValue(node, out var neighbors))
            {
                foreach (var next in neighbors)
                {
                    if (!visited.Contains(next))
                    {
                        stack.Push(next);
                    }
                }
            }
        }

        return false;
    }

    private static string SanitizeDisplayFileName(string originalFileName)
    {
        var baseName = Path.GetFileName(originalFileName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(baseName))
        {
            return "attachment.bin";
        }

        return baseName.Length > 240 ? baseName[..240] : baseName;
    }
}
