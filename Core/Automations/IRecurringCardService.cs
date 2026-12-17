using App.Core.Cards;

namespace App.Core.Automations;

public interface IRecurringCardService
{
    Task<IReadOnlyList<RecurringCardRuleDto>> ListRulesAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<RecurringCardRuleDto> CreateRuleAsync(
        Guid userId,
        Guid boardId,
        CreateRecurringCardRuleRequest request,
        CancellationToken cancellationToken = default
    );

    Task<RecurringCardRuleDto> UpdateRuleAsync(
        Guid userId,
        Guid boardId,
        Guid ruleId,
        UpdateRecurringCardRuleRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteRuleAsync(
        Guid userId,
        Guid boardId,
        Guid ruleId,
        CancellationToken cancellationToken = default
    );

    Task<CardDetailDto> RunRuleNowAsync(
        Guid userId,
        Guid boardId,
        Guid ruleId,
        CancellationToken cancellationToken = default
    );

    Task<int> ProcessDueRulesAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    );

    Task TriggerOnCardCompletedAsync(
        Guid boardId,
        Guid cardId,
        Guid actorUserId,
        CancellationToken cancellationToken = default
    );
}
