using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using App.Core.Authentication;
using App.Core.Automations;
using App.Core.Boards;
using Microsoft.Playwright;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace App.Client.E2ETests;

[TestClass]
public sealed class McpAndPatE2ETests : E2ETestBase
{
    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task PersonalAccessToken_MintInUI_ExecuteMcpTools_VerifyLastUsed()
    {
        await RegisterAndLoginAsync();

        await Page.Locator(".user-profile-btn").ClickAsync();
        var tokensMenuItem = Page.Locator(
            "button[mat-menu-item]",
            new() { HasText = "MCP & API Tokens" }
        );
        await Expect(tokensMenuItem).ToBeVisibleAsync();
        await tokensMenuItem.ClickAsync();

        var dialog = Page.Locator("app-account-settings-dialog");
        await Expect(dialog).ToBeVisibleAsync();

        var activeTab = dialog.Locator(".mat-mdc-tab[aria-selected='true']");
        await Expect(activeTab).ToContainTextAsync("MCP Tokens");
        await Expect(dialog.Locator(".mcp-config-card")).ToBeVisibleAsync();

        await dialog.Locator("input[formcontrolname='name']").FillAsync("E2E MCP Client");
        await dialog.Locator("mat-select[formcontrolname='expirationDays']").ClickAsync();
        await Page.Locator("mat-option", new() { HasText = "30 days" }).ClickAsync();
        await dialog.Locator("button.generate-btn").ClickAsync();

        var secretCode = dialog.Locator(".pat-secret-value");
        await Expect(secretCode).ToBeVisibleAsync();
        var plaintextToken = (await secretCode.InnerTextAsync()).Trim();
        Assert.StartsWith("pat_", plaintextToken);

        using var httpClient = new HttpClient { BaseAddress = new Uri(ServerUrl) };
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(new Uri(ServerUrl), "/api/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string>
                {
                    ["Authorization"] = $"Bearer {plaintextToken}",
                },
            },
            httpClient: httpClient,
            ownsHttpClient: false
        );

        await using var mcpClient = await McpClient.CreateAsync(transport);

        var tools = await mcpClient.ListToolsAsync();
        var toolNames = tools.Select(t => t.Name).ToHashSet();
        Assert.Contains("list_boards", toolNames);
        Assert.Contains("create_board", toolNames);
        Assert.Contains("get_board", toolNames);
        Assert.Contains("create_card", toolNames);
        Assert.Contains("move_card", toolNames);
        Assert.Contains("archive_card", toolNames);

        var boardTitle = $"MCP Board {Guid.NewGuid():N}"[..20];
        var createResult = await mcpClient.CallToolAsync(
            "create_board",
            new Dictionary<string, object?> { ["title"] = boardTitle }
        );
        Assert.AreNotEqual(true, createResult.IsError);
        StringAssert.Contains(((TextContentBlock)createResult.Content[0]).Text, boardTitle);

