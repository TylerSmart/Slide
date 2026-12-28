namespace App.Core.Automations;

public interface IAutomationRuleEngine
{
    Task EvaluateAsync(
        AutomationTriggerContext context,
        int depth = 0,
        CancellationToken cancellationToken = default
    );

    Task<int> ProcessDueApproachingAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    );

    Task<int> ProcessStaleAndOverdueAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    );
}
