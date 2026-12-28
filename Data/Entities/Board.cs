using App.Core.Boards;

namespace App.Data.Entities;

public sealed class Board : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string KeyPrefix { get; set; } = "SLD";

    public int NextCardNumber { get; set; } = 1;

    public string Icon { get; set; } = "view_kanban";

    public string AccentColor { get; set; } = "#2563eb";

    public BoardBackgroundType BackgroundType { get; set; } = BoardBackgroundType.Default;

    public string? BackgroundValue { get; set; }

    public CardDensity DefaultCardDensity { get; set; } = CardDensity.Comfortable;

    public string? FeatureSettingsJson { get; set; }

    public string? TimeZoneId { get; set; }

    public Guid OwnerId { get; set; }

    public bool IsArchived { get; set; }

    public DateTimeOffset? ArchivedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public User Owner { get; set; } = null!;

    public ICollection<BoardMember> Members { get; set; } = new List<BoardMember>();

    public ICollection<BoardColumn> Columns { get; set; } = new List<BoardColumn>();

    public ICollection<BoardSwimlane> Swimlanes { get; set; } = new List<BoardSwimlane>();

    public ICollection<BoardLabel> Labels { get; set; } = new List<BoardLabel>();

    public ICollection<Card> Cards { get; set; } = new List<Card>();

    public ICollection<CardActivity> Activities { get; set; } = new List<CardActivity>();

    public BoardShareLink? ShareLink { get; set; }

    public ICollection<CardAttachment> Attachments { get; set; } = new List<CardAttachment>();

    public ICollection<CardLink> CardLinks { get; set; } = new List<CardLink>();

    public ICollection<BoardCustomField> CustomFields { get; set; } = new List<BoardCustomField>();

    public ICollection<CardCustomFieldValue> CustomFieldValues { get; set; } =
        new List<CardCustomFieldValue>();

    public ICollection<CardTimeEntry> TimeEntries { get; set; } = new List<CardTimeEntry>();

    public ICollection<SavedBoardView> SavedViews { get; set; } = new List<SavedBoardView>();

    public ICollection<CardTemplate> CardTemplates { get; set; } = new List<CardTemplate>();

    public ICollection<RecurringCardRule> RecurringCardRules { get; set; } =
        new List<RecurringCardRule>();

    public ICollection<BoardAutomationRule> AutomationRules { get; set; } =
        new List<BoardAutomationRule>();

    public ICollection<BoardWebhook> Webhooks { get; set; } = new List<BoardWebhook>();

    public ICollection<BoardInboundWebhook> InboundWebhooks { get; set; } =
        new List<BoardInboundWebhook>();

    public ICollection<WorkItemType> WorkItemTypes { get; set; } = new List<WorkItemType>();

    public ICollection<ProjectBoard> ProjectBoards { get; set; } = new List<ProjectBoard>();
}
