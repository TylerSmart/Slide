using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class ProjectWorkflowsAndTypesIntegrationTests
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
    public async Task ProjectCreation_SeedsDefaultWorkItemTypesAndMainBoard_AndSupportsWorkflowEnforcementAndHierarchy()
    {
        await RegisterAndAuthenticateAsync(_client, "wf1@example.com", "wfowner1");

        // 1. Create Project (Board) -> verify default Work Item Types and Main Board are seeded
        var createBoardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Platform Core", "Jira workflow test", "PLT")
        );
        Assert.AreEqual(HttpStatusCode.Created, createBoardResp.StatusCode);
        var project = await createBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(project);
        Assert.IsNotNull(project.WorkItemTypes);
        Assert.HasCount(4, project.WorkItemTypes);
        Assert.IsNotNull(project.ProjectBoards);
        Assert.HasCount(1, project.ProjectBoards);

        var epicType = project.WorkItemTypes.Single(t => t.Name == "Epic");
        Assert.AreEqual(1, epicType.HierarchyLevel);
        var bugType = project.WorkItemTypes.Single(t => t.Name == "Bug");
        var defaultMainBoard = project.ProjectBoards.Single(b => b.IsDefault);
        Assert.AreEqual("Main Board", defaultMainBoard.Name);
        Assert.HasCount(4, defaultMainBoard.Columns);

        var backlogCol = project.Columns.Single(c => c.Title == "Backlog");
        var toDoCol = project.Columns.Single(c => c.Title == "To Do");
        var inProgressCol = project.Columns.Single(c => c.Title == "In Progress");
        var doneCol = project.Columns.Single(c => c.Title == "Done");

        // 2. Restrict Bug workflow to only To Do & Done (disallow Backlog / In Progress)
        var restrictBugResp = await _client.PutAsJsonAsync(
            $"/api/boards/{project.Id}/work-types/{bugType.Id}",
            new UpdateWorkItemTypeRequest(
                bugType.Name,
                bugType.Icon,
                bugType.Color,
                bugType.Description,
                bugType.HierarchyLevel,
                bugType.IsDefault,
                [toDoCol.Id, doneCol.Id]
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, restrictBugResp.StatusCode);

        // Creating a Bug in disallowed Backlog status is rejected (400 BadRequest)
        var disallowedCreateResp = await _client.PostAsJsonAsync(
            $"/api/boards/{project.Id}/cards",
            new CreateCardRequest(
                backlogCol.Id,
                Title: "Disallowed Bug",
                WorkItemTypeId: bugType.Id
            )
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, disallowedCreateResp.StatusCode);

        // Create Epic first in In Progress
        var createEpicResp = await _client.PostAsJsonAsync(
            $"/api/boards/{project.Id}/cards",
            new CreateCardRequest(
                inProgressCol.Id,
                Title: "Q4 Auth Overhaul",
                WorkItemTypeId: epicType.Id
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createEpicResp.StatusCode);
        var epicCard = await createEpicResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(epicCard);
        Assert.AreEqual("Epic", epicCard.WorkItemTypeName);
        Assert.AreEqual(1, epicCard.WorkItemTypeHierarchyLevel);

        // Create Bug in allowed To Do status linked to Parent Epic
        var createBugResp = await _client.PostAsJsonAsync(
            $"/api/boards/{project.Id}/cards",
            new CreateCardRequest(
                toDoCol.Id,
                Title: "Fix Token Refresh",
                WorkItemTypeId: bugType.Id,
                ParentCardId: epicCard.Id
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createBugResp.StatusCode);
        var bugCard = await createBugResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(bugCard);
        Assert.AreEqual("Bug", bugCard.WorkItemTypeName);
        Assert.AreEqual(epicCard.Id, bugCard.ParentCardId);
        Assert.AreEqual(epicCard.CardKey, bugCard.ParentCardKey);
        Assert.AreEqual("Q4 Auth Overhaul", bugCard.ParentCardTitle);

        // Verify Epic detail exposes ChildCards
        var fetchedEpic = await _client.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{project.Id}/cards/{epicCard.Id}"
        );
        Assert.IsNotNull(fetchedEpic?.ChildCards);
        Assert.HasCount(1, fetchedEpic.ChildCards);
        Assert.AreEqual(bugCard.CardKey, fetchedEpic.ChildCards[0].CardKey);

        // Moving Bug to disallowed In Progress is rejected; moving to Done succeeds
        var disallowedMoveResp = await _client.PostAsJsonAsync(
            $"/api/boards/{project.Id}/cards/{bugCard.Id}/move",
            new MoveCardRequest(inProgressCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, disallowedMoveResp.StatusCode);

        var allowedMoveResp = await _client.PostAsJsonAsync(
            $"/api/boards/{project.Id}/cards/{bugCard.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, allowedMoveResp.StatusCode);

        // 3. Create a custom Work Item Type (Hotfix) & specialized Sub-Board (Bug Triage)
        var createHotfixResp = await _client.PostAsJsonAsync(
            $"/api/boards/{project.Id}/work-types",
            new CreateWorkItemTypeRequest(
                "Hotfix",
                "local_fire_department",
                "#ea580c",
                "Urgent production patch",
                0,
                [toDoCol.Id, doneCol.Id]
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createHotfixResp.StatusCode);
        var hotfixType = await createHotfixResp.Content.ReadFromJsonAsync<WorkItemTypeDto>();
        Assert.IsNotNull(hotfixType);

        var createSubBoardResp = await _client.PostAsJsonAsync(
            $"/api/boards/{project.Id}/sub-boards",
            new CreateProjectBoardRequest(
                "Bug Triage",
                "Focused board for Bugs & Hotfixes",
                "bug_report",
                [bugType.Id, hotfixType.Id],
                [
                    new ProjectBoardColumnInput("Open Bugs", [toDoCol.Id]),
                    new ProjectBoardColumnInput("Resolved", [doneCol.Id]),
                ]
            )
        );
        Assert.AreEqual(HttpStatusCode.Created, createSubBoardResp.StatusCode);
        var triageBoard = await createSubBoardResp.Content.ReadFromJsonAsync<ProjectBoardDto>();
        Assert.IsNotNull(triageBoard);
        Assert.AreEqual("Bug Triage", triageBoard.Name);
        Assert.HasCount(2, triageBoard.FilteredWorkItemTypeIds);
        Assert.HasCount(2, triageBoard.Columns);

        // Project detail reflects custom type, sub-board, and BoardSummary SubBoardCount = 2
        var refreshedProject = await _client.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{project.Id}"
        );
        Assert.IsNotNull(refreshedProject?.WorkItemTypes);
        Assert.IsNotNull(refreshedProject.ProjectBoards);
        Assert.HasCount(5, refreshedProject.WorkItemTypes);
        Assert.HasCount(2, refreshedProject.ProjectBoards);

        var summaries = await _client.GetFromJsonAsync<IReadOnlyList<BoardSummaryDto>>(
            "/api/boards"
        );
        Assert.IsNotNull(summaries);
        Assert.AreEqual(2, summaries.Single(s => s.Id == project.Id).SubBoardCount);

        // Permanently deleting the project succeeds cleanly without cascade/NoAction FK errors
        var deleteProjectResp = await _client.DeleteAsync($"/api/boards/{project.Id}");
        Assert.AreEqual(HttpStatusCode.NoContent, deleteProjectResp.StatusCode);
    }

    private static async Task<AuthResponse> RegisterAndAuthenticateAsync(
        HttpClient client,
        string email,
        string username,
        string password = "Password123!"
    )
    {
        var resp = await client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(email, username, password)
        );
        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(auth);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.Token
        );
        return auth;
    }
}
