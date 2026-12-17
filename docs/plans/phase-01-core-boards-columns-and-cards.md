# Phase 01: Core Boards, Columns, Swimlanes & Cards

> **Branch:** `feature/phase-01-core-boards-columns-and-cards`
> **Status:** `[~]` In Progress
> **PRD Reference:** `docs/prd.md` — Sections 3, 4.1, 4.3, 4.4, 4.5, 4.6, 4.7, 4.10
> **Target Execution:** Two-part execution: Part C (`Core/`, `Data/`, `API/`, Backend Tests) followed by Part D (`Client/` Angular UI, Unit Tests & `Tests/Client.E2ETests`).

---

## 1. Scope & Objectives

Phase 01 replaces the template `TodoItem` reference slice with **Slide**'s core Kanban vertical slice across the entire stack:

- **Backend Removal of `TodoItem`:** Remove `Core/Todos/*`, `Data/Entities/TodoItem.cs`, `Data/Configurations/TodoItemConfiguration.cs`, `Data/Services/TodoService.cs`, `API/Controllers/TodosController.cs`, `API/Mcp/TodoMcpTools.cs`, `Tests/API.IntegrationTests/TodoIntegrationTests.cs`, and `User.TodoItems` / `AppDbContext.TodoItems`.
- **Boards Hub & Personal Folders:** `BoardFolder`, `Board`, and `BoardMember` (creator gets `Owner`, personal `IsFavorite` and optional `FolderId`), plus compact "My Focus" preview strip.
- **Columns, WIP Limits, Collapse & Semantic Stages:** `BoardColumn` with fractional-index ordering, soft/strict WIP limits (`EnforceWipLimit`), collapsible rail mode, accent color/icon, and `ColumnStage` (`Backlog`, `Active`, `Done`).
- **Dual Swimlanes:** Optional persisted `BoardSwimlane` rows (`General` lane fallback when lanes exist) plus on-the-fly visual swimlane grouping in the UI (`None`, `Custom Swimlanes`, `Priority`, `Assignee`, `Label`).
- **Rich Cards, Checklists, Comments & Activity:** Human-readable per-board `CardKey` (`<PREFIX>-<N>`), Base-62 `FractionalIndex` positioning, Markdown description, Priority, Labels, Multi-Assignees (board members), Start/Due dates, Story Points, Cover color, multiple Checklists & Checklist Items, Markdown Comments, `CardActivity` transition log, and Archive/Restore + Undo + explicit Permanent Delete.
- **Angular Workspace & Mobile PWA Ergonomics:** Boards Hub (`/boards`, replacing `/dashboard` with redirects from `/` and `/dashboard`), Board Workspace (`/boards/:boardId` and `/boards/:boardId/cards/:cardKey`), Slide-over Card Detail Drawer + Expand modal, Card Face Density selector (`Compact` / `Comfortable` / `Detailed`), Toast Undo for moves/archives, `360px` mobile snap-scrolling column pager + Move Sheet, and starter `BoardMcpTools` at `/api/mcp`.
- **Deferred to Later Phases (Explicitly Out of Scope in Phase 01):** SignalR hub & live presence, multi-user invite/sharing UI & `/share/:token` public links, `/data/uploads` file attachments/image covers, `CardLink` dependencies (Phase 2); Custom Fields, Time Tracking, List/Calendar/My Focus views, Global Search, Bulk Actions, `Ctrl+K` Palette (Phase 3); Templates, Recurrence, Rules, Notification Center, Webhooks, SMTP (Phase 4); Analytics, Import/Export, `.ics` (Phase 5); Full MCP Copilot suite (Phase 6).

---

## 2. Domain & Database Design (`Core/` & `Data/`)

### 2.1 Enums & Ordering (`Core/Boards/`, `Core/Ordering/`)

