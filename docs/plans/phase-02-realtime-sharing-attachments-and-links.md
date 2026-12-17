# Phase 02: Real-Time Sync, Sharing, Attachments & Card Links

> **Branch:** `feature/phase-02-realtime-sharing-attachments-and-links`
> **Status:** `[~]` In Progress
> **PRD Reference:** `docs/prd.md` — Sections 2.1, 2.2, 3, 4.2, 4.5, 4.6
> **Target Execution:** Two-part execution: Part C (`Core/`, `Infrastructure/`, `Data/`, `API/`, Backend Tests) followed by Part D (`Client/` Angular UI, Unit Tests & `Tests/Client.E2ETests`).

---

## 1. Scope & Objectives

Phase 02 transforms Slide into a collaborative, real-time, media-rich Kanban workbench while preserving zero-ceremony personal usability and strict security boundaries:

- **SignalR Real-Time Board Hub (`/hubs/board`) & Live Presence:**
  - Authenticated clients join `board:{boardId}` after server-verified `Viewer+` membership; unauthenticated public share viewers join `share:{token}`.
  - Domain services publish granular events (`BoardUpdated`, `ColumnChanged`, `SwimlaneChanged`, `LabelChanged`, `CardCreated`, `CardUpdated`, `CardMoved`, `CardArchived`, `CardDeleted`, `CommentChanged`, `ChecklistChanged`, `AttachmentChanged`, `LinkChanged`, `PresenceUpdated`, `ShareRevoked`) via `IBoardRealtimeNotifier` -> `SignalRBoardRealtimeNotifier`.
  - Live presence avatar stack (`BoardPresenceTracker`) tracks active authenticated viewers per board.
- **Per-Board Sharing & Public Read-Only Links:**
  - Board Owners can invite registered Slide users by username or email as `Owner`, `Editor`, or `Viewer`, update member roles, or remove members (with self-leave support for non-last owners and strict Last-Owner Invariant protection).
  - Removed members' `CardAssignee` and `CardChecklistItem.AssigneeId` assignments on that board are automatically unassigned.
  - Boards Hub gains a `Shared with Me` filter pill and collaborator/shared indicator badges (`IsSharedWithMe`, `MemberCount`).
  - Optional revocable `BoardShareLink` (`/share/:token`, off by default) exposes a strictly sanitized `PublicBoardDto` stripping emails, internal user IDs, comments, and private activity logs, with live SignalR refresh and instant `ShareRevoked` invalidation on rotate/revoke.
- **File Attachments & WebP Cover Images (`/data/uploads`):**
  - Filesystem-backed `IFileStorageService` -> `LocalFileStorageService` storing uploads at `{UploadsPath}/boards/{boardId}/cards/{cardId}/{attachmentId}{ext}` (up to `26,214,400` bytes by default) with `SixLabors.ImageSharp` generating `<= 640x480` WebP thumbnails (`{attachmentId}_thumb.webp`).
  - Supports multipart upload, drag-and-drop dropzone, clipboard `paste` image upload, secure authenticated download/thumbnail streaming (`Content-Disposition: attachment`, `X-Content-Type-Options: nosniff`), public share cover thumbnail serving for active share tokens, "Set as Card Cover" / "Remove Cover", and cascading file cleanup on delete.
- **Card Links & Blocking Dependencies (`CardLink`):**
  - Typed relationships (`Blocks`, `RelatedTo`, `ParentOf` with directional UI choices `Blocks`, `BlockedBy`, `RelatedTo`, `ParentOf`, `SubCardOf`).
  - Server-side validation for same-board scope, no self-links, no duplicates/reverse `RelatedTo`, and DFS cycle detection across `Blocks` and `ParentOf`.
  - Cards with at least one active non-archived, non-`Done` blocker display `IsBlocked = true`, `ActiveBlockerCount`, and a crisp **"Blocked"** badge on card faces, drawers, and public board views.

---

## 2. Backend Design (`Core/`, `Infrastructure/`, `Data/`, `API/`)

### `Core/`
- `Core/Boards/BoardEnums.cs`: `CardLinkType`, `CardLinkDirection`, expanded `CardActivityType`.
- `Core/Realtime/IBoardRealtimeNotifier.cs`: `BoardRealtimeEvents`, `BoardEventEnvelope`, `BoardPresenceUserDto`, `IBoardRealtimeNotifier`.
- `Core/Storage/StorageOptions.cs` & `Core/Storage/IFileStorageService.cs`: `StoredFileResult`, `SaveAsync`, `OpenReadAsync`, `DeleteAsync`.
- `Core/Boards/BoardSharingModels.cs` & `Core/Boards/IBoardSharingService.cs`: `BoardMemberDetailDto`, `AddBoardMemberRequest`, `UpdateBoardMemberRoleRequest`, `BoardShareLinkDto`, `UpsertBoardShareLinkRequest`, sanitized `PublicBoardDto` / `PublicColumnDto` / `PublicSwimlaneDto` / `PublicLabelDto` / `PublicCardSummaryDto`.
- `Core/Cards/CardCollaborationModels.cs` & `Core/Cards/ICardCollaborationService.cs`: `CardAttachmentDto`, `CardAttachmentStreamDto`, `CardLinkViewDto`, `CreateCardLinkRequest`.
- Updated `BoardModels.cs` (`IsSharedWithMe`, `MemberCount`) and `CardModels.cs` (`CoverAttachmentId`, `AttachmentCount`, `LinkCount`, `IsBlocked`, `ActiveBlockerCount`, `Attachments`, `Links`).

