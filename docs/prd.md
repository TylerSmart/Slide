# Product Requirements Document (PRD): Slide

**Slide** is a self-hosted, real-time Kanban workbench designed to combine personal-first speed with effortless multi-user collaboration, deep workflow modeling, and native AI-agent interoperability via the Model Context Protocol (MCP).

> [!NOTE]
> **Document Scope:** This PRD is the authoritative source of truth for **Slide**'s product vision, domain model, security invariants, functional requirements, and 6-phase vertical-slice delivery roadmap. Slide is built on **FullStackTemplate** (`.NET 10`, EF Core 10 / SQL Server 2022, Angular 22 / Material 3, PWA, embedded MCP Server).

---

## 1. Executive Summary & Product Vision

Most self-hosted Kanban tools fall into one of two traps: either they are overly simplistic sticky-note boards missing essentials like WIP limits, dependencies, recurring tasks, search, and analytics; or they impose heavy enterprise ceremony (mandatory workspaces, rigid sprint hierarchies, slow multi-page edits) before a user can even track a weekend homelab task.

**Slide** bridges that gap around four core pillars:

1. **Personal-First Speed, Effortless Sharing:** Launch into a clean Boards Hub (`/boards`) with zero workspace ceremony. Organize personal boards with Stars and optional Folders, and share any individual board with collaborators (`Owner`, `Editor`, `Viewer`) or a revocable read-only link (`/share/:token`) in two clicks.
2. **Real-Time Flow Without Collisions:** Every board synchronizes live over SignalR (`/hubs/board`) with active presence avatars and optimistic drag-and-drop backed by deterministic Base-62 fractional indexing (`FractionalIndex`) so simultaneous drags on desktop, mobile PWA, and collaborator browsers never collide or corrupt column order.
3. **Power Depth With Progressive Disclosure:** Simple boards look calm and uncluttered by default (`Compact` / `Comfortable` / `Detailed` density, optional custom swimlanes, collapsible rail columns, optional strict WIP limits). Power capabilities—dynamic swimlane grouping, custom fields, dependencies, built-in timers, List/Calendar/My Focus/Analytics views, `Ctrl+K` command palette, templates, recurring cards, and trigger-action board rules—stay unobtrusively one toggle or shortcut away.
4. **Self-Hosted Portability & AI-Native MCP Control:** Single-container Docker deployment for homelabs and TrueNAS Scale, persistent filesystem attachment storage (`/data/uploads`), lossless Slide JSON + CSV/Markdown portability, `.ics` calendar feeds, and a rich Streamable HTTP MCP server (`/api/mcp`) authenticated via Personal Access Tokens or OAuth 2.1.

---

## 2. Target Users, Collaboration & Operating Environment

### 2.1 Personas & Access Roles

| Persona / Role | Access Scope | Primary Workflows |
| :--- | :--- | :--- |
| **Board Owner (`BoardRole.Owner`)** | Full control of owned/co-owned boards | Configure board identity & surface, manage columns/swimlanes/labels/custom fields, configure WIP rules, templates, automations, webhooks, share links, and member roles; archive or permanently delete boards. |
| **Board Editor (`BoardRole.Editor`)** | Read + full workflow execution | Create, edit, move, assign, label, link, checklist, comment, track time, archive/restore cards, and adjust personal folder/star preferences. |
| **Board Viewer (`BoardRole.Viewer`)** | Authenticated read-only | Inspect boards, filter views, view card drawers, export read-only views, and adjust personal folder/star preferences without mutating board state. |
| **External Link Viewer** | Unauthenticated read-only (`/share/:token`) | View a sanitized, read-only snapshot of a board when the Owner explicitly enables a share token (off by default; strips member emails and internal user IDs). |
| **AI Agent / Automation Client** | Authenticated via `pat_...` or MCP OAuth 2.1 | Query boards/cards/analytics, create/move/update cards, toggle checklists, post comments, and run MCP prompts over `/api/mcp` strictly scoped to the token owner's board permissions. |

### 2.2 Operating Environment & Inherited Platform Foundations

