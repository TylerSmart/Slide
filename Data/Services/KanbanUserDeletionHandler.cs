using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Realtime;
using App.Core.Storage;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class KanbanUserDeletionHandler(
    AppDbContext dbContext,
    IFileStorageService fileStorage,
    IBoardRealtimeNotifier realtimeNotifier
) : IUserDeletionHandler
{
    public async Task PrepareForUserDeletionAsync(
        Guid actorAdminUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default
    )
    {
        var ownedBoards = await dbContext
            .Boards.Include(b => b.Members)
            .Where(b => b.OwnerId == targetUserId)
            .ToListAsync(cancellationToken);

        var deletedBoardIds = new HashSet<Guid>();
        var filesToDelete = new List<(string StorageKey, string? ThumbnailStorageKey)>();
        var revokedShareTokens = new List<string>();

        foreach (var board in ownedBoards)
        {
            var successor = board
                .Members.Where(m => m.UserId != targetUserId)
                .OrderBy(m => m.Role)
                .ThenBy(m => m.CreatedAt)
                .FirstOrDefault();

            if (successor is not null)
            {
                board.OwnerId = successor.UserId;
                successor.Role = BoardRole.Owner;
            }
            else
            {
                var (boardFiles, shareTokens) = await KanbanAccessHelper.StageBoardDeletionAsync(
                    dbContext,
                    board,
                    cancellationToken
                );
                filesToDelete.AddRange(boardFiles);
                revokedShareTokens.AddRange(shareTokens);
                deletedBoardIds.Add(board.Id);
            }
        }

        var remainingMemberships = await dbContext
            .BoardMembers.Where(m =>
                m.UserId == targetUserId && !deletedBoardIds.Contains(m.BoardId)
            )
            .ToListAsync(cancellationToken);
        dbContext.BoardMembers.RemoveRange(remainingMemberships);

        var folders = await dbContext
            .BoardFolders.Where(f => f.OwnerId == targetUserId)
            .ToListAsync(cancellationToken);
        dbContext.BoardFolders.RemoveRange(folders);

        var templates = await dbContext
            .BoardTemplates.Where(t => t.OwnerId == targetUserId)
            .ToListAsync(cancellationToken);
        dbContext.BoardTemplates.RemoveRange(templates);

        var pushSubs = await dbContext
            .PushSubscriptions.Where(s => s.UserId == targetUserId)
            .ToListAsync(cancellationToken);
        dbContext.PushSubscriptions.RemoveRange(pushSubs);

        var calendarTokens = await dbContext
            .UserCalendarFeedTokens.Where(t => t.UserId == targetUserId)
            .ToListAsync(cancellationToken);
        dbContext.UserCalendarFeedTokens.RemoveRange(calendarTokens);

        var notifPrefs = await dbContext
            .UserNotificationPreferences.Where(p => p.UserId == targetUserId)
            .ToListAsync(cancellationToken);
        dbContext.UserNotificationPreferences.RemoveRange(notifPrefs);

        var userNotifications = await dbContext
            .UserNotifications.Where(n => n.UserId == targetUserId)
            .ToListAsync(cancellationToken);
        dbContext.UserNotifications.RemoveRange(userNotifications);

        var focusPins = await dbContext
            .UserFocusPins.Where(p =>
                p.UserId == targetUserId || deletedBoardIds.Contains(p.Card.BoardId)
            )
            .ToListAsync(cancellationToken);
        dbContext.UserFocusPins.RemoveRange(focusPins);

        var cardAssignees = await dbContext
            .CardAssignees.Where(a =>
                a.UserId == targetUserId && !deletedBoardIds.Contains(a.Card.BoardId)
            )
            .ToListAsync(cancellationToken);
        dbContext.CardAssignees.RemoveRange(cardAssignees);

        var timeEntries = await dbContext
            .CardTimeEntries.Where(t =>
                t.UserId == targetUserId && !deletedBoardIds.Contains(t.BoardId)
            )
            .ToListAsync(cancellationToken);
        dbContext.CardTimeEntries.RemoveRange(timeEntries);

        var checklistItems = await dbContext
            .CardChecklistItems.Where(i =>
                i.AssigneeId == targetUserId && !deletedBoardIds.Contains(i.Checklist.Card.BoardId)
            )
            .ToListAsync(cancellationToken);
        foreach (var item in checklistItems)
        {
            item.AssigneeId = null;
        }

        var automationRules = await dbContext
            .BoardAutomationRules.Where(r =>
                r.ActionUserId == targetUserId && !deletedBoardIds.Contains(r.BoardId)
            )
            .ToListAsync(cancellationToken);
        foreach (var rule in automationRules)
        {
            rule.ActionUserId = null;
        }

        var comments = await dbContext
            .CardComments.Where(cm =>
                cm.AuthorId == targetUserId && !deletedBoardIds.Contains(cm.Card.BoardId)
            )
            .ToListAsync(cancellationToken);
        foreach (var comment in comments)
        {
            comment.AuthorId = actorAdminUserId;
        }

        var attachments = await dbContext
            .CardAttachments.Where(a =>
                a.UploadedByUserId == targetUserId && !deletedBoardIds.Contains(a.BoardId)
            )
            .ToListAsync(cancellationToken);
        foreach (var att in attachments)
        {
            att.UploadedByUserId = actorAdminUserId;
        }

        var activities = await dbContext
            .CardActivities.Where(a =>
                a.ActorUserId == targetUserId && !deletedBoardIds.Contains(a.BoardId)
            )
            .ToListAsync(cancellationToken);
        foreach (var act in activities)
        {
            act.ActorUserId = actorAdminUserId;
        }

        var links = await dbContext
            .CardLinks.Where(l =>
                l.CreatedByUserId == targetUserId && !deletedBoardIds.Contains(l.BoardId)
            )
            .ToListAsync(cancellationToken);
        foreach (var link in links)
        {
            link.CreatedByUserId = actorAdminUserId;
        }

        var recurringRules = await dbContext
            .RecurringCardRules.Where(r =>
                r.CreatedByUserId == targetUserId && !deletedBoardIds.Contains(r.BoardId)
            )
            .ToListAsync(cancellationToken);
        foreach (var rule in recurringRules)
        {
            rule.CreatedByUserId = actorAdminUserId;
        }

        var savedViews = await dbContext
            .SavedBoardViews.Where(v =>
                v.CreatedByUserId == targetUserId && !deletedBoardIds.Contains(v.BoardId)
            )
            .ToListAsync(cancellationToken);
        foreach (var view in savedViews)
        {
            view.CreatedByUserId = actorAdminUserId;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var fileKey in filesToDelete)
        {
            await fileStorage.DeleteAsync(
                fileKey.StorageKey,
                fileKey.ThumbnailStorageKey,
                CancellationToken.None
            );
        }

        foreach (var shareToken in revokedShareTokens)
        {
            await realtimeNotifier.NotifyShareRevokedAsync(shareToken, CancellationToken.None);
        }
    }
}
