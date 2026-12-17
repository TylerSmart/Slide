# Phase 06: Full MCP Copilot Suite & Final Verification

> **Branch:** `feature/phase-06-full-mcp-copilot-suite`
> **Status:** `[~]` In Progress
> **PRD Reference:** `docs/prd.md` — Section 4.10
> **Target Execution:** Vertical slice across `Core/`, `API/Mcp/`, `Tests/Core.UnitTests/`, `Tests/API.IntegrationTests/`, `Client/`, and `Tests/Client.E2ETests/`, merged into `main` on completion.

---

## 1. Scope & Objectives

- **Pure Prompt Formatter (`Core/Mcp/SlidePromptFormatter`):**
  - `FormatTriageBoardPrompt`: Summarizes board status, WIP compliance (`OVER WIP` warnings), overdue/blocked/unprioritized active cards, and actionable MCP triage guidance.
  - `FormatDailyStandupPrompt`: Summarizes `MyFocus` overdue, due-today, upcoming (7 days), in-progress work, active timers, and optional scoped board flow throughput.
  - `FormatBreakDownCardPrompt`: Summarizes card details, description Markdown, checklists, blockers/links, and available board columns/labels for checklist or sub-card decomposition.
- **Full Embedded MCP Tools (`API/Mcp/`):**
  - `BoardMcpTools`: Complete board, column, swimlane, and label CRUD (`list_boards`, `get_board`, `create_board`, `update_board`, `archive_board`, `restore_board`, `delete_board`, `create_column`, `update_column`, `move_column`, `archive_column`, `restore_column`, `delete_column`, `create_swimlane`, `update_swimlane`, `archive_swimlane`, `restore_swimlane`, `delete_swimlane`, `create_label`, `update_label`, `delete_label`).
  - `CardMcpTools`: Complete card, bulk action, checklist & item, comment, dependency link, custom field, and time-tracking tools (`get_card`, `create_card`, `update_card`, `move_card`, `archive_card`, `restore_card`, `delete_card`, `bulk_update_cards`, `create_checklist`, `delete_checklist`, `add_checklist_item`, `update_checklist_item`, `delete_checklist_item`, `add_comment`, `update_comment`, `delete_comment`, `link_cards`, `unlink_cards`, `list_custom_fields`, `create_custom_field`, `set_card_custom_fields`, `get_active_timer`, `start_timer`, `stop_timer`, `log_time`).
  - `WorkspaceAnalyticsMcpTools`: Cross-board search, focus workbench, and flow analytics (`search_workspace`, `get_my_focus`, `get_board_analytics`).
  - All mutations invoke Slide's domain services with `IUserContext` so role authorization (`Owner`/`Editor`/`Viewer`), SignalR `/hubs/board` broadcasts, and board automation rules execute identically to HTTP endpoints.
- **MCP Prompts & Resources:**
  - `SlideMcpPrompts`: `triage_board`, `daily_standup_summary`, `break_down_card`.
  - `SlideMcpResources`: `slide://boards`, `slide://boards/{id}`, `slide://focus`.
- **Client MCP Capability Polish & Verification:**
  - Update `APP_MCP_CAPABILITIES` badges in `Client/src/app/app.branding.ts` and verify full end-to-end live SignalR + automation rule parity from MCP mutations in Playwright E2E.

---

## 2. Verification Checklist

- [ ] Phase 06 branch & plan blueprint committed
- [ ] `Core/Mcp/SlidePromptFormatter` & `SlidePromptFormatterTests` passing in `Core.UnitTests`
- [ ] Expanded `BoardMcpTools`, `CardMcpTools`, `WorkspaceAnalyticsMcpTools`, `SlideMcpPrompts`, and `SlideMcpResources` wired in `McpServiceCollectionExtensions`
- [ ] `McpServerIntegrationTests` verifying full tool suite, prompts, resources, `Viewer`/`Owner` RBAC, SignalR & automation rule parity
- [ ] Client `APP_MCP_CAPABILITIES` updated & Angular lint, Prettier, Vitest, and production build passing
- [ ] Playwright E2E (`McpAndPatE2ETests`) live SignalR + automation rule parity and all 5 suites passing (0 failures, 0 skips)
- [ ] Blueprint marked `[x]` Completed, committed, and merged `--no-ff` into `main`
