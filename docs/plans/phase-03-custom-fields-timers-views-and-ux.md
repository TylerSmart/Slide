# Phase 03: Custom Fields, Time Tracking, Multi-Views & Power UX

> **Branch:** `feature/phase-03-custom-fields-timers-views-and-ux`
> **Status:** `[x]` Completed
> **PRD Reference:** `docs/prd.md` — Sections 2.1, 2.2, 3, 4.3, 4.4, 4.5, 4.7
> **Target Execution:** Step-by-step vertical implementation: Core contracts -> Data entities, EF migration & services -> API controllers & integration tests -> Angular UI, unit tests & Playwright E2E -> full regression & merge to `main`.

---

## 1. Scope & Objectives

Phase 03 expands Slide from a real-time Kanban board into a full power-user multi-view workspace:

- **Board Custom Fields (`BoardCustomField` + `CardCustomFieldValue`):**
  - Board Owners define per-board typed fields (`Text`, `Number`, `Dropdown`, `Date`, `Checkbox`, `Url`) with optional `ShowOnCardFace` toggle (displayed in `Detailed` card density).
  - Editors update card field values with strict server validation (valid dropdown option, valid `http/https` URL, clearing empty values cleanly).
- **Built-In Time Tracking (`CardTimeEntry`):**
  - Start/stop live timer per card, strictly enforcing **at most one active running timer per user across all boards** (starting a timer automatically stops any previously running timer with >= 1s recorded duration and broadcasts `CardUpdated`).
  - Log manual time entries (`DurationSeconds`, `StartedAt`, optional `Note`), delete own/Owner entries, and view live ticking timer + total tracked seconds across card faces, drawer, and My Focus.
- **Multi-View Board Workspace (`Board` / `List` / `Calendar`) & Saved Views (`SavedBoardView`):**
  - Sortable dense **List / Table View** with inline edits for Column, Priority, Due Date, Story Points, tracked time badges, and custom field values.
  - Month & Week **Calendar View** plotting cards across `StartDate..DueDate` spans (or `DueDate`), with drag-to-reschedule (`@angular/cdk/drag-drop`) updating dates cleanly plus an Unscheduled card strip.
  - Per-board **Saved Filter Views** (`Personal` for Viewers+, `Shared` for Editors+) storing filter presets + view mode.
- **Multi-Select Bulk Actions, Global `Ctrl+K` Command Palette, Keyboard Shortcuts & My Focus (`/focus`):**
  - Selection mode (`Shift+Click` or toggle + per-card checkboxes) in Board & List views with contextual Bulk Action Bar (`MoveToColumn` enforcing strict WIP limits across the whole batch, `SetPriority`, `AddLabel`, `AddAssignee`, `Archive`, confirmed `Delete`).
  - Global Search (`GET /api/search`) strictly scoped to caller's accessible boards across card keys, titles, Markdown descriptions, checklist items, comments, and custom field text values.
  - Cross-board **My Focus** workbench (`/focus`, `GET /api/focus`) grouping non-Done assigned/solo cards into `Overdue`, `Due Today`, `Upcoming`, and `In Progress & Other`, with active timer banner, Start Timer, and Mark Done + Undo toast.
  - Board shortcuts (`n`, `/`, `1-3`, `?` help overlay, `Esc`) and `360px` mobile overflow compliance.

---

## 2. Backend Design (`Core/`, `Data/`, `API/`)

