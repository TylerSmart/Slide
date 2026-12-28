using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Account;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Calendar;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class SecurityAndOpsHardeningIntegrationTests
{
    private AppWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    [TestInitialize]
    public void Setup()
    {
        _factory = new AppWebApplicationFactory();
        _client = _factory.CreateClient();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [TestMethod]
    public async Task Healthz_AllowsAnonymousAndReturnsOk()
    {
        var resp = await _client.GetAsync("/healthz");
        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);
    }

    [TestMethod]
    public async Task SecurityStamp_InvalidatesOldJwtOnPasswordChangeAndRoleChange()
    {
        using var adminClient = _factory.CreateClient();
        using var userClient = _factory.CreateClient();

        // First registered user is admin
        var adminReg = await adminClient.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest("sec-admin@example.com", "secadmin", "Password123!")
        );
        adminReg.EnsureSuccessStatusCode();
        var adminAuth = await adminReg.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(adminAuth);
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            adminAuth.Token
        );

        var userReg = await userClient.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest("sec-user@example.com", "secuser", "Password123!")
        );
        userReg.EnsureSuccessStatusCode();
        var userAuth = await userReg.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(userAuth);
        var oldToken = userAuth.Token;

        userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            oldToken
        );

        // Old token works initially
        Assert.AreEqual(HttpStatusCode.OK, (await userClient.GetAsync("/api/account")).StatusCode);

        // Password change rotates SecurityStamp -> old token immediately returns 401; new token works
        var pwdResp = await userClient.PutAsJsonAsync(
            "/api/account/password",
            new ChangePasswordRequest("Password123!", "NewPassword456!")
        );
        pwdResp.EnsureSuccessStatusCode();
        var refreshedAuth = await pwdResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(refreshedAuth);

        Assert.AreEqual(
            HttpStatusCode.Unauthorized,
            (await userClient.GetAsync("/api/account")).StatusCode
        );

        userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            refreshedAuth.Token
        );
        Assert.AreEqual(HttpStatusCode.OK, (await userClient.GetAsync("/api/account")).StatusCode);

        // Admin role change rotates SecurityStamp -> previous user token immediately returns 401
        var roleResp = await adminClient.PutAsJsonAsync(
            $"/api/account/users/{userAuth.Id}/role",
            new UpdateUserRoleRequest(AppRoles.Admin)
        );
        roleResp.EnsureSuccessStatusCode();

        Assert.AreEqual(
            HttpStatusCode.Unauthorized,
            (await userClient.GetAsync("/api/account")).StatusCode
        );
    }

    [TestMethod]
    public async Task Directory_MasksEmailsForNonAdmin_AndShowsFullEmailsForAdmin()
    {
        using var adminClient = _factory.CreateClient();
        using var memberClient = _factory.CreateClient();

        var adminReg = await adminClient.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest("dir-admin@example.com", "diradmin", "Password123!")
        );
        adminReg.EnsureSuccessStatusCode();
        var adminAuth = await adminReg.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(adminAuth);
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            adminAuth.Token
        );

        var memberReg = await memberClient.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest("member-alice@example.com", "diralice", "Password123!")
        );
        memberReg.EnsureSuccessStatusCode();
        var memberAuth = await memberReg.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(memberAuth);
        memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            memberAuth.Token
        );

        // Non-admin sees masked email for other users, unmasked for self
        var memberView = await memberClient.GetFromJsonAsync<List<UserDirectoryEntryDto>>(
            "/api/account/directory?includeSelf=true"
        );
        Assert.IsNotNull(memberView);
        var adminEntryAsMember = memberView.Single(u => u.Username == "diradmin");
        var selfEntryAsMember = memberView.Single(u => u.Username == "diralice");
        Assert.AreEqual("d***@example.com", adminEntryAsMember.Email);
        Assert.AreEqual("member-alice@example.com", selfEntryAsMember.Email);

        // Admin sees full emails
        var adminView = await adminClient.GetFromJsonAsync<List<UserDirectoryEntryDto>>(
            "/api/account/directory?includeSelf=true"
        );
        Assert.IsNotNull(adminView);
        Assert.AreEqual(
            "member-alice@example.com",
            adminView.Single(u => u.Username == "diralice").Email
        );
    }

    [TestMethod]
    public async Task PublicShareAndCalendarFeed_ReturnETagAnd304NotModified()
    {
        var reg = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest("etag-owner@example.com", "etagowner", "Password123!")
        );
        reg.EnsureSuccessStatusCode();
        var auth = await reg.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(auth);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.Token
        );

        var boardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("ETag Board", KeyPrefix: "ETG")
        );
        boardResp.EnsureSuccessStatusCode();
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);

        // Public share ETag / 304
        var shareResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/link",
            new UpsertBoardShareLinkRequest(IsActive: true, ExpiresAt: null)
        );
        shareResp.EnsureSuccessStatusCode();
        var share = await shareResp.Content.ReadFromJsonAsync<BoardShareLinkDto>();
        Assert.IsNotNull(share);
        Assert.IsNotNull(share.Token);

        using var anonClient = _factory.CreateClient();
        var firstShare = await anonClient.GetAsync($"/api/share/{share.Token}");
        Assert.AreEqual(HttpStatusCode.OK, firstShare.StatusCode);
        Assert.IsNotNull(firstShare.Headers.ETag);

        using var conditionalShare = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/share/{share.Token}"
        );
        conditionalShare.Headers.IfNoneMatch.Add(firstShare.Headers.ETag);
        var secondShare = await anonClient.SendAsync(conditionalShare);
        Assert.AreEqual(HttpStatusCode.NotModified, secondShare.StatusCode);

        // Calendar .ics ETag / 304
        var feedResp = await _client.PostAsync("/api/calendar/feed/token", null);
        feedResp.EnsureSuccessStatusCode();
        var feed = await feedResp.Content.ReadFromJsonAsync<CalendarFeedTokenDto>();
        Assert.IsNotNull(feed);
        Assert.IsNotNull(feed.Token);

        var firstIcs = await anonClient.GetAsync($"/api/calendar/{feed.Token}.ics");
        Assert.AreEqual(HttpStatusCode.OK, firstIcs.StatusCode);
        Assert.IsNotNull(firstIcs.Headers.ETag);

        using var conditionalIcs = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/calendar/{feed.Token}.ics"
        );
        conditionalIcs.Headers.IfNoneMatch.Add(firstIcs.Headers.ETag);
        var secondIcs = await anonClient.SendAsync(conditionalIcs);
        Assert.AreEqual(HttpStatusCode.NotModified, secondIcs.StatusCode);
    }
}
