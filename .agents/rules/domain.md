# Domain Entities & Business Invariants

> **Source of Truth:** Derived from [`docs/prd.md`](../../docs/prd.md). Always keep domain logic in `App.Core` and `App.Data`, leaving `App.API` controllers as thin HTTP adapters.

## 1. Core Identity & Platform Entities (`App.Data.Entities`, Inherited from FullStackTemplate)

- **`User` (`IAuditable`):**
  - Stores local credentials (`Email`, `NormalizedEmail`, `Username`, `NormalizedUsername`, `PasswordHash`), `IsAdmin` flag (granted automatically to the first registered user), `Role`, and optional external OIDC identity (`ExternalProvider`, `ExternalSubjectId`).
  - Persists user-level UI preferences in `ThemeSettings` (JSON up to 4000 chars) via `AccountController` (`/api/account/theme`).
- **`UserInvite` (`IAuditable`):**
  - Single-use, expiring, SHA-256 hashed invitation tokens (`inv_...`) created by Admin users via `/api/account/invites`.
- **`PersonalAccessToken` (`IAuditable`):**
  - SHA-256 hashed API/MCP tokens (`pat_...`) scoped to `UserId` for Streamable HTTP `/api/mcp`.
- **`McpOAuthClient`, `McpOAuthAuthorizationCode`, `McpOAuthToken`:**
  - Built-in OAuth 2.1 provider entities enabling web MCP portals to authenticate via `/oauth/authorize`.
- **`PushVapidConfiguration`, `PushSubscription`:**
  - VAPID keys and per-device Web Push subscription endpoints.

---

## 2. Slide Kanban Domain Entities (`App.Data.Entities`)

### Phase 1 (Core Kanban)

- **`BoardFolder` (`IAuditable`):** User-scoped optional folder/collection (`OwnerId`, `Name`, `Color`, `SortOrder`).
- **`Board` (`IAuditable`):** Core Kanban board (`Title`, `Description`, `KeyPrefix` `^[A-Z0-9]{2,10}$`, `NextCardNumber`, `Icon`, `AccentColor`, `BackgroundType`, `BackgroundValue`, `DefaultCardDensity`, `OwnerId`, `IsArchived`, `ArchivedAt`).
- **`BoardMember` (`IAuditable`):** Per-board RBAC (`BoardId`, `UserId`, `Role`: `Owner` / `Editor` / `Viewer`) plus user-specific organization preferences (`IsFavorite`, `FolderId`).
- **`BoardColumn` (`IAuditable`):** Ordered board column (`BoardId`, `Title`, `Position`, `Color`, `Icon`, `WipLimit`, `EnforceWipLimit`, `Stage`: `Backlog` / `Active` / `Done`, `IsCollapsed`, `IsArchived`, `ArchivedAt`).
- **`BoardSwimlane` (`IAuditable`):** Optional persisted horizontal lane (`BoardId`, `Title`, `Position`, `Color`, `IsCollapsed`, `IsArchived`, `ArchivedAt`).
- **`BoardLabel` (`IAuditable`):** Board-scoped colored tag (`BoardId`, `Name`, `Color`, unique `(BoardId, Name)`).
- **`Card` (`IAuditable`):** Work item belonging to a `Board` and `BoardColumn` (and optional `BoardSwimlane`), identified by `CardNumber` and immutable `CardKey` (`<KeyPrefix>-<Number>`), ordered by Base-62 `Position`, with `Title`, `DescriptionMarkdown`, `Priority`, `StartDate`, `DueDate`, `CompletedAt`, `StoryPoints` (`decimal(6,2)`), `CoverColor`, `IsArchived`, `ArchivedAt`.
- **`CardLabel` & `CardAssignee`:** Join tables linking cards to `BoardLabel`s and assigned `User`s.
- **`CardChecklist` & `CardChecklistItem` (`IAuditable`):** Ordered checklists per card with item completion, optional `DueDate`, and optional `AssigneeId`.
- **`CardComment` (`IAuditable`):** Markdown comments (`AuthorId`, `BodyMarkdown`, `IsEdited`).
- **`CardActivity`:** Immutable transition & audit log (`BoardId`, `CardId`, `ActorUserId`, `EventType`, `FromColumnId`, `ToColumnId`, `FromStage`, `ToStage`, `Summary`, `OccurredAt`).

