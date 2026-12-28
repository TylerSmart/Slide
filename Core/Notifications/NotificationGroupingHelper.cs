using System.Globalization;

namespace App.Core.Notifications;

public sealed record DueCardSummaryItem(
    Guid CardId,
    Guid BoardId,
    string BoardTitle,
    string CardKey,
    string Title,
    DateOnly DueDate
);

public sealed record GroupedNotificationContent(
    string Title,
    string Body,
    string? ActionUrl,
    Guid? BoardId,
    Guid? CardId,
    int GroupCount
);

public static class NotificationGroupingHelper
{
    private const string LatestPrefix = "Latest · ";

    public static GroupedNotificationContent BuildDueSummary(
        NotificationType type,
        IReadOnlyList<DueCardSummaryItem> cards,
        DateOnly referenceDate
    )
    {
        if (cards.Count == 0)
        {
            throw new ArgumentException("At least one card is required.", nameof(cards));
        }

        var dedupedCards = cards.DistinctBy(c => c.CardId).ToList();

        if (dedupedCards.Count == 1)
        {
            var single = dedupedCards[0];
            var dateLabel = single.DueDate.ToString("MMM d", CultureInfo.InvariantCulture);
            var actionUrl = $"/boards/{single.BoardId}/cards/{single.CardKey}";

            var (title, body) = type switch
            {
                NotificationType.DueSoon => (
                    $"Due soon: {single.CardKey} — {single.Title}",
                    $"{single.BoardTitle} · Due tomorrow ({dateLabel})"
                ),
                NotificationType.DueToday => (
                    $"Due today: {single.CardKey} — {single.Title}",
                    $"{single.BoardTitle} · Due today"
                ),
                NotificationType.Overdue => (
                    $"Overdue: {single.CardKey} — {single.Title}",
                    $"{single.BoardTitle} · Was due {dateLabel}"
                ),
                _ => ($"{single.CardKey} — {single.Title}", single.BoardTitle),
            };

            return new GroupedNotificationContent(
                title,
                body,
                actionUrl,
                single.BoardId,
                single.CardId,
                GroupCount: 1
            );
        }

        var preview = string.Join(", ", dedupedCards.Take(3).Select(c => $"{c.CardKey} {c.Title}"));
        var overflow = dedupedCards.Count > 3 ? $", +{dedupedCards.Count - 3} more" : string.Empty;
        var distinctBoards = dedupedCards
            .Select(c => (c.BoardId, c.BoardTitle))
            .Distinct()
            .ToList();

        Guid? boardId;
        string actionUrlMulti;
        string boardPrefix;
        if (distinctBoards.Count == 1)
        {
            boardId = distinctBoards[0].BoardId;
            actionUrlMulti = $"/boards/{boardId.Value}";
            boardPrefix = distinctBoards[0].BoardTitle;
        }
        else
        {
            boardId = null;
            actionUrlMulti = "/focus";
            boardPrefix = $"{distinctBoards.Count} projects";
        }

        var (multiTitle, multiBody) = type switch
        {
            NotificationType.DueSoon => (
                $"{dedupedCards.Count} items due tomorrow",
                $"{boardPrefix} ({referenceDate.ToString("MMM d", CultureInfo.InvariantCulture)}) · {preview}{overflow}"
            ),
            NotificationType.DueToday => (
                $"{dedupedCards.Count} items due today",
                $"{boardPrefix} · {preview}{overflow}"
            ),
            NotificationType.Overdue => (
                $"{dedupedCards.Count} overdue items",
                $"{boardPrefix} · {preview}{overflow}"
            ),
            _ => ($"{dedupedCards.Count} items", $"{boardPrefix} · {preview}{overflow}"),
        };

        return new GroupedNotificationContent(
            multiTitle,
            multiBody,
            actionUrlMulti,
            boardId,
            CardId: null,
            GroupCount: dedupedCards.Count
        );
    }

