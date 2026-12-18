using App.Core.Authentication;
using App.Core.Boards;
using App.Data;
using App.Data.Entities;
using App.Data.Seeding;
using App.Data.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class DemoDataSeederTests
{
    [TestMethod]
    public async Task SeedAsync_FirstRun_SeedsCompleteRealisticWorkspaceAndNotifications()
    {
        await using var dbContext = CreateInMemoryDbContext();
        var hasher = new PasswordHasher();
        var admin = SeedAdminUser(dbContext, hasher);
        await dbContext.SaveChangesAsync();

        var result = await DemoDataSeeder.SeedAsync(dbContext, hasher, admin.Email);

        Assert.IsFalse(result.SkippedAlreadySeeded);
        Assert.AreEqual(admin.Username, result.TargetUsername);
        Assert.AreEqual(6, result.UsersCreated);
        Assert.AreEqual(3, result.FoldersCreated);
        Assert.AreEqual(5, result.BoardsCreated);
        Assert.IsGreaterThan(40, result.CardsCreated);
        Assert.AreEqual(5, result.NotificationsCreated);
        CollectionAssert.AreEquivalent(
            new[] { "demo-customer-roadmap", "demo-slide-core-roadmap" },
            result.PublicShareTokens.ToArray()
        );

        var boards = await dbContext.Boards.ToListAsync();
        Assert.HasCount(5, boards);

        var coreBoard = boards.Single(b => b.KeyPrefix == "CORE");
        var mobBoard = boards.Single(b => b.KeyPrefix == "MOB");
        var infraBoard = boards.Single(b => b.KeyPrefix == "INFRA");
        var roadBoard = boards.Single(b => b.KeyPrefix == "ROAD");
        var legacyBoard = boards.Single(b => b.KeyPrefix == "LEG");

        Assert.IsFalse(coreBoard.IsArchived);
        Assert.IsFalse(mobBoard.IsArchived);
        Assert.IsFalse(infraBoard.IsArchived);
        Assert.IsFalse(roadBoard.IsArchived);
        Assert.IsTrue(legacyBoard.IsArchived);

        var coreCards = await dbContext.Cards.Where(c => c.BoardId == coreBoard.Id).ToListAsync();
        Assert.IsGreaterThanOrEqualTo(20, coreCards.Count);
        var maxCoreCardNumber = coreCards.Max(c => c.CardNumber);
        Assert.IsGreaterThan(maxCoreCardNumber, coreBoard.NextCardNumber);

        Assert.IsGreaterThan(
            0,
            await dbContext.WorkItemTypes.CountAsync(t => t.BoardId == coreBoard.Id)
        );
        Assert.IsTrue(
            await dbContext.WorkItemTypes.AnyAsync(t =>
                t.BoardId == coreBoard.Id && t.Name == "Incident"
            )
        );
        Assert.IsGreaterThan(
            1,
            await dbContext.ProjectBoards.CountAsync(pb => pb.BoardId == coreBoard.Id)
        );
        Assert.IsGreaterThan(
            0,
            await dbContext.BoardCustomFields.CountAsync(f => f.BoardId == coreBoard.Id)
        );
        Assert.IsGreaterThan(
            0,
            await dbContext.CardLinks.CountAsync(l => l.BoardId == coreBoard.Id)
        );
        Assert.IsGreaterThan(
            0,
            await dbContext.CardTimeEntries.CountAsync(t => t.BoardId == coreBoard.Id)
        );
        Assert.IsGreaterThan(
            0,
            await dbContext.CardActivities.CountAsync(a => a.BoardId == coreBoard.Id)
        );
        Assert.IsGreaterThan(
            0,
            await dbContext.CardComments.CountAsync(c =>
                coreCards.Select(x => x.Id).Contains(c.CardId)
            )
        );
        Assert.IsGreaterThan(
            0,
            await dbContext.CardChecklists.CountAsync(cl =>
                coreCards.Select(x => x.Id).Contains(cl.CardId)
            )
        );

        var adminNotifications = await dbContext
            .UserNotifications.Where(n => n.UserId == admin.Id)
            .ToListAsync();
        Assert.HasCount(5, adminNotifications);
        Assert.AreEqual(3, adminNotifications.Count(n => !n.IsRead));
        Assert.AreEqual(2, adminNotifications.Count(n => n.IsRead));
    }

    [TestMethod]
    public async Task SeedAsync_SecondRunWithoutReset_IsIdempotent()
    {
        await using var dbContext = CreateInMemoryDbContext();
        var hasher = new PasswordHasher();
        var admin = SeedAdminUser(dbContext, hasher);
        await dbContext.SaveChangesAsync();

        var first = await DemoDataSeeder.SeedAsync(dbContext, hasher, admin.Username);
        Assert.IsFalse(first.SkippedAlreadySeeded);

        var userCountBefore = await dbContext.Users.CountAsync();
        var boardCountBefore = await dbContext.Boards.CountAsync();
        var cardCountBefore = await dbContext.Cards.CountAsync();
        var folderCountBefore = await dbContext.BoardFolders.CountAsync();
        var notifCountBefore = await dbContext.UserNotifications.CountAsync();

        var second = await DemoDataSeeder.SeedAsync(dbContext, hasher, admin.Username);

        Assert.IsTrue(second.SkippedAlreadySeeded);
        Assert.AreEqual(0, second.UsersCreated);
        Assert.AreEqual(0, second.FoldersCreated);
        Assert.AreEqual(0, second.BoardsCreated);
        Assert.AreEqual(0, second.CardsCreated);
        Assert.AreEqual(0, second.NotificationsCreated);
        CollectionAssert.AreEquivalent(
            first.PublicShareTokens.ToArray(),
            second.PublicShareTokens.ToArray()
        );

        Assert.AreEqual(userCountBefore, await dbContext.Users.CountAsync());
        Assert.AreEqual(boardCountBefore, await dbContext.Boards.CountAsync());
        Assert.AreEqual(cardCountBefore, await dbContext.Cards.CountAsync());
        Assert.AreEqual(folderCountBefore, await dbContext.BoardFolders.CountAsync());
        Assert.AreEqual(notifCountBefore, await dbContext.UserNotifications.CountAsync());
    }

    [TestMethod]
    public async Task SeedAsync_CoreBoard_ProducesRichFlowAnalyticsMetrics()
    {
        await using var dbContext = CreateInMemoryDbContext();
        var hasher = new PasswordHasher();
        var admin = SeedAdminUser(dbContext, hasher);
        await dbContext.SaveChangesAsync();

        await DemoDataSeeder.SeedAsync(dbContext, hasher, admin.Email);
        var coreBoard = await dbContext.Boards.SingleAsync(b => b.KeyPrefix == "CORE");

        var analyticsService = new BoardAnalyticsService(dbContext);
        var analytics = await analyticsService.GetBoardAnalyticsAsync(
            admin.Id,
            coreBoard.Id,
            windowDays: 30
        );

        Assert.HasCount(30, analytics.CumulativeFlow);
        Assert.IsGreaterThan(0, analytics.WeeklyThroughput.Sum(w => w.CompletedCards));
        Assert.IsGreaterThan(0, analytics.CompletedInWindowCount);
        Assert.IsNotNull(analytics.AverageCycleTimeHours);
        Assert.IsGreaterThan(0d, analytics.AverageCycleTimeHours.Value);
        Assert.IsNotNull(analytics.AverageLeadTimeHours);
        Assert.IsGreaterThan(0d, analytics.AverageLeadTimeHours.Value);
    }

    [TestMethod]
    public async Task SeedAsync_WithResetTrue_ReplacesDemoDataWithoutTouchingExistingUserBoards()
    {
        await using var dbContext = CreateInMemoryDbContext();
        var hasher = new PasswordHasher();
        var admin = SeedAdminUser(dbContext, hasher);

        var keepBoard = new Board
        {
            Id = Guid.NewGuid(),
            Title = "Existing User Board",
            Description = "Should never be touched by DemoSeeder --reset",
            KeyPrefix = "KEEP",
            NextCardNumber = 1,
            OwnerId = admin.Id,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-10),
            CreatedBy = admin.Username,
            ModifiedAt = DateTimeOffset.UtcNow.AddDays(-10),
            ModifiedBy = admin.Username,
        };
        dbContext.Boards.Add(keepBoard);
        dbContext.BoardMembers.Add(
            new BoardMember
            {
                Id = Guid.NewGuid(),
                BoardId = keepBoard.Id,
                UserId = admin.Id,
                Role = BoardRole.Owner,
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-10),
                CreatedBy = admin.Username,
                ModifiedAt = DateTimeOffset.UtcNow.AddDays(-10),
                ModifiedBy = admin.Username,
            }
        );
        await dbContext.SaveChangesAsync();

        var initial = await DemoDataSeeder.SeedAsync(dbContext, hasher, admin.Email);
        Assert.IsFalse(initial.SkippedAlreadySeeded);

        var resetResult = await DemoDataSeeder.SeedAsync(
            dbContext,
            hasher,
            admin.Email,
            reset: true
        );

        Assert.IsFalse(resetResult.SkippedAlreadySeeded);
        Assert.AreEqual(5, resetResult.BoardsCreated);
        Assert.IsTrue(await dbContext.Boards.AnyAsync(b => b.Id == keepBoard.Id));
        Assert.AreEqual(
            5,
            await dbContext.Boards.CountAsync(b => b.CreatedBy == DemoDataSeeder.DemoCreatedBy)
        );
        Assert.AreEqual(
            3,
            await dbContext.BoardFolders.CountAsync(f =>
                f.CreatedBy == DemoDataSeeder.DemoCreatedBy
            )
        );
    }

    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"DemoSeederTests_{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }

    private static User SeedAdminUser(AppDbContext dbContext, PasswordHasher hasher)
    {
        var now = DateTimeOffset.UtcNow.AddDays(-30);
        var admin = new User
        {
            Id = Guid.NewGuid(),
            Username = "test",
            NormalizedUsername = "TEST",
            Email = "test@test.com",
            NormalizedEmail = "TEST@TEST.COM",
            PasswordHash = hasher.HashPassword("TestPass123!"),
            IsAdmin = true,
            Role = AppRoles.Admin,
            CreatedAt = now,
            CreatedBy = "System",
            ModifiedAt = now,
            ModifiedBy = "System",
        };
        dbContext.Users.Add(admin);
        return admin;
    }
}