Slide deploys as a unified ASP.NET Core 10 + Angular 22 container paired with Microsoft SQL Server 2022 (see [Docker Deployment](deployment/docker-deployment.md) and [TrueNAS Scale Guide](deployment/truenas-scale.md)):

- **Reverse Proxy & WebSockets:** Designed to sit behind Nginx, Caddy, Traefik, or Cloudflare Tunnel with TLS and WebSocket forwarding (`Upgrade` / `Connection`) for SignalR (`/hubs/board`).
- **Persistent Attachment Volume:** Uploaded files, card covers, and generated WebP thumbnails are stored on a mounted filesystem volume (`/data/uploads`, mapped to `/mnt/tank/slide/uploads` on TrueNAS Scale and configurable via `Storage:UploadsPath`) rather than bloating SQL Server `VARBINARY` columns.
- **Inherited Platform Foundations (`FullStackTemplate` v1.6.2):**
  - Local email/password authentication (PBKDF2-SHA256) and external OIDC/SSO (Google, Authentik, Keycloak, Entra ID) with persistent JWT sessions.
  - Registration policy controls (`FirstUserOnly`, `InviteOnly`, `Disabled`, `Open`), single-use `inv_...` user invites, and Admin user/role management.
  - Database-persisted Material 3 Theme Customizer (`light`, `dark`, `system`, custom palettes & fonts).
  - Installable PWA (`@angular/service-worker`), VAPID Web Push infrastructure, Personal Access Tokens (`pat_...`), MCP OAuth 2.1 consent/provider, and Lenser observability.

---

## 3. Domain Model & Core Entities

```mermaid
erDiagram
    USER ||--o{ BOARD_FOLDER : "owns"
    USER ||--o{ BOARD : "creates / owns"
    USER ||--o{ BOARD_MEMBER : "participates via"
    BOARD ||--o{ BOARD_MEMBER : "grants access to"
    BOARD_FOLDER ||--o{ BOARD_MEMBER : "organizes (per-user)"
    BOARD ||--o| BOARD_SHARE_LINK : "optionally exposes"
    BOARD ||--o{ BOARD_COLUMN : "contains"
    BOARD ||--o{ BOARD_SWIMLANE : "optionally groups by"
    BOARD ||--o{ BOARD_LABEL : "defines"
    BOARD ||--o{ BOARD_CUSTOM_FIELD : "defines"
    BOARD ||--o{ CARD : "holds"
    BOARD_COLUMN ||--o{ CARD : "houses"
    BOARD_SWIMLANE ||--o{ CARD : "optionally lanes"
    CARD ||--o{ CARD_LABEL : "tagged with"
    BOARD_LABEL ||--o{ CARD_LABEL : "applied to"
    CARD ||--o{ CARD_ASSIGNEE : "assigned to"
    USER ||--o{ CARD_ASSIGNEE : "works on"
    CARD ||--o{ CARD_CHECKLIST : "contains"
    CARD_CHECKLIST ||--o{ CARD_CHECKLIST_ITEM : "tracks"
    CARD ||--o{ CARD_COMMENT : "discusses"
    CARD ||--o{ CARD_ATTACHMENT : "attaches"
    CARD ||--o{ CARD_LINK : "relates / blocks"
    CARD ||--o{ CARD_CUSTOM_FIELD_VALUE : "stores"
    BOARD_CUSTOM_FIELD ||--o{ CARD_CUSTOM_FIELD_VALUE : "typed by"
    CARD ||--o{ CARD_TIME_ENTRY : "logs time on"
    CARD ||--o{ CARD_ACTIVITY : "audits transitions"
    BOARD ||--o{ SAVED_BOARD_VIEW : "saves filters"
    BOARD ||--o{ BOARD_AUTOMATION_RULE : "automates"
    BOARD ||--o{ BOARD_WEBHOOK : "notifies"
    CARD ||--o| RECURRING_CARD_RULE : "recurs via"
    USER ||--o{ USER_NOTIFICATION : "receives"
    USER ||--o| USER_NOTIFICATION_PREFERENCE : "configures"
    USER ||--o| USER_CALENDAR_FEED_TOKEN : "subscribes via .ics"
    USER ||--o{ BOARD_TEMPLATE : "saves"
    BOARD ||--o{ CARD_TEMPLATE : "defines"
```

