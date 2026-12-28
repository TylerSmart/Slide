# Phase 08: Comprehensive Product, UX, AI/MCP & Scale Improvements

> **Branch:** `main` (iterative milestones verified end-to-end)
> **Status:** `[x]` Complete
> **User Constraint:** Card Detail Drawer MUST continue opening in **Read-Only View Mode by default** (`editModeEnabled = false`, `[data-testid="card-view-mode"]` visible on open, `form.card-details-form` hidden until `Edit details` is clicked).

---

## Milestone 1: 7-Bug Sweep + Card Drawer Safety, Collaboration & Accessibility

- [x] **1.1 Fix all 7 verified bugs:**
  - [x] Epic child progress `0/N done` mismatch (`ChildCardSummaryDto.stage` vs `columnStage`)
  - [x] Analytics "Open & Risk" KPI excluding `Done` cards in `FlowAnalyticsCalculator`
  - [x] `Ctrl+K` inside `MarkdownEditorComponent` stopping propagation so global Command Palette does not open simultaneously
  - [x] Calendar multi-day drag delta using dragged day cell date (`previousContainer.data`) + wire `(cdkDropListDropped)` on `.unscheduled-list`
  - [x] Recurring card requeue preserving `CardAssignees` & checklist item `AssigneeId`, and `RecurringCardService` resolving default `WorkItemTypeId`
  - [x] Automation `MoveToColumn` enforcing `AllowedStatuses`, `EnforceWipLimit`, clearing `Resolution` when leaving `Done`, updating `ColumnEnteredAt`, and firing recurrence/requeue hooks
  - [x] Implement `KanbanUserDeletionHandler` (`IUserDeletionHandler`) so Admin user deletion transfers/cleans up boards, memberships, comments, attachments, and folders without `500 DbUpdateException`
- [x] **1.2 Card Detail Drawer Collaboration, Draft Safety & Accessibility (Keeping Read-Only Default):**
  - [x] View-mode quick collaboration: 1-click status menu on `drawer-status-pill`, interactive checklist checkboxes, view-mode timer toggle (single `card-timer-toggle-btn` DOM instance), and view-mode comment composer (single `comment-input` / `post-comment-btn` DOM instance)
  - [x] Guard `card()` reactive `effect()` from wiping unsaved Edit Mode / comment drafts on sub-actions or SignalR reloads; show non-destructive `"Updated remotely — Reload latest"` banner when dirty
  - [x] Persist dirty Custom Fields automatically on `Save Card Details` (while preserving `save-custom-fields-btn`)
  - [x] Auto-save Edit Mode & comment drafts to `localStorage` with restore/discard bar; confirm before closing dirty drawer (`Esc`, backdrop, `X`); wire `(submitShortcut)` on Description editor
  - [x] Add `cdkTrapFocus` on `CardDetailDrawerComponent` & `PublicBoardComponent`, `Esc` close handler on `PublicBoardComponent`, and `Prev / Next` card stepper in drawer header
- [x] **Milestone 1 Verification Gate:** Solution build, backend unit/integration tests (122 Core, 27 Infrastructure, 168 API), frontend lint/unit/prod build (425 Vitest) green

---

## Milestone 2: Global Active Timer, Keyboard Triage, `Ctrl+K` Runner, Rich Editor & Laptop Chrome Polish

- [x] **2.1 Global Active Timer Pill & Complete Time Tracking Loop:**
  - [x] Add `Card.EstimatedMinutes`, `AutoStopTimersOnDone` board feature setting, `UpdateTimeEntryAsync` (`PUT`), `GetBoardTimeSummaryAsync` (`GET /summary`), auto-stop on `Done`/archive, and >12h runaway timer alert in `SlideAutomationWorker`
  - [x] Hydrate `TimeTrackingService.refreshActiveTimer()` in `AppShellComponent`, render live top-bar timer pill (`CARD-KEY · mm:ss` + Stop button), conditional 1Hz ticks only while running, active timer badge on Kanban/List cards, clickable `/focus` timer link, time entry edit UI, and `BoardsHubComponent` active timer sync
- [x] **2.2 Linear-Style Keyboard Triage & Actionable `Ctrl+K` Command Palette:**
  - [x] Roving card focus (`j`/`k`/`h`/`l` & arrows) + single-key triage (`Enter`, `x`, `m`, `i`, `p`, `f`, `c`, `#`) in `BoardWorkspaceComponent` + updated `ShortcutsHelpDialogComponent`
  - [x] Gate `3/4/5/6` view shortcuts by board features and route `n` through `headerCreateCard()`
  - [x] Fix `Ctrl+K` `selectedIndex` jump bug, preselect active route board in Quick Create, `Esc` exits Quick Create sub-view, and add contextual commands (*Stop Timer*, *Switch Theme*, *Create Project*, *Switch View*, *Density*, *Shortcuts*)
