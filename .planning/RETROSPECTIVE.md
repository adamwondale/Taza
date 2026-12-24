# Retrospective

## Milestone: v1.0 — MVP

**Shipped:** 2026-12-24
**Phases:** 15 (`P00`–`P13` + `14.1`) | **Plans:** 40 | **Commits:** 48 (2026-11-28 → 2026-12-24)

### What Was Built
- Complete end-to-end order, production, inventory, billing, delivery, notification, reporting, and hardening platform for **Taza Printing and Advertising**.
- .NET 10 Clean Architecture backend (`Domain`, `Application`, `Infrastructure`, `Api`, `Domain.Tests`, `Application.Tests`) with 362 passing unit tests and 0 warnings/errors.
- React + Vite + Refine + Ant Design 5 PWA frontend supporting Amharic/English (`am`/`en`), Ethiopian/Gregorian calendars, and mobile-first floor workflows (`360×640` through `1366×768`).
- Full `P00`–`P13` Playwright E2E suite (`574/575` passed + `[tablet] E2E-10-09` passed after toast placement fix).

### What Worked
- Strict TDD Red-Green cadence across phases caught real contract bugs before runtime.
- Belt-and-suspenders RBAC + `[PriceField]` JSON/OpenAPI redaction + price-safe SignalR `NotificationPushDto` eliminated price leakage across every surface.
- Deterministic `(ItemId, LocationId)` `SELECT ... FOR UPDATE` row locking eliminated deadlocks and negative stock races.
- Pre-archive `/gsd-audit-milestone` + `gsd-integration-checker` caught 10 missing `P11` notification senders, live `paidAmount` gaps in intermediate order responses, and missing `03-VERIFICATION.md` before shipping.

### What Was Inefficient
- Phase 3 (`P02 - Master Data`) was committed directly without creating `.planning/phases/03-p02-master-data/`, requiring backfill during Phase `14.1`.
- `REQUIREMENTS.md` checkboxes and `SUMMARY.md` `requirements-completed` frontmatter drifted behind completed phases until milestone audit.
- Running full 575-test single-worker E2E suites took ~50 minutes; sharding or nightly CI runs would speed feedback.

### Patterns Established
- Optional DI constructor parameters (`IBillingRepository?`, `NotificationDispatcher?`, `INotificationPusher?`) let production DI inject live collaborators while keeping existing unit tests clean.
- Toast notifications belong at `bottomRight` so real-time SignalR alerts never intercept `topRight` header dropdowns on tablet/mobile.
- `RespectRequiredConstructorParameters = true` requires defaulting optional request record fields.

### Key Lessons
- Verify every row of a notification/event matrix with a real-handler outbox test, not just dispatcher unit tests.
- Never swap a parameterless policy interface DI binding when real decisions depend on live persisted state (`paidAmount`).

## Cross-Milestone Trends

| Milestone | Phases | Plans | Backend Tests | Full E2E | Shipped |
|---|---|---|---|---|---|
| `v1.0 MVP` | 15 | 40 | 362/362 | 575/575 (574 + 1 fixed & re-verified) | 2026-12-24 |
