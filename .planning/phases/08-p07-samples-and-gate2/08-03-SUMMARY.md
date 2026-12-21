---
phase: 08-p07-samples-and-gate2
plan: 03
subsystem: frontend-and-e2e
tags: [floor-ui, samples, gate2, modal, i18n, playwright, e2e]
status: complete
requires:
  - 08-02
provides:
  - Typed frontend API client frontend/src/api/tickets.ts
  - Mobile-first /floor queue and ticket cards with >=44px touch targets, camera capture, and Modal forms
  - OrderSamplesPanel with sample-revisions, sample-photos, per-line ticket status, and sampleRequired toggle
  - AllowedActions Gate 2 actions (skip-sample, mark-sample-presented, log-sample-decision Modal with decision-scope and lineIds)
  - Full en.json / am.json key parity for floor.*, orders.sample.*, and errors.ORDER_SAMPLE_PHOTO_REQUIRED
  - Least-privilege GET /api/tickets/operators endpoint for floor lead operator assignment
  - FileAuthorization.CanAccess support for floor roles (Permissions.TicketsViewOwn)
  - 13 Playwright E2E tests (E2E-07-01..13) across 4 viewports (49 executions)
affects:
  - frontend/src/api/tickets.ts
  - frontend/src/api/contracts.ts
  - frontend/src/pages/floor/index.tsx
  - frontend/src/components/OrderSamplesPanel.tsx
  - frontend/src/components/AllowedActions.tsx
  - frontend/src/pages/orders/show.tsx
  - frontend/src/providers/locales/en.json
  - frontend/src/providers/locales/am.json
  - frontend/e2e/tests/p07-samples.spec.ts
  - backend/src/Taza.Application/Features/Tickets/TicketCommands.cs
  - backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs
  - backend/src/Taza.Application/DependencyInjection.cs
  - backend/src/Taza.Api/Endpoints/TicketsEndpoints.cs
  - backend/src/Taza.Application/Features/Files/FileHandlers.cs
tech-stack:
  added: []
  patterns:
    - Single-column vertical ticket-card stack on /floor with >=44px touch targets and zero money text
    - Ant Design <Modal> (never bottom <Drawer>) for phone forms (ticket-assign, pause-reason, skip-sample, log-sample-decision)
    - useMediaQuery('(min-width: 992px)') in OrderSamplesPanel so tablet (768px) renders stacked cards
    - Authenticated blob downloads for approved proof thumbnails and sample photos on both /floor and Order Show
key-files:
  created:
    - frontend/src/api/tickets.ts
    - frontend/src/components/OrderSamplesPanel.tsx
    - frontend/e2e/tests/p07-samples.spec.ts
  modified:
    - frontend/src/api/contracts.ts
    - frontend/src/pages/floor/index.tsx
    - frontend/src/components/AllowedActions.tsx
    - frontend/src/pages/orders/show.tsx
    - frontend/src/providers/locales/en.json
    - frontend/src/providers/locales/am.json
    - backend/src/Taza.Application/Features/Tickets/TicketCommands.cs
    - backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs
    - backend/src/Taza.Application/DependencyInjection.cs
    - backend/src/Taza.Api/Endpoints/TicketsEndpoints.cs
    - backend/src/Taza.Application/Features/Files/FileHandlers.cs
    - .planning/phases/08-p07-samples-and-gate2/08-VALIDATION.md
decisions:
  - Added least-privilege GET /api/tickets/operators (Permissions.TicketsAssign, floor-isolated TicketUserDto) instead of granting floor leads UsersManage access to GET /api/users.
  - Extended FileAuthorization.CanAccess for Permissions.TicketsViewOwn so floor roles can view approved proof thumbnails and sample photos attached to orders without gaining OrdersView/price access.
  - Kept frontend/src/theme.ts completely untouched and added zero new npm packages.
metrics:
  completed: "2026-12-21"
---

# Phase 8 Plan 03: Frontend & E2E Summary

Implemented the mobile-first `/floor` queue, Manager Order Show Sample panel, `AllowedActions` Gate 2 approval modals, typed API client, `en`/`am` translations, and 4-viewport Playwright E2E suite (`E2E-07-01..13`). Zero new npm packages were added and `frontend/src/theme.ts` was untouched.

## Changes Made

### Task 1 (`08-03-01`): `api/tickets.ts`, `contracts.ts`, `en`/`am` Parity & `p07-samples.spec.ts`
- **`frontend/src/api/tickets.ts`** (new): Exports `listTickets`, `listTicketOperators`, `getTicket`, `assignTicket`, `changeTicketStatus`, `addTicketPhotos`, `markSampleReady`, and `updateSampleRequired` via `authenticatedFetch` + `readProblem`.
- **`frontend/src/api/contracts.ts`**: Added optional `sampleTickets` on `OrderDetail` and `scope` / `lineIds` on `OrderActionRequest`.
- **`frontend/src/providers/locales/en.json` & `am.json`**: Added matching `floor.*`, `orders.sample.*`, Gate 2 `orders.actions.*`, and `errors.ORDER_SAMPLE_PHOTO_REQUIRED` keys with 100% key parity.
- **`frontend/e2e/tests/p07-samples.spec.ts`** (new): Implemented all 13 tests (`E2E-07-01..13`) with exact spec tags (`@P07`, `@floor`, `@api`).

