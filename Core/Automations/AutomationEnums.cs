namespace App.Core.Automations;

public enum RecurrenceFrequency
{
    Daily = 0,
    Weekly = 1,
    Monthly = 2,
    CustomDays = 3,
    OnMoveToDone = 4,
    Custom = 5,
}

public enum AutomationTriggerType
{
    CardCreated = 0,
    CardMovedToColumn = 1,
    CardMovedToStage = 2,
    ChecklistCompleted = 3,
    DueDateApproaching = 4,
    AllChildCardsCompleted = 5,
    CardStaleInColumn = 6,
    CardUnblocked = 7,
    LabelAdded = 8,
    CardFlagged = 9,
    CardOverdue = 10,
}

public enum AutomationActionType
{
    MoveToColumn = 0,
    AddLabel = 1,
    AssignMember = 2,
    SetPriority = 3,
    StopActiveTimers = 4,
    ArchiveCard = 5,
    SendNotification = 6,
    AssignActorIfUnassigned = 7,
    RemoveLabel = 8,
    SetDueDateOffset = 9,
    AddComment = 10,
    SetFlag = 11,
    SetCustomField = 12,
}

public enum WebhookFormat
{
    GenericJson = 0,
    Discord = 1,
    Slack = 2,
    Ntfy = 3,
    Gotify = 4,
    Mattermost = 5,
}

public enum WebhookDeliveryStatus
{
    Pending = 0,
    Succeeded = 1,
    Failed = 2,
    DeadLettered = 3,
}

public enum InboundWebhookProvider
{
    Generic = 0,
    GitHub = 1,
    GitLab = 2,
    UptimeKuma = 3,
}
