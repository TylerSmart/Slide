using App.Core.Maintenance;
using App.Core.Storage;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Services;

public sealed class HousekeepingService(
    AppDbContext dbContext,
    IFileStorageService fileStorageService,
    TimeProvider? timeProvider = null
) : IHousekeepingService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<int> RunDailyHousekeepingAsync(CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow();
        var notificationsCutoff = now.AddDays(-90);
        var logsCutoff = now.AddDays(-30);
        var totalRemoved = 0;

        var oldReadNotifications = await dbContext
            .UserNotifications.Where(n => n.IsRead && n.CreatedAt < notificationsCutoff)
            .ToListAsync(cancellationToken);
        if (oldReadNotifications.Count > 0)
        {
            dbContext.UserNotifications.RemoveRange(oldReadNotifications);
            totalRemoved += oldReadNotifications.Count;
        }

        var oldExecutions = await dbContext
            .BoardAutomationExecutions.Where(e => e.ExecutedAt < logsCutoff)
            .ToListAsync(cancellationToken);
        if (oldExecutions.Count > 0)
        {
            dbContext.BoardAutomationExecutions.RemoveRange(oldExecutions);
            totalRemoved += oldExecutions.Count;
        }

        var oldDeliveries = await dbContext
            .BoardWebhookDeliveries.Where(d =>
                d.Status != App.Core.Automations.WebhookDeliveryStatus.Pending
                && d.CreatedAt < logsCutoff
            )
            .ToListAsync(cancellationToken);
        if (oldDeliveries.Count > 0)
        {
            dbContext.BoardWebhookDeliveries.RemoveRange(oldDeliveries);
            totalRemoved += oldDeliveries.Count;
        }

        var expiredCodes = await dbContext
            .McpOAuthAuthorizationCodes.Where(c => c.ExpiresAt < now)
            .ToListAsync(cancellationToken);
        if (expiredCodes.Count > 0)
        {
            dbContext.McpOAuthAuthorizationCodes.RemoveRange(expiredCodes);
            totalRemoved += expiredCodes.Count;
        }

        if (totalRemoved > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        totalRemoved += await fileStorageService.PruneStaleTempFilesAsync(
            TimeSpan.FromHours(24),
            cancellationToken
        );

        return totalRemoved;
    }
}
