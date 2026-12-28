using App.Core.Account;
using App.Core.Analytics;
using App.Core.Authentication;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Calendar;
using App.Core.Cards;
using App.Core.Notifications;
using App.Core.Portability;
using App.Core.Push;
using App.Core.Realtime;
using App.Core.Templates;
using App.Core.Workspace;
using App.Data.Auditing;
using App.Data.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace App.Data;

public static class DataServiceCollectionExtensions
{
    public static IServiceCollection AddDataServices(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<RegistrationOptions>(options =>
        {
            var section = configuration.GetSection(RegistrationOptions.SectionName);
            var modeValue = section["Mode"];
            if (Enum.TryParse<RegistrationMode>(modeValue, ignoreCase: true, out var parsedMode))
            {
                options.Mode = parsedMode;
            }

            var allowedEmails = section
                .GetSection("AllowedEmails")
                .GetChildren()
                .Select(c => c.Value)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => v!)
                .ToArray();
            if (allowedEmails.Length > 0)
            {
                options.AllowedEmails = allowedEmails;
            }

            if (
                bool.TryParse(
                    section["GrantAdminOnOpenRegistration"],
                    out var grantAdminOnOpenRegistration
                )
            )
            {
                options.GrantAdminOnOpenRegistration = grantAdminOnOpenRegistration;
            }
        });
        services.AddScoped<AuditSaveChangesInterceptor>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IPersonalAccessTokenService, PersonalAccessTokenService>();
        services.AddScoped<IMcpOAuthService, McpOAuthService>();
        services.AddScoped<IUserInviteService, UserInviteService>();
        services.AddScoped<IUserDeletionHandler, KanbanUserDeletionHandler>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IPushNotificationService, PushNotificationService>();
        services.TryAddSingleton<IBoardRealtimeNotifier, NullBoardRealtimeNotifier>();
        services.AddScoped<IBoardService, BoardService>();
        services.AddScoped<IProjectWorkflowService, ProjectWorkflowService>();
        services.AddScoped<IBoardSharingService, BoardSharingService>();
        services.AddScoped<CardService>();
        services.AddScoped<ICardService>(sp => sp.GetRequiredService<CardService>());
        services.AddScoped<ICardCollaborationService, CardCollaborationService>();
        services.AddScoped<ICustomFieldService, CustomFieldService>();
        services.AddScoped<ITimeTrackingService, TimeTrackingService>();
        services.AddScoped<ISavedBoardViewService, SavedBoardViewService>();
        services.AddScoped<IWorkspaceQueryService, WorkspaceQueryService>();
        services.AddScoped<ITemplateService, TemplateService>();
        services.AddScoped<IRecurringCardService, RecurringCardService>();
        services.AddScoped<BoardAutomationService>();
        services.AddScoped<IBoardAutomationService>(sp =>
            sp.GetRequiredService<BoardAutomationService>()
        );
        services.AddScoped<IAutomationRuleEngine>(sp =>
            sp.GetRequiredService<BoardAutomationService>()
        );
        services.AddScoped<IBoardWebhookService, BoardWebhookService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IDigestService, DigestService>();
        services.AddScoped<IBoardAnalyticsService, BoardAnalyticsService>();
        services.AddScoped<IBoardPortabilityService, BoardPortabilityService>();
        services.AddScoped<ICalendarFeedService, CalendarFeedService>();
        services.AddScoped<App.Core.Maintenance.IHousekeepingService, HousekeepingService>();

        if (
            string.Equals(
                configuration["UseInMemoryDatabase"],
                "true",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            var inMemoryDbName = configuration["InMemoryDatabaseName"] ?? "App_Testing";
            services.AddDbContext<AppDbContext>(
                (provider, options) =>
                {
                    options.UseInMemoryDatabase(inMemoryDbName);
                    options.AddInterceptors(
                        provider.GetRequiredService<AuditSaveChangesInterceptor>()
                    );
                }
            );

            return services;
        }

        var connectionString =
            ResolveConfiguredConnectionString(configuration)
            ?? throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is not configured."
            );

        services.AddDbContext<AppDbContext>(
            (provider, options) =>
            {
                options.UseSqlServer(
                    connectionString,
                    sql =>
                    {
                        sql.EnableRetryOnFailure();
                        sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                    }
                );
                options.AddInterceptors(provider.GetRequiredService<AuditSaveChangesInterceptor>());
            }
        );

        return services;
    }

    internal static string? ResolveConfiguredConnectionString(IConfiguration configuration)
    {
        var appName = configuration["App:Name"];
        return FirstConfigured(
            configuration.GetConnectionString("DefaultConnection"),
            configuration["ConnectionString:DefaultConnection"],
            !string.IsNullOrWhiteSpace(appName) ? configuration.GetConnectionString(appName) : null,
            !string.IsNullOrWhiteSpace(appName)
                ? configuration[$"ConnectionString:{appName}"]
                : null
        );
    }

    private static string? FirstConfigured(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (
                !string.IsNullOrWhiteSpace(candidate)
                && !string.Equals(candidate, "REPLACE_ME", StringComparison.OrdinalIgnoreCase)
            )
            {
                return candidate;
            }
        }

        return null;
    }
}