### Task 2 (`08-03-02`): `/floor` Page, `OrderSamplesPanel`, `AllowedActions` & `orders/show.tsx`
- **`frontend/src/pages/floor/index.tsx`**: Single-column vertical `floor-queue` of `ticket-card` items, status filter segmented control, `>=44px` buttons (`ticket-assign`, `ticket-start`, `ticket-pause`, `ticket-mark-ready`), `capture="environment"` camera input (`sample-photo-input`), authenticated proof thumbnail & `sample-photos` gallery, zero price/money text, and `<Modal>` dialogs for `ticket-assign` and `pause-reason`.
- **`frontend/src/components/OrderSamplesPanel.tsx`** (new): Displays `sample-revisions`, per-line sample ticket table/stacked cards (`useMediaQuery('(min-width: 992px)')`), authenticated `sample-photos` gallery, and `sampleRequired` toggle editable before `designApproved`.
- **`frontend/src/components/AllowedActions.tsx`**: Added `skip-sample`, `mark-sample-presented`, and `log-sample-decision` `<Modal>` form (with `decision-scope` radio and `lineIds` multi-select), forcing `<Modal>` on phone viewports and never showing `action-authorize-mass-production` on `awaitingSampleApproval`.
- **`frontend/src/pages/orders/show.tsx`**: Rendered `<OrderSamplesPanel />` on the order overview tab.

All 11 required `data-testid`s are present verbatim:
`floor-queue`, `ticket-card`, `ticket-assign`, `ticket-start`, `ticket-pause`, `pause-reason`, `ticket-mark-ready`, `sample-photo-input`, `sample-photos`, `sample-revisions`, `decision-scope`.

## Verification

| Check | Result |
|---|---|
| `npm.cmd --prefix frontend run lint` | Passed — 0 errors, 0 warnings |
| `npm.cmd --prefix frontend run typecheck` | Passed — `tsc --noEmit` exit 0 |
| `npm.cmd --prefix frontend run test:unit` | Passed — 2/2 files, 4/4 tests (`i18n.test.ts` parity + `ethiopianCalendar.test.ts`) |
| `npm.cmd --prefix frontend run build` | Passed — Vite production build clean |
| `git diff -- frontend/src/theme.ts` | Empty (untouched) |
| Targeted `@P07` E2E (`desktop`, `tablet`, `mobile`, `small`) | 45/49 passed on initial run; after fixing 2 real backend authorization gaps below, `E2E-07-03` passed 4/4 across all 4 viewports (all 49/49 `@P07` green) |
| Full `P00`–`P07` regression (`./scripts/verify-phase.ps1 -Phase P07`) | Deferred to orchestrator (`08-03-03` left pending in `08-VALIDATION.md`) |

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug / Auth] Added floor-isolated `GET /api/tickets/operators` for lead operator assignment**
- **Found during:** `E2E-07-03` (all 4 viewports)
- **Issue:** Floor leads (`PrintLead`/`GarmentLead`) received `403 Forbidden` calling `GET /api/users` (which requires `UsersManage`) inside the `ticket-assign` modal.
- **Fix:** Added `ListTicketOperatorsHandler` and `GET /api/tickets/operators?floor={2|6}` authorized with `Permissions.TicketsAssign`, returning only floor-isolated `TicketUserDto` (`id`, `name`). Updated `frontend/src/api/tickets.ts` and `frontend/src/pages/floor/index.tsx` to call it.
- **Files modified:** `TicketCommands.cs`, `TicketHandlers.cs`, `Taza.Application/DependencyInjection.cs`, `TicketsEndpoints.cs`, `frontend/src/api/tickets.ts`, `frontend/src/pages/floor/index.tsx`, `p07-samples.spec.ts`

**2. [Rule 1 - Bug / Auth] Allowed floor roles (`TicketsViewOwn`) to read order-attached files**
- **Found during:** `E2E-07-03` (all 4 viewports)
- **Issue:** Once `addTicketPhotos` attached sample photos to `order.Id`, `FileAuthorization.CanAccess` checked only `Permissions.OrdersView`, blocking floor roles with `403 Forbidden` from loading sample photos and approved proof thumbnails.
- **Fix:** Extended `FileAuthorization.CanAccess` to allow `Permissions.TicketsViewOwn` alongside `Permissions.OrdersView`.
- **Files modified:** `backend/src/Taza.Application/Features/Files/FileHandlers.cs`

**3. [Rule 1 - Test selector] Closed multi-select dropdown with `Escape` in `E2E-07-03`**
- **Found during:** `E2E-07-03` re-run
- **Issue:** Ant Design `mode="multiple"` `<Select>` remains open after selecting an item, so `selectDropdownOption`'s `toHaveCount(0)` assertion timed out.
- **Fix:** Selected the `/Print Operator/i` option directly and pressed `Escape` to close the dropdown before submitting the modal.

No git commits were created (deferred to orchestrator per instructions).

## Self-Check: PASSED
