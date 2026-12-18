---
phase: 04-p03-order-intake-state-machine-core
plan: 03
subsystem: ui
tags: [react, typescript, refine, antd, i18next, playwright, responsive, orders, ethiopian-calendar]

requires:
  - phase: 04-p03-order-intake-state-machine-core
    provides: OrdersEndpoints (/api/orders CRUD, actions, duplicate), OrderDtos with [PriceField], order-pending-printing seed
  - phase: 02-p01-auth-roles-i18n
    provides: DualDate, Money, ResponsiveList, MobileActionBar, ethiopianCalendar, i18n en/am parity, palette in theme.ts
  - phase: 03-p02-master-data
    provides: listClients API client for searchable order client selector
provides:
  - Regenerated schema.d.ts with optional [PriceField] money fields, typed Order contracts, orders.ts API client, and dataProvider orders branches
  - Complete bilingual orders.* and P03 errors.* translations (100% en.json / am.json key parity)
  - StatusBadge (15 statuses mapped to theme.ts palette), DualDatePicker (Gregorian + Ethiopian sync), and AllowedActions (reason Modal/Drawer + blockedActions)
  - OrderForm (create/edit with Form.List line editor, garment size grid, live order-category chip, MobileActionBar sticky order-save, P04 attachment stub)
  - OrdersPage (ResponsiveList + 4-viewport orders-board) and OrderShowPage (6-step stepper, price-redacted lines/totals, timeline, duplicate)
  - Full 4-viewport Playwright suite p03-orders.spec.ts (E2E-03-01..14) and passing verify-phase.ps1 -Phase P03 gate
affects: [p04-design-proofs, p06-materials, p07-sample-production, p09-billing, p10-delivery]

actuals:
  tokens: 34421
  tasks: 3
  commits: 0

tech-stack:
  added: []
  patterns:
    - "dataProvider normalizes orders enum query params (status, category) to PascalCase to match ASP.NET Minimal API Enum.TryParse binding while JSON responses remain camelCase"
    - "OrderForm uses form={formId} on order-save so MobileActionBar outside <Form> submits cleanly on < md viewports"
    - "SizeGridContainer decouples AntD Form.Item validation from DOM <div> props to prevent React prop warnings on garment size grids"
    - "DualDatePicker syncs native <input type='date'> with Ethiopian month/day/year controls via lib/ethiopianCalendar.ts"

key-files:
  created:
    - frontend/src/api/orders.ts
    - frontend/src/components/StatusBadge.tsx
    - frontend/src/components/DualDatePicker.tsx
    - frontend/src/components/AllowedActions.tsx
    - frontend/src/pages/orders/OrderForm.tsx
    - frontend/src/pages/orders/create.tsx
    - frontend/src/pages/orders/edit.tsx
    - frontend/src/pages/orders/index.tsx
    - frontend/src/pages/orders/show.tsx
    - frontend/e2e/tests/p03-orders.spec.ts
  modified:
    - frontend/src/api/schema.d.ts
    - frontend/src/api/contracts.ts
    - frontend/src/providers/dataProvider.ts
    - frontend/src/providers/locales/en.json
    - frontend/src/providers/locales/am.json
    - frontend/src/components/MobileActionBar.tsx
    - frontend/src/App.tsx
    - frontend/src/index.css
    - docs/phases/P03-orders-intake.md

key-decisions:
  - "Normalized status and category query parameters to PascalCase in dataProvider.ts rather than altering backend endpoint signatures, preserving OpenAPI schema typing and zero backend churn."
  - "Used SizeGridContainer wrapper inside Form.Item so garment size validation runs natively via dependencies without passing Form value/onChange props onto DOM divs."
  - "Attached order-save to the form via HTML form={formId} so a single save button instance can live inline on >= md and inside MobileActionBar on < md."

patterns-established:
  - "Price-redacted UI rendering: check order.totalAmount !== undefined before rendering order-total or price table columns/descriptions."
  - "Responsive board pattern: horizontal .orders-board-scroll columns on >= md, overflowing .orders-board-segments Segmented control + stacked cards on < md."

requirements-completed: [ORDR-01, ORDR-02]