- `Core/Ordering/FractionalIndex.cs`: Deterministic Base-62 (`0-9A-Za-z`, ordinal ASCII comparison) key generator (`GenerateKeyBetween`, `GenerateNKeysBetween`).
- `Core/Boards/BoardEnums.cs` (namespace `App.Core.Boards`):
  - `BoardRole`: `Owner = 0`, `Editor = 1`, `Viewer = 2`
  - `BoardBackgroundType`: `Default = 0`, `Tint = 1`, `Dots = 2`, `Grid = 3`, `CoverImage = 4`
  - `CardDensity`: `Compact = 0`, `Comfortable = 1`, `Detailed = 2`
  - `ColumnStage`: `Backlog = 0`, `Active = 1`, `Done = 2`
  - `CardPriority`: `None = 0`, `Low = 1`, `Medium = 2`, `High = 3`, `Urgent = 4`
  - `CardActivityType`: `Created = 0`, `Updated = 1`, `Moved = 2`, `Archived = 3`, `Restored = 4`, `Commented = 5`, `Assigned = 6`, `Unassigned = 7`, `ChecklistCompleted = 8`, `LabelChanged = 9`

### 2.2 Entities (`Data/Entities/`, namespace `App.Data.Entities`)

All primary entities implement `IAuditable`:
- `BoardFolder`: `Id`, `OwnerId`, `Name`, `Color`, `SortOrder`, audit columns.
- `Board`: `Id`, `Title`, `Description`, `KeyPrefix`, `NextCardNumber`, `Icon`, `AccentColor`, `BackgroundType`, `BackgroundValue`, `DefaultCardDensity`, `OwnerId`, `IsArchived`, `ArchivedAt`, audit columns.
- `BoardMember`: `Id`, `BoardId`, `UserId`, `Role`, `IsFavorite`, `FolderId`, audit columns.
- `BoardColumn`: `Id`, `BoardId`, `Title`, `Position`, `Color`, `Icon`, `WipLimit`, `EnforceWipLimit`, `Stage`, `IsCollapsed`, `IsArchived`, `ArchivedAt`, audit columns.
- `BoardSwimlane`: `Id`, `BoardId`, `Title`, `Position`, `Color`, `IsCollapsed`, `IsArchived`, `ArchivedAt`, audit columns.
- `BoardLabel`: `Id`, `BoardId`, `Name`, `Color`, audit columns.
- `Card`: `Id`, `BoardId`, `ColumnId`, `SwimlaneId`, `CardNumber`, `CardKey`, `Title`, `DescriptionMarkdown`, `Position`, `Priority`, `StartDate`, `DueDate`, `CompletedAt`, `StoryPoints`, `CoverColor`, `IsArchived`, `ArchivedAt`, audit columns.
- `CardLabel`: `CardId`, `LabelId`.
- `CardAssignee`: `CardId`, `UserId`, `AssignedAt`.
- `CardChecklist`: `Id`, `CardId`, `Title`, `Position`, audit columns.
- `CardChecklistItem`: `Id`, `ChecklistId`, `Title`, `IsCompleted`, `Position`, `DueDate`, `AssigneeId`, audit columns.
- `CardComment`: `Id`, `CardId`, `AuthorId`, `BodyMarkdown`, `IsEdited`, audit columns.
- `CardActivity`: `Id`, `BoardId`, `CardId`, `ActorUserId`, `EventType`, `FromColumnId`, `ToColumnId`, `FromStage`, `ToStage`, `Summary`, `OccurredAt`.

### 2.3 EF Core Fluent Configurations (`Data/Configurations/`)