---

## 4. Functional Requirements & Business Logic

### 4.1 Boards Hub & Personal Organization

- **Landing Experience (`/boards`):**
  - Authenticated navigation lands on `/boards` (`/` and `/dashboard` redirect to `/boards`).
  - Displays three cohesive sections with instant search and filter pills (`All`, `Starred`, `Owned`, `Shared with Me`, `Archived`):
    1. **Compact "My Focus" Strip:** Shows top due-soon, overdue, and assigned cards across all boards with one-click deep links straight into the card drawer.
    2. **Starred / Pinned Boards:** Quick-access grid of favorite boards.
    3. **Boards Grid Grouped by Optional Folders:** User-scoped `BoardFolder` collections (`Name`, `Color`, `SortOrder`). Boards with no folder appear cleanly in an ungrouped section—folders are completely optional.
- **Per-Board Visual Identity:**
  - Each board configures a `Title`, `Description`, `KeyPrefix` (`^[A-Z0-9]{2,10}$`, auto-derived from title if omitted, e.g., `SLD`, `HOME`), Material Symbol `Icon`, `AccentColor`, `DefaultCardDensity`, and `BoardBackgroundType`:
    - `Default` (clean Material 3 surface)
    - `Tint` (subtle surface tint matching the board accent)
    - `Dots` (light dot-matrix canvas)
    - `Grid` (architectural hairline grid canvas)
    - `CoverImage` (uploaded/selected cover image harmonizing with Light/Dark theme contrast overlays)

### 4.2 Per-Board Sharing & Public Read-Only Links

- **Board Membership (`BoardMember`):**
  - Creating a board automatically inserts a `BoardMember` row with `BoardRole.Owner` for the creator.
  - Owners can invite/add existing registered Slide users by username or email with `Owner`, `Editor`, or `Viewer` role, change roles, or remove members.
  - **Last-Owner Invariant:** A board must always retain at least one `Owner`; attempting to demote or remove the last `Owner` throws `DomainValidationException`.
  - Membership preferences (`IsFavorite`, `FolderId`) are **per-user** on `BoardMember`, so each collaborator organizes shared boards in their own folders and favorites independently.
- **Optional Revocable Public Read-Only Share Links (`BoardShareLink`):**
  - Disabled by default. Only a Board `Owner` can generate, rotate, toggle active/inactive, or revoke a share link (`/share/:token`).
  - Public access (`GET /api/share/{token}`) is strictly read-only and returns a sanitized `PublicBoardDto` that strips all member emails, internal user IDs, private comments/activity (unless explicitly safe or summarized—comments/emails/user IDs are omitted by default), and automation/webhook configs.

### 4.3 Columns, WIP Limits & Semantic Stages

- **Rich Column Configuration (`BoardColumn`):**
  - `Title`, `Position` (fractional index), optional `Color`, optional Material Symbol `Icon`, `IsCollapsed` (renders as a slim vertical rail with vertical title + card count badge), `WipLimit` (nullable positive integer), `EnforceWipLimit` (bool, `false` by default = soft visual warning; `true` = strict drop/create enforcement), and `ColumnStage` (`Backlog`, `Active`, `Done`).
  - **WIP Semantics:**
    - When `WipLimit` is set and active (non-archived) card count exceeds `WipLimit`, the column header highlights in warning/error state.
    - When `EnforceWipLimit == true`, creating a card in that column or moving a card into it from another column when `activeCount >= WipLimit` is rejected server-side with `DomainValidationException` (`400 Bad Request`) and clearly explained in the UI. (Reordering within the same column is always allowed.)
  - **Semantic Stage Behavior:**
    - Moving a card into a `ColumnStage.Done` column sets `Card.CompletedAt = UtcNow` (if unset) and suppresses overdue visual alarms/badges.
    - Moving a card out of a `Done` column into `Backlog` or `Active` clears `Card.CompletedAt = null`.
    - Every column transition records a `CardActivity` row (`FromColumnId`, `ToColumnId`, `FromStage`, `ToStage`, `OccurredAt`) to power exact cycle-time and lead-time metrics.

