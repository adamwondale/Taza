---
phase: 10-p09-billing-payments
plan: 03
subsystem: billing-ui-e2e
tags: [frontend, react, antd, i18n, rbac, playwright, e2e, responsive]
status: complete
requires:
  - 10-02-PLAN
provides:
  - Typed frontend billing API client (frontend/src/api/billing.ts) and DTO contracts (frontend/src/api/contracts.ts)
  - Exact en.json / am.json key parity for billing, receivables, and all PAYMENT_* error codes
  - Responsive OrderBillingTab.tsx (hidden without prices.view, FM read-only, Accountant write actions, SM Authorize Credit, bottom Drawer on mobile/small)
  - ReceivablesPage (/receivables) gated by prices.view
  - Client show page Billing Summary card (client-billed, client-paid, client-outstanding, client-credit-exposure)
  - All 21 required data-testid attributes matching docs/phases/P09-billing-payments.md
  - Full 4-viewport Playwright E2E suite (frontend/e2e/tests/p09-billing.spec.ts, E2E-09-01..15)
affects:
  - Full P00-P09 regression gate (./scripts/verify-phase.ps1 -Phase P09, run by orchestrator)
tech-stack:
  added: []
  patterns:
    - ResponsiveFormSheet (Modal on >= 768px, bottom Drawer placement='bottom' height='auto' with inline footer buttons on < 768px)
    - Card action buttons rendered inside card body on < 992px to prevent horizontal overflow on 360px viewports
    - SaveChangesAsync flush inside transaction before RecalculateAndApplyReadyForDeliveryAsync in all 5 billing write handlers
    - Explicit 409 PAYMENT_IMMUTABLE response for PUT/PATCH/DELETE on /api/payments/{id}
key-files:
  created:
    - frontend/src/api/billing.ts
    - frontend/src/components/OrderBillingTab.tsx
    - frontend/src/pages/receivables/index.tsx
    - frontend/e2e/tests/p09-billing.spec.ts
  modified:
    - frontend/src/api/contracts.ts
    - frontend/src/providers/locales/en.json
    - frontend/src/providers/locales/am.json
    - frontend/src/providers/accessControl.ts
    - frontend/src/App.tsx
    - frontend/src/components/AppLayout.tsx
    - frontend/src/pages/orders/show.tsx
    - frontend/src/pages/clients/show.tsx
    - backend/src/Taza.Application/Features/Billing/BillingHandlers.cs
    - backend/src/Taza.Api/Endpoints/BillingEndpoints.cs
    - backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs
    - .planning/phases/10-p09-billing-payments/10-VALIDATION.md
decisions:
  - Moved OrderBillingTab card action buttons from Card.extra into the card body on viewports < 992px after Playwright caught a 398px layout-viewport overflow on 360x640 (small).
  - Rendered bottom Drawer Cancel/Submit footer buttons inside the scrollable drawer body (below a divider) so fields never overlap footer buttons on compact phone screens.
  - Mapped PUT/PATCH/DELETE on /api/payments/{id:guid} to return 409 PAYMENT_IMMUTABLE explicitly (previously 404 because no verb was mapped on that exact route path).
  - Deferred full P00-P09 regression gate (10-03-03) and git commit to the orchestrator as instructed.
completed: "2026-12-22"
---

# Phase 10 Plan 03: Billing UI & 4-Viewport E2E Summary

Completed the frontend billing experience (`OrderBillingTab`, `ReceivablesPage`, Client Billing Summary card, typed `billing.ts` client, `en.json`/`am.json` parity, all 21 required `data-testid`s) and full 4-viewport Playwright E2E suite (`E2E-09-01..15`), fixing real backend and responsive layout bugs surfaced by live Docker testing.

## Tasks Completed

| Task | Name | Status |
|------|------|--------|
| `10-03-01` | Billing API Client & Contracts, i18n Parity (`en.json`/`am.json`) & E2E Spec (`p09-billing.spec.ts`) | Complete (`✅ green`) |
| `10-03-02` | `OrderBillingTab.tsx`, `ReceivablesPage`, Client Balances Card & All 21 `data-testid`s | Complete (`✅ green`) |
| `10-03-03` | Full `P00`–`P09` regression gate (`./scripts/verify-phase.ps1 -Phase P09`) | Pending orchestrator |