### `Core/`
- `Core/Boards/BoardEnums.cs`: `CustomFieldType`, `BulkCardActionType`, extended `CardActivityType` (`CustomFieldUpdated`, `TimeLogged`).
- `Core/Boards/CustomFieldModels.cs` & `Core/Boards/ICustomFieldService.cs`.
- `Core/Cards/TimeTrackingModels.cs` & `Core/Cards/ITimeTrackingService.cs`.
- `Core/Boards/SavedBoardViewModels.cs` & `Core/Boards/ISavedBoardViewService.cs`.
- `Core/Cards/BulkCardModels.cs` & updated `Core/Cards/ICardService.cs` (`BulkActionAsync`).
- `Core/Workspace/WorkspaceModels.cs` & `Core/Workspace/IWorkspaceQueryService.cs`.
- Updated `BoardDetailDto` (`CustomFields`, `SavedViews`), `CardSummaryDto` (`CustomFieldValues`, `TotalTrackedSeconds`), `CardDetailDto` (`CustomFieldValues`, `TimeEntries`, `TotalTrackedSeconds`).

### `Data/`
- Entities & EF Configurations (SQL Server safe: `BoardId` -> `DeleteBehavior.Cascade`, secondary FKs -> `DeleteBehavior.Restrict`):
  - `BoardCustomField`, `CardCustomFieldValue`, `CardTimeEntry`, `SavedBoardView`.
- Migration: `AddCustomFieldsTimeTrackingAndSavedViews` (`dotnet ef migrations add AddCustomFieldsTimeTrackingAndSavedViews --project Data/App.Data.csproj`).
- Services: `CustomFieldService`, `TimeTrackingService`, `SavedBoardViewService`, `WorkspaceQueryService`, plus updates to `KanbanAccessHelper`, `BoardService`, and `CardService`.

### `API/`
- `BoardCustomFieldsController` (`boards/{boardId:guid}/custom-fields`)
- `CardCustomFieldsController` (`boards/{boardId:guid}/cards/{cardId:guid}/custom-fields`)
- `CardTimeEntriesController` (`boards/{boardId:guid}/cards/{cardId:guid}/time-entries`)
- `ActiveTimerController` (`time-entries`, `GET active`)
- `SavedBoardViewsController` (`boards/{boardId:guid}/views`)
- `CardsController` (`POST bulk`)
- `SearchController` (`search`)
- `FocusController` (`focus`)

---

## 3. Frontend Design (`Client/`)

- Models & Services: updated `board.models.ts`, `card.models.ts`, new `workspace.models.ts`; `CustomFieldService`, `TimeTrackingService`, `SavedViewService`, `WorkspaceQueryService`, updated `CardService`.
- Components:
  - `custom-field-manager-dialog/`
  - `board-list-view/`
  - `board-calendar-view/`
  - `shortcuts-help-dialog/`
  - `features/focus/my-focus/` (`/focus`)
  - `features/command-palette/command-palette-dialog/` (`Ctrl+K` / `Cmd+K`)
  - Updates to `AppShellComponent`, `app.routes.ts`, `ngsw-config.json`, `BoardWorkspaceComponent`, and `CardDetailDrawerComponent`.

---

## 4. Verification Plan & Checklist

- [x] Branch & Phase 03 plan blueprint created (`feature/phase-03-custom-fields-timers-views-and-ux`)
- [x] Core contracts & enums added cleanly
- [x] Data entities, EF migration `AddCustomFieldsTimeTrackingAndSavedViews`, and services implemented
- [x] API controllers and integration tests (`CustomFieldsAndTimeTrackingIntegrationTests`, `WorkspaceSearchFocusAndBulkIntegrationTests`) passing (`88/88` API integration, `77/77` Core unit, `24/24` Infrastructure unit)
- [x] Angular Client services, views, shortcuts, command palette, Focus page, lint/format/Vitest (`53` files / `212` tests)/prod build passing
- [x] Playwright E2E (`PowerViewsAndWorkspaceE2ETests`) and full 5-suite regression passing (`25/25`, 0 failures, 0 skips)
- [x] Blueprint marked `[x]` Completed, committed, and merged `--no-ff` into `main`

> **Migration Note:** EF migration `20261217214550_AddCustomFieldsTimeTrackingAndSavedViews.cs` was generated, formatted with CSharpier, and verified for SQL Server cascade safety, though `dotnet ef database update` has not yet been applied against local SQL Server because Docker Desktop was unavailable during execution.
