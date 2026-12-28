using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;
using Microsoft.AspNetCore.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class UserManagementIntegrationTests
{
    private AppWebApplicationFactory _factory = null!;

    [TestInitialize]
    public void Setup()
    {
        _factory = new AppWebApplicationFactory();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _factory.Dispose();
    }

    [TestMethod]
    public async Task AdminCanListUsersPromoteDemoteDeleteAndIssueRoleScopedInvites()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("Authentication:Registration:Mode", "FirstUserOnly")
        );

        using var adminClient = factory.CreateClient();
        var adminAuth = await (
            await adminClient.PostAsJsonAsync(
                "/api/auth/register",
                new RegisterRequest("rootadmin@example.com", "rootadmin", "Password123!")
            )
        ).Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(adminAuth);
        Assert.AreEqual(AppRoles.Admin, adminAuth.Role);
        Assert.IsTrue(adminAuth.IsAdmin);

        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            adminAuth.Token
        );

        // Issue a standard User invite and redeem it
        var userInviteResp = await adminClient.PostAsJsonAsync(
            "/api/account/invites",
            new CreateUserInviteRequest("Standard Member", ExpirationDays: 7, Role: AppRoles.User)
        );
        Assert.AreEqual(HttpStatusCode.Created, userInviteResp.StatusCode);
        var userInvite = await userInviteResp.Content.ReadFromJsonAsync<CreatedUserInviteDto>();
        Assert.IsNotNull(userInvite);
        Assert.AreEqual(AppRoles.User, userInvite.Invite.Role);

        using var anonClient = factory.CreateClient();
        var memberReg = await anonClient.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(
                "member1@example.com",
                "member1",
                "Password123!",
                userInvite.PlaintextToken
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, memberReg.StatusCode);
        var memberAuth = await memberReg.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(memberAuth);
        Assert.AreEqual(AppRoles.User, memberAuth.Role);
        Assert.IsFalse(memberAuth.IsAdmin);

        using var memberClient = factory.CreateClient();
        memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            memberAuth.Token
        );

        // Non-admin cannot access /api/account/users
        var nonAdminOverviewResp = await memberClient.GetAsync("/api/account/users");
        Assert.AreEqual(HttpStatusCode.Forbidden, nonAdminOverviewResp.StatusCode);

        // Admin can list users and available roles
        var overview = await adminClient.GetFromJsonAsync<UserManagementOverviewDto>(
            "/api/account/users"
        );
        Assert.IsNotNull(overview);
        Assert.HasCount(2, overview.Users);
        Assert.IsTrue(overview.AvailableRoles.Any(r => r.Name == AppRoles.Admin));
        Assert.IsTrue(overview.AvailableRoles.Any(r => r.Name == AppRoles.User));

        // Self-demotion & self-deletion are blocked
        var selfDemoteResp = await adminClient.PutAsJsonAsync(
            $"/api/account/users/{adminAuth.Id}/role",
            new UpdateUserRoleRequest(AppRoles.User)
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, selfDemoteResp.StatusCode);

        var selfDeleteResp = await adminClient.DeleteAsync($"/api/account/users/{adminAuth.Id}");
        Assert.AreEqual(HttpStatusCode.BadRequest, selfDeleteResp.StatusCode);

        // Invalid role is rejected
        var invalidRoleResp = await adminClient.PutAsJsonAsync(
            $"/api/account/users/{memberAuth.Id}/role",
            new UpdateUserRoleRequest("NonExistentRole")
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidRoleResp.StatusCode);

        // Promote member1 -> Admin: old JWT is revoked by SecurityStamp; fresh login gets Admin access
        var promoteResp = await adminClient.PutAsJsonAsync(
            $"/api/account/users/{memberAuth.Id}/role",
            new UpdateUserRoleRequest(AppRoles.Admin)
        );
        Assert.AreEqual(HttpStatusCode.OK, promoteResp.StatusCode);
        var promoted = await promoteResp.Content.ReadFromJsonAsync<ManagedUserDto>();
        Assert.IsNotNull(promoted);
        Assert.IsTrue(promoted.IsAdmin);
        Assert.AreEqual(AppRoles.Admin, promoted.Role);

        var stalePromotedResp = await memberClient.GetAsync("/api/account/users");
        Assert.AreEqual(HttpStatusCode.Unauthorized, stalePromotedResp.StatusCode);

        var promotedLoginResp = await memberClient.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("member1@example.com", "Password123!")
        );
        promotedLoginResp.EnsureSuccessStatusCode();
        var promotedAuth = await promotedLoginResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(promotedAuth);
        memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            promotedAuth.Token
        );

        var promotedOverviewResp = await memberClient.GetAsync("/api/account/users");
        Assert.AreEqual(HttpStatusCode.OK, promotedOverviewResp.StatusCode);

        // Demote member1 -> User: old JWT is revoked by SecurityStamp; fresh login loses Admin access
        var demoteResp = await adminClient.PutAsJsonAsync(
            $"/api/account/users/{memberAuth.Id}/role",
            new UpdateUserRoleRequest(AppRoles.User)
        );
        Assert.AreEqual(HttpStatusCode.OK, demoteResp.StatusCode);

        var staleDemotedResp = await memberClient.GetAsync("/api/account/users");
        Assert.AreEqual(HttpStatusCode.Unauthorized, staleDemotedResp.StatusCode);

        var demotedLoginResp = await memberClient.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("member1@example.com", "Password123!")
        );
        demotedLoginResp.EnsureSuccessStatusCode();
        var demotedAuth = await demotedLoginResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(demotedAuth);
        memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            demotedAuth.Token
        );

        var demotedOverviewResp = await memberClient.GetAsync("/api/account/users");
        Assert.AreEqual(HttpStatusCode.Forbidden, demotedOverviewResp.StatusCode);

        // Issue an Admin-role invite and verify redemption grants Admin
        var adminInviteResp = await adminClient.PostAsJsonAsync(
            "/api/account/invites",
            new CreateUserInviteRequest("Second Admin", Role: AppRoles.Admin)
        );
        Assert.AreEqual(HttpStatusCode.Created, adminInviteResp.StatusCode);
        var adminInvite = await adminInviteResp.Content.ReadFromJsonAsync<CreatedUserInviteDto>();
        Assert.IsNotNull(adminInvite);
        Assert.AreEqual(AppRoles.Admin, adminInvite.Invite.Role);

        var secondAdminReg = await anonClient.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(
                "co_admin@example.com",
                "coadmin",
                "Password123!",
                adminInvite.PlaintextToken
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, secondAdminReg.StatusCode);
        var secondAdminAuth = await secondAdminReg.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(secondAdminAuth);
        Assert.IsTrue(secondAdminAuth.IsAdmin);
        Assert.AreEqual(AppRoles.Admin, secondAdminAuth.Role);

        // Delete member1 cleanly (clears RedeemedByUserId FK on UserInvite)
        var deleteResp = await adminClient.DeleteAsync($"/api/account/users/{memberAuth.Id}");
        Assert.AreEqual(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var afterDeleteMe = await memberClient.GetAsync("/api/auth/me");
        Assert.AreEqual(HttpStatusCode.Unauthorized, afterDeleteMe.StatusCode);
    }

    [TestMethod]
    public async Task AdminCanDeleteUserWhoOwnsSoloAndSharedBoardsWithCardsCommentsAndAttachments()
    {
        using var adminClient = _factory.CreateClient();
        var adminAuth = await (
            await adminClient.PostAsJsonAsync(
                "/api/auth/register",
                new RegisterRequest("admin_del@example.com", "admindel", "Password123!")
            )
        ).Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(adminAuth);
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            adminAuth.Token
        );

        using var targetClient = _factory.CreateClient();
        var targetAuth = await (
            await targetClient.PostAsJsonAsync(
                "/api/auth/register",
                new RegisterRequest("target_del@example.com", "targetdel", "Password123!")
            )
        ).Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(targetAuth);
        targetClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            targetAuth.Token
        );

        // 1) Target owns a solo board with card, checklist, comment, and attachment
        var soloResp = await targetClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Solo Board", KeyPrefix: "SOL")
        );
        soloResp.EnsureSuccessStatusCode();
        var soloBoard = await soloResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(soloBoard);

        var soloCardResp = await targetClient.PostAsJsonAsync(
            $"/api/boards/{soloBoard.Id}/cards",
            new CreateCardRequest(soloBoard.Columns[0].Id, Title: "Solo Card")
        );
        soloCardResp.EnsureSuccessStatusCode();
        var soloCard = await soloCardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(soloCard);

        await targetClient.PostAsJsonAsync(
            $"/api/boards/{soloBoard.Id}/cards/{soloCard.Id}/comments",
            new CreateCommentRequest("Solo comment")
        );

        using (var form = new MultipartFormDataContent())
        {
            var bytes = new ByteArrayContent("hello"u8.ToArray());
            bytes.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
            form.Add(bytes, "file", "note.txt");
            var attResp = await targetClient.PostAsync(
                $"/api/boards/{soloBoard.Id}/cards/{soloCard.Id}/attachments",
                form
            );
            attResp.EnsureSuccessStatusCode();
        }

        // 2) Target owns a shared board where admin is Editor (should transfer ownership to admin)
        var sharedResp = await targetClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Shared Board", KeyPrefix: "SHR")
        );
        sharedResp.EnsureSuccessStatusCode();
        var sharedBoard = await sharedResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(sharedBoard);

        var addMemberResp = await targetClient.PostAsJsonAsync(
            $"/api/boards/{sharedBoard.Id}/sharing/members",
            new AddBoardMemberRequest("admindel", BoardRole.Editor)
        );
        addMemberResp.EnsureSuccessStatusCode();

        var sharedCardResp = await targetClient.PostAsJsonAsync(
            $"/api/boards/{sharedBoard.Id}/cards",
            new CreateCardRequest(
                sharedBoard.Columns[0].Id,
                Title: "Shared Card",
                AssigneeIds: [targetAuth.Id]
            )
        );
        sharedCardResp.EnsureSuccessStatusCode();
        var sharedCard = await sharedCardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(sharedCard);

        await targetClient.PostAsJsonAsync(
            $"/api/boards/{sharedBoard.Id}/cards/{sharedCard.Id}/comments",
            new CreateCommentRequest("Shared comment")
        );

        // Delete target user via admin endpoint — must succeed cleanly with 204
        var deleteResp = await adminClient.DeleteAsync($"/api/account/users/{targetAuth.Id}");
        Assert.AreEqual(HttpStatusCode.NoContent, deleteResp.StatusCode);

        // Solo board is removed; shared board survives with admin promoted to Owner
        var soloGetResp = await adminClient.GetAsync($"/api/boards/{soloBoard.Id}");
        Assert.AreEqual(HttpStatusCode.NotFound, soloGetResp.StatusCode);

        var sharedAfter = await adminClient.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{sharedBoard.Id}"
        );
        Assert.IsNotNull(sharedAfter);
        Assert.AreEqual(BoardRole.Owner, sharedAfter.Role);
        Assert.HasCount(1, sharedAfter.Cards);
    }
}