## Deviations & Root-Cause Fixes Found During E2E

### Auto-fixed Issues

1. **[Rule 1 - Bug] `MasterDataSeedService.SeedOrderProductionCompletedUnpaidAsync` used wrong action name**
   - **Issue:** Seed threw `ORDER_INVALID_TRANSITION` calling `"auto-production-completed"` instead of `"report-production-complete"`.
   - **Fix:** Updated to `"report-production-complete"` and added explicit error assertions for `authorize-mass-production` and `report-production-complete`.
   - **File:** `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs`

2. **[Rule 1 - Bug] Billing write handlers recalculated `PaymentStatus` / `auto-ready-for-delivery` before flushing new row to Postgres**
   - **Issue:** `RecordPaymentHandler`, `ReversePaymentHandler`, `AddChequeEventHandler`, `AuthorizeCreditHandler`, and `RecordRefundDecisionHandler` called `RecalculateAndApplyReadyForDeliveryAsync` before `unitOfWork.SaveChangesAsync(ct)`, so EF Core DB queries missed the newly inserted payment/credit/event/refund row.
   - **Fix:** Flushed `await unitOfWork.SaveChangesAsync(ct);` inside the same transaction immediately before calling `RecalculateAndApplyReadyForDeliveryAsync`.
   - **File:** `backend/src/Taza.Application/Features/Billing/BillingHandlers.cs`

3. **[Rule 1 - Bug] `PATCH`/`DELETE` `/api/payments/{id}` returned `404` instead of `405`/`409 PAYMENT_IMMUTABLE`**
   - **Issue:** With no handler mapped on `/api/payments/{id:guid}`, ASP.NET Core returned `404`.
   - **Fix:** Mapped `PUT`, `PATCH`, `DELETE` on `/api/payments/{id:guid}` to return `409 PAYMENT_IMMUTABLE` via `ProblemDetailsMapper.ToResult(...)`.
   - **File:** `backend/src/Taza.Api/Endpoints/BillingEndpoints.cs`

4. **[Rule 1 - Bug] 398px horizontal overflow on `small` (360×640) viewport caused Drawer bottom shift**
   - **Issue:** Putting `Create invoice` + `Record payment` inside `<Card extra={...}>` forced a 398px row on 360px phones, causing mobile Chromium to zoom out the layout viewport to 398×706 and anchor bottom `<Drawer>` 66px below the visual viewport.
   - **Fix:** Rendered billing action buttons inside the `<Card>` body on `< 992px` and placed Drawer footer buttons inline below a divider inside the scrollable Drawer body.
   - **File:** `frontend/src/components/OrderBillingTab.tsx`

## Verification Results

- `frontend` `lint` (`eslint .`): **exit 0**
- `frontend` `typecheck` (`tsc --noEmit`): **exit 0**
- `frontend` `test:unit` (`vitest run`): **2 files passed (4 tests, including `i18n.test.ts` key parity)**
- `frontend` `build` (`tsc -b && vite build`): **exit 0**
- `git diff -- frontend/src/theme.ts`: **empty**
- New npm or NuGet packages: **none**
- Targeted Docker E2E:
  - `@P09` on `desktop`: **15/15 passed**
  - `@P09` on `tablet`: **13/13 passed**
  - `@P09` on `mobile`: **13/13 passed**
  - `@P09` on `small`: **13/13 passed**
  - `E2E-04-08` (real deposit policy before design): **4/4 viewports passed**
  - `E2E-08-02` (real deposit/material gate before mass production): **4/4 viewports passed**

## Notes

- Zero new npm or NuGet packages added.
- `frontend/src/theme.ts` completely untouched.
- No git commit created (deferred to orchestrator after full regression gate).
- Backend unit tests were not re-run in this agent after the 3 surgical backend fixes above; orchestrator's `./scripts/verify-phase.ps1 -Phase P09` will run all backend + frontend + E2E checks.
