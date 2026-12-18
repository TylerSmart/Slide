using System.Text.Json;
using App.Core.Authentication;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Notifications;
using App.Core.Ordering;
using App.Data.Auditing;
using App.Data.Entities;
using App.Data.Services;
using Microsoft.EntityFrameworkCore;

namespace App.Data.Seeding;

public sealed record DemoSeedResult(
    string TargetUsername,
    int UsersCreated,
    int FoldersCreated,
    int BoardsCreated,
    int CardsCreated,
    int NotificationsCreated,
    IReadOnlyList<string> PublicShareTokens,
    bool SkippedAlreadySeeded
);

public static class DemoDataSeeder
{
    public const string DemoCreatedBy = "DemoSeeder";
    public const string DemoPassword = "SlideDemo123!";

    private sealed record DemoUserSpec(string Username, string Email, bool IsAdmin = false);

    private sealed record ColumnSpec(
        string Title,
        ColumnStage Stage,
        string Color,
        int? WipLimit = null,
        bool EnforceWipLimit = false
    );

    private sealed record LabelSpec(string Name, string Color);

    private sealed record WorkTypeSpec(
        string Name,
        string Icon,
        string Color,
        string Description,
        int HierarchyLevel = 0,
        bool IsDefault = false,
        IReadOnlyList<string>? AllowedColumnTitles = null
    );

    private sealed record SubBoardColSpec(
        string Title,
        IReadOnlyList<string> MappedColumnTitles,
        int? WipLimit = null,
        bool EnforceWipLimit = false
    );

    private sealed record SubBoardSpec(
        string Name,
        string Description,
        string Icon,
        bool IsDefault,
        IReadOnlyList<string>? FilteredTypeNames,
        IReadOnlyList<SubBoardColSpec> Columns
    );

    private sealed record ChecklistSpec(string Title, params (string Title, bool Done)[] Items);

    private sealed record CommentSpec(Guid AuthorId, int DaysAgo, string Body);

    private sealed record TimeEntrySpec(Guid UserId, int DaysAgo, int Minutes, string Note);

    private sealed record CardSeedSpec(
        string Title,
        string ColumnTitle,
        string WorkTypeName = "Task",
        CardPriority Priority = CardPriority.Medium,
        decimal? StoryPoints = null,
        int? StartOffsetDays = null,
        int? DueOffsetDays = null,
        int CreatedDaysAgo = 7,
        int? ActiveDaysAgo = null,
        int? CompletedDaysAgo = null,
        string? SwimlaneTitle = null,
        string? ParentEpicKey = null,
        string? CoverColor = null,
        string? DescriptionMarkdown = null,
        bool IsArchived = false,
        IReadOnlyList<Guid>? AssigneeIds = null,
        IReadOnlyList<string>? LabelNames = null,
        IReadOnlyList<ChecklistSpec>? Checklists = null,
        IReadOnlyList<CommentSpec>? Comments = null,
        IReadOnlyList<TimeEntrySpec>? TimeEntries = null,
        IReadOnlyDictionary<string, object?>? CustomFields = null
    );

    private static readonly DemoUserSpec[] TeamUserSpecs =
    [
        new("maya.chen", "maya.chen@slide.demo"),
        new("liam.patel", "liam.patel@slide.demo"),
        new("sofia.rivera", "sofia.rivera@slide.demo"),
        new("marcus.brooks", "marcus.brooks@slide.demo"),
        new("priya.nair", "priya.nair@slide.demo"),
        new("owen.keller", "owen.keller@slide.demo"),
    ];

    public static async Task<DemoSeedResult> SeedAsync(
        AppDbContext dbContext,
        IPasswordHasher passwordHasher,
        string? targetEmailOrUsername = null,
        bool reset = false,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(passwordHasher);

        var now = DateTimeOffset.UtcNow;

        using var _ = AuditSaveChangesInterceptor.BeginRestoreScope();

        if (reset)
        {
            await RemoveExistingDemoDataAsync(dbContext, cancellationToken);
        }

        var (primaryUser, createdPrimary) = await ResolvePrimaryUserAsync(
            dbContext,
            passwordHasher,
            targetEmailOrUsername,
            now,
            cancellationToken
        );

        var (teamUsers, createdTeammates) = await EnsureTeamUsersAsync(
            dbContext,
            passwordHasher,
            now,
            cancellationToken
        );
        var usersCreated = (createdPrimary ? 1 : 0) + createdTeammates;

        var alreadySeeded = await dbContext.Boards.AnyAsync(
            b => b.CreatedBy == DemoCreatedBy,
            cancellationToken
        );
        if (alreadySeeded)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            var existingTokens = await dbContext
                .BoardShareLinks.Where(s => s.CreatedBy == DemoCreatedBy && s.IsActive)
                .Select(s => s.Token)
                .OrderBy(t => t)
                .ToListAsync(cancellationToken);
            return new DemoSeedResult(
                primaryUser.Username,
                usersCreated,
                0,
                0,
                0,
                0,
                existingTokens,
                SkippedAlreadySeeded: true
            );
        }

        var maya = teamUsers["maya.chen"];
        var liam = teamUsers["liam.patel"];
        var sofia = teamUsers["sofia.rivera"];
        var marcus = teamUsers["marcus.brooks"];
        var priya = teamUsers["priya.nair"];
        var owen = teamUsers["owen.keller"];

        var (folders, foldersCreated) = await EnsureFoldersAsync(
            dbContext,
            primaryUser.Id,
            now,
            cancellationToken
        );

        var totalCards = 0;
        var shareTokens = new List<string>();

        // 1. Slide Core Platform (CORE) — flagship Engineering board owned by primaryUser
        var coreCtx = SeedCorePlatformBoard(
            dbContext,
            primaryUser,
            maya,
            liam,
            sofia,
            marcus,
            priya,
            owen,
            folders["Core Engineering"],
            now
        );
        totalCards += coreCtx.CardCount;
        if (coreCtx.ShareToken is not null)
        {
            shareTokens.Add(coreCtx.ShareToken);
        }

        // 2. Q1 Mobile & Design Launch (MOB) — custom swimlanes showcase owned by primaryUser
        var mobCtx = SeedMobileLaunchBoard(
            dbContext,
            primaryUser,
            maya,
            liam,
            marcus,
            priya,
            folders["Product & Growth"],
            now
        );
        totalCards += mobCtx.CardCount;

        // 3. Cloud Infrastructure & SRE (INFRA) — shared WITH primaryUser (Editor)
        var infraCtx = SeedInfraBoard(
            dbContext,
            primaryUser,
            maya,
            sofia,
            owen,
            folders["Operations & Homelab"],
            now
        );
        totalCards += infraCtx.CardCount;

        // 4. Customer Roadmap 2026 (ROAD) — shared WITH primaryUser (Viewer) + public share
        var roadCtx = SeedRoadmapBoard(
            dbContext,
            primaryUser,
            liam,
            marcus,
            folders["Product & Growth"],
            now
        );
        totalCards += roadCtx.CardCount;
        if (roadCtx.ShareToken is not null)
        {
            shareTokens.Add(roadCtx.ShareToken);
        }

        // 5. Legacy v1 Migration (2025) (LEG) — archived project owned by primaryUser
        var legacyCtx = SeedLegacyArchivedBoard(dbContext, primaryUser, maya, now);
        totalCards += legacyCtx.CardCount;

