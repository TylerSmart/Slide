using System.Security.Cryptography;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Exceptions;
using App.Core.Notifications;
using App.Core.Realtime;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class BoardSharingService(
    AppDbContext dbContext,
    IBoardRealtimeNotifier realtimeNotifier,
    INotificationService notificationService,
    IBoardWebhookService boardWebhookService
) : IBoardSharingService
{
    public async Task<IReadOnlyList<BoardMemberDetailDto>> ListMembersAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    )
    {
        var (board, callerMembership) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Viewer,
            asNoTracking: true,
            cancellationToken
        );

        var includeEmail = callerMembership.Role == BoardRole.Owner;
        var members = await dbContext
            .BoardMembers.AsNoTracking()
            .Include(m => m.User)
            .Where(m => m.BoardId == boardId)
            .ToListAsync(cancellationToken);

        return members
            .OrderBy(m => m.Role)
            .ThenBy(m => m.User.Username, StringComparer.OrdinalIgnoreCase)
            .Select(m => new BoardMemberDetailDto(
                m.UserId,
                m.User.Username,
                includeEmail ? m.User.Email : null,
                m.Role,
                m.UserId == board.OwnerId,
                m.CreatedAt
            ))
            .ToList();
    }

    public async Task<BoardMemberDetailDto> AddMemberAsync(
        Guid userId,
        Guid boardId,
        AddBoardMemberRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var (board, _) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: true,
            cancellationToken
        );

        if (string.IsNullOrWhiteSpace(request.Identifier))
        {
            throw new DomainValidationException(
                "Username or email identifier is required.",
                "Invalid member identifier"
            );
        }

        var normalized = request.Identifier.Trim().ToUpperInvariant();
        var targetUser =
            await dbContext
                .Users.AsNoTracking()
                .FirstOrDefaultAsync(
                    u => u.NormalizedUsername == normalized || u.NormalizedEmail == normalized,
                    cancellationToken
                )
            ?? throw new NotFoundException(
                $"No registered user matched '{request.Identifier.Trim()}'."
            );

        var alreadyMember = await dbContext.BoardMembers.AnyAsync(
            m => m.BoardId == boardId && m.UserId == targetUser.Id,
            cancellationToken
        );
        if (alreadyMember)
        {
            throw new ConflictException(
                $"User '{targetUser.Username}' is already a member of this board."
            );
        }

        var member = new BoardMember
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            UserId = targetUser.Id,
            Role = request.Role,
        };

        dbContext.BoardMembers.Add(member);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            member.Id,
            userId,
            includePublicShare: false,
            detail: $"Added member {targetUser.Username}",
            cancellationToken
        );

        if (targetUser.Id != userId)
        {
            await notificationService.NotifyAsync(
                new CreateNotificationInput(
                    targetUser.Id,
                    NotificationType.BoardShared,
                    $"Added to board '{board.Title}'",
                    $"You were granted {member.Role} access to '{board.Title}'.",
                    $"/boards/{boardId}",
                    boardId,
                    DeduplicationKey: $"board-share:{boardId}:{targetUser.Id}:{member.Id}"
                ),
                cancellationToken
            );
        }

        await boardWebhookService.DispatchBoardEventAsync(
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            $"Added member {targetUser.Username} ({member.Role}) to '{board.Title}'",
            new
            {
                memberId = member.Id,
                targetUserId = targetUser.Id,
                role = member.Role,
            },
            cancellationToken
        );

        return new BoardMemberDetailDto(
            targetUser.Id,
            targetUser.Username,
            targetUser.Email,
            member.Role,
            targetUser.Id == board.OwnerId,
            member.CreatedAt
        );
    }

    public async Task<BoardMemberDetailDto> UpdateMemberRoleAsync(
        Guid userId,
        Guid boardId,
        Guid targetUserId,
        UpdateBoardMemberRoleRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var (board, _) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: true,
            cancellationToken
        );

        var membership =
            await dbContext
                .BoardMembers.Include(m => m.User)
                .FirstOrDefaultAsync(
                    m => m.BoardId == boardId && m.UserId == targetUserId,
                    cancellationToken
                )
            ?? throw new NotFoundException("Board member was not found.");

        if (membership.Role == BoardRole.Owner && request.Role != BoardRole.Owner)
        {
            var ownerCount = await dbContext.BoardMembers.CountAsync(
                m => m.BoardId == boardId && m.Role == BoardRole.Owner,
                cancellationToken
            );
            if (ownerCount <= 1)
            {
                throw new DomainValidationException(
                    "A board must retain at least one owner.",
                    "Last owner invariant"
                );
            }
        }

        membership.Role = request.Role;
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            membership.Id,
            userId,
            includePublicShare: false,
            detail: $"Updated role for {membership.User.Username}",
            cancellationToken
        );

        return new BoardMemberDetailDto(
            membership.UserId,
            membership.User.Username,
            membership.User.Email,
            membership.Role,
            membership.UserId == board.OwnerId,
            membership.CreatedAt
        );
    }

    public async Task RemoveMemberAsync(
        Guid userId,
        Guid boardId,
        Guid targetUserId,
        CancellationToken cancellationToken = default
    )
    {
        var requiredRole = userId == targetUserId ? BoardRole.Viewer : BoardRole.Owner;
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            requiredRole,
            asNoTracking: true,
            cancellationToken
        );

        var membership =
            await dbContext
                .BoardMembers.Include(m => m.User)
                .FirstOrDefaultAsync(
                    m => m.BoardId == boardId && m.UserId == targetUserId,
                    cancellationToken
                )
            ?? throw new NotFoundException("Board member was not found.");

        if (membership.Role == BoardRole.Owner)
        {
            var ownerCount = await dbContext.BoardMembers.CountAsync(
                m => m.BoardId == boardId && m.Role == BoardRole.Owner,
                cancellationToken
            );
            if (ownerCount <= 1)
            {
                throw new DomainValidationException(
                    "A board must retain at least one owner.",
                    "Last owner invariant"
                );
            }
        }

        var boardCardIds = await dbContext
            .Cards.Where(c => c.BoardId == boardId)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        if (boardCardIds.Count > 0)
        {
            var cardAssignees = await dbContext
                .CardAssignees.Where(ca =>
                    boardCardIds.Contains(ca.CardId) && ca.UserId == targetUserId
                )
                .ToListAsync(cancellationToken);
            dbContext.CardAssignees.RemoveRange(cardAssignees);

            var checklistItems = await dbContext
                .CardChecklistItems.Include(i => i.Checklist)
                .Where(i =>
                    boardCardIds.Contains(i.Checklist.CardId) && i.AssigneeId == targetUserId
                )
                .ToListAsync(cancellationToken);
            foreach (var item in checklistItems)
            {
                item.AssigneeId = null;
            }
        }

        var removedUsername = membership.User.Username;
        dbContext.BoardMembers.Remove(membership);
        await dbContext.SaveChangesAsync(cancellationToken);

        await KanbanAccessHelper.NotifyBoardEventAsync(
            dbContext,
            realtimeNotifier,
            boardId,
            BoardRealtimeEvents.BoardUpdated,
            null,
            userId,
            includePublicShare: false,
            detail: $"Removed member {removedUsername}",
            cancellationToken
        );
    }

    public async Task<BoardShareLinkDto?> GetShareLinkAsync(
        Guid userId,
        Guid boardId,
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

        var link = await dbContext
            .BoardShareLinks.AsNoTracking()
            .FirstOrDefaultAsync(x => x.BoardId == boardId, cancellationToken);

        return link is null ? null : MapShareLink(link);
    }

    public async Task<BoardShareLinkDto> UpsertShareLinkAsync(
        Guid userId,
        Guid boardId,
        UpsertBoardShareLinkRequest request,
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

        if (request.ExpiresAt.HasValue && request.ExpiresAt.Value <= DateTimeOffset.UtcNow)
        {
            throw new DomainValidationException(
                "Share link expiration must be in the future.",
                "Invalid expiration"
            );
        }

        var link = await dbContext.BoardShareLinks.FirstOrDefaultAsync(
            x => x.BoardId == boardId,
            cancellationToken
        );

        string? revokedToken = null;
        if (link is null)
        {
            link = new BoardShareLink
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                Token = GenerateShareToken(),
                IsActive = request.IsActive,
                ExpiresAt = request.ExpiresAt,
            };
            dbContext.BoardShareLinks.Add(link);
        }
        else
        {
            if (link.IsActive && !request.IsActive)
            {
                revokedToken = link.Token;
            }

            link.IsActive = request.IsActive;
            link.ExpiresAt = request.ExpiresAt;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrEmpty(revokedToken))
        {
            await realtimeNotifier.NotifyShareRevokedAsync(revokedToken, cancellationToken);
        }

        return MapShareLink(link);
    }

    public async Task<BoardShareLinkDto> RotateShareLinkAsync(
        Guid userId,
        Guid boardId,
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

        var link = await dbContext.BoardShareLinks.FirstOrDefaultAsync(
            x => x.BoardId == boardId,
            cancellationToken
        );

        string? oldToken = null;
        if (link is null)
        {
            link = new BoardShareLink
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                Token = GenerateShareToken(),
                IsActive = true,
            };
            dbContext.BoardShareLinks.Add(link);
        }
        else
        {
            oldToken = link.Token;
            link.Token = GenerateShareToken();
            link.IsActive = true;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrEmpty(oldToken))
        {
            await realtimeNotifier.NotifyShareRevokedAsync(oldToken, cancellationToken);
        }

        return MapShareLink(link);
    }

    public async Task RevokeShareLinkAsync(
        Guid userId,
        Guid boardId,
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

        var link = await dbContext.BoardShareLinks.FirstOrDefaultAsync(
            x => x.BoardId == boardId,
            cancellationToken
        );

        if (link is null)
        {
            return;
        }

        var oldToken = link.Token;
        link.IsActive = false;
        await dbContext.SaveChangesAsync(cancellationToken);
        await realtimeNotifier.NotifyShareRevokedAsync(oldToken, cancellationToken);
    }

    public async Task<PublicBoardDto> GetPublicBoardAsync(
        string token,
        CancellationToken cancellationToken = default
    )
    {
        var boardId =
            await ResolvePublicShareBoardIdAsync(token, cancellationToken)
            ?? throw new NotFoundException(
                "This public share link is invalid, expired, or revoked."
            );

        var board =
            await dbContext
                .Boards.AsNoTracking()
                .AsSplitQuery()
                .Include(b => b.Columns)
                .Include(b => b.Swimlanes)
                .Include(b => b.Labels)
                .FirstOrDefaultAsync(b => b.Id == boardId && !b.IsArchived, cancellationToken)
            ?? throw new NotFoundException("This shared board is no longer available.");

        var featureSettings = BoardFeatureSettingsSerializer.Deserialize(board.FeatureSettingsJson);
        var retentionDays = BoardFeatureSettingsDto.NormalizeDoneCardRetentionDays(
            featureSettings.DoneCardRetentionDays
        );
        DateTimeOffset? doneRetentionCutoff =
            retentionDays > 0 ? DateTimeOffset.UtcNow.AddDays(-retentionDays) : null;

        var cardsQuery = dbContext
            .Cards.AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Labels)
            .Include(c => c.Assignees)
                .ThenInclude(a => a.User)
            .Include(c => c.Checklists)
                .ThenInclude(cl => cl.Items)
            .Include(c => c.Attachments)
            .Include(c => c.OutgoingLinks)
            .Include(c => c.IncomingLinks)
                .ThenInclude(l => l.SourceCard)
                    .ThenInclude(sc => sc.Column)
            .Include(c => c.Column)
            .Where(c => c.BoardId == boardId && !c.IsArchived && !c.Column.IsArchived);

        if (doneRetentionCutoff.HasValue)
        {
            var cutoff = doneRetentionCutoff.Value;
            cardsQuery = cardsQuery.Where(c =>
                c.Column.Stage != ColumnStage.Done || (c.CompletedAt ?? c.ColumnEnteredAt) >= cutoff
            );
        }

        var cards = await cardsQuery.ToListAsync(cancellationToken);

        var columns = board
            .Columns.Where(c => !c.IsArchived)
            .OrderBy(c => c.Position, StringComparer.Ordinal)
            .Select(c => new PublicColumnDto(
                c.Id,
                c.Title,
                c.Position,
                c.Color,
                c.Icon,
                c.WipLimit,
                c.EnforceWipLimit,
                c.Stage,
                c.IsCollapsed
            ))
            .ToList();

        var swimlanes = board
            .Swimlanes.Where(s => !s.IsArchived)
            .OrderBy(s => s.Position, StringComparer.Ordinal)
            .Select(s => new PublicSwimlaneDto(s.Id, s.Title, s.Position, s.Color, s.IsCollapsed))
            .ToList();

        var labels = board
            .Labels.OrderBy(l => l.Position)
            .ThenBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .Select(l => new PublicLabelDto(l.Id, l.Name, l.Color))
            .ToList();

        var publicCards = cards
            .OrderBy(c => c.Position, StringComparer.Ordinal)
            .Select(c =>
            {
                var checklistCount = c.Checklists.Sum(cl => cl.Items.Count);
                var completedCount = c.Checklists.Sum(cl => cl.Items.Count(i => i.IsCompleted));
                var (isBlocked, activeBlockers) = KanbanAccessHelper.ComputeBlockedMetrics(c);
                return new PublicCardSummaryDto(
                    c.Id,
                    c.ColumnId,
                    c.SwimlaneId,
                    c.CardNumber,
                    c.CardKey,
                    c.Title,
                    c.DescriptionMarkdown,
                    c.Position,
                    c.Priority,
                    c.StartDate,
                    c.DueDate,
                    c.CompletedAt,
                    c.StoryPoints,
                    c.CoverColor,
                    c.CoverAttachmentId,
                    c.Labels.Select(l => l.LabelId).ToList(),
                    c.Assignees.Select(a => a.User.Username)
                        .OrderBy(u => u, StringComparer.OrdinalIgnoreCase)
                        .ToList(),
                    checklistCount,
                    completedCount,
                    c.Attachments.Count,
                    c.OutgoingLinks.Count + c.IncomingLinks.Count,
                    isBlocked,
                    activeBlockers,
                    c.CreatedAt,
                    c.ColumnEnteredAt == default ? c.CreatedAt : c.ColumnEnteredAt
                );
            })
            .ToList();

        return new PublicBoardDto(
            board.Id,
            board.Title,
            board.Description,
            board.KeyPrefix,
            board.Icon,
            board.AccentColor,
            board.BackgroundType,
            board.BackgroundValue,
            board.DefaultCardDensity,
            board.ModifiedAt,
            columns,
            swimlanes,
            labels,
            publicCards
        );
    }

    public async Task<Guid?> ResolvePublicShareBoardIdAsync(
        string token,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var trimmed = token.Trim();
        var now = DateTimeOffset.UtcNow;

        var match = await dbContext
            .BoardShareLinks.AsNoTracking()
            .Include(x => x.Board)
            .FirstOrDefaultAsync(x => x.Token == trimmed, cancellationToken);

        if (
            match is null
            || !match.IsActive
            || (match.ExpiresAt.HasValue && match.ExpiresAt.Value <= now)
            || match.Board.IsArchived
        )
        {
            return null;
        }

        return match.BoardId;
    }

    public Task<bool> CanAccessBoardAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    ) =>
        dbContext
            .BoardMembers.AsNoTracking()
            .AnyAsync(m => m.BoardId == boardId && m.UserId == userId, cancellationToken);

    private static string GenerateShareToken()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static BoardShareLinkDto MapShareLink(BoardShareLink link) =>
        new(
            link.Id,
            link.BoardId,
            link.Token,
            link.IsActive,
            link.ExpiresAt,
            link.CreatedAt,
            link.ModifiedAt
        );
}
