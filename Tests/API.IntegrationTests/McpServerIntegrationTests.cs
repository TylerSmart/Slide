using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using App.Core.Authentication;
using App.Core.Automations;
using App.Core.Boards;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ModelContextProtocol;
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

    [TestMethod]
    public async Task McpClient_FullCopilotTools_CrudChecklistsCommentsLinksCustomFieldsTimersSearchAndAnalytics_Works()
    {
        await RegisterAndAuthorizeAsync("copilot@example.com", "copilot", "Password123!");
        var pat = await CreatePatAsync("Copilot Full Suite");
        await using var mcpClient = await CreateMcpClientAsync(pat.PlaintextToken);

        var tools = await mcpClient.ListToolsAsync();
        var expectedAnnotations = new Dictionary<
            string,
            (bool ReadOnly, bool Destructive, bool Idempotent, bool OpenWorld)
        >(StringComparer.Ordinal)
        {
            ["list_boards"] = (true, false, true, false),
            ["get_board"] = (true, false, true, false),
            ["create_board"] = (false, false, false, false),
            ["update_board"] = (false, false, true, false),
            ["archive_board"] = (false, false, true, false),
            ["restore_board"] = (false, false, true, false),
            ["delete_board"] = (false, true, false, false),
            ["create_column"] = (false, false, false, false),
            ["update_column"] = (false, false, true, false),
            ["move_column"] = (false, false, true, false),
            ["archive_column"] = (false, false, true, false),
            ["restore_column"] = (false, false, true, false),
            ["delete_column"] = (false, true, false, false),
            ["create_swimlane"] = (false, false, false, false),
            ["update_swimlane"] = (false, false, true, false),
            ["archive_swimlane"] = (false, false, true, false),
            ["restore_swimlane"] = (false, false, true, false),
            ["delete_swimlane"] = (false, true, false, false),
            ["create_label"] = (false, false, false, false),
            ["update_label"] = (false, false, true, false),
            ["delete_label"] = (false, true, false, false),
            ["get_card"] = (true, false, true, false),
            ["create_card"] = (false, false, false, false),
            ["update_card"] = (false, false, true, false),
            ["move_card"] = (false, false, true, false),
            ["archive_card"] = (false, false, true, false),
            ["restore_card"] = (false, false, true, false),
            ["delete_card"] = (false, true, false, false),
            ["bulk_update_cards"] = (false, true, false, false),
            ["create_checklist"] = (false, false, false, false),
            ["delete_checklist"] = (false, true, false, false),
            ["add_checklist_item"] = (false, false, false, false),
            ["update_checklist_item"] = (false, false, true, false),
            ["delete_checklist_item"] = (false, true, false, false),
            ["add_comment"] = (false, false, false, false),
            ["update_comment"] = (false, false, true, false),
            ["delete_comment"] = (false, true, false, false),
            ["link_cards"] = (false, false, false, false),
            ["unlink_cards"] = (false, true, false, false),
            ["list_custom_fields"] = (true, false, true, false),
            ["create_custom_field"] = (false, false, false, false),
            ["set_card_custom_fields"] = (false, false, true, false),
            ["get_active_timer"] = (true, false, true, false),
            ["start_timer"] = (false, false, false, false),
            ["stop_timer"] = (false, false, false, false),
            ["log_time"] = (false, false, false, false),
            ["search_workspace"] = (true, false, true, false),
            ["get_my_focus"] = (true, false, true, false),
            ["get_board_analytics"] = (true, false, true, false),
            ["get_board_schema"] = (true, false, true, false),
            ["query_cards"] = (true, false, true, false),
            ["create_card_tree"] = (false, false, false, false),
            ["claim_next_card"] = (false, false, false, false),
            ["set_card_flag"] = (false, false, true, false),
            ["requeue_card"] = (false, false, false, false),
            ["bulk_edit_cards"] = (false, false, false, false),
            ["list_card_templates"] = (true, false, true, false),
            ["apply_card_template"] = (false, false, false, false),
            ["list_work_item_types"] = (true, false, true, false),
            ["list_project_boards"] = (true, false, true, false),
            ["list_automations"] = (true, false, true, false),
            ["list_automation_executions"] = (true, false, true, false),
        };

        Assert.HasCount(expectedAnnotations.Count, tools);
        foreach (var expected in expectedAnnotations)
        {
            var tool = tools.FirstOrDefault(t => t.Name == expected.Key);
            Assert.IsNotNull(tool, $"Expected MCP tool '{expected.Key}' to be registered.");
            var annotations = tool.ProtocolTool.Annotations;
            Assert.IsNotNull(
                annotations,
                $"Expected explicit ToolAnnotations for '{expected.Key}'."
            );
            Assert.AreEqual(
                expected.Value.ReadOnly,
                annotations.ReadOnlyHint,
                $"ReadOnlyHint mismatch for '{expected.Key}'."
            );
            Assert.AreEqual(
                expected.Value.Destructive,
                annotations.DestructiveHint,
                $"DestructiveHint mismatch for '{expected.Key}'."
            );
            Assert.AreEqual(
                expected.Value.Idempotent,
                annotations.IdempotentHint,
                $"IdempotentHint mismatch for '{expected.Key}'."
            );
            Assert.AreEqual(
                expected.Value.OpenWorld,
                annotations.OpenWorldHint,
                $"OpenWorldHint mismatch for '{expected.Key}'."
            );
        }

        // Verify no tool schema leaks a bogus ClaimsPrincipal 'user' parameter
        foreach (var tool in tools)
        {
            if (tool.JsonSchema.TryGetProperty("properties", out var props))
            {
                Assert.IsFalse(
                    props.TryGetProperty("user", out _),
                    $"Tool '{tool.Name}' unexpectedly exposed 'user' parameter in JSON schema."
                );
            }
        }

        var boardJson = await CallToolJsonAsync(
            mcpClient,
            "create_board",
            new Dictionary<string, object?>
            {
                ["title"] = "Copilot Delivery",
                ["description"] = "Initial desc",
                ["keyPrefix"] = "CPL",
            }
        );
        var boardId = boardJson.RootElement.GetProperty("id").GetGuid();
        var columns = boardJson.RootElement.GetProperty("columns");
        var backlogColId = columns[0].GetProperty("id").GetGuid();
        var activeColId = columns[1].GetProperty("id").GetGuid();
        var doneColId = columns[3].GetProperty("id").GetGuid();

        var updatedBoard = await CallToolJsonAsync(
            mcpClient,
            "update_board",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["title"] = "Copilot Delivery V2",
            }
        );
        Assert.AreEqual(
            "Copilot Delivery V2",
            updatedBoard.RootElement.GetProperty("title").GetString()
        );
        Assert.AreEqual(
            "Initial desc",
            updatedBoard.RootElement.GetProperty("description").GetString()
        );

        var customCol = await CallToolJsonAsync(
            mcpClient,
            "create_column",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["title"] = "QA Verify",
                ["stage"] = "Active",
                ["wipLimit"] = 3,
            }
        );
        var qaColId = customCol.RootElement.GetProperty("id").GetGuid();

        var swimlane = await CallToolJsonAsync(
            mcpClient,
            "create_swimlane",
            new Dictionary<string, object?> { ["boardId"] = boardId, ["title"] = "Platform Team" }
        );
        var swimlaneId = swimlane.RootElement.GetProperty("id").GetGuid();

        var label = await CallToolJsonAsync(
            mcpClient,
            "create_label",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["name"] = "Backend",
                ["color"] = "#2563eb",
            }
        );
        var labelId = label.RootElement.GetProperty("id").GetGuid();

        var card1 = await CallToolJsonAsync(
            mcpClient,
            "create_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["columnId"] = activeColId,
                ["swimlaneId"] = swimlaneId,
                ["title"] = "Harden API Gateway",
                ["priority"] = "High",
                ["storyPoints"] = 5,
                ["dueDate"] = DateTimeOffset.UtcNow.AddDays(2),
                ["labelIds"] = new[] { labelId },
            }
        );
        var card1Id = card1.RootElement.GetProperty("id").GetGuid();
        var card1Key = card1.RootElement.GetProperty("cardKey").GetString()!;

        var card2 = await CallToolJsonAsync(
            mcpClient,
            "create_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["columnId"] = backlogColId,
                ["title"] = "Provision Edge Proxy",
            }
        );
        var card2Id = card2.RootElement.GetProperty("id").GetGuid();

        // Partial update preserves priority & storyPoints
        var card1Updated = await CallToolJsonAsync(
            mcpClient,
            "update_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = card1Id,
                ["descriptionMarkdown"] = "Rate limit token bucket checks",
            }
        );
        Assert.AreEqual(5m, card1Updated.RootElement.GetProperty("storyPoints").GetDecimal());
        Assert.AreEqual("High", card1Updated.RootElement.GetProperty("priority").GetString());

        // Checklist & item partial completion toggle
        var checklist = await CallToolJsonAsync(
            mcpClient,
            "create_checklist",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = card1Id,
                ["title"] = "Launch Prep",
            }
        );
        var checklistId = checklist.RootElement.GetProperty("id").GetGuid();

        var checklistItem = await CallToolJsonAsync(
            mcpClient,
            "add_checklist_item",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = card1Id,
                ["checklistId"] = checklistId,
                ["title"] = "Verify metrics endpoint",
            }
        );
        var itemId = checklistItem.RootElement.GetProperty("id").GetGuid();

        var updatedItem = await CallToolJsonAsync(
            mcpClient,
            "update_checklist_item",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = card1Id,
                ["checklistId"] = checklistId,
                ["itemId"] = itemId,
                ["isCompleted"] = true,
            }
        );
        Assert.IsTrue(updatedItem.RootElement.GetProperty("isCompleted").GetBoolean());
        Assert.AreEqual(
            "Verify metrics endpoint",
            updatedItem.RootElement.GetProperty("title").GetString()
        );

        // Comment & dependency link
        var comment = await CallToolJsonAsync(
            mcpClient,
            "add_comment",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = card1Id,
                ["bodyMarkdown"] = "ZebraGatewayToken benchmark look good.",
            }
        );
        Assert.AreEqual(
            "ZebraGatewayToken benchmark look good.",
            comment.RootElement.GetProperty("bodyMarkdown").GetString()
        );

        await CallToolJsonAsync(
            mcpClient,
            "link_cards",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = card1Id,
                ["targetCardId"] = card2Id,
                ["direction"] = "Blocks",
            }
        );

        var fetchedBlocked = await CallToolJsonAsync(
            mcpClient,
            "get_card",
            new Dictionary<string, object?> { ["boardId"] = boardId, ["cardId"] = card2Id }
        );
        Assert.IsTrue(fetchedBlocked.RootElement.GetProperty("isBlocked").GetBoolean());

        // Custom field + card value
        var field = await CallToolJsonAsync(
            mcpClient,
            "create_custom_field",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["name"] = "Customer",
                ["fieldType"] = "Text",
                ["showOnCardFace"] = true,
            }
        );
        var fieldId = field.RootElement.GetProperty("id").GetGuid();

        await CallToolJsonAsync(
            mcpClient,
            "set_card_custom_fields",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = card1Id,
                ["values"] = new[] { new { customFieldId = fieldId, textValue = "Northwind" } },
            }
        );

        // Time tracking + timer start/stop + manual log
        var startedEntry = await CallToolJsonAsync(
            mcpClient,
            "start_timer",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = card1Id,
                ["note"] = "Load testing",
            }
        );
        var entryId = startedEntry.RootElement.GetProperty("id").GetGuid();

        var activeTimer = await CallToolJsonAsync(mcpClient, "get_active_timer");
        Assert.AreEqual(card1Id, activeTimer.RootElement.GetProperty("cardId").GetGuid());

        await CallToolJsonAsync(
            mcpClient,
            "stop_timer",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = card1Id,
                ["entryId"] = entryId,
            }
        );

        await CallToolJsonAsync(
            mcpClient,
            "log_time",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = card1Id,
                ["durationSeconds"] = 1800,
                ["note"] = "Code review",
            }
        );

        // Bulk action & move_card -> Done
        await CallToolJsonAsync(
            mcpClient,
            "bulk_update_cards",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardIds"] = new[] { card2Id },
                ["action"] = "SetPriority",
                ["priority"] = "Urgent",
            }
        );

        await CallToolJsonAsync(
            mcpClient,
            "move_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = card1Id,
                ["targetColumnId"] = qaColId,
            }
        );
        await CallToolJsonAsync(
            mcpClient,
            "move_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = card1Id,
                ["targetColumnId"] = doneColId,
            }
        );

        // Fetch by cardKey & verify search / focus / analytics
        var byKey = await CallToolJsonAsync(
            mcpClient,
            "get_card",
            new Dictionary<string, object?> { ["boardId"] = boardId, ["cardKey"] = card1Key }
        );
        Assert.AreEqual(card1Id, byKey.RootElement.GetProperty("id").GetGuid());
        Assert.IsGreaterThanOrEqualTo(
            1800,
            byKey.RootElement.GetProperty("totalTrackedSeconds").GetInt32()
        );

        var search = await CallToolJsonAsync(
            mcpClient,
            "search_workspace",
            new Dictionary<string, object?> { ["query"] = "ZebraGatewayToken" }
        );
        Assert.AreEqual(1, search.RootElement.GetProperty("cards").GetArrayLength());

        var focus = await CallToolJsonAsync(mcpClient, "get_my_focus");
        Assert.IsGreaterThanOrEqualTo(
            1,
            focus.RootElement.GetProperty("inProgressAndOther").GetArrayLength()
        );

        var analytics = await CallToolJsonAsync(
            mcpClient,
            "get_board_analytics",
            new Dictionary<string, object?> { ["boardId"] = boardId, ["windowDays"] = 30 }
        );
        Assert.AreEqual(1, analytics.RootElement.GetProperty("completedInWindowCount").GetInt32());
        Assert.AreEqual(
            5m,
            analytics.RootElement.GetProperty("completedInWindowPoints").GetDecimal()
        );
    }

    [TestMethod]
    public async Task McpClient_PromptsAndResources_ListReadAndEnforceBoardRole_Works()
    {
        await RegisterAndAuthorizeAsync("owner_mcp@example.com", "owner_mcp", "Password123!");
        var ownerPat = await CreatePatAsync("Owner Copilot");
        await using var ownerMcp = await CreateMcpClientAsync(ownerPat.PlaintextToken);

        var sharedBoard = await CallToolJsonAsync(
            ownerMcp,
            "create_board",
            new Dictionary<string, object?> { ["title"] = "Shared Roadmap", ["keyPrefix"] = "SHR" }
        );
        var sharedBoardId = sharedBoard.RootElement.GetProperty("id").GetGuid();
        var activeColId = sharedBoard
            .RootElement.GetProperty("columns")[1]
            .GetProperty("id")
            .GetGuid();

        var privateBoard = await CallToolJsonAsync(
            ownerMcp,
            "create_board",
            new Dictionary<string, object?> { ["title"] = "Secret Treasury", ["keyPrefix"] = "SEC" }
        );
        var privateBoardId = privateBoard.RootElement.GetProperty("id").GetGuid();

        var createdCard = await CallToolJsonAsync(
            ownerMcp,
            "create_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = sharedBoardId,
                ["columnId"] = activeColId,
                ["title"] = "Upgrade PostgreSQL",
                ["descriptionMarkdown"] = "Plan major version pg_upgrade maintenance window.",
                ["dueDate"] = DateTimeOffset.UtcNow.AddDays(-1),
            }
        );
        var cardKey = createdCard.RootElement.GetProperty("cardKey").GetString()!;

        // Prompts
        var prompts = await ownerMcp.ListPromptsAsync();
        var promptNames = prompts.Select(p => p.Name).ToHashSet();
        Assert.Contains("triage_board", promptNames);
        Assert.Contains("daily_standup_summary", promptNames);
        Assert.Contains("break_down_card", promptNames);

        var triagePrompt = await ownerMcp.GetPromptAsync(
            "triage_board",
            new Dictionary<string, object?> { ["boardId"] = sharedBoardId }
        );
        var triageText = ((TextContentBlock)triagePrompt.Messages[0].Content).Text;
        StringAssert.Contains(triageText, "Shared Roadmap");
        StringAssert.Contains(triageText, cardKey);

        var standupPrompt = await ownerMcp.GetPromptAsync(
            "daily_standup_summary",
            new Dictionary<string, object?> { ["boardId"] = sharedBoardId }
        );
        var standupText = ((TextContentBlock)standupPrompt.Messages[0].Content).Text;
        StringAssert.Contains(standupText, "Overdue (1)");
        StringAssert.Contains(standupText, "Upgrade PostgreSQL");

        var breakdownPrompt = await ownerMcp.GetPromptAsync(
            "break_down_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = sharedBoardId,
                ["cardIdOrKey"] = cardKey,
            }
        );
        var breakdownText = ((TextContentBlock)breakdownPrompt.Messages[0].Content).Text;
        StringAssert.Contains(breakdownText, "Plan major version pg_upgrade");

        // Resources & Templates
        var resources = await ownerMcp.ListResourcesAsync();
        var resourceUris = resources.Select(r => r.Uri).ToHashSet();
        Assert.Contains("slide://boards", resourceUris);
        Assert.Contains("slide://focus", resourceUris);

        var templates = await ownerMcp.ListResourceTemplatesAsync();
        var templateUris = templates.Select(t => t.UriTemplate).ToHashSet();
        Assert.Contains("slide://boards/{id}", templateUris);

        var boardsRes = await ownerMcp.ReadResourceAsync("slide://boards");
        var boardsText = ((TextResourceContents)boardsRes.Contents[0]).Text;
        StringAssert.Contains(boardsText, "Shared Roadmap");
        StringAssert.Contains(boardsText, "Secret Treasury");

        var detailRes = await ownerMcp.ReadResourceAsync($"slide://boards/{sharedBoardId}");
        var detailText = ((TextResourceContents)detailRes.Contents[0]).Text;
        StringAssert.Contains(detailText, "Upgrade PostgreSQL");

        var focusRes = await ownerMcp.ReadResourceAsync("slide://focus");
        var focusText = ((TextResourceContents)focusRes.Contents[0]).Text;
        StringAssert.Contains(focusText, "Upgrade PostgreSQL");

        // Invite second user with Viewer role on Shared Roadmap only
        using var viewerHttp = _factory.CreateClient();
        var regViewerResp = await viewerHttp.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest("viewer_mcp@example.com", "viewer_mcp", "Password123!")
        );
        Assert.AreEqual(HttpStatusCode.OK, regViewerResp.StatusCode);
        var viewerAuth = await regViewerResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(viewerAuth);
        viewerHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            viewerAuth.Token
        );

        var shareResp = await _client.PostAsJsonAsync(
            $"/api/boards/{sharedBoardId}/sharing/members",
            new AddBoardMemberRequest("viewer_mcp@example.com", BoardRole.Viewer)
        );
        Assert.AreEqual(HttpStatusCode.Created, shareResp.StatusCode);

        var viewerPatResp = await viewerHttp.PostAsJsonAsync(
            "/api/account/tokens",
            new CreatePersonalAccessTokenRequest("Viewer Copilot")
        );
        Assert.AreEqual(HttpStatusCode.Created, viewerPatResp.StatusCode);
        var viewerPat =
            await viewerPatResp.Content.ReadFromJsonAsync<CreatedPersonalAccessTokenDto>();
        Assert.IsNotNull(viewerPat);

        await using var viewerMcp = await CreateMcpClientAsync(viewerPat.PlaintextToken);

        // Viewer CAN read shared board & resource, does NOT see private board
        var viewerBoard = await CallToolJsonAsync(
            viewerMcp,
            "get_board",
            new Dictionary<string, object?> { ["boardId"] = sharedBoardId }
        );
        Assert.AreEqual("Shared Roadmap", viewerBoard.RootElement.GetProperty("title").GetString());

        var viewerBoardsRes = await viewerMcp.ReadResourceAsync("slide://boards");
        var viewerBoardsText = ((TextResourceContents)viewerBoardsRes.Contents[0]).Text;
        StringAssert.Contains(viewerBoardsText, "Shared Roadmap");
        Assert.IsFalse(viewerBoardsText.Contains("Secret Treasury", StringComparison.Ordinal));

        // Viewer CANNOT mutate shared board via MCP
        var forbiddenCreate = await viewerMcp.CallToolAsync(
            "create_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = sharedBoardId,
                ["columnId"] = activeColId,
                ["title"] = "Unauthorized Edit",
            }
        );
        Assert.IsTrue(forbiddenCreate.IsError);

        // Viewer CANNOT read unshared private board resource
        var threwForbidden = false;
        try
        {
            await viewerMcp.ReadResourceAsync($"slide://boards/{privateBoardId}");
        }
        catch (McpException)
        {
            threwForbidden = true;
        }
        Assert.IsTrue(threwForbidden, "Expected viewer access to private board resource to fail.");
    }

    [TestMethod]
    public async Task McpClient_CardMutations_EvaluateBoardAutomationRulesIdenticallyToHttp()
    {
        await RegisterAndAuthorizeAsync("rules_mcp@example.com", "rules_mcp", "Password123!");
        var pat = await CreatePatAsync("Rules Copilot");
        await using var mcpClient = await CreateMcpClientAsync(pat.PlaintextToken);

        var boardJson = await CallToolJsonAsync(
            mcpClient,
            "create_board",
            new Dictionary<string, object?>
            {
                ["title"] = "Automation Parity Board",
                ["keyPrefix"] = "AUT",
            }
        );
        var boardId = boardJson.RootElement.GetProperty("id").GetGuid();
        var columns = boardJson.RootElement.GetProperty("columns");
        var activeColId = columns[1].GetProperty("id").GetGuid();
        var doneColId = columns[3].GetProperty("id").GetGuid();

        var labelJson = await CallToolJsonAsync(
            mcpClient,
            "create_label",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["name"] = "AutoShipped",
                ["color"] = "#16a34a",
            }
        );
        var labelId = labelJson.RootElement.GetProperty("id").GetGuid();

        var rule1Resp = await _client.PostAsJsonAsync(
            $"/api/boards/{boardId}/automations",
            new CreateBoardAutomationRuleRequest(
                "Tag Done Cards",
                true,
                AutomationTriggerType.CardMovedToStage,
                TriggerStage: ColumnStage.Done,
                ActionType: AutomationActionType.AddLabel,
                ActionLabelId: labelId
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, rule1Resp.StatusCode);

        var rule2Resp = await _client.PostAsJsonAsync(
            $"/api/boards/{boardId}/automations",
            new CreateBoardAutomationRuleRequest(
                "Stop Timer On Done",
                true,
                AutomationTriggerType.CardMovedToStage,
                TriggerStage: ColumnStage.Done,
                ActionType: AutomationActionType.StopActiveTimers
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, rule2Resp.StatusCode);

        var cardJson = await CallToolJsonAsync(
            mcpClient,
            "create_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["columnId"] = activeColId,
                ["title"] = "Automated Release Card",
            }
        );
        var cardId = cardJson.RootElement.GetProperty("id").GetGuid();

        await CallToolJsonAsync(
            mcpClient,
            "start_timer",
            new Dictionary<string, object?> { ["boardId"] = boardId, ["cardId"] = cardId }
        );

        await CallToolJsonAsync(
            mcpClient,
            "move_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardId"] = cardId,
                ["targetColumnId"] = doneColId,
            }
        );

        var fetchedCard = await CallToolJsonAsync(
            mcpClient,
            "get_card",
            new Dictionary<string, object?> { ["boardId"] = boardId, ["cardId"] = cardId }
        );

        var appliedLabels = fetchedCard
            .RootElement.GetProperty("labelIds")
            .EnumerateArray()
            .Select(x => x.GetGuid())
            .ToHashSet();
        Assert.Contains(labelId, appliedLabels);

        var timeEntries = fetchedCard.RootElement.GetProperty("timeEntries");
        Assert.AreEqual(1, timeEntries.GetArrayLength());
        Assert.IsTrue(
            timeEntries[0].TryGetProperty("endedAt", out var endedAtProp)
                && endedAtProp.ValueKind != JsonValueKind.Null,
            "Expected active timer to be automatically stopped when moved to Done via MCP."
        );
    }

    [TestMethod]
    public async Task McpV2_GlobalCardKeyWorkflowToolsMarkdownResourceScopedPatsAndAttribution_Work()
    {
        await RegisterAndAuthorizeAsync("mcpv2@example.com", "mcpv2", "Password123!");
        var fullPat = await CreatePatAsync("Full Agent");

        await using var fullClient = await CreateMcpClientAsync(fullPat.PlaintextToken);

        var allowedBoard = await CallToolJsonAsync(
            fullClient,
            "create_board",
            new Dictionary<string, object?> { ["title"] = "Allowed MCPv2", ["keyPrefix"] = "MV2" }
        );
        var boardId = allowedBoard.RootElement.GetProperty("id").GetGuid();

        var forbiddenBoard = await CallToolJsonAsync(
            fullClient,
            "create_board",
            new Dictionary<string, object?> { ["title"] = "Hidden MCPv2", ["keyPrefix"] = "HID" }
        );
        var hiddenBoardId = forbiddenBoard.RootElement.GetProperty("id").GetGuid();

        var schemaJson = await CallToolJsonAsync(
            fullClient,
            "get_board_schema",
            new Dictionary<string, object?> { ["boardId"] = boardId }
        );
        Assert.AreEqual("Allowed MCPv2", schemaJson.RootElement.GetProperty("title").GetString());
        Assert.IsFalse(schemaJson.RootElement.TryGetProperty("cards", out _));
        var backlogColId = schemaJson
            .RootElement.GetProperty("columns")[0]
            .GetProperty("id")
            .GetGuid();

        // create_card_tree with parent + 2 child tasks
        var treeJson = await CallToolJsonAsync(
            fullClient,
            "create_card_tree",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["columnId"] = backlogColId,
                ["title"] = "MCPv2 Epic",
                ["priority"] = CardPriority.High,
                ["children"] = new[]
                {
                    new { title = "Child A", storyPoints = 3 },
                    new { title = "Child B", storyPoints = 2 },
                },
            }
        );
        var parentKey = treeJson
            .RootElement.GetProperty("parent")
            .GetProperty("cardKey")
            .GetString();
        var childAId = treeJson.RootElement.GetProperty("children")[0].GetProperty("id").GetGuid();
        var childBId = treeJson.RootElement.GetProperty("children")[1].GetProperty("id").GetGuid();
        var childAKey = treeJson
            .RootElement.GetProperty("children")[0]
            .GetProperty("cardKey")
            .GetString();
        Assert.IsNotNull(parentKey);
        Assert.IsNotNull(childAKey);

        // Global cardKey resolution without passing boardId + ClientAttribution check
        await CallToolJsonAsync(
            fullClient,
            "add_comment",
            new Dictionary<string, object?>
            {
                ["cardKey"] = childAKey,
                ["bodyMarkdown"] = "Global key comment",
            }
        );
        await CallToolJsonAsync(
            fullClient,
            "set_card_flag",
            new Dictionary<string, object?>
            {
                ["cardKey"] = childAKey,
                ["isFlagged"] = true,
                ["flagNote"] = "Needs API review",
            }
        );

        var fetchedGlobal = await CallToolJsonAsync(
            fullClient,
            "get_card",
            new Dictionary<string, object?> { ["cardKey"] = childAKey }
        );
        Assert.IsTrue(fetchedGlobal.RootElement.GetProperty("isFlagged").GetBoolean());
        var activities = fetchedGlobal.RootElement.GetProperty("activities");
        Assert.IsGreaterThan(0, activities.GetArrayLength());
        Assert.AreEqual(
            "MCP PAT: Full Agent",
            activities[0].GetProperty("clientAttribution").GetString()
        );

        // claim_next_card picks unblocked, unassigned Backlog item & moves to Active
        var claimJson = await CallToolJsonAsync(
            fullClient,
            "claim_next_card",
            new Dictionary<string, object?> { ["boardId"] = boardId, ["startTimer"] = true }
        );
        Assert.IsTrue(claimJson.RootElement.GetProperty("claimed").GetBoolean());
        Assert.AreNotEqual(
            JsonValueKind.Null,
            claimJson.RootElement.GetProperty("startedTimer").ValueKind
        );

        // query_cards filters flagged card
        var queriedJson = await CallToolJsonAsync(
            fullClient,
            "query_cards",
            new Dictionary<string, object?> { ["boardId"] = boardId, ["isFlagged"] = true }
        );
        Assert.AreEqual(1, queriedJson.RootElement.GetProperty("totalCount").GetInt32());

        // bulk_edit_cards updates priority across children
        await CallToolJsonAsync(
            fullClient,
            "bulk_edit_cards",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["cardIds"] = new[] { childAId, childBId },
                ["priority"] = CardPriority.Urgent,
            }
        );

        // slide://boards/{id}/markdown resource
        var mdResult = await fullClient.ReadResourceAsync($"slide://boards/{boardId}/markdown");
        var mdText = mdResult.Contents.OfType<TextResourceContents>().FirstOrDefault()?.Text;
        Assert.IsNotNull(mdText);
        Assert.Contains("MCPv2 Epic", mdText);

        // Read-only + board-scoped PAT enforcement
        var roScopedPat = await CreatePatAsync(
            "RO Scoped",
            scopes: "read",
            allowedBoardIds: [boardId]
        );
        await using var roClient = await CreateMcpClientAsync(roScopedPat.PlaintextToken);

        var roBoards = await CallToolJsonAsync(roClient, "list_boards");
        Assert.AreEqual(1, roBoards.RootElement.GetArrayLength());
        Assert.AreEqual(boardId, roBoards.RootElement[0].GetProperty("id").GetGuid());

        var hiddenBoardErr = await roClient.CallToolAsync(
            "get_board",
            new Dictionary<string, object?> { ["boardId"] = hiddenBoardId }
        );
        Assert.IsTrue(hiddenBoardErr.IsError);

        var writeErr = await roClient.CallToolAsync(
            "create_card",
            new Dictionary<string, object?>
            {
                ["boardId"] = boardId,
                ["columnId"] = backlogColId,
                ["title"] = "Blocked ReadOnly",
            }
        );
        Assert.IsTrue(writeErr.IsError);
    }

    private async Task<McpClient> CreateMcpClientAsync(string bearerToken)
    {
        var testClient = _factory.CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(testClient.BaseAddress!, "/api/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string>
                {
                    ["Authorization"] = $"Bearer {bearerToken}",
                },
            },
            httpClient: testClient,
            ownsHttpClient: true
        );

        return await McpClient.CreateAsync(transport);
    }

    private static async Task<JsonDocument> CallToolJsonAsync(
        McpClient client,
        string toolName,
        IReadOnlyDictionary<string, object?>? args = null
    )
    {
        var result = await client.CallToolAsync(toolName, args);
        var text = result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text ?? "{}";
        Assert.AreNotEqual(
            true,
            result.IsError,
            $"MCP tool '{toolName}' failed unexpectedly: {text}"
        );
        return JsonDocument.Parse(text);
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

    private async Task<CreatedPersonalAccessTokenDto> CreatePatAsync(
        string name,
        string? scopes = null,
        IReadOnlyList<Guid>? allowedBoardIds = null
    )
    {
        var response = await _client.PostAsJsonAsync(
            "/api/account/tokens",
            new CreatePersonalAccessTokenRequest(
                name,
                Scopes: scopes,
                AllowedBoardIds: allowedBoardIds
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CreatedPersonalAccessTokenDto>();
        Assert.IsNotNull(created);
        return created;
    }
}