### 4.4 Dual Swimlanes (Persisted Custom + Dynamic Visual Grouping)

1. **Persisted Custom Swimlanes (`BoardSwimlane`):**
   - Optional user-created horizontal rows stored on the board (`Title`, `Color`, `Position`, `IsCollapsed`, `IsArchived`).
   - Boards start with zero swimlanes (clean classic column board). Once one or more custom swimlanes exist, cards with `SwimlaneId == null` appear in an implicit `"General"` / `"Unassigned Lane"` row, and dragging cards across `(Column, Swimlane)` cells persists both `ColumnId` and `SwimlaneId`.
2. **Dynamic Visual Swimlanes (On-the-Fly View Mode):**
   - Board view toolbar includes a **Group By** selector: `None` | `Custom Swimlanes` | `Priority` | `Assignee` | `Label`.
   - Grouping dynamically by `Priority`, `Assignee`, or `Label` renders visual swimlane rows without mutating `BoardSwimlane` schema; dragging a card into a dynamic Priority/Assignee/Label row updates that card's Priority/Assignee/Label alongside its Column & Position!

### 4.5 Rich Card Anatomy

Every card (`Card`) belongs to a `Board` and `BoardColumn` (and optional `BoardSwimlane`), and carries:

- **Identity & Ordering:** Auto-incremented per-board `CardNumber` and immutable human-readable `CardKey` (`<KeyPrefix>-<Number>`, e.g., `SLD-42`), plus ordinal Base-62 `Position`.
- **Content & Scheduling:** `Title`, `DescriptionMarkdown` (rendered cleanly with safe Markdown preview & edit toggle), `Priority` (`None`, `Low`, `Medium`, `High`, `Urgent`), `StartDate`, `DueDate`, `CompletedAt`, and `StoryPoints` (effort decimal `decimal(6,2)`).
- **Categorization & Ownership:** Multi-label tags (`CardLabel` -> `BoardLabel`) and multi-user assignees (`CardAssignee` restricted to current board members).
- **Visual Cover:** Optional `CoverColor` banner or uploaded `CoverAttachmentId` image rendered at the top of the card face according to card density.
- **Structured Checklists (`CardChecklist` + `CardChecklistItem`):** Multiple named checklists per card; items support completion toggle, fractional ordering, optional `DueDate`, and optional `AssigneeId`.
- **Markdown Comments (`CardComment`) & `@mentions`:** Threaded/chronological comments supporting `@username` mentions and card-key references (`#SLD-14`). Authors and Board Owners can edit (`IsEdited = true`) or delete comments.
- **Audit & Transition Log (`CardActivity`):** Immutable chronological timeline capturing creation, column/stage moves, field edits, assignments, checklist milestones, and archive/restore events.
- **File Attachments (`CardAttachment`):** Drag-and-drop, file picker, and clipboard image paste (`Ctrl+V`) uploading files to `/data/uploads/boards/{boardId}/cards/{cardId}/...` with automatic image thumbnail generation (WebP), download streaming with access checks, and optional "Set as Card Cover".
- **Card Relationships & Dependencies (`CardLink`):** Typed links between cards (`Blocks` / `BlockedBy`, `RelatedTo`, `Parent` / `SubCard`). Cards with an active non-Done, non-archived blocker display a crisp **"Blocked"** badge and link summary.
- **Board Custom Fields (`BoardCustomField` + `CardCustomFieldValue`):** Per-board typed field definitions (`Text`, `Number`, `Dropdown`, `Date`, `Checkbox`, `URL`), optionally toggled onto card faces in `Detailed` density.
- **Built-In Time Tracking (`CardTimeEntry`):** Start/stop live timer (enforcing at most one active running timer per user across all boards—starting a new timer cleanly stops any previous running timer) plus manual time entries with optional note and duration calculation.

