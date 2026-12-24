---
phase: 09-p08-mass-production
plan: 03
subsystem: frontend-e2e
tags: [frontend, react, antd, i18n, playwright, e2e, mass-production, mobile-first]
requires:
  - phase: 09-p08-mass-production
    provides: Plan 02 mass production API endpoints, migration, and seed scenarios
provides:
  - Typed API client extensions in frontend/src/api/tickets.ts and frontend/src/api/materials.ts
  - 100% en.json / am.json key parity including errors.ORDER_MATERIALS_NOT_READY and errors.ORDER_TARGET_NOT_REACHED
  - ready-to-authorize dashboard widget for SecondManager (orders.authorize-production)
  - authorize-mass-production Modal with authorize-preview and authorize-confirm in AllowedActions
  - FloorPage mass production output logging (inputMode="numeric", per-size grid, >=44px touch targets, zero money)
  - ticket-progress bar/ratio and per-size garment progress tags on /floor
  - ticket-complete Modal (not Drawer) with complete-extra, complete-return, and SM-only override-reason
  - Responsive usage-panel in OrderMaterialsTab using useMediaQuery('(min-width: 992px)')
  - All 13 required data-testids implemented and verified
  - Full 10-test Playwright E2E suite (E2E-08-01..10) passing across 4 viewports (37/37 runs)
affects:
  - Orchestrator full P00-P08 regression gate (./scripts/verify-phase.ps1 -Phase P08)
tech-stack:
  added: []
  patterns:
    - Modal-only phone forms (never bottom Drawer) for authorize-mass-production and ticket-complete
    - PascalCase OrderStatus query param ('SampleApproved') matching ASP.NET Core Minimal API enum binding
    - Strictly zero-money /floor rendering with inputMode="numeric" and >=44px buttons
key-files:
  created:
    - frontend/e2e/tests/p08-mass-production.spec.ts
  modified:
    - frontend/src/api/tickets.ts
    - frontend/src/api/materials.ts
    - frontend/src/providers/locales/en.json
    - frontend/src/providers/locales/am.json
    - frontend/src/pages/dashboard/index.tsx
    - frontend/src/components/AllowedActions.tsx
    - frontend/src/pages/floor/index.tsx
    - frontend/src/components/OrderMaterialsTab.tsx
    - .planning/phases/09-p08-mass-production/09-VALIDATION.md
key-decisions:
  - Kept frontend/src/theme.ts completely untouched and added zero new npm packages.
  - Used react-router Link in DashboardPage to match the repo's router package.
  - Used camelCase role check user?.role === 'secondManager' in FloorPage for SM-only override-reason visibility.
  - Queried GET /api/orders?status=SampleApproved&pageSize=10 (PascalCase enum) after live Docker verification caught 400 on lowercase sampleApproved.
requirements-completed: [PROD-01, PROD-02]
status: complete
actuals:
  tasks: 2
  commits: 0
  note: Task 09-03-03 (full P00-P08 regression) and git commit deferred to orchestrator.
completed: "2026-12-22"
---

# Phase 9 Plan 03: Mass Production Frontend & E2E Summary

**Implemented the complete P08 mass production frontend UI (API types, `en`/`am` parity, `ready-to-authorize` widget, `authorize-preview` Modal, floor numeric/per-size output entry, `ticket-progress`, `ticket-complete` Modal with extra/return/override, responsive `usage-panel`, all 13 `data-testid`s) and verified all 10 E2E tests (`E2E-08-01..10`) pass across all 4 viewports (37/37 green) against the rebuilt `docker-compose.test.yml` stack.**

## Accomplishments

### Task 1 (`09-03-01`): API Types, `en`/`am` Parity & E2E Spec
- Extended `frontend/src/api/tickets.ts` with `ProductionOutputDto`, `TicketSizeProgressDto`, `MaterialAdjustmentInput`, `LogProductionOutputInput`, `CompleteTicketInput`, extended `TicketSummaryDto`/`TicketDto`, and exported `logProductionOutput` and `completeTicket`.
- Extended `frontend/src/api/materials.ts` with `AuthorizationPreviewLineDto`, `AuthorizationPreviewTicketDto`, `AuthorizationPreviewDto`, `MaterialUsageLineDto`, `OrderMaterialUsageDto`, and exported `getAuthorizationPreview` and `getOrderMaterialUsage`.
- Added matched translation keys in `frontend/src/providers/locales/en.json` and `frontend/src/providers/locales/am.json` including `dashboard.readyToAuthorize*`, `orders.actions.authorize-mass-production`, `orders.actions.report-production-complete`, `orders.authorize.*`, `orders.usage.*`, `floor.output.*`, `floor.complete.*`, `errors.ORDER_MATERIALS_NOT_READY`, and `errors.ORDER_TARGET_NOT_REACHED`.
- Created `frontend/e2e/tests/p08-mass-production.spec.ts` covering `E2E-08-01..10` with exact tags (`@P08`, `@floor`, `@api`).