- `BoardFolder`: `OwnerId -> User` (`Cascade`), index `(OwnerId, SortOrder)`.
- `Board`: `OwnerId -> User` (`Restrict`), `KeyPrefix` max 10, `Title` max 160, `Description` max 2000.
- `BoardMember`: `BoardId -> Board` (`Cascade`), `UserId -> User` (`Restrict`), `FolderId -> BoardFolder` (`SetNull`), unique index `(BoardId, UserId)`.
- `BoardColumn`: `BoardId -> Board` (`Cascade`), `Position` max 128, index `(BoardId, Position)`.
- `BoardSwimlane`: `BoardId -> Board` (`Cascade`), `Position` max 128, index `(BoardId, Position)`.
- `BoardLabel`: `BoardId -> Board` (`Cascade`), unique index `(BoardId, Name)`.
- `Card`: `BoardId -> Board` (`Cascade`), `ColumnId -> BoardColumn` (`Restrict`), `SwimlaneId -> BoardSwimlane` (`Restrict`), `StoryPoints` `HasPrecision(6, 2)`, unique `(BoardId, CardKey)`, unique `(BoardId, CardNumber)`, index `(BoardId, ColumnId, SwimlaneId, Position)`, index `(DueDate)`.
- `CardLabel`: PK `(CardId, LabelId)`, `CardId -> Card` (`Cascade`), `LabelId -> BoardLabel` (`Restrict`).
- `CardAssignee`: PK `(CardId, UserId)`, `CardId -> Card` (`Cascade`), `UserId -> User` (`Restrict`).
- `CardChecklist`: `CardId -> Card` (`Cascade`), index `(CardId, Position)`.
- `CardChecklistItem`: `ChecklistId -> CardChecklist` (`Cascade`), `AssigneeId -> User` (`Restrict`), index `(ChecklistId, Position)`.
- `CardComment`: `CardId -> Card` (`Cascade`), `AuthorId -> User` (`Restrict`), index `(CardId, CreatedAt)`.
- `CardActivity`: `BoardId -> Board` (`Cascade`), `CardId -> Card` (`Restrict`), `ActorUserId -> User` (`Restrict`), indexes `(CardId, OccurredAt)`, `(BoardId, OccurredAt)`.
- **Migration:** `dotnet ef migrations add AddCoreKanbanDomain --project Data/App.Data.csproj`.

### 2.4 DTOs, Requests & Service Contracts (`Core/Boards/`, `Core/Cards/`)

- `Core/Boards/BoardModels.cs`: `BoardFolderDto`, `CreateBoardFolderRequest`, `UpdateBoardFolderRequest`, `BoardMemberSummaryDto`, `BoardSummaryDto`, `BoardColumnDto`, `BoardSwimlaneDto`, `BoardLabelDto`, `BoardDetailDto`, `FocusCardPreviewDto`, `BoardHubSummaryDto`, `CreateBoardRequest`, `UpdateBoardRequest`, `UpdateBoardMembershipPreferencesRequest`, `CreateBoardColumnRequest`, `UpdateBoardColumnRequest`, `MoveBoardColumnRequest`, `CreateBoardSwimlaneRequest`, `UpdateBoardSwimlaneRequest`, `MoveBoardSwimlaneRequest`, `CreateBoardLabelRequest`, `UpdateBoardLabelRequest`.
- `Core/Boards/IBoardService.cs`: Hub/Folders, Board CRUD/Archive/Restore/Delete, Membership Preferences, Column CRUD/Move/Archive/Restore/Delete, Swimlane CRUD/Move/Archive/Restore/Delete, Label CRUD/Delete.
- `Core/Cards/CardModels.cs`: `CardAssigneeDto`, `CardChecklistItemDto`, `CardChecklistDto`, `CardCommentDto`, `CardActivityDto`, `CardSummaryDto`, `CardDetailDto`, `CreateCardRequest`, `UpdateCardRequest`, `MoveCardRequest`, `CreateChecklistRequest`, `UpdateChecklistRequest`, `CreateChecklistItemRequest`, `UpdateChecklistItemRequest`, `CreateCommentRequest`, `UpdateCommentRequest`.
- `Core/Cards/ICardService.cs`: Card Get/GetByKey/ListArchived/Create/Update/Move/Archive/Restore/Delete, Checklist & Item CRUD, Comment CRUD.

### 2.5 Service Business Logic & Invariants (`Data/Services/`)

