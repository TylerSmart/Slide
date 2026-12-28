using App.Core.Automations;
using App.Core.Boards;

namespace App.Data.Entities;

public sealed class BoardAutomationRule : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    public AutomationTriggerType TriggerType { get; set; }

    public Guid? TriggerColumnId { get; set; }

    public ColumnStage? TriggerStage { get; set; }

    public int? TriggerStaleHours { get; set; }

    public Guid? TriggerLabelId { get; set; }

    public string? ConditionsJson { get; set; }

    public string? ActionsJson { get; set; }

    public AutomationActionType ActionType { get; set; }

    public Guid? ActionColumnId { get; set; }

    public Guid? ActionLabelId { get; set; }

    public Guid? ActionUserId { get; set; }

    public CardPriority? ActionPriority { get; set; }

    public string? ActionMessage { get; set; }

    public int ExecutionCount { get; set; }

    public DateTimeOffset? LastTriggeredAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public ICollection<BoardAutomationExecution> Executions { get; set; } =
        new List<BoardAutomationExecution>();
}