### `Infrastructure/` & `Data/`
- `Infrastructure/Storage/LocalFileStorageService.cs`: `SixLabors.ImageSharp` WebP thumbnail generation + path-traversal-safe disk storage under `StorageOptions.UploadsPath`.
- Entities & EF Configurations: `BoardShareLink`, `CardAttachment`, `CardLink` (SQL Server multiple-cascade-path safe: `BoardId` cascades, secondary FKs `DeleteBehavior.Restrict`).
- Migration: `AddRealtimeSharingAttachmentsAndLinks` (`dotnet ef migrations add AddRealtimeSharingAttachmentsAndLinks --project Data/App.Data.csproj`).
- Services: `NullBoardRealtimeNotifier`, `BoardSharingService`, `CardCollaborationService`, plus updates to `BoardService` & `CardService`.

### `API/`
- `API/Hubs/BoardPresenceTracker.cs`, `API/Hubs/BoardHub.cs`, `API/Hubs/SignalRBoardRealtimeNotifier.cs` mapped at `/hubs/board`.
- Thin controllers: `BoardSharingController` (`boards/{boardId:guid}/sharing`), `PublicShareController` (`share`), `CardAttachmentsController` (`boards/{boardId:guid}/cards/{cardId:guid}/attachments`), `CardLinksController` (`boards/{boardId:guid}/cards/{cardId:guid}/links`).

---

## 3. Frontend Design (`Client/`)

- Dependencies: `@microsoft/signalr`, updated `Client/proxy.conf.json` (`"/hubs"` ws proxy) and `Client/ngsw-config.json` (`"!/hubs/**"`).
- Services: `BoardRealtimeService`, `BoardSharingService`, `CardCollaborationService` (including authenticated thumbnail `ObjectURL` cache).
- Components under `Client/src/app/features/boards/`:
  - `board-share-dialog/`: Manage members (`Owner`/`Editor`/`Viewer`, invite, role change, remove) and revocable public share link controls.
  - `public-board/`: Anonymous `/share/:token` responsive read-only board viewer with theme toggle, live SignalR sync, revoked banner, read-only card dialog, and `360px` column tabs.
  - Updated `boards-hub/`, `board-workspace/`, and `card-detail-drawer/` supporting live presence avatars, auto-refresh on remote SignalR events, `Shared with Me` filter, drop/paste attachment upload, WebP covers, and dependency linking with Blocked indicators.

---

## 4. Playwright E2E Scenarios (`Tests/Client.E2ETests/CollaborationAndAttachmentsE2ETests.cs`)

- `BoardSharing_InviteEditorAndViewer_EnforcesRolesAndSharedWithMeFilter`
- `RealtimeSync_TwoBrowserContexts_PropagatesCardCreationAndPresence`
- `PublicShareLink_GenerateViewSanitizedAndRevoke_WorksEndToEnd` (including `360px` mobile width check)
- `CardAttachmentsAndLinks_UploadCoverAndBlockingDependency_WorksEndToEnd`

---

## 5. Execution Checklist

- [ ] **Task 1 (Part C): Core Contracts & Local Storage Pipeline**
  - Configure `StorageOptions`, install `SixLabors.ImageSharp`, implement `IFileStorageService` / `LocalFileStorageService`, add Phase 02 Core contracts, and add `LocalFileStorageServiceTests`.
- [ ] **Task 2 (Part C): EF Entities, Migration, Sharing/Collaboration Services, SignalR Hub & Controllers**
  - Implement `BoardShareLink`, `CardAttachment`, `CardLink`, migration `AddRealtimeSharingAttachmentsAndLinks`, `BoardSharingService`, `CardCollaborationService`, real-time broadcasts across `BoardService`/`CardService`, `/hubs/board`, 4 thin controllers, and integration tests (`BoardSharingIntegrationTests`, `CardAttachmentsAndLinksIntegrationTests`, `BoardRealtimeHubIntegrationTests`).
- [ ] **Task 3 (Part D): Angular Client Real-Time, Sharing, Public Board & Attachments/Links UI**
  - Install `@microsoft/signalr`, implement services & `board-share-dialog` / `public-board`, update `boards-hub`, `board-workspace`, `card-detail-drawer`, routes, and verify ESLint, Prettier, Vitest, and production build.
- [ ] **Task 4 (Part D): Playwright E2E Verification, Formatting & Merge to `main`**
  - Implement `CollaborationAndAttachmentsE2ETests.cs`, run full `.NET` + E2E + Angular verification suites until 100% green, mark plan `[x]` Completed, commit Phase 02, and merge `--no-ff` into `main`.