- [x] **2.3 Rich Editor (`@mention` / `#CARD-KEY` Typeahead, Inline Images, Lightbox & Searchable Pickers):**
  - [x] `@` member & `#` card-key autocomplete popup in `MarkdownEditorComponent`
  - [x] Render `![alt](url)`, bare `https://` links, and clickable `#KEY` pills in `markdown-preview.ts` + inline image paste upload at cursor + `CreateCardDialogComponent` queued paste uploads
  - [x] Add `ImageLightboxDialogComponent` for image attachments; switch Parent Epic & Card Link pickers to `app-searchable-select`; expose checklist item inline rename, due date, and assignee UI
- [x] **2.4 Laptop Chrome Compression (`1280×800`) & Hub/Notification Polish:**
  - [x] Tighten board header/toolbar vertical height at `<= 1440px`, hide/disable `Group` & `Select` on Analytics view, fix stacked rail tooltip clearance, and distinct deterministic 2-letter avatar hues + tooltips
  - [x] Curate default visible List columns so key metadata fits `1280px` without horizontal scroll
  - [x] Stabilize `/boards` vs `/projects` tab layout (eliminate layout jump/underline glitch), tighten Recent Projects responsive grid, expose folder management clearly on `/projects`, and deduplicate grouped overdue notifications

---

## Milestone 3: Intentional `/focus` ("Today's Plan"), Timeline/Gantt View, Backlog Drag-Reorder, Unified Hierarchy & Actionable Analytics

- [x] **3.1 EF Migration Batch 1 (`AddFocusPinsEstimatesAndHierarchyRollups`):**
  - [x] `UserFocusPin` entity/config, `Card.EstimatedMinutes`, extended `BoardFeatureSettingsDto`, migration applied & formatted
- [x] **3.2 "Today's Plan" Focus Workbench (`/focus`):**
  - [x] Backend `TodayPlan` pins API (`POST/DELETE /api/focus/pins`, `PUT /api/focus/pins/reorder`) & separate `InProgress` vs `Backlog`
  - [x] Drag-reorderable Today's Plan section, star/pin toggles, 1-click due-date snooze, `Blocked` item completion confirmation, and in-place `CardDetailDrawerComponent` overlay on `/focus`
- [x] **3.3 Unified Hierarchy, Active Dependencies & Server-Side Epic Rollups:**
  - [x] Reconcile `CardLinkType.ParentOf`/`SubCardOf` onto `Card.ParentCardId`; optional `StrictHierarchyLevels` enforcement; full cycle detection without 64-depth cutoff
  - [x] Cross-board `Blocks`/`RelatedTo` links with redacted target access; enforce `ProjectBoardColumn.EnforceWipLimit`; safe status migration on `WorkItemType` narrow/delete
  - [x] Server-side Epic rollups on `CardSummaryDto` + Kanban Epic card progress bar; `NotificationType.CardUnblocked` on blocker completion
- [x] **3.4 Timeline / Gantt View, Backlog Tree Drag-Reorder & Continuous Calendar Bars:**
  - [x] New `BoardTimelineViewComponent` (`view=timeline`, shortcut `6`) with Week/Month/Quarter zoom, date-bar drag/resize, Epic rollups, and SVG dependency arrows + conflict warnings
  - [x] Positional sibling ordering, `cdkDrag` reorder & reparenting, `"Change Parent..."` picker, multi-select checkboxes, and Due Date column in `BoardHierarchyViewComponent`
  - [x] Continuous multi-day week-row span bars, collapsible Unscheduled sidebar (no `SAT` clipping), and hover `+` day quick-create in `BoardCalendarViewComponent`
- [x] **3.5 Actionable Flow Analytics & Cycle-Time Accuracy:**
  - [x] Optional filters (`projectBoardId`, `workItemTypeId`, `assigneeId`, `labelId`, `excludeWeekends`), true Active dwell intervals, non-delivery resolution exclusion, `Board.TimeZoneId` support, window-relative CFD option, per-column dwell/SLE Aging WIP, Flow Efficiency %, and Epic Burnup
  - [x] Charts/KPIs & clickable drill-downs in `BoardAnalyticsViewComponent`

---

## Milestone 4: AI-Native MCP v2, Automations 2.0 & Async/Inbound Webhooks