coverage:
  - id: T03-09
    description: "OrderForm (create/edit), searchable client select, DualDatePicker, Form.List line editor with garment size grid, live order-category, P04 attachment stub, and MobileActionBar sticky order-save"
    requirement: "ORDR-01"
    verification:
      - kind: e2e
        ref: "frontend/e2e/tests/p03-orders.spec.ts#E2E-03-01,E2E-03-02,E2E-03-12,E2E-03-13,E2E-03-14"
        status: pass
    human_judgment: false
  - id: T03-10
    description: "OrdersPage ResponsiveList + orders-board with status/category/overdue/q filters across all 4 viewports"
    requirement: "ORDR-02"
    verification:
      - kind: e2e
        ref: "frontend/e2e/tests/p03-orders.spec.ts#E2E-03-03,E2E-03-04,E2E-03-05"
        status: pass
    human_judgment: false
  - id: T03-11
    description: "OrderShowPage with 6-step progress stepper, AllowedActions (hold/resume/cancel + reason dialog + blockedActions), order-timeline, duplicate, and zero price leakage for Designer"
    requirement: "ORDR-02"
    verification:
      - kind: e2e
        ref: "frontend/e2e/tests/p03-orders.spec.ts#E2E-03-06,E2E-03-07,E2E-03-08,E2E-03-09,E2E-03-10,E2E-03-11"
        status: pass
    human_judgment: false

duration: 48min
completed: 2026-12-18
status: complete
---

# Phase 4 Plan 03: Wave 3 — Frontend & E2E Summary

**Bilingual Amharic/English order intake, 4-viewport list & Kanban board, dual Ethiopian/Gregorian date picker, state-machine action controls, and 14-spec Playwright verification (`E2E-03-01`..`14`) passing full `P00`–`P03` regression**

## Performance

- **Duration:** 48 min
- **Started:** 2026-12-18T06:18:32Z
- **Completed:** 2026-12-18T07:06:30Z
- **Tasks:** 3
- **Files modified:** 19 (10 created, 9 modified) + `04-VALIDATION.md` + `graphify-out/`

## Accomplishments

- **Task 1 (TDD RED → Part A GREEN):** Rebuilt the Docker test stack with Wave 2's Orders API and regenerated `frontend/src/api/schema.d.ts` (`npm run gen:api`). Authored `frontend/e2e/tests/p03-orders.spec.ts` (`E2E-03-01`..`E2E-03-14`) first, confirmed `E2E-03-09` (`@api`) passed while `E2E-03-01` failed RED on the placeholder `/orders` route, then implemented `contracts.ts`, `orders.ts`, `dataProvider.ts`, `en.json`, and `am.json` with 100% key parity (`i18n.test.ts` green, `lint` & `typecheck` clean).
- **Task 2 (Frontend UI):** Extended `MobileActionBar` (`testId`), built `StatusBadge` (15 statuses mapped strictly to `palette` from untouched `theme.ts`), `DualDatePicker` (bidirectional Gregorian `<input type="date">` + Ethiopian Year/Month/Day inputs), `AllowedActions` (server-driven `allowedActions`, `Modal`/`Drawer` reason form for `hold`/`cancel` with required validation, and disabled `blockedActions` with `action-blocked-reason`), `OrderForm` (`create`/`edit`, `Form.List` line editor, wrapping `order-line-sizes` grid, live `order-category` chip, quotation summary, P04 attachment stub, sticky `order-save` in `MobileActionBar` on `< md`), `OrdersPage` (`ResponsiveList` + `orders-board` + filters), `OrderShowPage` (6-step stepper, price-redacted lines/totals gated on `order.totalAmount !== undefined`, `order-timeline`, `order-duplicate`), and `App.tsx` (`orders` routes + `orders.create` permission guard).
- **Task 3 (4-Viewport Gate & Regression):** Resolved filter enum casing in `dataProvider.ts` and API/selector precision in `p03-orders.spec.ts`, passed all 53 `@P03` Playwright runs across `desktop`, `tablet`, `mobile`, and `small`, and passed `./scripts/verify-phase.ps1 -Phase P03` (`140/140` E2E tests across `P00`–`P03`, `96/96` backend unit tests, `4/4` Vitest unit tests, `dotnet format`, `eslint`, `tsc --noEmit`). Ticked the Exit checklist in `docs/phases/P03-orders-intake.md`, validated `04-VALIDATION.md`, and updated `graphify`.

## Task Commits

Skipped git commits per protected `main` branch guard — all Wave 3 files are verified on disk and ready for orchestrator commit:

1. **Task 1 (04-03-01): OpenAPI `schema.d.ts`, `contracts.ts`, `orders.ts`, `dataProvider.ts`, `en.json`/`am.json` & TDD `p03-orders.spec.ts`** - pending orchestrator commit
2. **Task 2 (04-03-02): `MobileActionBar`, `StatusBadge`, `DualDatePicker`, `AllowedActions`, `OrderForm`, `OrdersPage`, `OrderShowPage`, `App.tsx` & `index.css`** - pending orchestrator commit
3. **Task 3 (04-03-03): 4-viewport verification, `P03-orders-intake.md` Exit checklist & `04-VALIDATION.md`** - pending orchestrator commit

## Files Created/Modified

- `frontend/src/api/schema.d.ts` - Regenerated OpenAPI TypeScript schema with optional `[PriceField]` properties on `OrderDto`, `OrderDetailDto`, and `OrderLineDto`.
- `frontend/src/api/contracts.ts` - Added `OrderStatus`, `OrderCategory`, `OrderLineKind`, `MaterialStatus`, `PaymentTerms`, `DepositGate`, `PaymentStatus`, `OrderPriority`, `OrderLineInput`, `OrderLine`, `OrderStatusHistory`, `BlockedAction`, `Order`, `OrderDetail`, `CreateOrder`, `UpdateOrder`, `OrderActionRequest`, `OrdersPage`, and `garmentSizes`.
- `frontend/src/api/orders.ts` - Typed client for `listOrders`, `getOrder`, `createOrder`, `updateOrder`, `runOrderAction`, and `duplicateOrder`.
- `frontend/src/providers/dataProvider.ts` - Added `orders` CRUD branches in `getList`, `getOne`, `create`, and `update`, normalizing `status`/`category` filter query parameters to PascalCase.
- `frontend/src/providers/locales/en.json` & `frontend/src/providers/locales/am.json` - Added full `orders.*` and P03 `errors.*` translations with 100% recursive key parity.
- `frontend/src/components/MobileActionBar.tsx` - Added optional `testId` prop defaulting to `mobile-action-bar`.
- `frontend/src/components/StatusBadge.tsx` - 15-status pill tag styled exclusively with `palette` tokens from `theme.ts`.
- `frontend/src/components/DualDatePicker.tsx` - Bidirectional Gregorian + Ethiopian date picker with live `<DualDate>` preview.
- `frontend/src/components/AllowedActions.tsx` - Server-driven `allowedActions`, `Modal`/`Drawer` reason prompt (`hold`/`cancel`), and `blockedActions` with translated reasons.
- `frontend/src/pages/orders/OrderForm.tsx` - Responsive order intake/edit form with searchable client select, `Form.List` lines editor, garment size grid, live category tag, P04 attachment stub, and `MobileActionBar` submit button.
- `frontend/src/pages/orders/create.tsx` & `frontend/src/pages/orders/edit.tsx` - Route wrappers for `/orders/create` and `/orders/:id/edit` (PendingReview guard + `rowVersion` concurrency).
- `frontend/src/pages/orders/index.tsx` - Orders `ResponsiveList` and `orders-board` (horizontal columns on `>= md`, `<Segmented>` + stacked cards on `< md`) with `q`, `category`, `status`, and `overdue` filters.
- `frontend/src/pages/orders/show.tsx` - Order detail header, 6-step progress stepper, details, price-safe lines & quotation summary, `AllowedActions`, `order-duplicate`, and `order-timeline`.
- `frontend/src/App.tsx` - Registered `orders` resource routes and `RequirePermission` (`orders.create`) guard on create/edit.
- `frontend/src/index.css` - Added responsive layout styles for `DualDatePicker`, `OrderForm` lines/sizes grid, `AllowedActions`, and `orders-board`.
- `frontend/e2e/tests/p03-orders.spec.ts` - 14 Playwright tests (`E2E-03-01`..`E2E-03-14`) covering all 4 viewports, touch targets, zero horizontal scroll, and price redaction.
- `docs/phases/P03-orders-intake.md` - Ticked Exit checklist items after full regression passed.

## Decisions Made