- `BoardService` & `CardService`:
  - Read requires `BoardMember` (`Viewer`+); mutations require `Editor`+; Board settings/archive/restore/delete require `Owner`; personal `IsFavorite`/`FolderId` preferences editable by any board member for themselves. Non-members receive `ForbiddenException`; missing boards receive `NotFoundException`.
  - Default board setup (`CreateDefaultColumns = true`) creates 4 columns (`Backlog` [`Backlog`], `To Do` [`Active`], `In Progress` [`Active`], `Done` [`Done`]) and 4 labels (`Bug`, `Feature`, `Urgent`, `Chore`).
  - `CreateCardAsync` increments `Board.NextCardNumber`, assigns `CardKey`, enforces `EnforceWipLimit`, sets `CompletedAt` when created in `Done` stage, logs `CardActivity` (`Created`).
  - `MoveCardAsync` enforces `EnforceWipLimit` when changing columns, updates fractional `Position`, sets/clears `CompletedAt` on `Done` transitions, and logs `CardActivity` (`Moved`).
  - Permanent delete methods manually remove `Restrict`-linked child entities in-memory/transaction without calling `ExecuteDeleteAsync` (ensuring EF InMemory integration test compatibility).
  - Comment edit/delete permitted only for `AuthorId` or Board `Owner`.

---

## 3. API Endpoints & MCP Tools (`API/`)

- Shared controller exception-to-`ProblemDetails` adapter (`API/Controllers/KanbanControllerBase.cs`) mapping `DomainValidationException` -> `400`, `ForbiddenException` -> `403`, `NotFoundException` -> `404`, `ConflictException` -> `409`.
- `FoldersController` (`/api/folders`): `POST`, `PUT {folderId}`, `DELETE {folderId}`.
- `BoardsController` (`/api/boards`): `GET hub`, `GET`, `GET {boardId}`, `POST`, `PUT {boardId}`, `PUT {boardId}/preferences`, `POST {boardId}/archive`, `POST {boardId}/restore`, `DELETE {boardId}`.
- `BoardColumnsController` (`/api/boards/{boardId}/columns`): `POST`, `PUT {columnId}`, `POST {columnId}/move`, `POST {columnId}/archive`, `POST {columnId}/restore`, `DELETE {columnId}`.
- `BoardSwimlanesController` (`/api/boards/{boardId}/swimlanes`): `POST`, `PUT {swimlaneId}`, `POST {swimlaneId}/move`, `POST {swimlaneId}/archive`, `POST {swimlaneId}/restore`, `DELETE {swimlaneId}`.
- `BoardLabelsController` (`/api/boards/{boardId}/labels`): `POST`, `PUT {labelId}`, `DELETE {labelId}`.
- `CardsController` (`/api/boards/{boardId}/cards`): `GET {cardId}`, `GET by-key/{cardKey}`, `GET archived`, `POST`, `PUT {cardId}`, `POST {cardId}/move`, `POST {cardId}/archive`, `POST {cardId}/restore`, `DELETE {cardId}`, plus `/checklists` & `/comments` sub-routes.
- `API/Mcp/BoardMcpTools.cs`: `list_boards`, `create_board`, `get_board`, `create_card`, `move_card`, `archive_card`.

---

## 4. Angular Frontend Design (`Client/`)

### 4.1 Models & Services (`src/app/core/`)

- Remove `core/models/todo.models.ts`, `core/services/todo/*`, and `features/dashboard/*`; update `ngsw-config.json` dataGroups (`/api/boards`, `/api/boards/**`).
- Create `core/models/board.models.ts` and `core/models/card.models.ts`.
- Create `@Service()` services: `core/services/board/board.service.ts` and `core/services/card/card.service.ts` using `apiUrl(...)`.
- Update routes (`app.routes.ts`, `auth.guard.ts`, `login.component.ts`, `oauth-consent`, `app-shell`): land on `/boards` (with `/` and `/dashboard` redirecting to `/boards`), add `/boards/:boardId` and `/boards/:boardId/cards/:cardKey`.

