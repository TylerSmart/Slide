using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Realtime;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class BoardRealtimeHubIntegrationTests
{
    private AppWebApplicationFactory _factory = null!;
    private HttpClient _ownerClient = null!;
    private HttpClient _editorClient = null!;
    private HttpClient _outsiderClient = null!;

    [TestInitialize]
    public void Setup()
    {
        _factory = new AppWebApplicationFactory();
        _ownerClient = _factory.CreateClient();
        _editorClient = _factory.CreateClient();
        _outsiderClient = _factory.CreateClient();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _ownerClient.Dispose();
        _editorClient.Dispose();
        _outsiderClient.Dispose();
        _factory.Dispose();
    }

    [TestMethod]
    public async Task BoardHub_AuthenticatedJoinPresenceBroadcastAndPublicShareRevoke_Work()
    {
        var ownerAuth = await RegisterAsync(_ownerClient, "rtowner@example.com", "rtowner");
        var editorAuth = await RegisterAsync(_editorClient, "rteditor@example.com", "rteditor");
        var outsiderAuth = await RegisterAsync(
            _outsiderClient,
            "rtoutsider@example.com",
            "rtoutsider"
        );

        var boardResp = await _ownerClient.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(Title: "Live Board", KeyPrefix: "LIVE")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var backlogCol = board.Columns[0];

        await _ownerClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/members",
            new AddBoardMemberRequest("rteditor", BoardRole.Editor)
        );

        var shareResp = await _ownerClient.PutAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/link",
            new UpsertBoardShareLinkRequest(IsActive: true)
        );
        var shareLink = await shareResp.Content.ReadFromJsonAsync<BoardShareLinkDto>();
        Assert.IsNotNull(shareLink);

        var ownerCardEventTcs = new TaskCompletionSource<BoardEventEnvelope>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var ownerTwoUsersPresenceTcs = new TaskCompletionSource<
            IReadOnlyList<BoardPresenceUserDto>
        >(TaskCreationOptions.RunContinuationsAsynchronously);
        var publicCardEventTcs = new TaskCompletionSource<BoardEventEnvelope>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var publicRevokedTcs = new TaskCompletionSource<string>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        await using var ownerConn = BuildHubConnection(ownerAuth.Token);
        await using var editorConn = BuildHubConnection(editorAuth.Token);
        await using var outsiderConn = BuildHubConnection(outsiderAuth.Token);
        await using var anonConn = BuildHubConnection(token: null);

        ownerConn.On<BoardEventEnvelope>(
            "ReceiveBoardEvent",
            evt =>
            {
                if (evt.EventType == BoardRealtimeEvents.CardCreated)
                {
                    ownerCardEventTcs.TrySetResult(evt);
                }
            }
        );
        ownerConn.On<IReadOnlyList<BoardPresenceUserDto>>(
            BoardRealtimeEvents.PresenceUpdated,
            users =>
            {
                if (users.Count >= 2)
                {
                    ownerTwoUsersPresenceTcs.TrySetResult(users);
                }
            }
        );

        anonConn.On<BoardEventEnvelope>(
            "ReceiveBoardEvent",
            evt =>
            {
                if (evt.EventType == BoardRealtimeEvents.CardCreated)
                {
                    publicCardEventTcs.TrySetResult(evt);
                }
            }
        );
        anonConn.On<string>(
            BoardRealtimeEvents.ShareRevoked,
            token => publicRevokedTcs.TrySetResult(token)
        );

        await ownerConn.StartAsync();
        await editorConn.StartAsync();
        await outsiderConn.StartAsync();
        await anonConn.StartAsync();

        var initialPresence = await ownerConn.InvokeAsync<IReadOnlyList<BoardPresenceUserDto>>(
            "JoinBoard",
            board.Id
        );
        Assert.HasCount(1, initialPresence);

        await editorConn.InvokeAsync<IReadOnlyList<BoardPresenceUserDto>>("JoinBoard", board.Id);
        await anonConn.InvokeAsync("JoinShare", shareLink.Token);

        var twoUsers = await ownerTwoUsersPresenceTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.HasCount(2, twoUsers);

        // Non-member rejected by hub
        await Assert.ThrowsExactlyAsync<HubException>(() =>
            outsiderConn.InvokeAsync<IReadOnlyList<BoardPresenceUserDto>>("JoinBoard", board.Id)
        );

        // Editor creates card -> both authenticated owner and anonymous share viewer receive event
        var cardResp = await _editorClient.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(backlogCol.Id, Title: "Broadcasted Card")
        );
        cardResp.EnsureSuccessStatusCode();

        var ownerEvt = await ownerCardEventTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(board.Id, ownerEvt.BoardId);
        Assert.AreEqual("rteditor", ownerEvt.ActorUsername);

        var pubEvt = await publicCardEventTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(board.Id, pubEvt.BoardId);
        Assert.IsNull(pubEvt.ActorUserId);
        Assert.IsNull(pubEvt.ActorUsername);

        // Revoking link sends ShareRevoked to public client
        var revokeResp = await _ownerClient.DeleteAsync($"/api/boards/{board.Id}/sharing/link");
        revokeResp.EnsureSuccessStatusCode();

        var revokedToken = await publicRevokedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(shareLink.Token, revokedToken);
    }

    private HubConnection BuildHubConnection(string? token)
    {
        var baseUri = _factory.Server.BaseAddress;
        var hubUrl = new Uri(baseUri, "/hubs/board");

        return new HubConnectionBuilder()
            .WithUrl(
                hubUrl,
                options =>
                {
                    options.Transports = HttpTransportType.LongPolling;
                    options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                    if (!string.IsNullOrEmpty(token))
                    {
                        options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                    }
                }
            )
            .Build();
    }

    private static async Task<AuthResponse> RegisterAsync(
        HttpClient client,
        string email,
        string username
    )
    {
        var resp = await client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(email, username, "Password123!")
        );
        resp.EnsureSuccessStatusCode();
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(auth);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.Token
        );
        return auth;
    }
}