- Normalized `status` and `category` query parameters in `dataProvider.ts` (`'mixed'` → `'Mixed'`, `'pendingReview'` → `'PendingReview'`) so Minimal API enum binding succeeds without altering backend endpoint signatures or OpenAPI schemas.
- Wrapped the garment size grid in `SizeGridContainer` inside AntD `Form.Item` so cross-field size-sum validation runs cleanly via `dependencies` without forwarding `value`/`onChange` props to DOM `<div>` elements.
- Connected `order-save` to `<Form id={formId}>` via `form={formId}` so `MobileActionBar` submits the form reliably when rendered outside the `<Form>` element on mobile/small viewports.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Fixed `orders` `status`/`category` query parameter casing for Minimal API enum binding**
- **Found during:** Task 3 (initial 4-viewport `@P03` E2E run — `E2E-03-13`)
- **Issue:** `dataProvider.ts` sent camelCase `category=mixed` on `GET /api/orders`, which ASP.NET Minimal API `Enum.TryParse<OrderCategory>` rejected with `400 VALIDATION_FAILED` because Minimal API query enum binding is case-sensitive.
- **Fix:** Capitalized `status` and `category` query parameter values to PascalCase inside `dataProvider.ts`'s `orders` `getList` branch.
- **Files modified:** `frontend/src/providers/dataProvider.ts`
- **Verification:** `E2E-03-03` and `E2E-03-13` passed across all 4 viewports (`desktop`, `tablet`, `mobile`, `small`).

**2. [Rule 1 - Bug] Fixed `E2E-03-03`/`E2E-03-04` API seed payload and `E2E-03-11` strict-mode locator**
- **Found during:** Task 3 (initial 4-viewport `@P03` E2E run)
- **Issue:** `createOrderViaApi` omitted required `specifications` property (`RespectRequiredConstructorParameters = true` in `Program.cs` returned 400), and `page.getByText('A4 flyer')` in `E2E-03-11` matched heading, specs, and line description simultaneously under Playwright strict mode.
- **Fix:** Included `specifications: { description: null }` in `createOrderViaApi` payloads and tightened the line description locator to `page.getByText(/^(\d+\.\s*)?A4 flyer$/)`.
- **Files modified:** `frontend/e2e/tests/p03-orders.spec.ts`
- **Verification:** Full `./scripts/verify-phase.ps1 -Phase P03` exited `0` (`53/53` `@P03` tests, `140/140` full `P00`–`P03` E2E tests).

---

**Total deviations:** 2 auto-fixed (both Rule 1)
**Impact on plan:** Necessary for Minimal API query binding and Playwright strict-mode reliability; zero scope creep.

## Issues Encountered

None beyond the two auto-fixed items above.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- `P03` is complete and verified end-to-end across all layers: `UT-03-01..27`, `VT-00/01`, `E2E-03-01..14`, and full `P00`–`P03` regression.
- Ready for Phase 5 (`P04` — Design Proofs & Client Approvals) to attach real MinIO proof uploads to the P04 stub card and add `start-design` / `upload-proof` transitions.

## Self-Check: PASSED

- All 19 Wave 3 created/modified files verified present on disk (`Checked=19 Missing=0`) and `git diff -- frontend/src/theme.ts` empty.
- TDD RED confirmed before Task 2 (`E2E-03-09` `@api` passed; `E2E-03-01` failed waiting for `orders-create`).
- `./scripts/verify-phase.ps1 -Phase P03` exited `0`:
  - `dotnet build backend/Taza.sln`: 0 warnings, 0 errors
  - `dotnet format backend/Taza.sln --verify-no-changes`: exited 0
  - `dotnet test backend/Taza.sln --no-build --filter Phase=P03`: 19/19 `Taza.Domain.Tests` + 9/9 `Taza.Application.Tests` passed
  - `npm --prefix frontend run lint`: exited 0
  - `npm --prefix frontend run typecheck`: exited 0
  - `npm --prefix frontend run test:unit`: 4/4 passed (`i18n.test.ts` + `ethiopianCalendar.test.ts`)
  - `npm --prefix frontend run test:e2e -- --grep "@P03\b"`: 53/53 passed across `desktop`, `tablet`, `mobile`, `small`
  - `dotnet test backend/Taza.sln --no-build`: 30/30 `Taza.Domain.Tests` + 66/66 `Taza.Application.Tests` = 96/96 passed
  - `npm --prefix frontend run test:e2e`: 140/140 passed across `desktop`, `tablet`, `mobile`, `small`
- `graphify update .`: rebuilt knowledge graph (2850 nodes, 7757 edges, 138 communities).

---
*Phase: 04-p03-order-intake-state-machine-core*
*Completed: 2026-12-18*