### Planned Subsequent Phases (Phases 2–5)

- **Phase 2:** `BoardShareLink` (optional revocable public `/share/:token`), `CardAttachment` (metadata pointing to `/data/uploads`), `CardLink` (`Blocks`, `BlockedBy`, `RelatedTo`, `Parent`/`SubCard`).
- **Phase 3:** `BoardCustomField`, `CardCustomFieldValue`, `CardTimeEntry`, `SavedBoardView`.
- **Phase 4:** `BoardTemplate`, `CardTemplate`, `RecurringCardRule`, `BoardAutomationRule`, `BoardWebhook`, `UserNotification`, `UserNotificationPreference`.
- **Phase 5:** `UserCalendarFeedToken` (`.ics` feed subscriptions).

---

## 3. Business & Persistence Invariants

1. **Per-Board RBAC (`BoardService`, `CardService`):**
   - Every board read requires a `BoardMember` row (`Viewer`+); non-members receive `ForbiddenException` (`403`).
   - Mutating cards, columns, swimlanes, labels, checklists, and comments requires `Editor`+ (`Viewer` gets `ForbiddenException`).
   - Updating board settings, archiving/restoring, or deleting a board requires `Owner` (except personal `IsFavorite` / `FolderId` preferences, which any member can update on their own `BoardMember` row).
   - Every board must retain at least one `Owner` member (`DomainValidationException` on last-owner demotion/removal).
   - Comment edits/deletes are allowed only for the comment `AuthorId` or a Board `Owner`.
   - Assignees on cards/checklist items must belong to the board (`BoardMember`), preventing assignment leakage outside the board.
2. **SQL Server Multiple-Cascade-Path Safety:**
   - Primary ownership cascades from `Board` (`BoardMember`, `BoardColumn`, `BoardSwimlane`, `BoardLabel`, `Card`, `CardActivity`).
   - Secondary foreign keys (`Board.OwnerId`, `BoardMember.UserId`, `Card.ColumnId`, `Card.SwimlaneId`, `CardLabel.LabelId`, `CardAssignee.UserId`, `CardChecklistItem.AssigneeId`, `CardComment.AuthorId`, `CardActivity.CardId`, `CardActivity.ActorUserId`) MUST use `DeleteBehavior.Restrict` (and `BoardMember.FolderId` uses `DeleteBehavior.SetNull`).
   - Permanent delete operations in `Data/Services/` must explicitly remove `Restrict`-linked dependents inside a transaction (and never call `ExecuteDeleteAsync`, which the EF InMemory test provider does not support).
3. **Ordinal Fractional Indexing (`Core/Ordering/FractionalIndex.cs`):**
   - Column, Swimlane, Card, Checklist, and ChecklistItem positions use ASCII ordinal Base-62 (`0-9A-Za-z`) lexicographic strings so concurrent inserts/drags only update the moved entity's `Position`.
4. **WIP Limits & Semantic Stage Lifecycle:**
   - Active card count per column counts only `!IsArchived` cards.
   - If `Column.EnforceWipLimit == true` and `Column.WipLimit` is set, creating a card or moving a card from another column when `activeCount >= WipLimit` throws `DomainValidationException`.
   - Entering a `ColumnStage.Done` column sets `Card.CompletedAt` (if null); moving out of `Done` clears `Card.CompletedAt = null`.
   - Moving a card across columns or swimlanes always inserts a `CardActivity` record with `FromColumnId`, `ToColumnId`, `FromStage`, and `ToStage`.
5. **Archive-First Safety & Media Storage:**
   - Archiving sets `IsArchived = true` and `ArchivedAt = UtcNow`; restoring clears both. Permanent deletion is a distinct explicit action.
   - Uploaded attachments and WebP covers belong on `/data/uploads` (never SQL `VARBINARY`); public share links never expose member emails or internal user IDs.
