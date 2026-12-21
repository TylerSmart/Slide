using System.Net;
using System.Text;
using App.Core.Email;
using App.Core.Notifications;
using App.Core.Workspace;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace App.Data.Services;

public sealed class DigestService(
    AppDbContext dbContext,
    IWorkspaceQueryService workspaceQueryService,
    IEmailSender emailSender,
    ILogger<DigestService> logger
) : IDigestService
{
    public async Task<int> SendDueDigestsAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!emailSender.IsConfigured)
        {
            return 0;
        }

        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var candidates = await dbContext
            .UserNotificationPreferences.Include(p => p.User)
            .Where(p => p.EnableEmailDigest && p.DigestFrequency != DigestFrequency.Off)
            .ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var pref in candidates)
        {
            var interval =
                pref.DigestFrequency == DigestFrequency.Weekly
                    ? TimeSpan.FromDays(6.5)
                    : TimeSpan.FromHours(23);

            if (pref.LastDigestSentAt.HasValue && now - pref.LastDigestSentAt.Value < interval)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(pref.User.Email))
            {
                continue;
            }

            var tz =
                !string.IsNullOrWhiteSpace(pref.TimeZoneId)
                && TimeZoneInfo.TryFindSystemTimeZoneById(pref.TimeZoneId.Trim(), out var resolved)
                    ? resolved
                    : TimeZoneInfo.Utc;
            var tzOffsetMinutes = -(int)Math.Round(tz.GetUtcOffset(now).TotalMinutes);

            var focus = await workspaceQueryService.GetMyFocusAsync(
                pref.UserId,
                timezoneOffsetMinutes: tzOffsetMinutes,
                cancellationToken
            );
            var unreadCount = await dbContext
                .UserNotifications.AsNoTracking()
                .CountAsync(n => n.UserId == pref.UserId && !n.IsRead, cancellationToken);

            if (
                focus.Overdue.Count == 0
                && focus.DueToday.Count == 0
                && focus.Upcoming.Count == 0
                && unreadCount == 0
            )
            {
                continue;
            }

            var (subject, htmlBody, textBody) = BuildDigestMessage(
                pref.User.Username,
                focus,
                unreadCount
            );

            try
            {
                if (
                    await emailSender.SendAsync(
                        pref.User.Email,
                        subject,
                        htmlBody,
                        textBody,
                        cancellationToken
                    )
                )
                {
                    pref.LastDigestSentAt = now;
                    sent++;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(
                    ex,
                    "Failed sending notification digest to user {UserId}.",
                    pref.UserId
                );
            }
        }

        if (sent > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return sent;
    }

    private static (string Subject, string HtmlBody, string TextBody) BuildDigestMessage(
        string username,
        MyFocusResponseDto focus,
        int unreadCount
    )
    {
        var subject =
            $"Slide Digest: {focus.Overdue.Count} overdue, {focus.DueToday.Count} due today";

        var html = new StringBuilder();
        html.Append("<h2>Hello ").Append(WebUtility.HtmlEncode(username)).Append(",</h2>");
        html.Append("<p>Here is your Slide workspace summary:</p><ul>");
        html.Append("<li><strong>Unread notifications:</strong> ")
            .Append(unreadCount)
            .Append("</li>");
        html.Append("<li><strong>Overdue cards:</strong> ")
            .Append(focus.Overdue.Count)
            .Append("</li>");
        html.Append("<li><strong>Due today:</strong> ")
            .Append(focus.DueToday.Count)
            .Append("</li>");
        html.Append("<li><strong>Upcoming:</strong> ").Append(focus.Upcoming.Count).Append("</li>");
        html.Append("</ul>");

        AppendCardSection(html, "Overdue", focus.Overdue.Take(5));
        AppendCardSection(html, "Due Today", focus.DueToday.Take(5));

        var text = new StringBuilder();
        text.AppendLine($"Hello {username},");
        text.AppendLine($"Unread notifications: {unreadCount}");
        text.AppendLine($"Overdue cards: {focus.Overdue.Count}");
        text.AppendLine($"Due today: {focus.DueToday.Count}");
        text.AppendLine($"Upcoming: {focus.Upcoming.Count}");

        return (subject, html.ToString(), text.ToString());
    }

    private static void AppendCardSection(
        StringBuilder html,
        string heading,
        IEnumerable<FocusCardItemDto> cards
    )
    {
        var list = cards.ToList();
        if (list.Count == 0)
        {
            return;
        }

        html.Append("<h3>").Append(WebUtility.HtmlEncode(heading)).Append("</h3><ul>");
        foreach (var card in list)
        {
            html.Append("<li><code>")
                .Append(WebUtility.HtmlEncode(card.CardKey))
                .Append("</code> ")
                .Append(WebUtility.HtmlEncode(card.Title))
                .Append(" (")
                .Append(WebUtility.HtmlEncode(card.BoardTitle))
                .Append(")</li>");
        }
        html.Append("</ul>");
    }
}
