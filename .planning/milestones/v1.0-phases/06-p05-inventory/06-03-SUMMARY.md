---
phase: 06-p05-inventory
plan: 03
subsystem: frontend-e2e-inventory
tags: [frontend, antd, mobile-first, notifications, openapi, playwright, tdd]
status: complete
requires: [06-02]
provides:
  - Regenerated OpenAPI TypeScript schema (frontend/src/api/schema.d.ts) after fixing StockEndpoints Guid? default parameter serialization
  - Typed API clients frontend/src/api/stock.ts and frontend/src/api/notifications.ts
  - accessControl.ts stock resource gate (stock.view) and 100% parity en.json/am.json translations
  - ResponsiveList optional rowTestId prop supporting stock-balance-row on >=768px
  - AppHeader notifications bell with unread badge and responsive Drawer containing notifications-list
  - Mobile-first StockPage (/stock) with all 12 data-testid hooks, full-width bottom drawers on <768px, camera photo input (capture="environment"), inputmode="numeric" inputs, and requestSeqRef race guards
  - Complete 4-viewport Playwright suite frontend/e2e/tests/p05-inventory.spec.ts (E2E-05-01..11, 38/38 passing)
affects: [P06, P08, P11]
tech-stack:
  added: []
  patterns:
    - Request sequence guard (requestSeqRef + activeTabRef) across tabbed inventory views
    - Responsive wrapping tabs (.stock-tabs) on <768px so all 5 tabs remain directly tappable with zero overflow
    - Explicit AntD Select dropdown open/close wait in Playwright helpers to prevent animation click races
key-files:
  created:
    - frontend/src/api/stock.ts
    - frontend/src/api/notifications.ts
    - frontend/src/pages/stock/index.tsx
    - frontend/e2e/tests/p05-inventory.spec.ts
  modified:
    - backend/src/Taza.Api/Endpoints/StockEndpoints.cs
    - frontend/src/api/schema.d.ts
    - frontend/src/providers/accessControl.ts
    - frontend/src/providers/locales/en.json
    - frontend/src/providers/locales/am.json
    - frontend/src/components/ResponsiveList.tsx
    - frontend/src/components/AppHeader.tsx
    - frontend/src/components/AppLayout.tsx
    - frontend/src/App.tsx
    - frontend/src/index.css
    - docs/phases/P05-inventory.md
    - .planning/phases/06-p05-inventory/06-VALIDATION.md
decisions:
  - Replaced Guid = default with Guid? = null on StockEndpoints.cs request records to fix .NET 10 JsonSchemaExporter 500 error on /openapi/v1.json while preserving FluentValidation VALIDATION_FAILED behavior.
  - Added optional rowTestId prop to ResponsiveList.tsx so desktop table rows expose data-testid="stock-balance-row".
  - Used <Input type="text" inputMode="numeric" /> for numeric stock fields so the rendered DOM <input> is guaranteed to carry inputmode="numeric".
  - Wrapped .stock-tabs nav list on <768px so Balances, Damage approvals, Transfers, Stock count, and Movements remain directly visible and tappable on 360px/393px phones without collapsing into the overflow menu.
metrics:
  tasks: 3
  completed: "2026-12-19"
---

# Phase 6 Plan 3: P05 Frontend, Notifications & E2E Verification Summary

Implemented Wave 3 of `P05 - Inventory`: OpenAPI schema regeneration (fixing a real .NET 10 OpenAPI `Guid = default` 500 bug in `StockEndpoints.cs`), typed stock & notifications API clients, `en`/`am` translations with 100% key parity, `AppHeader` notifications bell/drawer, mobile-first `StockPage` (`/stock`) with all 12 `data-testid`s, and the 4-viewport Playwright suite `E2E-05-01..11`.

## Tasks Completed

### Task 1 (`06-03-01`, TDD)
- Booted Docker test stack and ran `npm run gen:api`, catching a 500 error on `/openapi/v1.json` caused by `Guid = default` on `StockEndpoints.cs` request records in .NET 10 `JsonSchemaExporter`. Fixed by changing to `Guid? = null` with `?? Guid.Empty` mapping in handlers; `gen:api` then exited 0 and regenerated `frontend/src/api/schema.d.ts`.
- Added `frontend/src/api/stock.ts`, `frontend/src/api/notifications.ts`, `stock: 'stock.view'` in `accessControl.ts`, and matching `nav.stock`, `stock.*`, `notifications.*`, and `errors.STOCK_*` keys in `en.json` and `am.json`.
- Wrote `frontend/e2e/tests/p05-inventory.spec.ts` covering `E2E-05-01..11` (`@P05`, `@floor`, `@api`).