### 4.6 Real-Time Sync & Concurrency

- **SignalR Board Hub (`/hubs/board`):**
  - Authenticated via JWT (Bearer token / query string for WebSocket upgrade).
  - Clients join `board:{boardId}` group after membership verification (`Viewer`+); public share clients may join `share:{token}` read-only group.
  - Broadcasts granular domain events: `BoardUpdated`, `ColumnChanged`, `SwimlaneChanged`, `LabelChanged`, `CardCreated`, `CardUpdated`, `CardMoved`, `CardArchived`, `CardDeleted`, `CommentChanged`, `ChecklistChanged`, `AttachmentChanged`, `LinkChanged`, `PresenceUpdated`.
  - Shows active viewer presence avatars in the board header.
- **Fractional-Index Ordering (`Core/Ordering/FractionalIndex.cs`):**
  - Deterministic Base-62 (`0-9A-Za-z`, ASCII ordinal comparison) lexicographic keys between arbitrary neighbors `(before, after)`.
  - Eliminates integer reindexing race conditions during simultaneous multi-user drag-and-drop; when moving a card, client sends `(TargetColumnId, TargetSwimlaneId, BeforeCardId, AfterCardId)` and performs optimistic UI placement immediately, reconciling cleanly with server confirmation.

### 4.7 Views, Power-User UX, Archive & Mobile Ergonomics

- **Multi-View Board Workspace (`/boards/:boardId`):**
  1. **Board View:** Drag-and-drop columns and cards (`@angular/cdk/drag-drop`), collapsible columns, custom & dynamic swimlanes, inline quick-add card composer at column top/bottom, configurable **Card Density** (`Compact`, `Comfortable`, `Detailed`), saved filter presets.
  2. **List / Table View:** Sortable, filterable dense table of board cards with keyboard-friendly inline edits for Column, Priority, Assignees, Start/Due Dates, Story Points, Labels, and Custom Fields.
  3. **Calendar View:** Month & Week grid plotting cards across `StartDate..DueDate` spans (or single-day `DueDate`), with drag-to-reschedule updating dates in place.
  4. **Flow Analytics View:** Interactive metrics calculated from `CardActivity` transitions and board snapshots: Average/Median Cycle Time (`Active -> Done`), Lead Time (`Created -> Done`), Weekly Throughput, Cumulative Flow Diagram (CFD), Current Column Distribution, and Effort-Weighted vs. Card-Count toggle.
- **Cross-Board Views & Global Search:**
  - **My Focus (`/focus`):** Cross-board personal workbench grouping cards assigned to the current user (or created on solo boards) into `Overdue`, `Due Today`, `Upcoming (7 Days)`, and `In Progress` / `No Due Date`, with quick completion/move actions.
  - **Global Search (`GET /api/search`):** Searches across card keys, titles, Markdown descriptions, checklist items, comments, and custom field values across all boards accessible to the user, plus **Saved Filter Views (`SavedBoardView`)** per board.
- **Slide-Over Card Detail Drawer & Permalinks:**
  - Clicking any card opens a non-blocking slide-over drawer at `/boards/:boardId/cards/:cardKey` (shareable deep link), with a button to expand into a centered full-focus modal and keyboard `Esc` to close back to `/boards/:boardId`.
- **Multi-Select & Bulk Actions:**
  - Toggle selection mode (`Shift+Click` or checkbox on hover) in Board & List views to batch-move, assign, label, set priority, archive, or delete multiple cards via one contextual action bar.
- **`Ctrl+K` Command Palette & Keyboard Shortcuts:**
  - Global `Ctrl+K` / `Cmd+K` palette to jump to any board, switch views, search cards by key or title, or quick-create a card.
  - Board shortcuts (`n` new card, `f` filter, `/` search, `1–4` switch views, `?` shortcut help overlay—automatically disabled while typing in inputs/editors).
