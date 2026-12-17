# Phase 05: Flow Analytics, Data Portability & iCalendar Feeds

> **Branch:** `feature/phase-05-flow-analytics-portability-and-icalendar`
> **Status:** `[~]` In Progress
> **PRD Reference:** `docs/prd.md` — Sections 4.7.4 & 4.9
> **Target Execution:** Vertical slice across `Core/`, `Data/`, `API/`, Backend Tests, Angular UI, Unit Tests, and Playwright E2E, merged into `main` on completion.

---

## 1. Scope & Objectives

- **Flow Analytics (`IBoardAnalyticsService` + `FlowAnalyticsCalculator`):**
  - Metrics computed from `Card`, `BoardColumn`, and chronological `CardActivity` stage transitions:
    - Average & Median Cycle Time (`Active -> Done`, falling back to `CreatedAt` when created directly in `Active`/`Done`) and Lead Time (`CreatedAt -> CompletedAt`).
    - Weekly Throughput (contiguous UTC weeks across windowDays) and daily Cumulative Flow Diagram (CFD) across `Backlog`, `Active`, and `Done` stages.
    - Column Distribution with WIP limits & over-WIP flags.
    - Both card-count and story-point (`StoryPoints`) weighting.
- **Data Portability (`IBoardPortabilityService` + `CsvCodec` + `BoardMarkdownExporter`):**
  - Lossless Slide JSON Export/Import (`SlideBoardBackupDto`) preserving columns, swimlanes, labels, custom fields, cards, checklists, comments, time entries, card links, card templates, recurring rules, and automation rules (excluding member emails & webhook secrets).
  - CSV Export (`CsvCodec`) + interactive CSV Bulk Import mapper (auto-creating missing columns/labels when enabled, reporting skipped rows with warnings).
  - Formatted Markdown summary export (`.md`).
- **Private iCalendar (`.ics`) Subscription Feed (`UserCalendarFeedToken` + `ICalendarFeedService`):**
  - Per-user revocable/rotatable token exposing anonymous RFC 5545 `GET /api/calendar/{token}.ics` containing `VEVENT` & `VTODO` entries with proper escaping and 75-octet CRLF folding.

---

## 2. Verification Checklist

- [ ] Phase 05 branch & plan blueprint committed
- [ ] Core analytics, portability, and iCalendar contracts & pure calculators covered by `Core.UnitTests`
- [ ] `UserCalendarFeedToken` EF entity/configuration/migration + Data services implemented
- [ ] Thin controllers (`BoardAnalyticsController`, `BoardPortabilityController`, `CalendarFeedController`) & `API.IntegrationTests` passing
- [ ] Angular UI (`BoardAnalyticsViewComponent`, `BoardPortabilityDialogComponent`, `BoardJsonImportDialogComponent`, `CalendarFeedPanelComponent`), ESLint, Prettier, Vitest & production build passing
- [ ] Playwright E2E (`AnalyticsPortabilityAndCalendarE2ETests`) and all 5 suites passing (0 failures, 0 skips)
- [ ] Blueprint marked `[x]` Completed, committed, and merged `--no-ff` into `main`