        // Seed Notifications for primaryUser pointing to seeded cards & boards
        var notifications = BuildPrimaryUserNotifications(
            primaryUser,
            maya,
            sofia,
            coreCtx,
            mobCtx,
            infraCtx,
            now
        );
        dbContext.UserNotifications.AddRange(notifications);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new DemoSeedResult(
            primaryUser.Username,
            usersCreated,
            foldersCreated,
            BoardsCreated: 5,
            totalCards,
            notifications.Count,
            shareTokens,
            SkippedAlreadySeeded: false
        );
    }

    private sealed record SeededBoardSummary(
        Board Board,
        IReadOnlyDictionary<string, Card> CardsByKey,
        int CardCount,
        string? ShareToken
    );

    private static async Task<(User User, bool Created)> ResolvePrimaryUserAsync(
        AppDbContext dbContext,
        IPasswordHasher passwordHasher,
        string? targetEmailOrUsername,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(targetEmailOrUsername))
        {
            var normalized = targetEmailOrUsername.Trim().ToUpperInvariant();
            var matched = await dbContext.Users.FirstOrDefaultAsync(
                u => u.NormalizedEmail == normalized || u.NormalizedUsername == normalized,
                cancellationToken
            );
            if (matched is null)
            {
                throw new InvalidOperationException(
                    $"Target user '{targetEmailOrUsername}' was not found."
                );
            }
            return (matched, false);
        }

        var admin = await dbContext
            .Users.Where(u => u.IsAdmin)
            .OrderBy(u => u.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (admin is not null)
        {
            return (admin, false);
        }

        var earliest = await dbContext
            .Users.Where(u => u.CreatedBy != DemoCreatedBy)
            .OrderBy(u => u.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (earliest is not null)
        {
            return (earliest, false);
        }

        var fallbackAdmin = Stamp(
            new User
            {
                Id = Guid.NewGuid(),
                Username = "demo.admin",
                NormalizedUsername = "DEMO.ADMIN",
                Email = "admin@slide.demo",
                NormalizedEmail = "ADMIN@SLIDE.DEMO",
                PasswordHash = passwordHasher.HashPassword(DemoPassword),
                IsAdmin = true,
                Role = AppRoles.Admin,
            },
            now
        );
        dbContext.Users.Add(fallbackAdmin);
        return (fallbackAdmin, true);
    }

    private static async Task<(
        Dictionary<string, User> Users,
        int CreatedCount
    )> EnsureTeamUsersAsync(
        AppDbContext dbContext,
        IPasswordHasher passwordHasher,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var result = new Dictionary<string, User>(StringComparer.OrdinalIgnoreCase);
        var created = 0;

        foreach (var spec in TeamUserSpecs)
        {
            var normEmail = spec.Email.ToUpperInvariant();
            var normUser = spec.Username.ToUpperInvariant();
            var existing = await dbContext.Users.FirstOrDefaultAsync(
                u => u.NormalizedEmail == normEmail || u.NormalizedUsername == normUser,
                cancellationToken
            );
            if (existing is not null)
            {
                result[spec.Username] = existing;
                continue;
            }

            var user = Stamp(
                new User
                {
                    Id = Guid.NewGuid(),
                    Username = spec.Username,
                    NormalizedUsername = normUser,
                    Email = spec.Email,
                    NormalizedEmail = normEmail,
                    PasswordHash = passwordHasher.HashPassword(DemoPassword),
                    IsAdmin = spec.IsAdmin,
                    Role = spec.IsAdmin ? AppRoles.Admin : AppRoles.User,
                },
                now.AddDays(-60)
            );
            dbContext.Users.Add(user);
            result[spec.Username] = user;
            created++;
        }

        return (result, created);
    }

    private static async Task<(
        Dictionary<string, BoardFolder> Folders,
        int CreatedCount
    )> EnsureFoldersAsync(
        AppDbContext dbContext,
        Guid ownerId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var specs = new (string Name, string Color, int SortOrder)[]
        {
            ("Core Engineering", "#2563eb", 0),
            ("Product & Growth", "#9333ea", 1),
            ("Operations & Homelab", "#16a34a", 2),
        };

        var existingFolders = await dbContext
            .BoardFolders.Where(f => f.OwnerId == ownerId)
            .ToListAsync(cancellationToken);

        var folders = new Dictionary<string, BoardFolder>(StringComparer.Ordinal);
        var created = 0;

        foreach (var spec in specs)
        {
            var match = existingFolders.FirstOrDefault(f =>
                string.Equals(f.Name, spec.Name, StringComparison.OrdinalIgnoreCase)
            );
            if (match is not null)
            {
                folders[spec.Name] = match;
                continue;
            }

            var folder = Stamp(
                new BoardFolder
                {
                    Id = Guid.NewGuid(),
                    OwnerId = ownerId,
                    Name = spec.Name,
                    Color = spec.Color,
                    SortOrder = spec.SortOrder,
                },
                now.AddDays(-45)
            );
            dbContext.BoardFolders.Add(folder);
            folders[spec.Name] = folder;
            created++;
        }

        return (folders, created);
    }

    private static async Task RemoveExistingDemoDataAsync(
        AppDbContext dbContext,
        CancellationToken cancellationToken
    )
    {
        var demoBoardIds = await dbContext
            .Boards.Where(b => b.CreatedBy == DemoCreatedBy)
            .Select(b => b.Id)
            .ToListAsync(cancellationToken);

        if (demoBoardIds.Count > 0)
        {
            // Break self-referencing ParentCardId first so Card deletions respect FK_Cards_Cards_ParentCardId
            var parentCards = await dbContext
                .Cards.Where(c => demoBoardIds.Contains(c.BoardId) && c.ParentCardId != null)
                .ToListAsync(cancellationToken);
            foreach (var card in parentCards)
            {
                card.ParentCardId = null;
            }
            if (parentCards.Count > 0)
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            var demoCardIds = await dbContext
                .Cards.Where(c => demoBoardIds.Contains(c.BoardId))
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);

            var demoChecklistIds = await dbContext
                .CardChecklists.Where(cl => demoCardIds.Contains(cl.CardId))
                .Select(cl => cl.Id)
                .ToListAsync(cancellationToken);

            var demoWorkTypeIds = await dbContext
                .WorkItemTypes.Where(t => demoBoardIds.Contains(t.BoardId))
                .Select(t => t.Id)
                .ToListAsync(cancellationToken);

            var demoSubBoardIds = await dbContext
                .ProjectBoards.Where(pb => demoBoardIds.Contains(pb.BoardId))
                .Select(pb => pb.Id)
                .ToListAsync(cancellationToken);

            var demoSubColIds = await dbContext
                .ProjectBoardColumns.Where(pbc => demoSubBoardIds.Contains(pbc.ProjectBoardId))
                .Select(pbc => pbc.Id)
                .ToListAsync(cancellationToken);

            dbContext.UserNotifications.RemoveRange(
                await dbContext
                    .UserNotifications.Where(n =>
                        n.CreatedBy == DemoCreatedBy
                        || (n.BoardId != null && demoBoardIds.Contains(n.BoardId.Value))
                    )
                    .ToListAsync(cancellationToken)
            );
            dbContext.CardLinks.RemoveRange(
                await dbContext
                    .CardLinks.Where(l => demoBoardIds.Contains(l.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.CardActivities.RemoveRange(
                await dbContext
                    .CardActivities.Where(a => demoBoardIds.Contains(a.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.CardTimeEntries.RemoveRange(
                await dbContext
                    .CardTimeEntries.Where(t => demoBoardIds.Contains(t.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.CardAttachments.RemoveRange(
                await dbContext
                    .CardAttachments.Where(a => demoBoardIds.Contains(a.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.CardCustomFieldValues.RemoveRange(
                await dbContext
                    .CardCustomFieldValues.Where(v => demoBoardIds.Contains(v.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.CardComments.RemoveRange(
                await dbContext
                    .CardComments.Where(cm => demoCardIds.Contains(cm.CardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.CardChecklistItems.RemoveRange(
                await dbContext
                    .CardChecklistItems.Where(ci => demoChecklistIds.Contains(ci.ChecklistId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.CardChecklists.RemoveRange(
                await dbContext
                    .CardChecklists.Where(cl => demoChecklistIds.Contains(cl.Id))
                    .ToListAsync(cancellationToken)
            );
            dbContext.CardAssignees.RemoveRange(
                await dbContext
                    .CardAssignees.Where(ca => demoCardIds.Contains(ca.CardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.CardLabels.RemoveRange(
                await dbContext
                    .CardLabels.Where(cl => demoCardIds.Contains(cl.CardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.RecurringCardRules.RemoveRange(
                await dbContext
                    .RecurringCardRules.Where(r => demoBoardIds.Contains(r.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.BoardAutomationRules.RemoveRange(
                await dbContext
                    .BoardAutomationRules.Where(r => demoBoardIds.Contains(r.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.CardTemplates.RemoveRange(
                await dbContext
                    .CardTemplates.Where(t => demoBoardIds.Contains(t.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.SavedBoardViews.RemoveRange(
                await dbContext
                    .SavedBoardViews.Where(v => demoBoardIds.Contains(v.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.BoardShareLinks.RemoveRange(
                await dbContext
                    .BoardShareLinks.Where(s => demoBoardIds.Contains(s.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.BoardWebhooks.RemoveRange(
                await dbContext
                    .BoardWebhooks.Where(w => demoBoardIds.Contains(w.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.Cards.RemoveRange(
                await dbContext
                    .Cards.Where(c => demoBoardIds.Contains(c.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.ProjectBoardColumnStatuses.RemoveRange(
                await dbContext
                    .ProjectBoardColumnStatuses.Where(s =>
                        demoSubColIds.Contains(s.ProjectBoardColumnId)
                    )
                    .ToListAsync(cancellationToken)
            );
            dbContext.ProjectBoardColumns.RemoveRange(
                await dbContext
                    .ProjectBoardColumns.Where(c => demoSubColIds.Contains(c.Id))
                    .ToListAsync(cancellationToken)
            );
            dbContext.ProjectBoardWorkItemTypes.RemoveRange(
                await dbContext
                    .ProjectBoardWorkItemTypes.Where(t =>
                        demoSubBoardIds.Contains(t.ProjectBoardId)
                    )
                    .ToListAsync(cancellationToken)
            );
            dbContext.ProjectBoards.RemoveRange(
                await dbContext
                    .ProjectBoards.Where(pb => demoSubBoardIds.Contains(pb.Id))
                    .ToListAsync(cancellationToken)
            );
            dbContext.WorkItemTypeStatuses.RemoveRange(
                await dbContext
                    .WorkItemTypeStatuses.Where(w => demoWorkTypeIds.Contains(w.WorkItemTypeId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.WorkItemTypes.RemoveRange(
                await dbContext
                    .WorkItemTypes.Where(w => demoWorkTypeIds.Contains(w.Id))
                    .ToListAsync(cancellationToken)
            );
            dbContext.BoardCustomFields.RemoveRange(
                await dbContext
                    .BoardCustomFields.Where(f => demoBoardIds.Contains(f.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.BoardLabels.RemoveRange(
                await dbContext
                    .BoardLabels.Where(l => demoBoardIds.Contains(l.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.BoardSwimlanes.RemoveRange(
                await dbContext
                    .BoardSwimlanes.Where(s => demoBoardIds.Contains(s.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.BoardColumns.RemoveRange(
                await dbContext
                    .BoardColumns.Where(c => demoBoardIds.Contains(c.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.BoardMembers.RemoveRange(
                await dbContext
                    .BoardMembers.Where(m => demoBoardIds.Contains(m.BoardId))
                    .ToListAsync(cancellationToken)
            );
            dbContext.Boards.RemoveRange(
                await dbContext
                    .Boards.Where(b => demoBoardIds.Contains(b.Id))
                    .ToListAsync(cancellationToken)
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var leftoverFolders = await dbContext
            .BoardFolders.Where(f =>
                f.CreatedBy == DemoCreatedBy && !dbContext.BoardMembers.Any(m => m.FolderId == f.Id)
            )
            .ToListAsync(cancellationToken);
        if (leftoverFolders.Count > 0)
        {
            dbContext.BoardFolders.RemoveRange(leftoverFolders);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private static SeededBoardSummary SeedCorePlatformBoard(
        AppDbContext dbContext,
        User primaryUser,
        User maya,
        User liam,
        User sofia,
        User marcus,
        User priya,
        User owen,
        BoardFolder folder,
        DateTimeOffset now
    )
    {
        var boardCreated = now.AddDays(-52);
        var columns = new ColumnSpec[]
        {
            new("Backlog", ColumnStage.Backlog, "#64748b"),
            new("Ready", ColumnStage.Backlog, "#0ea5e9"),
            new("In Progress", ColumnStage.Active, "#2563eb", WipLimit: 4, EnforceWipLimit: false),
            new("In Review", ColumnStage.Active, "#d97706", WipLimit: 3, EnforceWipLimit: false),
            new("Done", ColumnStage.Done, "#16a34a"),
        };

        var labels = new LabelSpec[]
        {
            new("Backend", "#2563eb"),
            new("Frontend", "#9333ea"),
            new("Security", "#dc2626"),
            new("Performance", "#d97706"),
            new("UX Polish", "#0ea5e9"),
            new("Tech Debt", "#64748b"),
        };

        var workTypes = new WorkTypeSpec[]
        {
            new(
                "Epic",
                "bolt",
                "#9333ea",
                "Major cross-team initiative or quarterly milestone.",
                HierarchyLevel: 1
            ),
            new("Story", "bookmark", "#16a34a", "End-user capability ready for sprint planning."),
            new(
                "Task",
                "check_box",
                "#2563eb",
                "Engineering, infra, or QA deliverable.",
                IsDefault: true
            ),
            new("Bug", "bug_report", "#dc2626", "Product defect requiring fix and verification."),
            new(
                "Incident",
                "flag",
                "#d97706",
                "Production reliability event or escalation.",
                AllowedColumnTitles: ["In Progress", "In Review", "Done"]
            ),
        };

        var subBoards = new SubBoardSpec[]
        {
            new(
                "Main Board",
                "Full delivery workflow from intake through production release.",
                "view_kanban",
                IsDefault: true,
                FilteredTypeNames: null,
                [
                    new("Backlog", ["Backlog"]),
                    new("Ready", ["Ready"]),
                    new("In Progress", ["In Progress"], WipLimit: 4),
                    new("In Review", ["In Review"], WipLimit: 3),
                    new("Done", ["Done"]),
                ]
            ),
            new(
                "Bug & Incident Triage",
                "Focused defect & live incident queue across triage and verification.",
                "bug_report",
                IsDefault: false,
                FilteredTypeNames: ["Bug", "Incident"],
                [
                    new("Triage", ["Backlog", "Ready"]),
                    new("Investigating & Fixing", ["In Progress", "In Review"]),
                    new("Resolved", ["Done"]),
                ]
            ),
            new(
                "Sprint Delivery",
                "Active sprint board for Stories and engineering Tasks.",
                "splitscreen",
                IsDefault: false,
                FilteredTypeNames: ["Story", "Task"],
                [
                    new("Committed", ["Ready"]),
                    new("Building & Reviewing", ["In Progress", "In Review"]),
                    new("Shipped", ["Done"]),
                ]
            ),
        };

        var setup = CreateBoardGraph(
            dbContext,
            title: "Slide Core Platform",
            description: "Next-gen real-time kanban engine, OIDC federation, SignalR sync, and Jira workflow platform.",
            keyPrefix: "CORE",
            icon: "rocket_launch",
            accentColor: "#2563eb",
            backgroundType: BoardBackgroundType.Default,
            defaultDensity: CardDensity.Comfortable,
            owner: primaryUser,
            ownerFolderId: folder.Id,
            ownerIsFavorite: true,
            isArchived: false,
            archivedAt: null,
            createdAt: boardCreated,
            members:
            [
                (maya, BoardRole.Editor, null, false),
                (liam, BoardRole.Editor, null, false),
                (sofia, BoardRole.Editor, null, false),
                (marcus, BoardRole.Editor, null, false),
                (priya, BoardRole.Editor, null, false),
                (owen, BoardRole.Viewer, null, false),
            ],
            columns: columns,
            swimlanes: [],
            labels: labels,
            workTypes: workTypes,
            subBoards: subBoards
        );

        // Custom fields for CORE
        var cfKeys = FractionalIndex.GenerateNKeysBetween(null, null, 4);
        var componentField = Stamp(
            new BoardCustomField
            {
                Id = Guid.NewGuid(),
                BoardId = setup.Board.Id,
                Name = "Component",
                FieldType = CustomFieldType.Dropdown,
                OptionsJson = JsonSerializer.Serialize(
                    new[] { "Auth", "Board UI", "Sync Engine", "Database", "API" }
                ),
                ShowOnCardFace = true,
                Position = cfKeys[0],
            },
            boardCreated
        );
        var customerField = Stamp(
            new BoardCustomField
            {
                Id = Guid.NewGuid(),
                BoardId = setup.Board.Id,
                Name = "Customer",
                FieldType = CustomFieldType.Text,
                OptionsJson = "[]",
                ShowOnCardFace = true,
                Position = cfKeys[1],
            },
            boardCreated
        );
        var prField = Stamp(
            new BoardCustomField
            {
                Id = Guid.NewGuid(),
                BoardId = setup.Board.Id,
                Name = "PR Link",
                FieldType = CustomFieldType.Url,
                OptionsJson = "[]",
                ShowOnCardFace = false,
                Position = cfKeys[2],
            },
            boardCreated
        );
        var releaseReadyField = Stamp(
            new BoardCustomField
            {
                Id = Guid.NewGuid(),
                BoardId = setup.Board.Id,
                Name = "Release Ready",
                FieldType = CustomFieldType.Checkbox,
                OptionsJson = "[]",
                ShowOnCardFace = false,
                Position = cfKeys[3],
            },
            boardCreated
        );
        var customFields = new Dictionary<string, BoardCustomField>
        {
            ["Component"] = componentField,
            ["Customer"] = customerField,
            ["PR Link"] = prField,
            ["Release Ready"] = releaseReadyField,
        };
        dbContext.BoardCustomFields.AddRange(customFields.Values);

        var cardSpecs = new List<CardSeedSpec>
        {
            // CORE-1, CORE-2, CORE-3: 3 Parent Epics
            new(
                Title: "Zero-Trust Auth & OIDC Federation",
                ColumnTitle: "In Progress",
                WorkTypeName: "Epic",
                Priority: CardPriority.Urgent,
                StoryPoints: 13,
                StartOffsetDays: -14,
                DueOffsetDays: 5,
                CreatedDaysAgo: 44,
                ActiveDaysAgo: 20,
                CoverColor: "#9333ea",
                DescriptionMarkdown: "## Milestone Goals\n- Ship PKCE OIDC + step-up consent prompts\n- Unify MCP OAuth token revocation and audit logging",
                AssigneeIds: [primaryUser.Id, maya.Id],
                LabelNames: ["Security", "Backend"],
                Checklists:
                [
                    new(
                        "Release Gate Criteria",
                        ("OIDC discovery caching verified", true),
                        ("Penetration test sign-off", false)
                    ),
                ],
                Comments:
                [
                    new(
                        maya.Id,
                        2,
                        $"@{primaryUser.Username} Updated token rotation spec after review with security."
                    ),
                    new(
                        primaryUser.Id,
                        1,
                        "Looks solid — let's lock down refresh leeway before shipping CORE-4."
                    ),
                ],
                TimeEntries: [new(maya.Id, 2, 95, "OIDC discovery claim mapper")]
            ),
            new(
                Title: "Real-Time SignalR Kanban & Scale Engine",
                ColumnTitle: "In Progress",
                WorkTypeName: "Epic",
                Priority: CardPriority.High,
                StoryPoints: 13,
                StartOffsetDays: -21,
                DueOffsetDays: 10,
                CreatedDaysAgo: 48,
                ActiveDaysAgo: 28,
                CoverColor: "#2563eb",
                DescriptionMarkdown: "Sub-50ms optimistic fractional-index ordering across active SignalR board rooms.",
                AssigneeIds: [liam.Id, primaryUser.Id],
                LabelNames: ["Backend", "Performance"],
                CustomFields: new Dictionary<string, object?> { ["Component"] = "Sync Engine" }
            ),
            new(
                Title: "Material 3 Board Redesign & URL Persistence",
                ColumnTitle: "Done",
                WorkTypeName: "Epic",
                Priority: CardPriority.High,
                StoryPoints: 8,
                StartOffsetDays: -30,
                DueOffsetDays: -3,
                CreatedDaysAgo: 46,
                ActiveDaysAgo: 32,
                CompletedDaysAgo: 4,
                CoverColor: "#16a34a",
                DescriptionMarkdown: "Jira-inspired project sidebar, mobile single-column tabs, M3 controls, and full URL state hydration.",
                AssigneeIds: [priya.Id, primaryUser.Id],
                LabelNames: ["Frontend", "UX Polish"]
            ),
            // In Progress (2 more to hit WIP limit of 4)
            new(
                Title: "Fix OAuth Consent PKCE Redirect Race",
                ColumnTitle: "In Progress",
                WorkTypeName: "Bug",
                Priority: CardPriority.Urgent,
                StoryPoints: 5,
                StartOffsetDays: -4,
                DueOffsetDays: -1, // Overdue assigned to primary user
                CreatedDaysAgo: 9,
                ActiveDaysAgo: 4,
                ParentEpicKey: "CORE-1",
                CoverColor: "#dc2626",
                DescriptionMarkdown: "**Repro:** Concurrent tabs completing consent exchange invalidate code verifier.\n\nEnsure single-flight lock on `/oauth/token`.",
                AssigneeIds: [primaryUser.Id, maya.Id],
                LabelNames: ["Security", "Backend"],
                Checklists:
                [
                    new(
                        "Fix Checklist",
                        ("Reproduce race in integration test", true),
                        ("Add atomic DB consume check", true),
                        ("Verify mobile Safari callback", false)
                    ),
                ],
                Comments:
                [
                    new(
                        primaryUser.Id,
                        1,
                        "Atomic update eliminated the duplicate code exchange in E2E."
                    ),
                ],
                TimeEntries:
                [
                    new(primaryUser.Id, 1, 125, "Root cause trace & atomic lock fix"),
                    new(maya.Id, 1, 45, "Verified Safari redirect flow"),
                ],
                CustomFields: new Dictionary<string, object?>
                {
                    ["Component"] = "Auth",
                    ["Customer"] = "Northwind Health",
                    ["PR Link"] = "https://github.com/slide/core/pull/412",
                }
            ),
            new(
                Title: "Throttle Telemetry Burst & Connection Banner Backoff",
                ColumnTitle: "In Progress",
                WorkTypeName: "Incident",
                Priority: CardPriority.Urgent,
                StoryPoints: 3,
                StartOffsetDays: -1,
                DueOffsetDays: 0, // Due Today assigned to primary user
                CreatedDaysAgo: 3,
                ActiveDaysAgo: 2,
                ParentEpicKey: "CORE-2",
                CoverColor: "#d97706",
                DescriptionMarkdown: "On reconnect storms, jitter exponential backoff between 2s and 30s.",
                AssigneeIds: [primaryUser.Id, sofia.Id],
                LabelNames: ["Performance", "Backend"],
                TimeEntries: [new(sofia.Id, 1, 70, "Backoff simulation load test")],
                CustomFields: new Dictionary<string, object?>
                {
                    ["Component"] = "Sync Engine",
                    ["Customer"] = "Contoso Cloud",
                }
            ),
            // In Review (3)
            new(
                Title: "Migrate Work Type Pickers to Material Chip Listbox",
                ColumnTitle: "In Review",
                WorkTypeName: "Story",
                Priority: CardPriority.High,
                StoryPoints: 3,
                StartOffsetDays: -5,
                DueOffsetDays: 0, // Due Today assigned to primary user
                CreatedDaysAgo: 12,
                ActiveDaysAgo: 7,
                ParentEpicKey: "CORE-3",
                AssigneeIds: [priya.Id, primaryUser.Id],
                LabelNames: ["Frontend", "UX Polish"],
                CustomFields: new Dictionary<string, object?>
                {
                    ["Component"] = "Board UI",
                    ["PR Link"] = "https://github.com/slide/core/pull/418",
                    ["Release Ready"] = true,
                }
            ),
            new(
                Title: "Token Refresh Clock Skew Grace Window",
                ColumnTitle: "In Review",
                WorkTypeName: "Bug",
                Priority: CardPriority.High,
                StoryPoints: 3,
                StartOffsetDays: -3,
                DueOffsetDays: -3, // Overdue assigned to primary user
                CreatedDaysAgo: 10,
                ActiveDaysAgo: 5,
                ParentEpicKey: "CORE-1",
                AssigneeIds: [primaryUser.Id],
                LabelNames: ["Security"],
                CustomFields: new Dictionary<string, object?>
                {
                    ["Component"] = "Auth",
                    ["Customer"] = "Northwind Health",
                }
            ),
            new(
                Title: "Cursor Pagination for Large Activity Feeds",
                ColumnTitle: "In Review",
                WorkTypeName: "Task",
                Priority: CardPriority.Medium,
                StoryPoints: 5,
                StartOffsetDays: -6,
                DueOffsetDays: 2,
                CreatedDaysAgo: 15,
                ActiveDaysAgo: 8,
                ParentEpicKey: "CORE-2",
                AssigneeIds: [liam.Id, maya.Id],
                LabelNames: ["Backend", "Performance"],
                TimeEntries: [new(liam.Id, 2, 140, "Keyset index tuning")],
                CustomFields: new Dictionary<string, object?>
                {
                    ["Component"] = "Database",
                    ["PR Link"] = "https://github.com/slide/core/pull/421",
                }
            ),
            // Ready (4)
            new(
                Title: "Keyboard Shortcuts Help Modal Accessibility Audit",
                ColumnTitle: "Ready",
                WorkTypeName: "Task",
                Priority: CardPriority.Medium,
                StoryPoints: 2,
                StartOffsetDays: 1,
                DueOffsetDays: 3,
                CreatedDaysAgo: 11,
                ParentEpicKey: "CORE-3",
                AssigneeIds: [priya.Id],
                LabelNames: ["Frontend", "UX Polish"]
            ),
            new(
                Title: "Sub-Board Filtered Type Counts in Sidebar",
                ColumnTitle: "Ready",
                WorkTypeName: "Story",
                Priority: CardPriority.Medium,
                StoryPoints: 3,
                StartOffsetDays: 2,
                DueOffsetDays: 6,
                CreatedDaysAgo: 8,
                AssigneeIds: [primaryUser.Id, marcus.Id],
                LabelNames: ["Frontend"]
            ),
            new(
                Title: "Webhook Retry Dead-Letter Inspection UI",
                ColumnTitle: "Ready",
                WorkTypeName: "Story",
                Priority: CardPriority.Low,
                StoryPoints: 5,
                StartOffsetDays: 4,
                DueOffsetDays: 9,
                CreatedDaysAgo: 14,
                AssigneeIds: [liam.Id],
                LabelNames: ["Backend", "API".Replace("API", "Frontend")]
            ),
            new(
                Title: "CSV Import Date Format Auto-Detection",
                ColumnTitle: "Ready",
                WorkTypeName: "Bug",
                Priority: CardPriority.Medium,
                StoryPoints: 2,
                StartOffsetDays: 3,
                DueOffsetDays: 7,
                CreatedDaysAgo: 6,
                AssigneeIds: [maya.Id],
                LabelNames: ["Backend"],
                CustomFields: new Dictionary<string, object?> { ["Customer"] = "Apex Logistics" }
            ),
            // Backlog (4)
            new(
                Title: "Bulk Edit Custom Fields in List View",
                ColumnTitle: "Backlog",
                WorkTypeName: "Story",
                Priority: CardPriority.Medium,
                StoryPoints: 5,
                DueOffsetDays: 12,
                CreatedDaysAgo: 18,
                ParentEpicKey: "CORE-3",
                AssigneeIds: [marcus.Id],
                LabelNames: ["Frontend", "UX Polish"]
            ),
            new(
                Title: "Export Analytics Flow Report as Vector SVG",
                ColumnTitle: "Backlog",
                WorkTypeName: "Task",
                Priority: CardPriority.Low,
                StoryPoints: 3,
                CreatedDaysAgo: 20, // Unscheduled
                LabelNames: ["Frontend"]
            ),
            new(
                Title: "Refactor Legacy SignalR Group Rejoin Mutex",
                ColumnTitle: "Backlog",
                WorkTypeName: "Task",
                Priority: CardPriority.Low,
                StoryPoints: 3,
                CreatedDaysAgo: 24, // Unscheduled
                ParentEpicKey: "CORE-2",
                LabelNames: ["Tech Debt", "Backend"]
            ),
            new(
                Title: "Stale Filter Chip Focus Ring in Dark High-Contrast",
                ColumnTitle: "Backlog",
                WorkTypeName: "Bug",
                Priority: CardPriority.None,
                StoryPoints: 1,
                CreatedDaysAgo: 5, // Unscheduled
                LabelNames: ["UX Polish"]
            ),
            // Done (8 historical cards spanning past 5 weeks so Analytics CFD + Throughput + Cycle/Lead Time shine)
            new(
                Title: "Enforce Fractional Index Rebalance Threshold",
                ColumnTitle: "Done",
                WorkTypeName: "Task",
                Priority: CardPriority.High,
                StoryPoints: 5,
                DueOffsetDays: -34,
                CreatedDaysAgo: 45,
                ActiveDaysAgo: 41,
                CompletedDaysAgo: 36,
                ParentEpicKey: "CORE-2",
                AssigneeIds: [liam.Id],
                LabelNames: ["Backend", "Performance"],
                TimeEntries: [new(liam.Id, 37, 110, "Fractional index stress tests")],
                CustomFields: new Dictionary<string, object?>
                {
                    ["Component"] = "Sync Engine",
                    ["Release Ready"] = true,
                }
            ),
            new(
                Title: "Scoped Personal Access Token Expiry Badges",
                ColumnTitle: "Done",
                WorkTypeName: "Story",
                Priority: CardPriority.Medium,
                StoryPoints: 3,
                DueOffsetDays: -27,
                CreatedDaysAgo: 40,
                ActiveDaysAgo: 35,
                CompletedDaysAgo: 29,
                ParentEpicKey: "CORE-1",
                AssigneeIds: [maya.Id],
                LabelNames: ["Security", "Frontend"],
                TimeEntries: [new(maya.Id, 30, 80, "PAT table + expiry pill")]
            ),
            new(
                Title: "SQL Server Split-Query Optimization for Board Load",
                ColumnTitle: "Done",
                WorkTypeName: "Task",
                Priority: CardPriority.High,
                StoryPoints: 8,
                DueOffsetDays: -21,
                CreatedDaysAgo: 34,
                ActiveDaysAgo: 28,
                CompletedDaysAgo: 22,
                ParentEpicKey: "CORE-2",
                AssigneeIds: [primaryUser.Id, sofia.Id],
                LabelNames: ["Performance", "Backend"],
                TimeEntries: [new(primaryUser.Id, 23, 165, "EF Core query profiling")],
                CustomFields: new Dictionary<string, object?>
                {
                    ["Component"] = "Database",
                    ["Release Ready"] = true,
                }
            ),
            new(
                Title: "Public Share Token Revocation Broadcast",
                ColumnTitle: "Done",
                WorkTypeName: "Story",
                Priority: CardPriority.High,
                StoryPoints: 3,
                DueOffsetDays: -15,
                CreatedDaysAgo: 28,
                ActiveDaysAgo: 22,
                CompletedDaysAgo: 17,
                AssigneeIds: [liam.Id],
                LabelNames: ["Security", "Backend"]
            ),
            new(
                Title: "Repair Drag-Drop Target Hitbox Under Swimlanes",
                ColumnTitle: "Done",
                WorkTypeName: "Bug",
                Priority: CardPriority.High,
                StoryPoints: 2,
                DueOffsetDays: -10,
                CreatedDaysAgo: 22,
                ActiveDaysAgo: 16,
                CompletedDaysAgo: 12,
                ParentEpicKey: "CORE-3",
                AssigneeIds: [priya.Id],
                LabelNames: ["Frontend", "UX Polish"]
            ),
            new(
                Title: "Mitigate Memory Leak on Disconnected WebSocket Clients",
                ColumnTitle: "Done",
                WorkTypeName: "Incident",
                Priority: CardPriority.Urgent,
                StoryPoints: 5,
                DueOffsetDays: -8,
                CreatedDaysAgo: 14,
                ActiveDaysAgo: 12,
                CompletedDaysAgo: 9,
                ParentEpicKey: "CORE-2",
                AssigneeIds: [sofia.Id, primaryUser.Id],
                LabelNames: ["Backend", "Performance"],
                TimeEntries: [new(sofia.Id, 9, 90, "Heap dump verification")]
            ),
            new(
                Title: "Implement Bi-Directional URL Query State Sync",
                ColumnTitle: "Done",
                WorkTypeName: "Story",
                Priority: CardPriority.High,
                StoryPoints: 5,
                DueOffsetDays: -4,
                CreatedDaysAgo: 13,
                ActiveDaysAgo: 9,
                CompletedDaysAgo: 4,
                ParentEpicKey: "CORE-3",
                AssigneeIds: [primaryUser.Id, priya.Id],
                LabelNames: ["Frontend", "UX Polish"],
                CustomFields: new Dictionary<string, object?>
                {
                    ["Component"] = "Board UI",
                    ["Release Ready"] = true,
                }
            ),
            new(
                Title: "Automate Nightly Board Backup Export Integrity Check",
                ColumnTitle: "Done",
                WorkTypeName: "Task",
                Priority: CardPriority.Medium,
                StoryPoints: 2,
                DueOffsetDays: -1,
                CreatedDaysAgo: 9,
                ActiveDaysAgo: 5,
                CompletedDaysAgo: 1,
                AssigneeIds: [maya.Id],
                LabelNames: ["Backend", "Tech Debt"]
            ),
            // 2 Archived cards so Archive panel has items
            new(
                Title: "Experimental GraphQL Prototype (Superseded)",
                ColumnTitle: "Backlog",
                WorkTypeName: "Task",
                Priority: CardPriority.Low,
                StoryPoints: 3,
                CreatedDaysAgo: 50,
                IsArchived: true,
                LabelNames: ["Tech Debt"]
            ),
            new(
                Title: "Duplicate Webhook Rate-Limit Alert",
                ColumnTitle: "Done",
                WorkTypeName: "Bug",
                Priority: CardPriority.Low,
                StoryPoints: 1,
                CreatedDaysAgo: 38,
                ActiveDaysAgo: 36,
                CompletedDaysAgo: 33,
                IsArchived: true,
                LabelNames: ["Backend"]
            ),
        };

        var cardsByKey = AddCardsToBoard(
            dbContext,
            setup,
            actor: primaryUser,
            cardSpecs: cardSpecs,
            customFields: customFields,
            now: now
        );

        // Blocking & related CardLinks so cards display the Blocked badge & link graph
        if (
            cardsByKey.TryGetValue("CORE-7", out var tokenBug)
            && cardsByKey.TryGetValue("CORE-4", out var pkceBug)
        )
        {
            dbContext.CardLinks.Add(
                Stamp(
                    new CardLink
                    {
                        Id = Guid.NewGuid(),
                        BoardId = setup.Board.Id,
                        SourceCardId = tokenBug.Id,
                        TargetCardId = pkceBug.Id,
                        LinkType = CardLinkType.Blocks,
                        CreatedByUserId = primaryUser.Id,
                    },
                    now.AddDays(-2)
                )
            );
        }
        if (
            cardsByKey.TryGetValue("CORE-1", out var authEpic)
            && cardsByKey.TryGetValue("CORE-2", out var engineEpic)
        )
        {
            dbContext.CardLinks.Add(
                Stamp(
                    new CardLink
                    {
                        Id = Guid.NewGuid(),
                        BoardId = setup.Board.Id,
                        SourceCardId = authEpic.Id,
                        TargetCardId = engineEpic.Id,
                        LinkType = CardLinkType.RelatedTo,
                        CreatedByUserId = maya.Id,
                    },
                    now.AddDays(-10)
                )
            );
        }

        // Saved views
        var bugType = setup.WorkTypes["Bug"];
        dbContext.SavedBoardViews.AddRange(
            Stamp(
                new SavedBoardView
                {
                    Id = Guid.NewGuid(),
                    BoardId = setup.Board.Id,
                    CreatedByUserId = primaryUser.Id,
                    Name = "Active Bugs (List)",
                    ViewMode = "list",
                    FilterJson = JsonSerializer.Serialize(
                        new { workTypeId = bugType.Id, groupBy = "none" }
                    ),
                    IsShared = true,
                },
                now.AddDays(-14)
            ),
            Stamp(
                new SavedBoardView
                {
                    Id = Guid.NewGuid(),
                    BoardId = setup.Board.Id,
                    CreatedByUserId = primaryUser.Id,
                    Name = "Priority Swimlanes",
                    ViewMode = "board",
                    FilterJson = JsonSerializer.Serialize(new { groupBy = "priority" }),
                    IsShared = true,
                },
                now.AddDays(-10)
            ),
            Stamp(
                new SavedBoardView
                {
                    Id = Guid.NewGuid(),
                    BoardId = setup.Board.Id,
                    CreatedByUserId = primaryUser.Id,
                    Name = "Sprint Schedule",
                    ViewMode = "calendar",
                    FilterJson = JsonSerializer.Serialize(new { dueState = "dueSoon" }),
                    IsShared = false,
                },
                now.AddDays(-5)
            )
        );

        // Automations & Card templates & Recurring rule
        var inReviewCol = setup.Columns["In Review"];
        var doneCol = setup.Columns["Done"];
        var readyCol = setup.Columns["Ready"];
        var securityLabel = setup.Labels["Security"];

        dbContext.BoardAutomationRules.AddRange(
            Stamp(
                new BoardAutomationRule
                {
                    Id = Guid.NewGuid(),
                    BoardId = setup.Board.Id,
                    Name = "Escalate Security Items in Review",
                    IsEnabled = true,
                    TriggerType = AutomationTriggerType.CardMovedToColumn,
                    TriggerColumnId = inReviewCol.Id,
                    ActionType = AutomationActionType.AddLabel,
                    ActionLabelId = securityLabel.Id,
                    ExecutionCount = 4,
                    LastTriggeredAt = now.AddDays(-2),
                },
                now.AddDays(-25)
            ),
            Stamp(
                new BoardAutomationRule
                {
                    Id = Guid.NewGuid(),
                    BoardId = setup.Board.Id,
                    Name = "Stop Active Timers When Done",
                    IsEnabled = true,
                    TriggerType = AutomationTriggerType.CardMovedToStage,
                    TriggerStage = ColumnStage.Done,
                    ActionType = AutomationActionType.StopActiveTimers,
                    ExecutionCount = 9,
                    LastTriggeredAt = now.AddDays(-1),
                },
                now.AddDays(-25)
            )
        );

        dbContext.CardTemplates.AddRange(
            Stamp(
                new CardTemplate
                {
                    Id = Guid.NewGuid(),
                    BoardId = setup.Board.Id,
                    Name = "Bug Report",
                    TitlePattern = "[Bug] {{summary}}",
                    DescriptionMarkdown =
                        "## Environment\n- Version:\n- Browser:\n\n## Steps to Reproduce\n1. ",
                    Priority = CardPriority.High,
                    StoryPoints = 2,
                    CoverColor = "#dc2626",
                    LabelIdsJson = JsonSerializer.Serialize(new[] { setup.Labels["Backend"].Id }),
                    ChecklistsJson = JsonSerializer.Serialize(
                        new[]
                        {
                            new
                            {
                                Title = "Triage Steps",
                                Items = new[]
                                {
                                    "Confirm reproducer",
                                    "Write regression test",
                                    "Verify in staging",
                                },
                            },
                        }
                    ),
                },
                now.AddDays(-30)
            ),
            Stamp(
                new CardTemplate
                {
                    Id = Guid.NewGuid(),
                    BoardId = setup.Board.Id,
                    Name = "Release Checklist",
                    TitlePattern = "Release Train v{{version}}",
                    DescriptionMarkdown =
                        "## Release Cutover\nTrack canary rollout, migration verification, and changelog sign-off.",
                    Priority = CardPriority.Medium,
                    StoryPoints = 3,
                    LabelIdsJson = JsonSerializer.Serialize(
                        new[] { setup.Labels["Backend"].Id, setup.Labels["Security"].Id }
                    ),
                    ChecklistsJson = JsonSerializer.Serialize(
                        new[]
                        {
                            new
                            {
                                Title = "Release Gates",
                                Items = new[]
                                {
                                    "Run E2E suite",
                                    "Review EF migrations",
                                    "Notify customer channels",
                                },
                            },
                        }
                    ),
                },
                now.AddDays(-28)
            )
        );

        dbContext.RecurringCardRules.Add(
            Stamp(
                new RecurringCardRule
                {
                    Id = Guid.NewGuid(),
                    BoardId = setup.Board.Id,
                    Name = "Weekly Dependency & CVE Audit",
                    TitlePattern = "Weekly CVE & NuGet/npm Security Sweep",
                    DescriptionMarkdown =
                        "Run `dotnet list package --vulnerable` and `npm audit` on main.",
                    Priority = CardPriority.Medium,
                    TargetColumnId = readyCol.Id,
                    CreatedByUserId = primaryUser.Id,
                    Frequency = RecurrenceFrequency.Weekly,
                    IntervalDays = 7,
                    NextRunAt = now.AddDays(3),
                    LastRunAt = now.AddDays(-4),
                    IsEnabled = true,
                },
                now.AddDays(-20)
            )
        );

        const string coreShareToken = "demo-slide-core-roadmap";
        dbContext.BoardShareLinks.Add(
            Stamp(
                new BoardShareLink
                {
                    Id = Guid.NewGuid(),
                    BoardId = setup.Board.Id,
                    Token = coreShareToken,
                    IsActive = true,
                },
                now.AddDays(-14)
            )
        );

        return new SeededBoardSummary(setup.Board, cardsByKey, cardSpecs.Count, coreShareToken);
    }

    private static SeededBoardSummary SeedMobileLaunchBoard(
        AppDbContext dbContext,
        User primaryUser,
        User maya,
        User liam,
        User marcus,
        User priya,
        BoardFolder folder,
        DateTimeOffset now
    )
    {
        var boardCreated = now.AddDays(-35);
        var columns = new ColumnSpec[]
        {
            new("Backlog", ColumnStage.Backlog, "#64748b"),
            new("In Design", ColumnStage.Active, "#9333ea", WipLimit: 3),
            new("In Development", ColumnStage.Active, "#2563eb", WipLimit: 4),
            new("Shipped", ColumnStage.Done, "#16a34a"),
        };

        var labels = new LabelSpec[]
        {
            new("iOS", "#2563eb"),
            new("Android", "#16a34a"),
            new("Design", "#9333ea"),
            new("Copy", "#d97706"),
        };

        var setup = CreateBoardGraph(
            dbContext,
            title: "Q1 Mobile & Design Launch",
            description: "PWA offline install flow, Material 3 tokens, swipe gestures, and product launch campaign.",
            keyPrefix: "MOB",
            icon: "palette",
            accentColor: "#9333ea",
            backgroundType: BoardBackgroundType.Tint,
            defaultDensity: CardDensity.Comfortable,
            owner: primaryUser,
            ownerFolderId: folder.Id,
            ownerIsFavorite: true,
            isArchived: false,
            archivedAt: null,
            createdAt: boardCreated,
            members:
            [
                (maya, BoardRole.Editor, null, false),
                (liam, BoardRole.Editor, null, false),
                (marcus, BoardRole.Editor, null, false),
                (priya, BoardRole.Editor, null, false),
            ],
            columns: columns,
            swimlanes:
            [
                ("iOS & Android PWA", "#9333ea"),
                ("Design System", "#0ea5e9"),
                ("Launch Marketing", "#d97706"),
            ],
            labels: labels,
            workTypes: null,
            subBoards:
            [
                new(
                    "Main Board",
                    "All Q1 mobile engineering, design, and launch tracks.",
                    "view_kanban",
                    IsDefault: true,
                    FilteredTypeNames: null,
                    [
                        new("Backlog", ["Backlog"]),
                        new("In Design", ["In Design"], WipLimit: 3),
                        new("In Development", ["In Development"], WipLimit: 4),
                        new("Shipped", ["Shipped"]),
                    ]
                ),
                new(
                    "Design Review",
                    "Focused board for design critiques and engineering handoff.",
                    "dashboard",
                    IsDefault: false,
                    FilteredTypeNames: ["Story", "Task"],
                    [
                        new("Design Queue", ["Backlog", "In Design"]),
                        new("Handoff", ["In Development"]),
                        new("Approved", ["Shipped"]),
                    ]
                ),
            ]
        );

        var cardSpecs = new List<CardSeedSpec>
        {
            new(
                Title: "PWA Offline Install & Push Prompt Flow",
                ColumnTitle: "In Development",
                WorkTypeName: "Epic",
                Priority: CardPriority.High,
                StoryPoints: 8,
                StartOffsetDays: -10,
                DueOffsetDays: 4,
                CreatedDaysAgo: 30,
                ActiveDaysAgo: 15,
                SwimlaneTitle: "iOS & Android PWA",
                CoverColor: "#9333ea",
                AssigneeIds: [primaryUser.Id, liam.Id],
                LabelNames: ["iOS", "Android"]
            ),
            new(
                Title: "Swipe Column Tabs Touch Momentum Tuning",
                ColumnTitle: "In Development",
                WorkTypeName: "Task",
                Priority: CardPriority.High,
                StoryPoints: 3,
                StartOffsetDays: -2,
                DueOffsetDays: 0, // Due Today assigned to primary user
                CreatedDaysAgo: 8,
                ActiveDaysAgo: 4,
                SwimlaneTitle: "iOS & Android PWA",
                ParentEpicKey: "MOB-1",
                AssigneeIds: [primaryUser.Id],
                LabelNames: ["iOS", "Android"]
            ),
            new(
                Title: "Fix Android Splash Icon Maskable Padding",
                ColumnTitle: "Backlog",
                WorkTypeName: "Bug",
                Priority: CardPriority.Medium,
                StoryPoints: 2,
                DueOffsetDays: 5,
                CreatedDaysAgo: 6,
                SwimlaneTitle: "iOS & Android PWA",
                ParentEpicKey: "MOB-1",
                AssigneeIds: [liam.Id],
                LabelNames: ["Android"]
            ),
            new(
                Title: "Service Worker Update Toast Timing on iOS",
                ColumnTitle: "Shipped",
                WorkTypeName: "Story",
                Priority: CardPriority.Medium,
                StoryPoints: 3,
                DueOffsetDays: -5,
                CreatedDaysAgo: 21,
                ActiveDaysAgo: 15,
                CompletedDaysAgo: 6,
                SwimlaneTitle: "iOS & Android PWA",
                ParentEpicKey: "MOB-1",
                AssigneeIds: [maya.Id],
                LabelNames: ["iOS"]
            ),
            new(
                Title: "Finalize Material 3 Elevation & Chip Density Tokens",
                ColumnTitle: "In Design",
                WorkTypeName: "Story",
                Priority: CardPriority.High,
                StoryPoints: 5,
                StartOffsetDays: -3,
                DueOffsetDays: 1,
                CreatedDaysAgo: 14,
                ActiveDaysAgo: 6,
                SwimlaneTitle: "Design System",
                CoverColor: "#0ea5e9",
                AssigneeIds: [priya.Id, primaryUser.Id],
                LabelNames: ["Design"],
                Checklists:
                [
                    new(
                        "Token QA",
                        ("Light contrast >= 4.5:1", true),
                        ("Dark AMOLED contrast verified", false)
                    ),
                ]
            ),
            new(
                Title: "Card Cover Aspect Ratio Clamp on 360px Viewports",
                ColumnTitle: "In Design",
                WorkTypeName: "Bug",
                Priority: CardPriority.Medium,
                StoryPoints: 2,
                CreatedDaysAgo: 7,
                ActiveDaysAgo: 3,
                SwimlaneTitle: "Design System",
                AssigneeIds: [priya.Id],
                LabelNames: ["Design"]
            ),
            new(
                Title: "Adaptive Compact Header Navigation Buttons",
                ColumnTitle: "Shipped",
                WorkTypeName: "Story",
                Priority: CardPriority.High,
                StoryPoints: 5,
                DueOffsetDays: -12,
                CreatedDaysAgo: 25,
                ActiveDaysAgo: 20,
                CompletedDaysAgo: 13,
                SwimlaneTitle: "Design System",
                AssigneeIds: [priya.Id, primaryUser.Id],
                LabelNames: ["Design"],
                TimeEntries: [new(priya.Id, 14, 150, "Responsive flex header polish")]
            ),
            new(
                Title: "Empty State Illustrations & Dark Mode Palettes",
                ColumnTitle: "Backlog",
                WorkTypeName: "Task",
                Priority: CardPriority.Low,
                StoryPoints: 2,
                DueOffsetDays: 11,
                CreatedDaysAgo: 12,
                SwimlaneTitle: "Design System",
                AssigneeIds: [priya.Id],
                LabelNames: ["Design"]
            ),
            new(
                Title: "Product Hunt Launch Walkthrough Video",
                ColumnTitle: "In Development",
                WorkTypeName: "Task",
                Priority: CardPriority.High,
                StoryPoints: 5,
                StartOffsetDays: -4,
                DueOffsetDays: 2,
                CreatedDaysAgo: 15,
                ActiveDaysAgo: 7,
                SwimlaneTitle: "Launch Marketing",
                CoverColor: "#d97706",
                AssigneeIds: [marcus.Id, primaryUser.Id],
                LabelNames: ["Copy"],
                Comments:
                [
                    new(marcus.Id, 1, "Uploaded rough cut — need final List/Analytics capture."),
                ]
            ),
            new(
                Title: "Self-Hosters Migration Blog & Docker Compose Guide",
                ColumnTitle: "Shipped",
                WorkTypeName: "Story",
                Priority: CardPriority.Medium,
                StoryPoints: 3,
                DueOffsetDays: -7,
                CreatedDaysAgo: 20,
                ActiveDaysAgo: 14,
                CompletedDaysAgo: 8,
                SwimlaneTitle: "Launch Marketing",
                AssigneeIds: [marcus.Id],
                LabelNames: ["Copy"]
            ),
            new(
                Title: "Release Notes & Migration Checklist Draft",
                ColumnTitle: "Backlog",
                WorkTypeName: "Task",
                Priority: CardPriority.Medium,
                StoryPoints: 2,
                DueOffsetDays: 8,
                CreatedDaysAgo: 9,
                SwimlaneTitle: "Launch Marketing",
                AssigneeIds: [marcus.Id],
                LabelNames: ["Copy"]
            ),
            new(
                Title: "Interactive Demo Sandbox Seed Dataset",
                ColumnTitle: "Shipped",
                WorkTypeName: "Task",
                Priority: CardPriority.High,
                StoryPoints: 5,
                DueOffsetDays: -1,
                CreatedDaysAgo: 10,
                ActiveDaysAgo: 6,
                CompletedDaysAgo: 2,
                SwimlaneTitle: "iOS & Android PWA",
                AssigneeIds: [primaryUser.Id, maya.Id],
                LabelNames: ["iOS", "Design"]
            ),
        };

        var cardsByKey = AddCardsToBoard(dbContext, setup, primaryUser, cardSpecs, null, now);
        return new SeededBoardSummary(setup.Board, cardsByKey, cardSpecs.Count, ShareToken: null);
    }

    private static SeededBoardSummary SeedInfraBoard(
        AppDbContext dbContext,
        User primaryUser,
        User maya,
        User sofia,
        User owen,
        BoardFolder folderForPrimary,
        DateTimeOffset now
    )
    {
        var boardCreated = now.AddDays(-40);
        var columns = new ColumnSpec[]
        {
            new("Triage", ColumnStage.Backlog, "#64748b"),
            new("Scheduled", ColumnStage.Backlog, "#0ea5e9"),
            new("In Progress", ColumnStage.Active, "#2563eb", WipLimit: 3),
            new("Verified", ColumnStage.Done, "#16a34a"),
        };

        var labels = new LabelSpec[]
        {
            new("Kubernetes", "#2563eb"),
            new("SQL Server", "#d97706"),
            new("TLS / Network", "#16a34a"),
            new("Monitoring", "#9333ea"),
        };

        var setup = CreateBoardGraph(
            dbContext,
            title: "Cloud Infrastructure & SRE",
            description: "Production cluster upgrades, SQL Server HA backups, automated TLS rotation, and TrueNAS homelab nodes.",
            keyPrefix: "INFRA",
            icon: "dns",
            accentColor: "#16a34a",
            backgroundType: BoardBackgroundType.Grid,
            defaultDensity: CardDensity.Compact,
            owner: sofia,
            ownerFolderId: null,
            ownerIsFavorite: true,
            isArchived: false,
            archivedAt: null,
            createdAt: boardCreated,
            members:
            [
                (primaryUser, BoardRole.Editor, folderForPrimary.Id, false),
                (maya, BoardRole.Editor, null, false),
                (owen, BoardRole.Viewer, null, false),
            ],
            columns: columns,
            swimlanes: [],
            labels: labels,
            workTypes: null,
            subBoards: null
        );

        var cardSpecs = new List<CardSeedSpec>
        {
            new(
                Title: "Kubernetes 1.33 Control Plane Upgrade",
                ColumnTitle: "In Progress",
                WorkTypeName: "Epic",
                Priority: CardPriority.High,
                StoryPoints: 8,
                StartOffsetDays: -5,
                DueOffsetDays: 3,
                CreatedDaysAgo: 25,
                ActiveDaysAgo: 10,
                CoverColor: "#16a34a",
                AssigneeIds: [sofia.Id, primaryUser.Id],
                LabelNames: ["Kubernetes"]
            ),
            new(
                Title: "Automate Let's Encrypt Wildcard Renewal Check",
                ColumnTitle: "In Progress",
                WorkTypeName: "Task",
                Priority: CardPriority.Urgent,
                StoryPoints: 3,
                StartOffsetDays: -3,
                DueOffsetDays: -1, // Overdue for primary user
                CreatedDaysAgo: 10,
                ActiveDaysAgo: 5,
                AssigneeIds: [primaryUser.Id, sofia.Id],
                LabelNames: ["TLS / Network", "Monitoring"],
                Comments:
                [
                    new(
                        sofia.Id,
                        1,
                        $"@{primaryUser.Username} DNS-01 TXT propagation timed out on edge node; added 45s poll."
                    ),
                ]
            ),
            new(
                Title: "Quarterly SQL Server Point-in-Time Restore Drill",
                ColumnTitle: "Scheduled",
                WorkTypeName: "Story",
                Priority: CardPriority.High,
                StoryPoints: 5,
                StartOffsetDays: 2,
                DueOffsetDays: 5,
                CreatedDaysAgo: 14,
                AssigneeIds: [primaryUser.Id, maya.Id],
                LabelNames: ["SQL Server"],
                Checklists:
                [
                    new(
                        "Restore Verification",
                        ("Restore backup to isolated staging", true),
                        ("Run EF migration check", false)
                    ),
                ]
            ),
            new(
                Title: "Fix Terraform State Drift on Ingress NLB Listener",
                ColumnTitle: "Triage",
                WorkTypeName: "Bug",
                Priority: CardPriority.High,
                StoryPoints: 3,
                DueOffsetDays: 2,
                CreatedDaysAgo: 4,
                AssigneeIds: [sofia.Id],
                LabelNames: ["TLS / Network", "Kubernetes"]
            ),
            new(
                Title: "Configure Prometheus Alert for p99 API Latency > 400ms",
                ColumnTitle: "Scheduled",
                WorkTypeName: "Task",
                Priority: CardPriority.Medium,
                StoryPoints: 2,
                DueOffsetDays: 7,
                CreatedDaysAgo: 12,
                AssigneeIds: [sofia.Id],
                LabelNames: ["Monitoring"]
            ),
            new(
                Title: "Upgrade TrueNAS ZFS Pool Scrub Alerts",
                ColumnTitle: "Triage",
                WorkTypeName: "Task",
                Priority: CardPriority.Low,
                StoryPoints: 2,
                CreatedDaysAgo: 18,
                AssigneeIds: [primaryUser.Id],
                LabelNames: ["Monitoring"]
            ),
            new(
                Title: "Enable Read-Committed Snapshot Isolation on Slide DB",
                ColumnTitle: "Verified",
                WorkTypeName: "Task",
                Priority: CardPriority.High,
                StoryPoints: 3,
                DueOffsetDays: -14,
                CreatedDaysAgo: 26,
                ActiveDaysAgo: 20,
                CompletedDaysAgo: 15,
                AssigneeIds: [sofia.Id, maya.Id],
                LabelNames: ["SQL Server"],
                TimeEntries: [new(sofia.Id, 16, 65, "RCSI rollout validation")]
            ),
            new(
                Title: "Rotate Container Registry Pull Credentials",
                ColumnTitle: "Verified",
                WorkTypeName: "Task",
                Priority: CardPriority.Medium,
                StoryPoints: 1,
                DueOffsetDays: -6,
                CreatedDaysAgo: 15,
                ActiveDaysAgo: 9,
                CompletedDaysAgo: 7,
                AssigneeIds: [primaryUser.Id],
                LabelNames: ["Kubernetes"]
            ),
        };

        var cardsByKey = AddCardsToBoard(dbContext, setup, sofia, cardSpecs, null, now);
        if (
            cardsByKey.TryGetValue("INFRA-4", out var driftBug)
            && cardsByKey.TryGetValue("INFRA-1", out var k8sEpic)
        )
        {
            dbContext.CardLinks.Add(
                Stamp(
                    new CardLink
                    {
                        Id = Guid.NewGuid(),
                        BoardId = setup.Board.Id,
                        SourceCardId = driftBug.Id,
                        TargetCardId = k8sEpic.Id,
                        LinkType = CardLinkType.Blocks,
                        CreatedByUserId = sofia.Id,
                    },
                    now.AddDays(-2)
                )
            );
        }

        return new SeededBoardSummary(setup.Board, cardsByKey, cardSpecs.Count, ShareToken: null);
    }

    private static SeededBoardSummary SeedRoadmapBoard(
        AppDbContext dbContext,
        User primaryUser,
        User liam,
        User marcus,
        BoardFolder folderForPrimary,
        DateTimeOffset now
    )
    {
        var boardCreated = now.AddDays(-30);
        var columns = new ColumnSpec[]
        {
            new("Exploring", ColumnStage.Backlog, "#64748b"),
            new("Planned", ColumnStage.Backlog, "#d97706"),
            new("Building", ColumnStage.Active, "#2563eb"),
            new("Launched", ColumnStage.Done, "#16a34a"),
        };

        var labels = new LabelSpec[]
        {
            new("Enterprise", "#2563eb"),
            new("Integrations", "#9333ea"),
            new("Self-Hosted", "#16a34a"),
            new("AI / MCP", "#d97706"),
        };

        var setup = CreateBoardGraph(
            dbContext,
            title: "Customer Roadmap 2026",
            description: "Public-facing product milestones shared with design partners and customers.",
            keyPrefix: "ROAD",
            icon: "lightbulb",
            accentColor: "#d97706",
            backgroundType: BoardBackgroundType.Dots,
            defaultDensity: CardDensity.Detailed,
            owner: marcus,
            ownerFolderId: null,
            ownerIsFavorite: true,
            isArchived: false,
            archivedAt: null,
            createdAt: boardCreated,
            members:
            [
                (liam, BoardRole.Editor, null, false),
                (primaryUser, BoardRole.Viewer, folderForPrimary.Id, false),
            ],
            columns: columns,
            swimlanes: [],
            labels: labels,
            workTypes: null,
            subBoards: null
        );

        var cardSpecs = new List<CardSeedSpec>
        {
            new(
                Title: "MCP Server Tooling for Automated Triage",
                ColumnTitle: "Building",
                WorkTypeName: "Epic",
                Priority: CardPriority.High,
                StoryPoints: 8,
                StartOffsetDays: -8,
                DueOffsetDays: 10,
                CreatedDaysAgo: 24,
                ActiveDaysAgo: 12,
                CoverColor: "#d97706",
                AssigneeIds: [liam.Id, marcus.Id],
                LabelNames: ["AI / MCP", "Integrations"]
            ),
            new(
                Title: "Bi-Directional Slack & Webhook Notifications",
                ColumnTitle: "Planned",
                WorkTypeName: "Story",
                Priority: CardPriority.Medium,
                StoryPoints: 5,
                DueOffsetDays: 14,
                CreatedDaysAgo: 18,
                AssigneeIds: [marcus.Id],
                LabelNames: ["Integrations", "Enterprise"]
            ),
            new(
                Title: "GitHub PR Status Sync Inside Card Drawer",
                ColumnTitle: "Building",
                WorkTypeName: "Story",
                Priority: CardPriority.High,
                StoryPoints: 5,
                StartOffsetDays: -2,
                DueOffsetDays: 6,
                CreatedDaysAgo: 16,
                ActiveDaysAgo: 5,
                ParentEpicKey: "ROAD-1",
                AssigneeIds: [liam.Id],
                LabelNames: ["Integrations"],
                Comments:
                [
                    new(
                        marcus.Id,
                        2,
                        "Three design partners voted for automatic PR preview badges."
                    ),
                ]
            ),
            new(
                Title: "Granular SAML Group Role Mapping",
                ColumnTitle: "Exploring",
                WorkTypeName: "Story",
                Priority: CardPriority.Medium,
                StoryPoints: 5,
                CreatedDaysAgo: 20,
                AssigneeIds: [marcus.Id],
                LabelNames: ["Enterprise", "Self-Hosted"]
            ),
            new(
                Title: "URL State & Deep Linkable Board Filters",
                ColumnTitle: "Launched",
                WorkTypeName: "Story",
                Priority: CardPriority.High,
                StoryPoints: 3,
                DueOffsetDays: -2,
                CreatedDaysAgo: 15,
                ActiveDaysAgo: 9,
                CompletedDaysAgo: 2,
                CoverColor: "#16a34a",
                AssigneeIds: [liam.Id],
                LabelNames: ["Self-Hosted"]
            ),
            new(
                Title: "iCal Subscribe Feed & Due Date Reminders",
                ColumnTitle: "Launched",
                WorkTypeName: "Story",
                Priority: CardPriority.Medium,
                StoryPoints: 3,
                DueOffsetDays: -11,
                CreatedDaysAgo: 25,
                ActiveDaysAgo: 18,
                CompletedDaysAgo: 11,
                AssigneeIds: [marcus.Id],
                LabelNames: ["Integrations"]
            ),
        };

        var cardsByKey = AddCardsToBoard(dbContext, setup, marcus, cardSpecs, null, now);
        const string roadShareToken = "demo-customer-roadmap";
        dbContext.BoardShareLinks.Add(
            Stamp(
                new BoardShareLink
                {
                    Id = Guid.NewGuid(),
                    BoardId = setup.Board.Id,
                    Token = roadShareToken,
                    IsActive = true,
                },
                now.AddDays(-10)
            )
        );

        return new SeededBoardSummary(setup.Board, cardsByKey, cardSpecs.Count, roadShareToken);
    }

    private static SeededBoardSummary SeedLegacyArchivedBoard(
        AppDbContext dbContext,
        User primaryUser,
        User maya,
        DateTimeOffset now
    )
    {
        var boardCreated = now.AddDays(-110);
        var archivedAt = now.AddDays(-35);
        var setup = CreateBoardGraph(
            dbContext,
            title: "Legacy v1 Migration (2025)",
            description: "Completed transition from the legacy v1 tracker schema and attachment store.",
            keyPrefix: "LEG",
            icon: "work",
            accentColor: "#475569",
            backgroundType: BoardBackgroundType.Default,
            defaultDensity: CardDensity.Compact,
            owner: primaryUser,
            ownerFolderId: null,
            ownerIsFavorite: false,
            isArchived: true,
            archivedAt: archivedAt,
            createdAt: boardCreated,
            members: [(maya, BoardRole.Editor, null, false)],
            columns:
            [
                new("Queued", ColumnStage.Backlog, "#64748b"),
                new("Migrating", ColumnStage.Active, "#2563eb"),
                new("Completed", ColumnStage.Done, "#16a34a"),
            ],
            swimlanes: [],
            labels: [new("Archive", "#475569")],
            workTypes: null,
            subBoards: null
        );

        var cardSpecs = new List<CardSeedSpec>
        {
            new(
                Title: "Archive Legacy SQLite Snapshot",
                ColumnTitle: "Completed",
                Priority: CardPriority.Medium,
                StoryPoints: 3,
                CreatedDaysAgo: 95,
                ActiveDaysAgo: 80,
                CompletedDaysAgo: 60,
                AssigneeIds: [primaryUser.Id]
            ),
            new(
                Title: "Verify Attachment Checksums Post-Cutover",
                ColumnTitle: "Completed",
                Priority: CardPriority.High,
                StoryPoints: 2,
                CreatedDaysAgo: 70,
                ActiveDaysAgo: 55,
                CompletedDaysAgo: 42,
                AssigneeIds: [maya.Id]
            ),
            new(
                Title: "Decommission Legacy Poll Endpoint",
                ColumnTitle: "Completed",
                Priority: CardPriority.Low,
                StoryPoints: 1,
                CreatedDaysAgo: 50,
                ActiveDaysAgo: 44,
                CompletedDaysAgo: 38,
                AssigneeIds: [primaryUser.Id]
            ),
        };

        var cardsByKey = AddCardsToBoard(dbContext, setup, primaryUser, cardSpecs, null, now);
        return new SeededBoardSummary(setup.Board, cardsByKey, cardSpecs.Count, ShareToken: null);
    }

    private sealed record BoardGraphSetup(
        Board Board,
        IReadOnlyDictionary<string, BoardColumn> Columns,
        IReadOnlyDictionary<string, BoardSwimlane> Swimlanes,
        IReadOnlyDictionary<string, BoardLabel> Labels,
        IReadOnlyDictionary<string, WorkItemType> WorkTypes
    );

    private static BoardGraphSetup CreateBoardGraph(
        AppDbContext dbContext,
        string title,
        string description,
        string keyPrefix,
        string icon,
        string accentColor,
        BoardBackgroundType backgroundType,
        CardDensity defaultDensity,
        User owner,
        Guid? ownerFolderId,
        bool ownerIsFavorite,
        bool isArchived,
        DateTimeOffset? archivedAt,
        DateTimeOffset createdAt,
        IReadOnlyList<(User User, BoardRole Role, Guid? FolderId, bool IsFavorite)> members,
        IReadOnlyList<ColumnSpec> columns,
        IReadOnlyList<(string Title, string Color)> swimlanes,
        IReadOnlyList<LabelSpec> labels,
        IReadOnlyList<WorkTypeSpec>? workTypes,
        IReadOnlyList<SubBoardSpec>? subBoards
    )
    {
        var boardId = Guid.NewGuid();
        var board = Stamp(
            new Board
            {
                Id = boardId,
                Title = title,
                Description = description,
                KeyPrefix = keyPrefix,
                NextCardNumber = 1,
                Icon = icon,
                AccentColor = accentColor,
                BackgroundType = backgroundType,
                DefaultCardDensity = defaultDensity,
                OwnerId = owner.Id,
                IsArchived = isArchived,
                ArchivedAt = archivedAt,
            },
            createdAt
        );
        dbContext.Boards.Add(board);

        // Members (Owner first, then distinct teammates)
        var addedMemberIds = new HashSet<Guid> { owner.Id };
        dbContext.BoardMembers.Add(
            Stamp(
                new BoardMember
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    UserId = owner.Id,
                    Role = BoardRole.Owner,
                    IsFavorite = ownerIsFavorite,
                    FolderId = ownerFolderId,
                },
                createdAt
            )
        );
        foreach (var (user, role, folderId, isFav) in members)
        {
            if (!addedMemberIds.Add(user.Id))
            {
                continue;
            }
            dbContext.BoardMembers.Add(
                Stamp(
                    new BoardMember
                    {
                        Id = Guid.NewGuid(),
                        BoardId = boardId,
                        UserId = user.Id,
                        Role = role,
                        IsFavorite = isFav,
                        FolderId = folderId,
                    },
                    createdAt
                )
            );
        }

        // Columns
        var colKeys = FractionalIndex.GenerateNKeysBetween(null, null, columns.Count);
        var colMap = new Dictionary<string, BoardColumn>(StringComparer.Ordinal);
        var colEntities = new List<BoardColumn>(columns.Count);
        for (var i = 0; i < columns.Count; i++)
        {
            var spec = columns[i];
            var col = Stamp(
                new BoardColumn
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    Title = spec.Title,
                    Position = colKeys[i],
                    Color = spec.Color,
                    WipLimit = spec.WipLimit,
                    EnforceWipLimit = spec.EnforceWipLimit,
                    Stage = spec.Stage,
                },
                createdAt
            );
            colEntities.Add(col);
            colMap[spec.Title] = col;
        }
        dbContext.BoardColumns.AddRange(colEntities);

        // Swimlanes
        var laneMap = new Dictionary<string, BoardSwimlane>(StringComparer.Ordinal);
        if (swimlanes.Count > 0)
        {
            var laneKeys = FractionalIndex.GenerateNKeysBetween(null, null, swimlanes.Count);
            for (var i = 0; i < swimlanes.Count; i++)
            {
                var lane = Stamp(
                    new BoardSwimlane
                    {
                        Id = Guid.NewGuid(),
                        BoardId = boardId,
                        Title = swimlanes[i].Title,
                        Color = swimlanes[i].Color,
                        Position = laneKeys[i],
                    },
                    createdAt
                );
                laneMap[lane.Title] = lane;
                dbContext.BoardSwimlanes.Add(lane);
            }
        }

        // Labels
        var labelMap = new Dictionary<string, BoardLabel>(StringComparer.Ordinal);
        foreach (var spec in labels)
        {
            var label = Stamp(
                new BoardLabel
                {
                    Id = Guid.NewGuid(),
                    BoardId = boardId,
                    Name = spec.Name,
                    Color = spec.Color,
                },
                createdAt
            );
            labelMap[spec.Name] = label;
            dbContext.BoardLabels.Add(label);
        }

        // Work item types
        var typeMap = new Dictionary<string, WorkItemType>(StringComparer.Ordinal);
        if (workTypes is null)
        {
            var defaults = ProjectWorkflowDefaultsHelper.BuildDefaultWorkItemTypes(boardId);
            foreach (var t in defaults)
            {
                Stamp(t, createdAt);
                typeMap[t.Name] = t;
            }
            dbContext.WorkItemTypes.AddRange(defaults);
        }
        else
        {
            var typeKeys = FractionalIndex.GenerateNKeysBetween(null, null, workTypes.Count);
            for (var i = 0; i < workTypes.Count; i++)
            {
                var spec = workTypes[i];
                var entity = Stamp(
                    new WorkItemType
                    {
                        Id = Guid.NewGuid(),
                        BoardId = boardId,
                        Name = spec.Name,
                        Icon = spec.Icon,
                        Color = spec.Color,
                        Description = spec.Description,
                        HierarchyLevel = spec.HierarchyLevel,
                        IsDefault = spec.IsDefault,
                        Position = typeKeys[i],
                    },
                    createdAt
                );
                typeMap[spec.Name] = entity;
                dbContext.WorkItemTypes.Add(entity);

                if (spec.AllowedColumnTitles is { Count: > 0 })
                {
                    foreach (var colTitle in spec.AllowedColumnTitles)
                    {
                        if (colMap.TryGetValue(colTitle, out var col))
                        {
                            dbContext.WorkItemTypeStatuses.Add(
                                new WorkItemTypeStatus
                                {
                                    WorkItemTypeId = entity.Id,
                                    StatusColumnId = col.Id,
                                }
                            );
                        }
                    }
                }
            }
        }

        // Project Sub-Boards
        if (subBoards is null)
        {
            var defaultPb = ProjectWorkflowDefaultsHelper.BuildDefaultProjectBoard(
                boardId,
                colEntities
            );
            StampProjectBoardGraph(defaultPb, createdAt);
            dbContext.ProjectBoards.Add(defaultPb);
        }
        else
        {
            var pbKeys = FractionalIndex.GenerateNKeysBetween(null, null, subBoards.Count);
            for (var i = 0; i < subBoards.Count; i++)
            {
                var spec = subBoards[i];
                var pb = Stamp(
                    new ProjectBoard
                    {
                        Id = Guid.NewGuid(),
                        BoardId = boardId,
                        Name = spec.Name,
                        Description = spec.Description,
                        Icon = spec.Icon,
                        IsDefault = spec.IsDefault,
                        Position = pbKeys[i],
                    },
                    createdAt
                );

                if (spec.FilteredTypeNames is { Count: > 0 })
                {
                    foreach (var typeName in spec.FilteredTypeNames)
                    {
                        if (typeMap.TryGetValue(typeName, out var wit))
                        {
                            pb.FilteredWorkItemTypes.Add(
                                new ProjectBoardWorkItemType
                                {
                                    ProjectBoardId = pb.Id,
                                    WorkItemTypeId = wit.Id,
                                }
                            );
                        }
                    }
                }

                var subColKeys = FractionalIndex.GenerateNKeysBetween(
                    null,
                    null,
                    spec.Columns.Count
                );
                for (var c = 0; c < spec.Columns.Count; c++)
                {
                    var colSpec = spec.Columns[c];
                    var pbCol = Stamp(
                        new ProjectBoardColumn
                        {
                            Id = Guid.NewGuid(),
                            ProjectBoardId = pb.Id,
                            Title = colSpec.Title,
                            Position = subColKeys[c],
                            WipLimit = colSpec.WipLimit,
                            EnforceWipLimit = colSpec.EnforceWipLimit,
                        },
                        createdAt
                    );
                    foreach (var statusTitle in colSpec.MappedColumnTitles)
                    {
                        if (colMap.TryGetValue(statusTitle, out var statusCol))
                        {
                            pbCol.MappedStatuses.Add(
                                new ProjectBoardColumnStatus
                                {
                                    ProjectBoardColumnId = pbCol.Id,
                                    StatusColumnId = statusCol.Id,
                                }
                            );
                        }
                    }
                    pb.Columns.Add(pbCol);
                }

                dbContext.ProjectBoards.Add(pb);
            }
        }

        return new BoardGraphSetup(board, colMap, laneMap, labelMap, typeMap);
    }

    private static void StampProjectBoardGraph(ProjectBoard pb, DateTimeOffset createdAt)
    {
        Stamp(pb, createdAt);
        foreach (var col in pb.Columns)
        {
            Stamp(col, createdAt);
        }
    }

    private static Dictionary<string, Card> AddCardsToBoard(
        AppDbContext dbContext,
        BoardGraphSetup setup,
        User actor,
        IReadOnlyList<CardSeedSpec> cardSpecs,
        IReadOnlyDictionary<string, BoardCustomField>? customFields,
        DateTimeOffset now
    )
    {
        var cardsByKey = new Dictionary<string, Card>(StringComparer.Ordinal);
        if (cardSpecs.Count == 0)
        {
            return cardsByKey;
        }

        var posKeys = FractionalIndex.GenerateNKeysBetween(null, null, cardSpecs.Count);
        var defaultType =
            setup.WorkTypes.Values.FirstOrDefault(t => t.IsDefault)
            ?? setup.WorkTypes.Values.First();
        var backlogStageCol =
            setup.Columns.Values.FirstOrDefault(c => c.Stage == ColumnStage.Backlog)
            ?? setup.Columns.Values.First();
        var activeStageCol =
            setup.Columns.Values.FirstOrDefault(c => c.Stage == ColumnStage.Active)
            ?? setup.Columns.Values.First();

        for (var i = 0; i < cardSpecs.Count; i++)
        {
            var spec = cardSpecs[i];
            var number = i + 1;
            var cardKey = $"{setup.Board.KeyPrefix}-{number}";
            var col = setup.Columns[spec.ColumnTitle];
            var wit = setup.WorkTypes.TryGetValue(spec.WorkTypeName, out var foundWit)
                ? foundWit
                : defaultType;
            var swimlaneId =
                spec.SwimlaneTitle is not null
                && setup.Swimlanes.TryGetValue(spec.SwimlaneTitle, out var lane)
                    ? lane.Id
                    : (Guid?)null;

            Guid? parentCardId =
                spec.ParentEpicKey is not null
                && cardsByKey.TryGetValue(spec.ParentEpicKey, out var parentCard)
                    ? parentCard.Id
                    : null;

            var createdAt = now.AddDays(-spec.CreatedDaysAgo);
            DateTimeOffset? completedAt = spec.CompletedDaysAgo.HasValue
                ? now.AddDays(-spec.CompletedDaysAgo.Value)
                : (col.Stage == ColumnStage.Done ? createdAt.AddHours(6) : null);

            DateTimeOffset? activeAt = null;
            if (spec.ActiveDaysAgo.HasValue)
            {
                var candidate = now.AddDays(-spec.ActiveDaysAgo.Value);
                activeAt = candidate < createdAt ? createdAt.AddHours(4) : candidate;
            }

            var modifiedAt = completedAt ?? activeAt ?? createdAt;
            var archivedAt = spec.IsArchived ? modifiedAt.AddDays(2) : (DateTimeOffset?)null;

            DateTimeOffset? startDate = spec.StartOffsetDays.HasValue
                ? UtcMidday(now.AddDays(spec.StartOffsetDays.Value))
                : null;
            DateTimeOffset? dueDate = spec.DueOffsetDays.HasValue
                ? UtcMidday(now.AddDays(spec.DueOffsetDays.Value))
                : null;

            var card = Stamp(
                new Card
                {
                    Id = Guid.NewGuid(),
                    BoardId = setup.Board.Id,
                    ColumnId = col.Id,
                    SwimlaneId = swimlaneId,
                    WorkItemTypeId = wit.Id,
                    ParentCardId = parentCardId,
                    CardNumber = number,
                    CardKey = cardKey,
                    Title = spec.Title,
                    DescriptionMarkdown = spec.DescriptionMarkdown,
                    Position = posKeys[i],
                    Priority = spec.Priority,
                    StartDate = startDate,
                    DueDate = dueDate,
                    CompletedAt = completedAt,
                    ColumnEnteredAt = completedAt ?? activeAt ?? createdAt,
                    StoryPoints = spec.StoryPoints,
                    CoverColor = spec.CoverColor,
                    IsArchived = spec.IsArchived,
                    ArchivedAt = archivedAt,
                },
                createdAt,
                modifiedAt
            );

            dbContext.Cards.Add(card);
            cardsByKey[cardKey] = card;

            // Assignees (deduplicated)
            if (spec.AssigneeIds is { Count: > 0 })
            {
                var seenUsers = new HashSet<Guid>();
                foreach (var userId in spec.AssigneeIds)
                {
                    if (!seenUsers.Add(userId))
                    {
                        continue;
                    }
                    dbContext.CardAssignees.Add(
                        new CardAssignee
                        {
                            CardId = card.Id,
                            UserId = userId,
                            AssignedAt = createdAt.AddMinutes(15),
                        }
                    );
                }
            }

            // Labels (deduplicated)
            if (spec.LabelNames is { Count: > 0 })
            {
                var seenLabels = new HashSet<Guid>();
                foreach (var labelName in spec.LabelNames)
                {
                    if (setup.Labels.TryGetValue(labelName, out var lbl) && seenLabels.Add(lbl.Id))
                    {
                        dbContext.CardLabels.Add(
                            new CardLabel { CardId = card.Id, LabelId = lbl.Id }
                        );
                    }
                }
            }

            // Checklists
            if (spec.Checklists is { Count: > 0 })
            {
                var clKeys = FractionalIndex.GenerateNKeysBetween(
                    null,
                    null,
                    spec.Checklists.Count
                );
                for (var c = 0; c < spec.Checklists.Count; c++)
                {
                    var clSpec = spec.Checklists[c];
                    var checklist = Stamp(
                        new CardChecklist
                        {
                            Id = Guid.NewGuid(),
                            CardId = card.Id,
                            Title = clSpec.Title,
                            Position = clKeys[c],
                        },
                        createdAt.AddHours(1)
                    );
                    dbContext.CardChecklists.Add(checklist);

                    if (clSpec.Items.Length > 0)
                    {
                        var itemKeys = FractionalIndex.GenerateNKeysBetween(
                            null,
                            null,
                            clSpec.Items.Length
                        );
                        for (var k = 0; k < clSpec.Items.Length; k++)
                        {
                            dbContext.CardChecklistItems.Add(
                                Stamp(
                                    new CardChecklistItem
                                    {
                                        Id = Guid.NewGuid(),
                                        ChecklistId = checklist.Id,
                                        Title = clSpec.Items[k].Title,
                                        IsCompleted = clSpec.Items[k].Done,
                                        Position = itemKeys[k],
                                    },
                                    createdAt.AddHours(2)
                                )
                            );
                        }
                    }
                }
            }

            // Comments
            if (spec.Comments is { Count: > 0 })
            {
                foreach (var comment in spec.Comments)
                {
                    dbContext.CardComments.Add(
                        Stamp(
                            new CardComment
                            {
                                Id = Guid.NewGuid(),
                                CardId = card.Id,
                                AuthorId = comment.AuthorId,
                                BodyMarkdown = comment.Body,
                            },
                            now.AddDays(-comment.DaysAgo)
                        )
                    );
                }
            }

            // Time entries
            if (spec.TimeEntries is { Count: > 0 })
            {
                foreach (var entry in spec.TimeEntries)
                {
                    var start = now.AddDays(-entry.DaysAgo).AddHours(-2);
                    var seconds = entry.Minutes * 60;
                    dbContext.CardTimeEntries.Add(
                        Stamp(
                            new CardTimeEntry
                            {
                                Id = Guid.NewGuid(),
                                BoardId = setup.Board.Id,
                                CardId = card.Id,
                                UserId = entry.UserId,
                                StartedAt = start,
                                EndedAt = start.AddSeconds(seconds),
                                DurationSeconds = seconds,
                                Note = entry.Note,
                                IsManual = true,
                            },
                            start
                        )
                    );
                }
            }

            // Custom fields
            if (spec.CustomFields is not null && customFields is not null)
            {
                foreach (var (fieldName, rawValue) in spec.CustomFields)
                {
                    if (!customFields.TryGetValue(fieldName, out var field))
                    {
                        continue;
                    }
                    var cfValue = Stamp(
                        new CardCustomFieldValue
                        {
                            Id = Guid.NewGuid(),
                            BoardId = setup.Board.Id,
                            CardId = card.Id,
                            CustomFieldId = field.Id,
                        },
                        createdAt.AddHours(1)
                    );
                    switch (field.FieldType)
                    {
                        case CustomFieldType.Checkbox:
                            cfValue.BoolValue = rawValue as bool?;
                            break;
                        case CustomFieldType.Number:
                            cfValue.NumberValue = rawValue is null
                                ? null
                                : Convert.ToDecimal(rawValue);
                            break;
                        case CustomFieldType.Date:
                            cfValue.DateValue = rawValue as DateTimeOffset?;
                            break;
                        default:
                            cfValue.TextValue = rawValue?.ToString();
                            break;
                    }
                    dbContext.CardCustomFieldValues.Add(cfValue);
                }
            }

            // Historical CardActivities for analytics CFD / throughput / lead & cycle time
            var primaryActorId = spec.AssigneeIds?.FirstOrDefault() ?? actor.Id;
            var startStage =
                col.Stage == ColumnStage.Backlog
                && !spec.ActiveDaysAgo.HasValue
                && !completedAt.HasValue
                    ? col.Stage
                    : ColumnStage.Backlog;
            var startColumn = startStage == ColumnStage.Backlog ? backlogStageCol : col;

            dbContext.CardActivities.Add(
                new CardActivity
                {
                    Id = Guid.NewGuid(),
                    BoardId = setup.Board.Id,
                    CardId = card.Id,
                    ActorUserId = primaryActorId,
                    EventType = CardActivityType.Created,
                    ToColumnId = startColumn.Id,
                    ToStage = startStage,
                    Summary = $"Created {cardKey}",
                    OccurredAt = createdAt,
                }
            );

            if (activeAt.HasValue)
            {
                var activeCol = col.Stage == ColumnStage.Active ? col : activeStageCol;
                dbContext.CardActivities.Add(
                    new CardActivity
                    {
                        Id = Guid.NewGuid(),
                        BoardId = setup.Board.Id,
                        CardId = card.Id,
                        ActorUserId = primaryActorId,
                        EventType = CardActivityType.Moved,
                        FromColumnId = backlogStageCol.Id,
                        ToColumnId = activeCol.Id,
                        FromStage = ColumnStage.Backlog,
                        ToStage = ColumnStage.Active,
                        Summary = $"Moved {cardKey} to {activeCol.Title}",
                        OccurredAt = activeAt.Value,
                    }
                );
            }

            if (completedAt.HasValue)
            {
                var fromCol = spec.ActiveDaysAgo.HasValue ? activeStageCol : backlogStageCol;
                var fromStage = spec.ActiveDaysAgo.HasValue
                    ? ColumnStage.Active
                    : ColumnStage.Backlog;
                dbContext.CardActivities.Add(
                    new CardActivity
                    {
                        Id = Guid.NewGuid(),
                        BoardId = setup.Board.Id,
                        CardId = card.Id,
                        ActorUserId = primaryActorId,
                        EventType = CardActivityType.Moved,
                        FromColumnId = fromCol.Id,
                        ToColumnId = col.Id,
                        FromStage = fromStage,
                        ToStage = ColumnStage.Done,
                        Summary = $"Moved {cardKey} to {col.Title}",
                        OccurredAt = completedAt.Value,
                    }
                );
            }
        }

        setup.Board.NextCardNumber = cardSpecs.Count + 1;
        return cardsByKey;
    }

    private static List<UserNotification> BuildPrimaryUserNotifications(
        User primaryUser,
        User maya,
        User sofia,
        SeededBoardSummary core,
        SeededBoardSummary mob,
        SeededBoardSummary infra,
        DateTimeOffset now
    )
    {
        var list = new List<UserNotification>();

        if (core.CardsByKey.TryGetValue("CORE-4", out var pkceCard))
        {
            list.Add(
                Stamp(
                    new UserNotification
                    {
                        Id = Guid.NewGuid(),
                        UserId = primaryUser.Id,
                        Type = NotificationType.Overdue,
                        Title = $"{pkceCard.CardKey} is overdue",
                        Body = $"{pkceCard.Title} is blocking release verification.",
                        ActionUrl = $"/boards/{core.Board.Id}/cards/{pkceCard.CardKey}",
                        BoardId = core.Board.Id,
                        CardId = pkceCard.Id,
                        IsRead = false,
                    },
                    now.AddHours(-3)
                )
            );
        }

        if (core.CardsByKey.TryGetValue("CORE-1", out var epicCard))
        {
            list.Add(
                Stamp(
                    new UserNotification
                    {
                        Id = Guid.NewGuid(),
                        UserId = primaryUser.Id,
                        Type = NotificationType.Mentioned,
                        Title = $"{maya.Username} mentioned you on {epicCard.CardKey}",
                        Body = "Updated token rotation spec after review with security.",
                        ActionUrl = $"/boards/{core.Board.Id}/cards/{epicCard.CardKey}",
                        BoardId = core.Board.Id,
                        CardId = epicCard.Id,
                        IsRead = false,
                    },
                    now.AddHours(-8)
                )
            );
        }

        if (infra.CardsByKey.TryGetValue("INFRA-2", out var tlsCard))
        {
            list.Add(
                Stamp(
                    new UserNotification
                    {
                        Id = Guid.NewGuid(),
                        UserId = primaryUser.Id,
                        Type = NotificationType.BoardShared,
                        Title = $"{sofia.Username} shared {infra.Board.Title}",
                        Body = $"You were added as Editor and assigned {tlsCard.CardKey}.",
                        ActionUrl = $"/boards/{infra.Board.Id}/cards/{tlsCard.CardKey}",
                        BoardId = infra.Board.Id,
                        CardId = tlsCard.Id,
                        IsRead = false,
                    },
                    now.AddDays(-1)
                )
            );
        }

        if (mob.CardsByKey.TryGetValue("MOB-2", out var swipeCard))
        {
            list.Add(
                Stamp(
                    new UserNotification
                    {
                        Id = Guid.NewGuid(),
                        UserId = primaryUser.Id,
                        Type = NotificationType.DueSoon,
                        Title = $"{swipeCard.CardKey} is due today",
                        Body = swipeCard.Title,
                        ActionUrl = $"/boards/{mob.Board.Id}/cards/{swipeCard.CardKey}",
                        BoardId = mob.Board.Id,
                        CardId = swipeCard.Id,
                        IsRead = true,
                        ReadAt = now.AddHours(-5),
                    },
                    now.AddDays(-1)
                )
            );
        }

        if (core.CardsByKey.TryGetValue("CORE-5", out var incidentCard))
        {
            list.Add(
                Stamp(
                    new UserNotification
                    {
                        Id = Guid.NewGuid(),
                        UserId = primaryUser.Id,
                        Type = NotificationType.CardAssigned,
                        Title = $"Assigned {incidentCard.CardKey}",
                        Body = incidentCard.Title,
                        ActionUrl = $"/boards/{core.Board.Id}/cards/{incidentCard.CardKey}",
                        BoardId = core.Board.Id,
                        CardId = incidentCard.Id,
                        IsRead = true,
                        ReadAt = now.AddDays(-1),
                    },
                    now.AddDays(-2)
                )
            );
        }

        return list;
    }

    private static DateTimeOffset UtcMidday(DateTimeOffset dt) =>
        new(dt.UtcDateTime.Date.AddHours(12), TimeSpan.Zero);

    private static T Stamp<T>(T entity, DateTimeOffset createdAt, DateTimeOffset? modifiedAt = null)
        where T : IAuditable
    {
        entity.CreatedAt = createdAt;
        entity.ModifiedAt = modifiedAt ?? createdAt;
        entity.CreatedBy = DemoCreatedBy;
        entity.ModifiedBy = DemoCreatedBy;
        return entity;
    }
}
