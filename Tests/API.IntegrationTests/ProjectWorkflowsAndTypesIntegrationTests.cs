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

    [TestMethod]
    public async Task ThreeTierPerTypeWorkflow_EnforcesStatusRulesAcrossSingleAndBulkMoves_AndSupportsScopedBoards()
    {
        await RegisterAndAuthenticateAsync(_client, "wf3tier@example.com", "wf3owner");

        var createBoardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest("Three Tier Workflow", "Per-type workflows", "TTW")
        );
        Assert.AreEqual(HttpStatusCode.Created, createBoardResp.StatusCode);
        var project = await createBoardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(project);

        var backlogCol = project.Columns.Single(c => c.Title == "Backlog");
        var toDoCol = project.Columns.Single(c => c.Title == "To Do");
        var inProgressCol = project.Columns.Single(c => c.Title == "In Progress");
        var doneCol = project.Columns.Single(c => c.Title == "Done");

        // Rename "In Progress" -> "Active"
        var renameActiveResp = await _client.PutAsJsonAsync(
            $"/api/boards/{project.Id}/columns/{inProgressCol.Id}",
            new UpdateBoardColumnRequest(
                "Active",
                ColumnStage.Active,
                inProgressCol.Color,
                inProgressCol.Icon,
                inProgressCol.WipLimit,
                inProgressCol.EnforceWipLimit,
                inProgressCol.IsCollapsed
            )
        );
        Assert.AreEqual(HttpStatusCode.OK, renameActiveResp.StatusCode);

        // Create "Review" status and place it before "Done"
        var createReviewResp = await _client.PostAsJsonAsync(
            $"/api/boards/{project.Id}/columns",
            new CreateBoardColumnRequest("Review", ColumnStage.Active)
        );
        Assert.AreEqual(HttpStatusCode.Created, createReviewResp.StatusCode);
        var reviewCol = await createReviewResp.Content.ReadFromJsonAsync<BoardColumnDto>();
        Assert.IsNotNull(reviewCol);

        var moveReviewResp = await _client.PostAsJsonAsync(
            $"/api/boards/{project.Id}/columns/{reviewCol.Id}/move",
            new MoveBoardColumnRequest(AfterColumnId: doneCol.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, moveReviewResp.StatusCode);

        // Verify Main Board columns reordered so Review precedes Done
        var reorderedProject = await _client.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{project.Id}"
        );
        Assert.IsNotNull(reorderedProject?.ProjectBoards);
        var mainCols = reorderedProject
            .ProjectBoards.Single(b => b.IsDefault)
            .Columns.OrderBy(c => c.Position, StringComparer.Ordinal)
            .Select(c => c.Title)
            .ToList();
        CollectionAssert.AreEqual(
            new[] { "Backlog", "To Do", "Active", "Review", "Done" },
            mainCols
        );

        var types = project.WorkItemTypes!;
        var epicType = types.Single(t => t.Name == "Epic");
        var storyType = types.Single(t => t.Name == "Story");
        var bugType = types.Single(t => t.Name == "Bug");
        var taskType = types.Single(t => t.Name == "Task");

        // Configure 3-tier hierarchy & per-type allowed statuses:
        // Epics (level 2): Backlog, Active, Done
        Assert.AreEqual(
            HttpStatusCode.OK,
            (
                await _client.PutAsJsonAsync(
                    $"/api/boards/{project.Id}/work-types/{epicType.Id}",
                    new UpdateWorkItemTypeRequest(
                        epicType.Name,
                        epicType.Icon,
                        epicType.Color,
                        epicType.Description,
                        HierarchyLevel: 2,
                        IsDefault: epicType.IsDefault,
                        AllowedStatusIds: [backlogCol.Id, inProgressCol.Id, doneCol.Id]
                    )
                )
            ).StatusCode
        );
        // Stories & Bugs (level 1): all 5 (empty AllowedStatusIds = all statuses allowed)
        foreach (var midType in new[] { storyType, bugType })
        {
            Assert.AreEqual(
                HttpStatusCode.OK,
                (
                    await _client.PutAsJsonAsync(
                        $"/api/boards/{project.Id}/work-types/{midType.Id}",
                        new UpdateWorkItemTypeRequest(
                            midType.Name,
                            midType.Icon,
                            midType.Color,
                            midType.Description,
                            HierarchyLevel: 1,
                            IsDefault: midType.IsDefault,
                            AllowedStatusIds: []
                        )
                    )
                ).StatusCode
            );
        }
        // Tasks (level 0): Backlog, Active, Done
        Assert.AreEqual(
            HttpStatusCode.OK,
            (
                await _client.PutAsJsonAsync(
                    $"/api/boards/{project.Id}/work-types/{taskType.Id}",
                    new UpdateWorkItemTypeRequest(
                        taskType.Name,
                        taskType.Icon,
                        taskType.Color,
                        taskType.Description,
                        HierarchyLevel: 0,
                        IsDefault: taskType.IsDefault,
                        AllowedStatusIds: [backlogCol.Id, inProgressCol.Id, doneCol.Id]
                    )
                )
            ).StatusCode
        );

        // Create 3-level hierarchy items in valid initial states
        var epicCard = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{project.Id}/cards",
                new CreateCardRequest(
                    backlogCol.Id,
                    Title: "Auth Epic",
                    WorkItemTypeId: epicType.Id
                )
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(epicCard);

        var storyCard = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{project.Id}/cards",
                new CreateCardRequest(
                    toDoCol.Id,
                    Title: "Login Story",
                    WorkItemTypeId: storyType.Id,
                    ParentCardId: epicCard.Id
                )
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(storyCard);
        Assert.AreEqual(epicCard.Id, storyCard.ParentCardId);

        var storyTaskCard = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{project.Id}/cards",
                new CreateCardRequest(
                    backlogCol.Id,
                    Title: "Story Child Task",
                    WorkItemTypeId: taskType.Id,
                    ParentCardId: storyCard.Id
                )
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(storyTaskCard);
        Assert.AreEqual(storyCard.Id, storyTaskCard.ParentCardId);

        var bugCard = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{project.Id}/cards",
                new CreateCardRequest(
                    reviewCol.Id,
                    Title: "Token Bug",
                    WorkItemTypeId: bugType.Id,
                    ParentCardId: epicCard.Id
                )
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(bugCard);

        var bugTaskCard = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{project.Id}/cards",
                new CreateCardRequest(
                    inProgressCol.Id,
                    Title: "Bug Child Task",
                    WorkItemTypeId: taskType.Id,
                    ParentCardId: bugCard.Id
                )
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(bugTaskCard);
        Assert.AreEqual(bugCard.Id, bugTaskCard.ParentCardId);

        // Single moves to disallowed states fail; allowed moves succeed
        Assert.AreEqual(
            HttpStatusCode.BadRequest,
            (
                await _client.PostAsJsonAsync(
                    $"/api/boards/{project.Id}/cards/{epicCard.Id}/move",
                    new MoveCardRequest(toDoCol.Id)
                )
            ).StatusCode
        );
        Assert.AreEqual(
            HttpStatusCode.BadRequest,
            (
                await _client.PostAsJsonAsync(
                    $"/api/boards/{project.Id}/cards/{storyTaskCard.Id}/move",
                    new MoveCardRequest(reviewCol.Id)
                )
            ).StatusCode
        );
        Assert.AreEqual(
            HttpStatusCode.OK,
            (
                await _client.PostAsJsonAsync(
                    $"/api/boards/{project.Id}/cards/{storyCard.Id}/move",
                    new MoveCardRequest(reviewCol.Id)
                )
            ).StatusCode
        );

        // Bulk move [Story, Task] -> Review rejects because Task forbids Review
        Assert.AreEqual(
            HttpStatusCode.BadRequest,
            (
                await _client.PostAsJsonAsync(
                    $"/api/boards/{project.Id}/cards/bulk",
                    new BulkCardActionRequest(
                        [storyCard.Id, storyTaskCard.Id],
                        BulkCardActionType.MoveToColumn,
                        TargetColumnId: reviewCol.Id
                    )
                )
            ).StatusCode
        );

        // Bulk move [Epic, Task] -> Active succeeds because both allow Active
        Assert.AreEqual(
            HttpStatusCode.OK,
            (
                await _client.PostAsJsonAsync(
                    $"/api/boards/{project.Id}/cards/bulk",
                    new BulkCardActionRequest(
                        [epicCard.Id, storyTaskCard.Id],
                        BulkCardActionType.MoveToColumn,
                        TargetColumnId: inProgressCol.Id
                    )
                )
            ).StatusCode
        );

        // Create 3 scoped boards: Epics (3 cols), Stories & Bugs (5 cols), Tasks (3 cols)
        var boardsToCreate = new[]
        {
            new CreateProjectBoardRequest(
                "Epics Board",
                null,
                "bolt",
                [epicType.Id],
                [
                    new ProjectBoardColumnInput("Backlog", [backlogCol.Id]),
                    new ProjectBoardColumnInput("Active", [inProgressCol.Id]),
                    new ProjectBoardColumnInput("Done", [doneCol.Id]),
                ]
            ),
            new CreateProjectBoardRequest(
                "Stories & Bugs",
                null,
                "bookmark",
                [storyType.Id, bugType.Id],
                [
                    new ProjectBoardColumnInput("Backlog", [backlogCol.Id]),
                    new ProjectBoardColumnInput("To Do", [toDoCol.Id]),
                    new ProjectBoardColumnInput("Active", [inProgressCol.Id]),
                    new ProjectBoardColumnInput("Review", [reviewCol.Id]),
                    new ProjectBoardColumnInput("Done", [doneCol.Id]),
                ]
            ),
            new CreateProjectBoardRequest(
                "Tasks Board",
                null,
                "checklist",
                [taskType.Id],
                [
                    new ProjectBoardColumnInput("Backlog", [backlogCol.Id]),
                    new ProjectBoardColumnInput("Active", [inProgressCol.Id]),
                    new ProjectBoardColumnInput("Done", [doneCol.Id]),
                ]
            ),
        };

        foreach (var req in boardsToCreate)
        {
            var sbResp = await _client.PostAsJsonAsync($"/api/boards/{project.Id}/sub-boards", req);
            Assert.AreEqual(HttpStatusCode.Created, sbResp.StatusCode);
        }

        var finalProject = await _client.GetFromJsonAsync<BoardDetailDto>(
            $"/api/boards/{project.Id}"
        );
        Assert.IsNotNull(finalProject?.ProjectBoards);
        Assert.HasCount(4, finalProject.ProjectBoards);
        Assert.HasCount(3, finalProject.ProjectBoards.Single(b => b.Name == "Epics Board").Columns);
        Assert.HasCount(
            5,
            finalProject.ProjectBoards.Single(b => b.Name == "Stories & Bugs").Columns
        );
        Assert.HasCount(3, finalProject.ProjectBoards.Single(b => b.Name == "Tasks Board").Columns);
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