- [x] **4.1 EF Migration Batch 2 (`AddAutomationsV2WebhooksOutboxAndScopedPats`)**
- [x] **4.2 MCP Server v2:**
  - [x] Global `cardKey` resolution across card tools, `get_board_schema`, filtered `query_cards`, transactional `create_card_tree`, autonomous `claim_next_card`, Phase 7 workflow/flag/resolution/bulk/template/requeue tools, `slide://boards/{id}/markdown` resource, updated `SlidePromptFormatter`, scoped PATs (`Scopes` + `AllowedBoardIds`), and `ClientAttribution` in `CardActivity`
- [x] **4.3 Automations 2.0 & Async/Inbound Webhooks:**
  - [x] `IF` conditions, multi-action lists, new triggers/actions (`AllChildCardsCompleted`, `CardStaleInColumn`, `CardUnblocked`, `LabelAdded`, `CardFlagged`, `CardOverdue`, `RemoveLabel`, `SetDueDateOffset`, `AddComment`, `SetFlag`, `SetCustomField`), and `BoardAutomationExecutions` log UI
  - [x] Async `BoardWebhookDelivery` outbox with 3x exponential retries & replay UI, SSRF private-IP guard, Slack/ntfy/Gotify/Mattermost formatters, missing webhook dispatch hooks, and `[AllowAnonymous] POST /api/webhooks/inbound/{token}` (Generic/GitHub/GitLab/UptimeKuma)

---

## Milestone 5: SQL Scaling, `FractionalIndex` Rebalance, `.slide.zip` Portability v2, PWA Offline/SignalR & Security Hardening

- [x] **5.1 SQL Query Projections, Atomic `NextCardNumber` & `FractionalIndex` Auto-Rebalance:**
  - [x] SQL `EF.Functions.Like` global search with structured facets & pagination; SQL projections for `ListBoardsAsync`/`GetHubAsync` and `CardSummaryDto`
  - [x] Paginated `/cards/archived` & `/activities`; public share `DoneCardRetentionDays`; remove write mutation from read-only `GET /boards/{id}`
  - [x] Atomic `NextCardNumber` allocator (relational + InMemory fallback) & automatic single-container `FractionalIndex` rebalance when key length > 64
- [x] **5.2 Lossless `.slide.zip` Portability v2:**
  - [x] Schema `2.0` JSON preserving WorkItemTypes, ProjectBoards, ParentCardKey, Flags, Resolutions, Estimates, Recurrence, FeatureSettings, TimeZoneId, SavedBoardViews, Assignees, and Attachments (>2,000 card streaming) + `.slide.zip` archive export/import + UI wiring
- [x] **5.3 Frontend Performance, SignalR Auto-Resync & PWA Offline Polish:**
  - [x] SignalR `onreconnected` resync, `onreconnecting` status chip, `backendRecovered$` reconnect, self-echo reload coalescing
  - [x] Memoized column card `computed` map, single shared card `<mat-menu>`, click-to-edit lightweight List/Tree cells
  - [x] `site.webmanifest` `shortcuts` & `share_target`, offline snapshot indicator + `localStorage` Quick-Capture Outbox
- [x] **5.4 Self-Hosted Storage, Security & Ops Hardening:**
  - [x] EF Migration Batch 3 (`AddUserSecurityStamp`) with JWT `security_stamp` verification
  - [x] Streaming file uploads, magic-byte MIME validation, ImageSharp pixel-bomb cap, empty dir pruning, daily worker housekeeping
  - [x] Directory email masking, user/token MCP rate limit partition, `ETag`/cache on share & `.ics`, `/healthz`, non-root `Dockerfile`

---

## Milestone 6: Comprehensive Testing, Live Visual Audit & Final Verification

- [x] **6.1 Formatting & Static Checks:** `dotnet csharpier format .`, `npm run lint:fix`, `npm run format`
- [x] **6.2 Full 5-Suite Automated Verification (0 failures / 0 skips):**
  - [x] `dotnet build App.slnx`
  - [x] `dotnet test --project Tests/Core.UnitTests/App.Core.UnitTests.csproj`
  - [x] `dotnet test --project Tests/Infrastructure.UnitTests/App.Infrastructure.UnitTests.csproj`
  - [x] `dotnet test --project Tests/API.IntegrationTests/App.API.IntegrationTests.csproj`
  - [x] `npm test -- --watch=false` & `npm run build:production`
  - [x] `dotnet test --project Tests/Client.E2ETests/App.Client.E2ETests.csproj`
- [x] **6.3 Live Visual & Geometric Verification (`1280×800` & `360×800`, Light & Dark)**
- [x] **6.4 Final Verification & Goal Completion**