### Task 2 (`06-03-02`, `T05-10`)
- Added optional `rowTestId?: string` prop to `frontend/src/components/ResponsiveList.tsx`.
- Updated `frontend/src/components/AppHeader.tsx` with a notification bell button (`notifications-button`), unread count badge, and responsive `Drawer` containing `data-testid="notifications-list"` with mark-as-read support.
- Added `stock` navigation item in `AppLayout.tsx` and `/stock` route guarded by `RequireResource resource="stock"` in `App.tsx`.
- Implemented `frontend/src/pages/stock/index.tsx` using Ant Design v5 components only (with `frontend/src/theme.ts` untouched), `requestSeqRef` + `activeTabRef` guards, full-width bottom drawers on `< 768px`, `capture="environment"` camera photo input wired to `uploadFile`, `inputmode="numeric"` inputs, `>= 44px` submit buttons, `<DualDate>`, `<Money>`-gated unit cost, and all 12 `data-testid`s.
- Added minimal layout CSS helpers in `frontend/src/index.css` (responsive `.stock-date-range` grid and wrapping `.stock-tabs` on `< 768px`).

### Task 3 (`06-03-03`, Verification)
- Verified `frontend/src/theme.ts` has zero diff (`git diff -- frontend/src/theme.ts` empty).
- Verified zero `MapPut`/`MapPatch`/`MapDelete` routes exist in `backend/src/Taza.Api/Endpoints/StockEndpoints.cs`.
- Ran `npx playwright test --grep "@P05\b"` across all 4 viewports (`desktop`, `tablet`, `mobile`, `small`): **38/38 passed (5.1m)** with zero horizontal scroll.
- Left full cross-phase `./scripts/verify-phase.ps1 -Phase P05` (`P00`–`P05` regression) to the orchestrator's final gate; ticked the verified no-mutation-route item in `docs/phases/P05-inventory.md`.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] `/openapi/v1.json` returned 500 due to `Guid = default` on `StockEndpoints.cs` request records**
- **Found during:** Task 1 (`06-03-01` `gen:api`)
- **Issue:** .NET 10 `System.Text.Json.Schema.JsonSchemaExporter` threw `JsonException: The JSON value could not be converted to System.Guid.` when exporting default values for `Guid ItemId = default` and `Guid PhotoFileId = default`.
- **Fix:** Changed those record parameters to `Guid? ... = null` and passed `request.ItemId ?? Guid.Empty` / `request.PhotoFileId ?? Guid.Empty` to the Application commands.
- **Files modified:** `backend/src/Taza.Api/Endpoints/StockEndpoints.cs`

**2. [Rule 1 - Bug] Movements tab date-range filter overflowed desktop viewport (`1421px > 1366px`)**
- **Found during:** Task 3 (`E2E-05-02`)
- **Issue:** Two `<Input type="date">` elements inside a non-wrapping `<Space>` inside a `1fr` grid track pushed total width past `1366px`.
- **Fix:** Replaced `<Space>` with a responsive `.stock-date-range` grid (`repeat(auto-fit, minmax(min(100%, 140px), 1fr))`).
- **Files modified:** `frontend/src/pages/stock/index.tsx`, `frontend/src/index.css`

**3. [Rule 1 - Bug] Mobile/small `<Tabs>` collapsed `Stock count` and `Movements` into overflow menu**
- **Found during:** Task 3 (`E2E-05-02`, `E2E-05-09` on `mobile`/`small`)
- **Issue:** 5 tabs exceeded `360px`/`393px` width and AntD hid the last two tabs inside `...`.
- **Fix:** Wrapped `.stock-tabs` nav list cleanly on `< 768px` and hid the redundant overflow button.
- **Files modified:** `frontend/src/pages/stock/index.tsx`, `frontend/src/index.css`

No git commits created (left to orchestrator).

## Known Stubs

None.

## Self-Check: PASSED

- All created/modified files exist on disk.
- `frontend/src/theme.ts` is untouched.
- `gen:api`, `lint`, `typecheck`, `test:unit`, `build`, `dotnet format --verify-no-changes`, and 38/38 `@P05` Playwright tests pass across all 4 viewports.