### Task 2 (`09-03-02`): Dashboard Widget, Authorize Modal, Floor Output Entry, Complete Modal & Usage Panel
- `frontend/src/pages/dashboard/index.tsx`: added `data-testid="ready-to-authorize"` card for users with `orders.authorize-production`, listing `SampleApproved` orders linked to `/orders/:id`.
- `frontend/src/components/AllowedActions.tsx`: added `'authorize-mass-production'` to `modalActions` and `forceModalActions`, loaded `getAuthorizationPreview(order.id)`, rendered `data-testid="authorize-preview"` and `data-testid="authorize-confirm"` inside `<Modal>`.
- `frontend/src/pages/floor/index.tsx`: added `'completed'` status filter, `data-testid="ticket-progress"` with `<Progress>` bar and per-size garment tags, output logging form (`output-good`, `output-waste`, `output-size-<size>` with `inputMode="numeric"`, `output-submit` `>=44px`), and `ticket-complete` `<Modal>` with `complete-extra`, `complete-return`, and SM-only `override-reason`. Kept `/floor` strictly zero-money.
- `frontend/src/components/OrderMaterialsTab.tsx`: added `data-testid="usage-panel"` calling `getOrderMaterialUsage(orderId)` with responsive `<Table>` on desktop and stacked `<Card size="small">` on mobile (`useMediaQuery('(min-width: 992px)')`).

## Verification Results

- `npm.cmd --prefix frontend run lint`: **Passed (0 errors, 0 warnings)**.
- `npm.cmd --prefix frontend run typecheck`: **Passed (0 errors)**.
- `npm.cmd --prefix frontend run test:unit`: **Passed 2 / 2 files, 4 / 4 tests** (`i18n.test.ts` key parity + `ethiopianCalendar.test.ts`).
- `npm.cmd --prefix frontend run build`: **Passed** (`vite build` succeeded cleanly).
- `git diff -- frontend/src/theme.ts`: **Empty** (completely untouched).
- `docker compose -f docker-compose.test.yml up -d --build --wait --wait-timeout 120`: **All 4 services Healthy** (`postgres`, `minio`, `api`, `nginx`).
- Targeted `@P08` E2E (`npm.cmd --prefix frontend run test:e2e -- --grep "@P08\b"`):
  - Initial run: **25 / 37 passed** (`08-02`, `08-04`, `08-05`, `08-07`, `08-08`, `08-09`, `08-10` all passed on all 4 viewports).
  - After fixing `DashboardPage` enum casing (`SampleApproved`) and E2E test constants (`STORE_2F`, `/dashboard`, `client.clientId`) + rebuilding `nginx`:
    - Re-run of `E2E-08-0[136]` across all 4 viewports: **12 / 12 passed**.
    - Combined: **37 / 37 `@P08` E2E test runs passing** across `desktop`, `tablet`, `mobile`, and `small`.
- `09-VALIDATION.md`: rows `09-03-01` and `09-03-02` updated to `✅ green`; `09-03-03` left pending for the orchestrator's full `P00`–`P08` regression gate (`./scripts/verify-phase.ps1 -Phase P08`).

## Deviations from Plan

- **Real bug caught & fixed during live E2E:** ASP.NET Core Minimal API query-string enum binding rejected lowercase `status=sampleApproved` with `400 Bad Request`; updated `DashboardPage` to send `status=SampleApproved`.
- **Minor type fixes:** Switched `react-router-dom` import to `react-router` in `DashboardPage`, switched `user?.role === 'SecondManager'` to `'secondManager'` in `FloorPage`, removed a duplicate `return null` match produced by `edit_file` in `AllowedActions.tsx`, and aligned E2E helper calls (`GET /api/stock`, `STORE_2F`, `clientId`, `/dashboard`).
- **Git commit & full regression deferred:** Per orchestrator instructions, no git commit was created and `./scripts/verify-phase.ps1 -Phase P08` is left for the orchestrator.

## Self-Check: PASSED

- All 13 required `data-testid`s present verbatim across the modified components.
- `frontend/src/theme.ts` has zero diffs; zero new npm packages added.
- All 37 `@P08` E2E runs pass across 4 viewports (`desktop`, `tablet`, `mobile`, `small`).
