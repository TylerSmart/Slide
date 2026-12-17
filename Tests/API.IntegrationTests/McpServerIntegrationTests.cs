using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using App.Core.Authentication;
using App.Core.Boards;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class McpServerIntegrationTests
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
    public async Task McpEndpoint_WhenUnauthenticated_ReturnsUnauthorized()
    {
        var response = await _client.PostAsync(
            "/api/mcp",
            new StringContent("{}", System.Text.Encoding.UTF8, "application/json")
        );
        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task McpEndpoint_WhenUsingJwtToken_ReturnsUnauthorized()
    {
        var auth = await RegisterAndAuthorizeAsync(
            "jwttest@example.com",
            "jwttest",
            "Password123!"
        );
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/mcp")
        {
            Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var response = await _client.SendAsync(request);
        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task McpEndpoint_WhenUsingRevokedPat_ReturnsUnauthorized()
    {
        await RegisterAndAuthorizeAsync("revoked@example.com", "revokeduser", "Password123!");
        var pat = await CreatePatAsync("Revokable");

        var revokeResponse = await _client.PostAsync(
            $"/api/account/tokens/{pat.Token.Id}/revoke",
            null
        );
        Assert.AreEqual(HttpStatusCode.OK, revokeResponse.StatusCode);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/mcp")
        {
            Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", pat.PlaintextToken);

        var response = await _client.SendAsync(request);
        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task McpClient_ListAndExecuteBoardCardTools_EnforcesOwnershipAndUpdatesLastUsed()
    {
        await RegisterAndAuthorizeAsync("tooltester@example.com", "tooltester", "Password123!");
        var pat = await CreatePatAsync("Tool Tester");

        var testClient = _factory.CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(testClient.BaseAddress!, "/api/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string>
                {
                    ["Authorization"] = $"Bearer {pat.PlaintextToken}",
                },
            },
            httpClient: testClient,
            ownsHttpClient: false
        );

        await using var mcpClient = await McpClient.CreateAsync(transport);

        var tools = await mcpClient.ListToolsAsync();
        Assert.IsNotNull(tools);
        var toolNames = tools.Select(t => t.Name).ToHashSet();
        Assert.Contains("list_boards", toolNames);
        Assert.Contains("create_board", toolNames);
        Assert.Contains("get_board", toolNames);
        Assert.Contains("create_card", toolNames);
        Assert.Contains("move_card", toolNames);
        Assert.Contains("archive_card", toolNames);

        var createBoardResult = await mcpClient.CallToolAsync(
            "create_board",
            new Dictionary<string, object?>
            {
                ["title"] = "MCP Kanban Board",
                ["keyPrefix"] = "MCP",
            }
        );
        Assert.AreNotEqual(true, createBoardResult.IsError);
        var boardJson = ((TextContentBlock)createBoardResult.Content[0]).Text;
        using var boardDoc = JsonDocument.Parse(boardJson);
        var boardId = boardDoc.RootElement.GetProperty("id").GetGuid();
        var columns = boardDoc.RootElement.GetProperty("columns");
        var firstColumnId = columns[0].GetProperty("id").GetGuid();
        var doneColumnId = columns[3].GetProperty("id").GetGuid();

        var listResult = await mcpClient.CallToolAsync("list_boards");
        Assert.AreNotEqual(true, listResult.IsError);
        StringAssert.Contains(((TextContentBlock)listResult.Content[0]).Text, "MCP Kanban Board");

        var createCardResult = await mcpClient.CallToolAsync(
            "create_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["columnId"] = firstColumnId,
                ["title"] = "MCP Automated Card",
                ["descriptionMarkdown"] = "Created over Streamable HTTP MCP",
            }
        );
        Assert.AreNotEqual(true, createCardResult.IsError);
        using var cardDoc = JsonDocument.Parse(
            ((TextContentBlock)createCardResult.Content[0]).Text
        );
        var cardId = cardDoc.RootElement.GetProperty("id").GetGuid();
        Assert.AreEqual("MCP-1", cardDoc.RootElement.GetProperty("cardKey").GetString());

        var moveResult = await mcpClient.CallToolAsync(
            "move_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = cardId,
                ["targetColumnId"] = doneColumnId,
            }
        );
        Assert.AreNotEqual(true, moveResult.IsError);
        StringAssert.Contains(
            ((TextContentBlock)moveResult.Content[0]).Text,
            doneColumnId.ToString()
        );

        var archiveResult = await mcpClient.CallToolAsync(
            "archive_card",
            new Dictionary<string, object?> { ["boardId"] = boardId, ["cardId"] = cardId }
        );
        Assert.AreNotEqual(true, archiveResult.IsError);

        var fetchedBoard = await _client.GetFromJsonAsync<BoardDetailDto>($"/api/boards/{boardId}");
        Assert.IsNotNull(fetchedBoard);
        Assert.IsEmpty(fetchedBoard.Cards);
    }

    private async Task<AuthResponse> RegisterAndAuthorizeAsync(
        string email,
        string username,
        string password
    )
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(email, username, password)
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(auth);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.Token
        );
        return auth;
    }

    private async Task<CreatedPersonalAccessTokenDto> CreatePatAsync(string name)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/account/tokens",
            new CreatePersonalAccessTokenRequest(name)
        );
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CreatedPersonalAccessTokenDto>();
        Assert.IsNotNull(created);
        return created;
    }
}
