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
}

public enum WebhookFormat
{
    GenericJson = 0,
    Discord = 1,
}
