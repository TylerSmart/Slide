using App.Core.Automations;
using App.Core.Cards;
using App.Core.Notifications;

namespace App.API.Workers;

public sealed class SlideAutomationWorker(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<SlideAutomationWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabled = configuration.GetValue("BackgroundWorkers:Enabled", true);
        if (!enabled)
        {
            return;
        }

        var intervalSeconds = Math.Max(
            10,
            configuration.GetValue("BackgroundWorkers:IntervalSeconds", 60)
        );
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSeconds));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunIterationSafeAsync(stoppingToken);
        }
    }

    private async Task RunIterationSafeAsync(CancellationToken stoppingToken)
    {
        using var scope = scopeFactory.CreateScope();
        var recurringService = scope.ServiceProvider.GetRequiredService<IRecurringCardService>();
        var cardService = scope.ServiceProvider.GetRequiredService<ICardService>();
        var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();
        var automationEngine = scope.ServiceProvider.GetRequiredService<IAutomationRuleEngine>();
        var digestService = scope.ServiceProvider.GetRequiredService<IDigestService>();

        await ExecuteStepAsync(
            "recurring card processing",
            () => recurringService.ProcessDueRulesAsync(null, stoppingToken),
            stoppingToken
        );
        await ExecuteStepAsync(
            "card requeue processing",
            () => cardService.ProcessDueCardRequeuesAsync(null, stoppingToken),
            stoppingToken
        );
        await ExecuteStepAsync(
            "due notification scan",
            () => notificationService.ScanDueNotificationsAsync(null, stoppingToken),
            stoppingToken
        );
        await ExecuteStepAsync(
            "due-today notification scan",
            () => notificationService.ScanDueTodayNotificationsAsync(null, stoppingToken),
            stoppingToken
        );
        await ExecuteStepAsync(
            "due-date automation scan",
            () => automationEngine.ProcessDueApproachingAsync(null, stoppingToken),
            stoppingToken
        );
        await ExecuteStepAsync(
            "notification digest dispatch",
            () => digestService.SendDueDigestsAsync(null, stoppingToken),
            stoppingToken
        );
    }

    private async Task ExecuteStepAsync(
        string stepName,
        Func<Task<int>> action,
        CancellationToken stoppingToken
    )
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SlideAutomationWorker step '{StepName}' failed.", stepName);
        }
    }
}
