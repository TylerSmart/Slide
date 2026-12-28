namespace App.Core.Automations;

public interface IBoardAutomationService
{
    Task<IReadOnlyList<BoardAutomationRuleDto>> ListRulesAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<BoardAutomationRuleDto> CreateRuleAsync(
        Guid userId,
        Guid boardId,
        CreateBoardAutomationRuleRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardAutomationRuleDto> UpdateRuleAsync(
        Guid userId,
        Guid boardId,
        Guid ruleId,
        UpdateBoardAutomationRuleRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteRuleAsync(
        Guid userId,
        Guid boardId,
        Guid ruleId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<BoardAutomationExecutionDto>> ListExecutionsAsync(
        Guid userId,
        Guid boardId,
        int limit = 50,
        CancellationToken cancellationToken = default
    );
}
