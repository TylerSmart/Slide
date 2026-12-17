# Phase 04: Templates, Recurrence, Automations & Notifications

> **Branch:** `feature/phase-04-templates-recurrence-automations-and-notifications`
> **Status:** `[~]` In Progress
> **PRD Reference:** `docs/prd.md` — Section 4.8
> **Target Execution:** Vertical slice across `Core/`, `Infrastructure/`, `Data/`, `API/`, Backend Tests, Angular UI, Unit Tests, and Playwright E2E, merged into `main` on completion.

---

## 1. Scope & Objectives

- **Board & Card Templates:**
  - Built-in starter Board Templates (*Personal Sprint*, *Home Projects*, *Bug Triage*, *Content Pipeline*) plus *"Save Board as Template"* (`BoardTemplate`) and 1-click creation from template.
  - Per-board `CardTemplate` definitions pre-populating title patterns (`{{date}}`, `{{weekday}}`), Markdown description, priority, story points, cover color, labels, and starter checklists with one-click instantiation.
- **Recurring Cards (`RecurringCardRule` + `SlideAutomationWorker`):**
  - Supports `Daily`, `Weekly`, `Monthly`, `CustomDays`, and `OnMoveToDone` triggers creating fresh cards (optionally backed by `CardTemplate`), advancing `NextRunAt`, logging `CardActivityType.RecurringCreated`, broadcasting SignalR `CardCreated`, and firing `CardCreated` automations.
- **Lightweight Board Automation Rules (`BoardAutomationRule` + `IAutomationRuleEngine`):**
  - Triggers: `CardCreated`, `CardMovedToColumn`, `CardMovedToStage`, `ChecklistCompleted`, `DueDateApproaching`.
  - Actions: `MoveToColumn`, `AddLabel`, `AssignMember`, `SetPriority`, `StopActiveTimers`, `ArchiveCard`, `SendNotification`.
  - Strictly enforces cycle prevention (`MaxDepth = 3` + `VisitedRuleIds`).
- **Notifications, Web Push Bridge, Outbound Webhooks & Optional SMTP Digest:**
  - Persistent `UserNotification` + `UserNotificationPreference` (per-type toggles, Web Push toggle, Digest frequency, UTC quiet hours), in-app Bell popover feed, and seamless bridge into Slide's VAPID Web Push pipeline.
  - `BoardWebhook` with generic HMAC-SHA256 JSON (`X-Slide-Signature`) and Discord embed formatting.
  - `EmailOptions` + `IEmailSender` (`SmtpEmailSender`) + `DigestService` that cleanly no-ops when SMTP host is unconfigured.

---

## 2. Verification Checklist

- [x] Branch & Phase 04 plan blueprint created (`feature/phase-04-templates-recurrence-automations-and-notifications`)
- [ ] Core contracts, enums, and options added cleanly
- [ ] Infrastructure senders, EF entities/configurations/migration, Data services, and `SlideAutomationWorker` implemented
- [ ] Thin controllers and backend unit/integration tests passing (`Infrastructure.UnitTests`, `API.IntegrationTests`)
- [ ] Angular UI (`BoardTemplatePickerDialog`, `BoardAutomationDialog`, `NotificationBell`, `NotificationPreferencesPanel`), ESLint, Prettier, Vitest, and production build passing
- [ ] Playwright E2E (`AutomationTemplatesNotificationsE2ETests`) and all 5 test suites passing (0 failures, 0 skips)
- [ ] Blueprint marked `[x]` Completed, committed, and merged `--no-ff` into `main`
