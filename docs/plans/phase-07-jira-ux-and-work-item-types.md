# Phase 07: Jira-Inspired UI/UX Redesign, Work Item Types & Multi-Board Architecture

> **Branch:** `feature/phase-07-jira-ux-and-work-item-types`
> **Status:** `[~]` In Progress
> **Target Execution:** Full-stack evolution across `Core/`, `Data/`, `API/`, Angular UI/UX redesign (`Client/`), live visual inspection, and full automated verification (Unit, Integration, Playwright E2E), merged `--no-ff` into `main` with local servers kept running on ports `5492` (API) & `4425` (Client).

---

## 1. Scope & Objectives

- **Jira Hierarchy (`Core/` + `Data/` + `API/`):**
  - **Projects (`Board`):** Top-level project workspace holding `KeyPrefix`, **Workflow Statuses** (`BoardColumns`), **Work Item Types** (`WorkItemType` — seeded defaults: *Epic*, *Story*, *Task*, *Bug* + owner-customizable icon, color, hierarchy level, and per-type allowed workflow statuses via `WorkItemTypeStatus`), and **Project Boards** (`ProjectBoard` — multiple views/boards per project, each filtering selected work item types via `ProjectBoardWorkItemType` and mapping workflow statuses to custom columns via `ProjectBoardColumn` & `ProjectBoardColumnStatus`).
  - **Work Items (`Card`):** Typed via `WorkItemTypeId` with optional **Parent Epic / Parent Item** (`ParentCardId`), enforcing per-type allowed workflow statuses on card creation, moves, and type changes, while exposing parent lozenge metadata and child work item summaries.
  - **API (`ProjectWorkflowsController`):** REST endpoints under `/api/boards/{boardId}/work-types` and `/api/boards/{boardId}/sub-boards` with role-based access control and SignalR broadcast parity.
- **UI/UX Redesign (`Client/`):**
  - Preserve `FullStackTemplate` navbar bar & `.dialog-shell` dialog visual continuity while transforming logged-in workflows cleanly:
  - **"Your Work" Home & Projects Directory (`/boards` & `/projects`):** Replace cluttered header buttons with a clean `+ Create Project` CTA + `More` overflow menu, sleek Recent Projects cards, and Jira underline tabs (*Your Work Overview* / *Projects Directory*).
  - **Jira Project Workspace (`/boards/:boardId`):** Collapsible **Left Project Sidebar** (Active Boards switcher + Planning Views + Project Settings moved out of the board header), Minimalist Header (`Share`, `+ Create`, `⋯` Board menu), Compact 36px **Filter Bar** (search, interactive assignee avatars, work item type chips, saved views, `Group by Epic / Work Type / ...`), mapped-status columns with inline work-type picker and drag workflow validation, **Parent Epic Lozenge** + **Work Type Badge** on card faces, and upgraded Card Detail Drawer (Work Item Type, Parent Epic, Child Work Items, status filtering by type workflow).
  - **Shared-Shell Workflow Dialogs:** `WorkItemTypesDialogComponent` & `ProjectBoardDialogComponent` adhering strictly to `.dialog-shell` and mobile `360px` circular icon-button invariants.

---

## 2. Verification Checklist

- [ ] Phase 07 branch & blueprint committed
- [ ] Core models (`ProjectWorkflowModels`, `IProjectWorkflowService`) & extended `BoardDetailDto`/`Card*Dto` implemented
- [ ] EF Core entities, SQL Server cascade-safe configurations, migration `AddWorkItemTypesAndProjectBoards`, `ProjectWorkflowService`, `CardService` enforcement, & `ProjectWorkflowsController` implemented
- [ ] `ProjectWorkflowsAndTypesIntegrationTests` & existing backend suites passing (`Core.UnitTests`, `Infrastructure.UnitTests`, `API.IntegrationTests`)
- [ ] Jira UI/UX redesign (`AppShellComponent`, `BoardsHubComponent`, `BoardWorkspaceComponent`, `CardDetailDrawerComponent`, `BoardListViewComponent`, `WorkItemTypesDialogComponent`, `ProjectBoardDialogComponent`) implemented & Angular lint/format/Vitest/build passing
- [ ] Live visual inspection via browser on port `4425` (API `5492`) completed & polished
- [ ] Full 5-suite verification (`CSharpier`, `dotnet build`, `Core.UnitTests`, `Infrastructure.UnitTests`, `API.IntegrationTests`, Client checks, full `Client.E2ETests` including `JiraWorkTypesAndBoardsE2ETests`) passing with 0 failures/0 skips
- [ ] Blueprint marked `[x]` Completed, committed, merged `--no-ff` into `main`, and local dev servers kept running cleanly