    public static CreateNotificationInput MergeBatch(IReadOnlyList<CreateNotificationInput> batch)
    {
        if (batch.Count == 0)
        {
            throw new ArgumentException("At least one notification is required.", nameof(batch));
        }

        if (batch.Count == 1)
        {
            return batch[0];
        }

        var first = batch[0];
        var last = batch[^1];
        var count = batch.Sum(x => Math.Max(1, x.GroupCount));

        var distinctCardIds = batch
            .Where(x => x.CardId.HasValue)
            .Select(x => x.CardId!.Value)
            .Distinct()
            .ToList();
        var cardId = distinctCardIds.Count == 1 ? distinctCardIds[0] : (Guid?)null;

        var distinctBoardIds = batch
            .Where(x => x.BoardId.HasValue)
            .Select(x => x.BoardId!.Value)
            .Distinct()
            .ToList();
        var boardId = distinctBoardIds.Count == 1 ? distinctBoardIds[0] : (Guid?)null;

        var actionUrl = cardId.HasValue
            ? (last.ActionUrl ?? first.ActionUrl ?? last.GroupActionUrl ?? first.GroupActionUrl)
            : (
                last.GroupActionUrl
                ?? first.GroupActionUrl
                ?? (boardId.HasValue ? $"/boards/{boardId.Value}" : "/focus")
            );

        var contextLabel = last.GroupContextLabel ?? first.GroupContextLabel;
        var itemLabels = batch
            .Select(x => x.GroupItemLabel?.Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var previewBody = BuildPreviewBody(itemLabels, count, last.Body);

        string title;
        string body;
        switch (first.Type)
        {
            case NotificationType.CardAssigned:
                title = $"Assigned to {count} items";
                body = string.IsNullOrWhiteSpace(contextLabel)
                    ? previewBody
                    : $"{contextLabel} · {previewBody}";
                break;

            case NotificationType.AutomationTriggered:
                title = string.IsNullOrWhiteSpace(contextLabel)
                    ? $"Automation ran on {count} items"
                    : $"Automation: {contextLabel} ({count} items)";
                body = previewBody;
                break;

            case NotificationType.CommentAdded:
                title = string.IsNullOrWhiteSpace(contextLabel)
                    ? $"{count} new comments"
                    : $"{count} new comments on {contextLabel}";
                body = $"{LatestPrefix}{StripLatestPrefix(last.Body)}";
                break;

            case NotificationType.Mentioned:
                title = string.IsNullOrWhiteSpace(contextLabel)
                    ? $"{count} new mentions"
                    : $"{count} mentions on {contextLabel}";
                body = $"{LatestPrefix}{StripLatestPrefix(last.GroupItemLabel ?? last.Body)}";
                break;

            case NotificationType.CardUnblocked:
                title = $"{count} blocked items unblocked";
                body = string.IsNullOrWhiteSpace(contextLabel)
                    ? previewBody
                    : $"{contextLabel} · {previewBody}";
                break;

            default:
                title = $"{first.Title} ({count})";
                body = string.IsNullOrWhiteSpace(contextLabel)
                    ? previewBody
                    : $"{contextLabel} · {previewBody}";
                break;
        }

        var sharedDedupKey =
            !string.IsNullOrWhiteSpace(first.DeduplicationKey)
            && batch.All(x =>
                string.Equals(x.DeduplicationKey, first.DeduplicationKey, StringComparison.Ordinal)
            )
                ? first.DeduplicationKey
                : null;

        return new CreateNotificationInput(
            UserId: first.UserId,
            Type: first.Type,
            Title: title,
            Body: body,
            ActionUrl: actionUrl,
            BoardId: boardId,
            CardId: cardId,
            DeduplicationKey: sharedDedupKey,
            BridgeToWebPush: batch.Any(x => x.BridgeToWebPush),
            GroupKey: first.GroupKey,
            GroupContextLabel: contextLabel,
            GroupItemLabel: last.GroupItemLabel,
            GroupActionUrl: last.GroupActionUrl ?? first.GroupActionUrl,
            GroupCount: count
        );
    }

    public static GroupedNotificationContent BuildCoalescedUpdate(
        NotificationType type,
        int existingGroupCount,
        Guid? existingBoardId,
        Guid? existingCardId,
        string? existingActionUrl,
        CreateNotificationInput incoming
    )
    {
        var newCount = Math.Max(1, existingGroupCount) + Math.Max(1, incoming.GroupCount);
        var sameCard =
            existingCardId.HasValue
            && incoming.CardId.HasValue
            && existingCardId == incoming.CardId;
        var newCardId = sameCard ? existingCardId : null;
        var newBoardId = existingBoardId == incoming.BoardId ? existingBoardId : null;
        var newActionUrl = sameCard
            ? (incoming.ActionUrl ?? existingActionUrl)
            : (
                incoming.GroupActionUrl
                ?? (newBoardId.HasValue ? $"/boards/{newBoardId.Value}" : "/focus")
            );

        var latestItem = StripLatestPrefix(incoming.GroupItemLabel ?? incoming.Body);

        string title;
        string body;
        switch (type)
        {
            case NotificationType.CardAssigned:
                title = $"Assigned to {newCount} items";
                body = BuildIncrementalBody(incoming.GroupContextLabel, latestItem, newCount);
                break;

            case NotificationType.AutomationTriggered:
                title = string.IsNullOrWhiteSpace(incoming.GroupContextLabel)
                    ? $"Automation ran on {newCount} items"
                    : $"Automation: {incoming.GroupContextLabel} ({newCount} items)";
                body = sameCard
                    ? $"{LatestPrefix}{StripLatestPrefix(incoming.Body)}"
                    : BuildIncrementalBody(null, latestItem, newCount);
                break;

            case NotificationType.CommentAdded:
                title = string.IsNullOrWhiteSpace(incoming.GroupContextLabel)
                    ? $"{newCount} new comments"
                    : $"{newCount} new comments on {incoming.GroupContextLabel}";
                body = $"{LatestPrefix}{StripLatestPrefix(incoming.Body)}";
                break;

            case NotificationType.Mentioned:
                title = string.IsNullOrWhiteSpace(incoming.GroupContextLabel)
                    ? $"{newCount} new mentions"
                    : $"{newCount} mentions on {incoming.GroupContextLabel}";
                body = $"{LatestPrefix}{latestItem}";
                break;

            case NotificationType.CardUnblocked:
                title = $"{newCount} items unblocked";
                body = BuildIncrementalBody(incoming.GroupContextLabel, latestItem, newCount);
                break;

            default:
                title = $"{incoming.Title} ({newCount})";
                body = BuildIncrementalBody(incoming.GroupContextLabel, latestItem, newCount);
                break;
        }

        return new GroupedNotificationContent(
            title,
            body,
            newActionUrl,
            newBoardId,
            newCardId,
            newCount
        );
    }

    private static string BuildPreviewBody(
        IReadOnlyList<string> itemLabels,
        int totalCount,
        string fallbackBody
    )
    {
        if (itemLabels.Count == 0)
        {
            return StripLatestPrefix(fallbackBody);
        }

        var preview = string.Join(", ", itemLabels.Take(3));
        var overflowCount = Math.Max(totalCount, itemLabels.Count) - Math.Min(3, itemLabels.Count);
        var overflow = overflowCount > 0 ? $", +{overflowCount} more" : string.Empty;
        return $"{preview}{overflow}";
    }

    private static string BuildIncrementalBody(string? prefix, string latestItem, int totalCount)
    {
        var others = Math.Max(1, totalCount - 1);
        var suffix = others == 1 ? "and 1 other item" : $"and {others} other items";
        return string.IsNullOrWhiteSpace(prefix)
            ? $"{latestItem} {suffix}"
            : $"{prefix} · {latestItem} {suffix}";
    }

    private static string StripLatestPrefix(string value)
    {
        var trimmed = value.Trim();
        while (trimmed.StartsWith(LatestPrefix, StringComparison.Ordinal))
        {
            trimmed = trimmed[LatestPrefix.Length..].TrimStart();
        }

        return trimmed;
    }
}