### 4.2 Feature Components (`src/app/features/boards/` — Strict Per-Component Folders)

Each component uses its own kebab-case folder with external `.ts`, `.html`, and `.scss` and `.spec.ts`:
- `features/boards/boards-hub/`: Boards Hub grid, search & filter pills (`All`/`Starred`/`Owned`/`Shared`/`Archived`), Folders management & grouping, Star toggles, compact My Focus preview strip, Archive/Restore/Delete actions.
- `features/boards/board-dialog/`: Create/Edit Board dialog (Title, KeyPrefix, Description, Icon picker, Accent Color, Surface Background selector, Default Card Density).
- `features/boards/folder-dialog/`: Create/Edit Folder dialog.
- `features/boards/board-workspace/`: Top toolbar (board badge, search/filter bar, Group By dynamic swimlanes selector, Card Density switcher, Column/Swimlane/Label/Archive management menus, Board settings), CDK drag-and-drop columns & cards, collapsible rail columns, WIP warning/strict indicators, inline quick-add, toast Undo on moves/archives, and `360px` mobile column pager + "Move to Column/Lane" bottom sheet.
- `features/boards/column-dialog/`: Create/Edit Column dialog (Title, Stage, Accent Color, Icon, WIP limit + strict block toggle).
- `features/boards/swimlane-dialog/`: Create/Edit Swimlane dialog.
- `features/boards/label-manager-dialog/`: Board Label CRUD dialog.
- `features/boards/card-detail-drawer/`: Slide-over drawer (expandable to modal) synced with `/boards/:boardId/cards/:cardKey`, editing Title, Markdown description (edit/preview), Priority, Labels, Assignees, Start/Due Dates, Story Points, Cover Color, Checklists + Items, Comments, Activity timeline, Archive/Restore/Delete.

---

## 5. Playwright E2E Test Scenarios (`Tests/Client.E2ETests/`)

Update existing E2E routes/tests replacing `/dashboard` + Todo assertions with `/boards` + Slide Kanban smoke tests, and create `Tests/Client.E2ETests/KanbanBoardE2ETests.cs`:
- `[TestMethod] BoardsHub_CreateFolderStarAndOpenBoard_WorksEndToEnd()`
- `[TestMethod] BoardWorkspace_CreateMoveCardsEnforceWipAndUndoArchive_WorksEndToEnd()`
- `[TestMethod] CardDrawer_PermalinkEditChecklistsCommentsAndActivity_Persists()`
- `[TestMethod] BoardWorkspace_DynamicSwimlanesDensityAndMobile360pxPager_WorksCleanly()`

---

## 6. Execution Checklist

- [ ] **Task 1 (Part C): Core & Data Layer + Migration**
  - Remove `TodoItem` backend slice, implement `FractionalIndex`, `Board*`/`Card*` contracts, Entities, Configurations, `BoardService`, `CardService`, migration `AddCoreKanbanDomain`, and `FractionalIndexTests`.
- [ ] **Task 2 (Part C): API Controllers, `BoardMcpTools` & Backend Tests**
  - Implement all 6 Kanban controllers + `BoardMcpTools`, `BoardsIntegrationTests`, `CardsIntegrationTests`, updated `OpenApiIntegrationTests` & `McpServerIntegrationTests`. Verify `dotnet build App.slnx`, `dotnet csharpier check .`, and all 3 backend test projects pass 100%.
- [ ] **Task 3 (Part D): Angular Client & Unit Tests**
  - Remove `Todo` frontend slice, implement models/services/components/routes under `Client/`, run `npm run lint`, `npm run format:check`, `npm test -- --watch=false`, and `npm run build:production`.
- [ ] **Task 4 (Part D): Playwright E2E Verification & Final Formatting**
  - Implement `KanbanBoardE2ETests` and update shared E2E tests for `/boards`, run `Tests/Client.E2ETests`, verify `360px` mobile views, format C# & Angular, mark plan `[x] Completed`.
