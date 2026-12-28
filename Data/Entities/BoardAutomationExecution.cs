namespace App.Data.Entities;

public sealed class BoardAutomationExecution
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public Guid RuleId { get; set; }

    public Guid? CardId { get; set; }

    public string TriggerType { get; set; } = string.Empty;

    public string Summary { get; set; } = string.Empty;

    public bool Succeeded { get; set; } = true;

    public string? ErrorMessage { get; set; }

    public DateTimeOffset ExecutedAt { get; set; } = DateTimeOffset.UtcNow;

    public Board Board { get; set; } = null!;

    public BoardAutomationRule Rule { get; set; } = null!;

    public Card? Card { get; set; }
}