- **Archive-First Safety + Toast Undo:**
  - Cards, columns, and boards archive cleanly (`IsArchived = true`, `ArchivedAt`) with one-click Restore from the board's Archive drawer or Boards Hub Archive filter.
  - Archiving or moving a card displays a `MatSnackBar` **"Undo"** button that reverses the operation immediately.
  - Permanent deletion (`DELETE`) requires explicit confirmation in `ConfirmDialogComponent`.
- **Mobile-First PWA Ergonomics (`360px+`):**
  - On narrow viewports (`< 768px`), Board view adapts into a horizontal snap-scrolling column pager with column indicator pills, floating `+` quick-capture button, and a one-tap **"Move to Column / Lane"** bottom action sheet so dragging is never mandatory on phones.

### 4.8 Notifications, Recurrence, Templates & Automations

- **Board & Card Templates:**
  - Built-in Starter Board Templates (*Personal Sprint*, *Home Projects*, *Bug Triage*, *Content Pipeline*) plus *"Save Board as Template"*.
  - Per-board **Card Templates** (`CardTemplate`) pre-populating title pattern, Markdown body, priority, labels, effort, custom field defaults, and starter checklists for 1-click card creation.
- **Recurring Cards (`RecurringCardRule`):**
  - Hosted background service (`RecurringCardWorker`) checks due schedules (`Daily`, `Weekly`, `Monthly`, `CustomDays`, or `OnMoveToDone`) and creates a fresh card (or resets checklist items) into the target column while preserving templates and logging `CardActivity`.
- **Lightweight Board Rules / Automations (`BoardAutomationRule`):**
  - Trigger-condition-action rules evaluated safely with cycle-prevention depth guards:
    - *Triggers:* `CardMovedToColumn`, `CardMovedToStage`, `ChecklistCompleted`, `CardCreated`, `DueDateApproaching`.
    - *Actions:* `MoveToColumn`, `AddLabel`, `AssignMember`, `SetPriority`, `StopActiveTimers`, `ArchiveCard`, `SendNotification`.
- **In-App Notification Center + PWA Web Push + Webhooks + Optional SMTP:**
  - Bell icon in shell header with unread badge and popover feed (`@mentions`, card assigned, comment added, due soon/overdue, board shared), backed by `UserNotification` and `UserNotificationPreference` (per-type toggles + quiet hours).
  - Bridges seamlessly into Slide's existing VAPID Web Push pipeline (`/api/push`) when push notifications are enabled.
  - **Outbound Webhooks (`BoardWebhook`):** Per-board Discord-formatted or generic JSON HMAC-signed webhooks for selected board events.
  - **Email Digest (`EmailOptions`):** Optional scheduled daily/weekly upcoming & overdue digest via SMTP (cleanly no-ops when SMTP host is unconfigured).

### 4.9 Data Portability & Calendar Feeds

- **Native Slide JSON Export/Import:** Lossless board backup and migration preserving columns, swimlanes, labels, custom fields, cards, checklists, comments, links, rules, and templates.
- **CSV & Markdown Export + CSV Bulk Import:** Export filtered board or full board to `.csv` or formatted `.md` summary; import `.csv` via an interactive column-mapping wizard.
- **iCalendar (`.ics`) Subscription Feed:** Each user can mint/rotate/revoke a private token (`UserCalendarFeedToken`) exposing `GET /api/calendar/{token}.ics` containing VEVENT / VTODO entries for assigned/owned due-dated cards.

### 4.10 Embedded MCP Server (`/api/mcp`)

- Authenticated via `pat_...` Personal Access Tokens or MCP OAuth 2.1 tokens (`PersonalAccessTokenAuthenticationHandler` / `DualBearerAuthenticationHandler`).
- Strictly invokes `IBoardService`, `ICardService`, and analytics/search services via `IUserContext` so agents only see and mutate boards matching the user's `BoardRole`.
- **Starter Phase 1 Tools (`BoardMcpTools`):** `list_boards`, `create_board`, `get_board`, `create_card`, `move_card`, `archive_card`.
- **Full Phase 6 Copilot Suite:** Complete board/column/swimlane/label/card CRUD, global search, checklist & item management, comments, dependencies, custom field updates, time entry logging, flow analytics summary tool, plus MCP Prompts (e.g., `triage_board`, `daily_standup_summary`, `break_down_card`) and MCP Resources (`slide://boards`, `slide://boards/{id}`, `slide://focus`). Every MCP mutation broadcasts SignalR updates and evaluates board automation rules identically to HTTP requests.

