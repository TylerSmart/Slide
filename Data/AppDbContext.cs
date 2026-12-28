using App.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace App.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<PersonalAccessToken> PersonalAccessTokens => Set<PersonalAccessToken>();

    public DbSet<McpOAuthClient> McpOAuthClients => Set<McpOAuthClient>();

    public DbSet<McpOAuthAuthorizationCode> McpOAuthAuthorizationCodes =>
        Set<McpOAuthAuthorizationCode>();

    public DbSet<McpOAuthToken> McpOAuthTokens => Set<McpOAuthToken>();

    public DbSet<UserInvite> UserInvites => Set<UserInvite>();

    public DbSet<PushVapidConfiguration> PushVapidConfigurations => Set<PushVapidConfiguration>();

    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();

    public DbSet<BoardFolder> BoardFolders => Set<BoardFolder>();

    public DbSet<Board> Boards => Set<Board>();

    public DbSet<BoardMember> BoardMembers => Set<BoardMember>();

    public DbSet<BoardColumn> BoardColumns => Set<BoardColumn>();

    public DbSet<BoardSwimlane> BoardSwimlanes => Set<BoardSwimlane>();

    public DbSet<BoardLabel> BoardLabels => Set<BoardLabel>();

    public DbSet<Card> Cards => Set<Card>();

    public DbSet<CardLabel> CardLabels => Set<CardLabel>();

    public DbSet<CardAssignee> CardAssignees => Set<CardAssignee>();

    public DbSet<CardChecklist> CardChecklists => Set<CardChecklist>();

    public DbSet<CardChecklistItem> CardChecklistItems => Set<CardChecklistItem>();

    public DbSet<CardComment> CardComments => Set<CardComment>();

    public DbSet<CardActivity> CardActivities => Set<CardActivity>();

    public DbSet<BoardShareLink> BoardShareLinks => Set<BoardShareLink>();

    public DbSet<CardAttachment> CardAttachments => Set<CardAttachment>();

    public DbSet<CardLink> CardLinks => Set<CardLink>();

    public DbSet<BoardCustomField> BoardCustomFields => Set<BoardCustomField>();

    public DbSet<CardCustomFieldValue> CardCustomFieldValues => Set<CardCustomFieldValue>();

    public DbSet<CardTimeEntry> CardTimeEntries => Set<CardTimeEntry>();

    public DbSet<SavedBoardView> SavedBoardViews => Set<SavedBoardView>();

    public DbSet<BoardTemplate> BoardTemplates => Set<BoardTemplate>();

    public DbSet<CardTemplate> CardTemplates => Set<CardTemplate>();

    public DbSet<RecurringCardRule> RecurringCardRules => Set<RecurringCardRule>();

    public DbSet<BoardAutomationRule> BoardAutomationRules => Set<BoardAutomationRule>();

    public DbSet<BoardAutomationExecution> BoardAutomationExecutions =>
        Set<BoardAutomationExecution>();

    public DbSet<BoardWebhook> BoardWebhooks => Set<BoardWebhook>();

    public DbSet<BoardWebhookDelivery> BoardWebhookDeliveries => Set<BoardWebhookDelivery>();

    public DbSet<BoardInboundWebhook> BoardInboundWebhooks => Set<BoardInboundWebhook>();

    public DbSet<UserNotification> UserNotifications => Set<UserNotification>();

    public DbSet<UserNotificationPreference> UserNotificationPreferences =>
        Set<UserNotificationPreference>();

    public DbSet<UserCalendarFeedToken> UserCalendarFeedTokens => Set<UserCalendarFeedToken>();

    public DbSet<UserFocusPin> UserFocusPins => Set<UserFocusPin>();

    public DbSet<WorkItemType> WorkItemTypes => Set<WorkItemType>();

    public DbSet<WorkItemTypeStatus> WorkItemTypeStatuses => Set<WorkItemTypeStatus>();

    public DbSet<ProjectBoard> ProjectBoards => Set<ProjectBoard>();

    public DbSet<ProjectBoardWorkItemType> ProjectBoardWorkItemTypes =>
        Set<ProjectBoardWorkItemType>();

    public DbSet<ProjectBoardColumn> ProjectBoardColumns => Set<ProjectBoardColumn>();

    public DbSet<ProjectBoardColumnStatus> ProjectBoardColumnStatuses =>
        Set<ProjectBoardColumnStatus>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