        // Close and re-open dialog to verify Last used is populated
        await dialog.Locator("button[aria-label='Close account settings']").ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);

        await Page.Locator(".user-profile-btn").ClickAsync();
        await Page.Locator("button[mat-menu-item]", new() { HasText = "MCP & API Tokens" })
            .ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog.Locator(".token-item", new() { HasText = "E2E MCP Client" }))
            .Not.ToContainTextAsync("Never used");
    }

    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task McpCopilot_MutationBroadcastsRealtimeSignalR_AndEvaluatesAutomationRuleInLiveBrowser()
    {
        await RegisterAndLoginAsync();

        // Create board via UI and stay on live /boards/{boardId} workspace
        await Page.GetByTestId("new-board-btn").ClickAsync();
        var dialog = Page.Locator("app-board-dialog");
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.Locator("input[formcontrolname='title']").FillAsync("MCP Live Sync");
        await dialog.Locator("input[formcontrolname='keyPrefix']").FillAsync("MLS");
        await dialog.Locator("button[type='submit']").ClickAsync();
        await Expect(dialog).Not.ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));

        var match = Regex.Match(Page.Url, "/boards/([0-9a-f-]+)");
        Assert.IsTrue(match.Success, $"Could not extract boardId from URL: {Page.Url}");
        var boardId = Guid.Parse(match.Groups[1].Value);

        // Wait for live SignalR connection (presence avatars) on open board page
        await Expect(Page.GetByTestId("presence-avatars")).ToBeVisibleAsync();

        var jwt = await GetAccessTokenAsync();
        using var apiClient = new HttpClient { BaseAddress = new Uri(ServerUrl) };
        apiClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            jwt
        );

        var labelResp = await apiClient.PostAsJsonAsync(
            $"/api/boards/{boardId}/labels",
            new CreateBoardLabelRequest("AutoShipped", "#16a34a")
        );
        Assert.AreEqual(HttpStatusCode.Created, labelResp.StatusCode);
        var label = await labelResp.Content.ReadFromJsonAsync<BoardLabelDto>();
        Assert.IsNotNull(label);

        var ruleResp = await apiClient.PostAsJsonAsync(
            $"/api/boards/{boardId}/automations",
            new CreateBoardAutomationRuleRequest(
                "Tag Done Cards",
                true,
                AutomationTriggerType.CardMovedToStage,
                TriggerStage: ColumnStage.Done,
                ActionType: AutomationActionType.AddLabel,
                ActionLabelId: label.Id
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, ruleResp.StatusCode);

        var patResp = await apiClient.PostAsJsonAsync(
            "/api/account/tokens",
            new CreatePersonalAccessTokenRequest("Live Copilot Agent")
        );
        Assert.AreEqual(HttpStatusCode.Created, patResp.StatusCode);
        var pat = await patResp.Content.ReadFromJsonAsync<CreatedPersonalAccessTokenDto>();
        Assert.IsNotNull(pat);

        using var mcpHttp = new HttpClient { BaseAddress = new Uri(ServerUrl) };
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(new Uri(ServerUrl), "/api/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string>
                {
                    ["Authorization"] = $"Bearer {pat.PlaintextToken}",
                },
            },
            httpClient: mcpHttp,
            ownsHttpClient: false
        );

        await using var mcpClient = await McpClient.CreateAsync(transport);

        // Read board resource via MCP
        var boardResource = await mcpClient.ReadResourceAsync($"slide://boards/{boardId}");
        var boardJson = ((TextResourceContents)boardResource.Contents[0]).Text;
        using var boardDoc = JsonDocument.Parse(boardJson);
        Assert.AreEqual("MCP Live Sync", boardDoc.RootElement.GetProperty("title").GetString());
        var columns = boardDoc.RootElement.GetProperty("columns");
        var toDoColId = columns[1].GetProperty("id").GetGuid();
        var doneColId = columns[3].GetProperty("id").GetGuid();

        // Read triage_board prompt via MCP
        var triagePrompt = await mcpClient.GetPromptAsync(
            "triage_board",
            new Dictionary<string, object?> { ["boardId"] = boardId }
        );
        StringAssert.Contains(
            ((TextContentBlock)triagePrompt.Messages[0].Content).Text,
            "MCP Live Sync"
        );

        // Create card via MCP -> appears live in open browser without reload
        var createCardResult = await mcpClient.CallToolAsync(
            "create_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["columnId"] = toDoColId,
                ["title"] = "Agent Created Task",
                ["storyPoints"] = 3,
            }
        );
        Assert.AreNotEqual(true, createCardResult.IsError);
        using var cardDoc = JsonDocument.Parse(
            ((TextContentBlock)createCardResult.Content[0]).Text
        );
        var cardId = cardDoc.RootElement.GetProperty("id").GetGuid();

        var toDoColLocator = Page.GetByTestId("kanban-column").Filter(new() { HasText = "To Do" });
        await Expect(
                toDoColLocator
                    .GetByTestId("kanban-card")
                    .Filter(new() { HasText = "Agent Created Task" })
            )
            .ToBeVisibleAsync();

        // Move card to Done via MCP -> triggers automation rule (adds AutoShipped label) & syncs via SignalR
        var moveCardResult = await mcpClient.CallToolAsync(
            "move_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = cardId,
                ["targetColumnId"] = doneColId,
            }
        );
        Assert.AreNotEqual(true, moveCardResult.IsError);

        var doneColLocator = Page.GetByTestId("kanban-column").Filter(new() { HasText = "Done" });
        var doneCard = doneColLocator
            .GetByTestId("kanban-card")
            .Filter(new() { HasText = "Agent Created Task" });
        await Expect(doneCard).ToBeVisibleAsync();
        await Expect(doneCard.Locator(".mini-label", new() { HasText = "AutoShipped" }))
            .ToBeVisibleAsync();

        // Verify analytics MCP tool reflects completed work
        var analyticsResult = await mcpClient.CallToolAsync(
            "get_board_analytics",
            new Dictionary<string, object?> { ["boardId"] = boardId, ["windowDays"] = 30 }
        );
        Assert.AreNotEqual(true, analyticsResult.IsError);
        using var analyticsDoc = JsonDocument.Parse(
            ((TextContentBlock)analyticsResult.Content[0]).Text
        );
        Assert.AreEqual(
            1,
            analyticsDoc.RootElement.GetProperty("completedInWindowCount").GetInt32()
        );
    }

    private async Task<string> GetAccessTokenAsync()
    {
        var token = await Page.EvaluateAsync<string?>(
            """
            () => {
                for (let i = 0; i < window.localStorage.length; i++) {
                    const k = window.localStorage.key(i);
                    if (k && k.endsWith('-token')) return window.localStorage.getItem(k);
                }
                return null;
            }
            """
        );
        Assert.IsFalse(string.IsNullOrWhiteSpace(token), "Expected auth JWT in localStorage.");
        return token!;
    }
}