---

## 5. Phased Delivery Roadmap

Each phase is structured as a complete, shippable vertical slice across `Core/`, `Data/`, `API/`, `Client/`, and automated Unit/Integration/Playwright E2E tests.

```mermaid
flowchart LR
    P1["Phase 1: Core Boards, Columns,<br/>Swimlanes & Cards<br/>(Replaces Starter Todo)"] --> P2["Phase 2: SignalR Real-Time,<br/>Sharing, Attachments & Links"]
    P2 --> P3["Phase 3: Custom Fields, Timers,<br/>List/Calendar/Focus & Power UX"]
    P3 --> P4["Phase 4: Templates, Recurrence,<br/>Rules, Push, Webhooks & Digest"]
    P4 --> P5["Phase 5: Flow Analytics,<br/>JSON/CSV/MD Portability & .ics"]
    P5 --> P6["Phase 6: Full MCP Copilot<br/>Tools, Prompts & Resources"]
```

| Phase | Milestone Title | Key Deliverables |
| :--- | :--- | :--- |
| **Phase 1** | **Core Boards, Columns, Swimlanes & Cards** | Remove starter `TodoItem` slice; implement `BoardFolder`, `Board`, `BoardMember`, `BoardColumn` (WIP soft/strict, collapse, semantic stage), `BoardSwimlane` + dynamic visual grouping, `BoardLabel`, `Card` (Keys, Markdown, Priority, Labels, Assignees, Start/Due Dates, Story Points, Checklists, Comments, `CardActivity`), `FractionalIndex` drag-and-drop, Boards Hub (`/boards`), Card Drawer + `/boards/:id/cards/:key` permalinks, Density selector, Archive/Restore + Undo toast, `360px` mobile column pager + Move sheet, starter `BoardMcpTools`. |
| **Phase 2** | **Real-Time Sync, Sharing, Attachments & Dependencies** | SignalR `/hubs/board` real-time updates + presence avatars; registered-user Board Sharing (`Owner`/`Editor`/`Viewer`) & revocable `/share/:token` public read-only view; `/data/uploads` attachment & WebP card cover pipeline with drag/paste upload; `CardLink` dependencies (`Blocks`/`BlockedBy`/`Related`/`SubCard`) with Blocked indicators. |
| **Phase 3** | **Custom Fields, Time Tracking, Multi-Views & Power UX** | Board `CustomFields` + typed values; built-in active/manual `CardTimeEntry` tracking; sortable/inline-editable **List View**; drag-reschedule **Calendar View**; cross-board **My Focus** (`/focus`); Global Search & `SavedBoardView` presets; Multi-select & Bulk Actions bar; `Ctrl+K` Command Palette & keyboard shortcuts. |
| **Phase 4** | **Templates, Recurrence, Automations & Notifications** | Starter & custom Board/Card Templates; `RecurringCardWorker` scheduler; trigger-action Board Automation Rules engine; In-App Notification Center + User Preferences + VAPID Web Push integration; Outbound Webhooks & Discord alerts; optional SMTP Digest worker. |
| **Phase 5** | **Flow Analytics, Data Portability & iCalendar Feeds** | Cycle Time, Lead Time, Throughput, CFD, and Effort-Weighted Flow Analytics view; lossless Slide JSON Export/Import; CSV Bulk Import mapper + CSV/Markdown Export; private revocable `.ics` calendar feed endpoint. |
| **Phase 6** | **Full MCP Copilot Suite** | Complete MCP tools across cards, checklists, comments, custom fields, dependencies, timers, search, and flow summaries; MCP Prompts (`triage_board`, `standup_brief`) & Resources; full SignalR + rule evaluation parity for agent actions. |
