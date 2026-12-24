---
phase: "9"
slug: "p08-mass-production"
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-22"
---

# Phase 9 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P08 - Mass Production`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10, `FakeTimeProvider`), Vitest (frontend utils + i18n parity), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vitest.config.ts` + `frontend/playwright.config.ts` |
| **Quick run command** | `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P08"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P08` |
| **Estimated runtime** | ~10 seconds (unit + Vitest) / ~30 minutes (Docker + full 4-viewport Playwright `P00`–`P08`) |

---

## Sampling Rate

- **After every task:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P08"` (backend tasks) or `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` (Waves 1–2) and `npm --prefix frontend run build` (Wave 3)
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P08` must exit `0`
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Spec Tasks / Test IDs Covered | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| `09-01-01` | 01 | 1 | `PROD-01`, `PROD-02` | `T-09-01` | `T08-01`, `T08-04`, `UT-08-01`..`06`, `UT-08-12`..`14`, `UT-08-19`..`22` | `authorize-mass-production` SM-only + `MaterialStatus` + `IDepositPolicy` guards, blocked action metadata, `report-production-complete` target guard + SM override with reason, mixed-order mass ticket events | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P08"` | ✅ | ✅ green |
| `09-01-02` | 01 | 1 | `PROD-01`, `PROD-02` | `T-09-02` | `T08-03`, `UT-08-09`..`11` | `ProductionTicket.CreateMass`/`MarkComplete`, `ProductionOutput` entity, non-negative validation, cumulative & per-size garment progress, `MaterialRequirement.ApplyReturnedQty` | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P08|Phase=P07|Phase=P06|Phase=P05|Phase=P04|Phase=P03|Phase=P02|Phase=P01|Phase=P00"` | ✅ | ✅ green |
| `09-02-01` | 02 | 2 | `PROD-01`, `PROD-02` | `T-09-03`, `T-09-04` | `T08-01`, `T08-02`, `T08-04`..`06`, `UT-08-07`..`08`, `UT-08-15`..`18` | Atomic `authorize-mass-production` converting reservations → `Issue` (failing issue rolls back status, `UT-08-18`), client-material zero movements, `extraIssued[]`/`returned[]` + usage net (`issued - returned`), `ProductionCompleted` notifying SM+FM+Accountant | unit | `dotnet test backend/tests/Taza.Application.Tests --disable-build-servers -m:1 --filter "Phase=P08"` | ✅ | ✅ green |
| `09-02-02` | 02 | 2 | `PROD-01`, `PROD-02` | `T-09-05`, `T-09-SC` | `T08-01`..`07` | `P08_MassProduction` migration (`production_outputs`, `production_tickets` updates), `IOrderRepository.LockByIdAsync` (`SELECT ... FOR UPDATE`), replace P07 stub `authorize-mass-production`, `authorization-preview`, `POST /api/tickets/{id}/outputs`, `report-production-complete`, `GET /api/orders/{id}/materials/usage`, `order-sample-approved-ready/mixed` seeds, FK-safe `ResetAsync`, zero new packages | build + unit + format | `dotnet build backend/Taza.sln --disable-build-servers -m:1; dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` | ✅ | ✅ green |
| `09-03-01` | 03 | 3 | `PROD-01`, `PROD-02` | `T-09-06`, `T-09-SC` | `VT-01-03` (parity), `E2E-08-01`..`10` (spec) | API client types, `en.json`/`am.json` parity (incl. `ORDER_MATERIALS_NOT_READY`, `ORDER_TARGET_NOT_REACHED`), TDD E2E spec `p08-mass-production.spec.ts` | unit + lint + typecheck | `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` | ✅ | ✅ green |
| `09-03-02` | 03 | 3 | `PROD-01`, `PROD-02` | `T-09-06`, `T-09-07` | `T08-08` | `ready-to-authorize` dashboard widget, `authorize-preview` + `authorize-confirm` modal, floor output entry (`inputMode="numeric"`, per-size grid, `>=44px`), `ticket-progress`, `ticket-complete` modal (`complete-extra`, `complete-return`, `override-reason`), `usage-panel`, all 13 `data-testid`s, `theme.ts` untouched | lint + typecheck + build | `npm --prefix frontend run lint; npm --prefix frontend run typecheck; npm --prefix frontend run test:unit; npm --prefix frontend run build` | ✅ | ✅ green |
| `09-03-03` | 03 | 3 | `PROD-01`, `PROD-02` | `T-09-04`, `T-09-06` | `E2E-08-01`..`10` + `P00`..`P07` | 4-viewport Playwright pass (`@floor` mandatory on mobile & small), zero horizontal scroll, full regression gate | full gate | `./scripts/verify-phase.ps1 -Phase P08` | ✅ | ✅ green |

---

## Complete Traceability Matrix

### Spec Tasks (`T08-01..08`) — 8 / 8 Mapped

| Task | Description | Plan / Task |
|---|---|---|
| `T08-01` | `authorize-mass-production` (SM, guards, convert Production-stage reservations → `Issue`, create `Mass` tickets per line) | `09-01` / `09-01-01`, `09-02` / `09-02-01`, `09-02` / `09-02-02` |
| `T08-02` | `GET /api/orders/{id}/authorization-preview` | `09-02` / `09-02-02` |
| `T08-03` | `POST /api/tickets/{id}/outputs` (cumulative & per-size progress) | `09-01` / `09-01-02`, `09-02` / `09-02-02` |
| `T08-04` | `report-production-complete {ticketId}` (lead/SM, override with reason, `extraIssued[]`/`returned[]`, order row lock) | `09-01` / `09-01-01`, `09-02` / `09-02-01`, `09-02` / `09-02-02` |
| `T08-05` | `GET /api/orders/{id}/materials/usage` (planned, issued, returned, net) | `09-02` / `09-02-01`, `09-02` / `09-02-02` |
| `T08-06` | `ProductionCompleted` alert to SM, FM, Accountant | `09-02` / `09-02-01`, `09-02` / `09-02-02` |
| `T08-07` | Seed `order-sample-approved-ready`, `order-sample-approved-mixed` | `09-02` / `09-02-02` |
| `T08-08` | UI (`ready-to-authorize`, authorize preview modal, floor output entry, progress bar, complete modal, `usage-panel`) | `09-03` / `09-03-01`, `09-03` / `09-03-02` |

### Backend Unit Tests (`[Trait("Phase", "P08")]`) — 22 / 22 Mapped

| Test ID | Class | Method | Plan / Task |
|---|---|---|---|
| `UT-08-01` | `OrderStateMachineTests` | `Authorize_MaterialsReady_MovesToMassProductionActive` | `09-01` / `09-01-01` |
| `UT-08-02` | `OrderStateMachineTests` | `Authorize_MaterialsShortage_ReturnsMaterialsNotReady` | `09-01` / `09-01-01` |
| `UT-08-03` | `OrderStateMachineTests` | `Authorize_MaterialsNotDefined_ReturnsMaterialsNotReady` | `09-01` / `09-01-01` |
| `UT-08-04` | `OrderStateMachineTests` | `Authorize_External_Allowed` | `09-01` / `09-01-01` |
| `UT-08-05` | `OrderStateMachineTests` | `Authorize_DepositBeforeProductionNotPaid_ReturnsDepositNotReceived` | `09-01` / `09-01-01` |
| `UT-08-06` | `OrderStateMachineTests` | `Authorize_ByFirstManager_ReturnsForbidden` | `09-01` / `09-01-01` |
| `UT-08-07` | `MassProductionIssueTests` | `Authorize_ConvertsReservationsToIssue` | `09-02` / `09-02-01` |
| `UT-08-08` | `MassProductionIssueTests` | `Authorize_ClientMaterialOrder_PostsNoMovements` | `09-02` / `09-02-01` |
| `UT-08-09` | `ProductionOutputTests` | `Outputs_AccumulateGoodQuantity` | `09-01` / `09-01-02` |
| `UT-08-10` | `ProductionOutputTests` | `Output_NegativeQuantity_Fails` | `09-01` / `09-01-02` |
| `UT-08-11` | `ProductionOutputTests` | `GarmentOutput_PerSizeProgress` | `09-01` / `09-01-02` |
| `UT-08-12` | `OrderStateMachineTests` | `Complete_GoodReachesTarget_ByLead_MovesToProductionCompleted` | `09-01` / `09-01-01` |
| `UT-08-13` | `OrderStateMachineTests` | `Complete_BelowTarget_ByLead_ReturnsTargetNotReached` | `09-01` / `09-01-01` |
| `UT-08-14` | `OrderStateMachineTests` | `Complete_BelowTarget_BySecondManagerWithReason_Allowed` | `09-01` / `09-01-01` |
| `UT-08-15` | `CompletionMaterialTests` | `Complete_WithExtraAndReturn_PostsIssueAndReturn` | `09-02` / `09-02-01` |
| `UT-08-16` | `CompletionMaterialTests` | `Usage_NetUsedIsIssuedMinusReturned` | `09-02` / `09-02-01` |
| `UT-08-17` | `CompletionNotificationTests` | `Complete_NotifiesSecondManagerFirstManagerAccountant` | `09-02` / `09-02-01` |
| `UT-08-18` | `MassProductionIssueTests` | `Authorize_IssueFails_StatusUnchanged` | `09-02` / `09-02-01` |
| `UT-08-19` | `OrderStateMachineTests` | `Authorize_MixedOrder_CreatesMassTicketPerLine` | `09-01` / `09-01-01` |
| `UT-08-20` | `OrderStateMachineTests` | `CompleteFirstOfTwoTickets_OrderStaysMassProductionActive` | `09-01` / `09-01-01` |
| `UT-08-21` | `OrderStateMachineTests` | `CompleteLastTicket_MovesOrderToProductionCompleted` | `09-01` / `09-01-01` |
| `UT-08-22` | `OrderStateMachineTests` | `Actions_MaterialsShortage_ReportsAuthorizeBlocked` | `09-01` / `09-01-01` |

### E2E Tests (`frontend/e2e/tests/p08-mass-production.spec.ts`) — 10 / 10 Mapped

| Test ID | Title | Tags | Plan / Task |
|---|---|---|---|
| `E2E-08-01` | `AT-06 authorization deducts reserved stock` | `@P08` | `09-03` / `09-03-01`, `09-03-03` |
| `E2E-08-02` | `shortage blocks authorization with message` | `@P08` | `09-03` / `09-03-01`, `09-03-03` |
| `E2E-08-03` | `AT-07 client material order leaves stock untouched` | `@P08` | `09-03` / `09-03-01`, `09-03-03` |
| `E2E-08-04` | `AT-08 floor logs output and completes` | `@P08 @floor` | `09-03` / `09-03-01`, `09-03-03` |
| `E2E-08-05` | `completion below target needs supervisor override` | `@P08 @floor` | `09-03` / `09-03-01`, `09-03-03` |
| `E2E-08-06` | `extra usage and returns update stock and usage report` | `@P08` | `09-03` / `09-03-01`, `09-03-03` |
| `E2E-08-07` | `garment output tracked per size` | `@P08 @floor` | `09-03` / `09-03-01`, `09-03-03` |
| `E2E-08-08` | `first manager cannot authorize` | `@P08 @api` | `09-03` / `09-03-01`, `09-03-03` |
| `E2E-08-09` | `output entry usable on small phones` | `@P08 @floor` | `09-03` / `09-03-01`, `09-03-03` |
| `E2E-08-10` | `mixed order completes only when both floors finish` | `@P08 @floor` | `09-03` / `09-03-01`, `09-03-03` |

### Required `data-testid`s — 13 / 13 Mapped

`ready-to-authorize`, `authorize-preview`, `authorize-confirm`, `output-good`, `output-waste`, `output-size-<size>`, `output-submit`, `ticket-progress`, `ticket-complete`, `complete-extra`, `complete-return`, `override-reason`, `usage-panel`.

---

## Exit Checklist

- [x] All `UT-08-01..22`, `E2E-08-01..10` pass on 4 viewports + full `P00`–`P07` regression
- [x] Authorization is atomic (`UT-08-18 Authorize_IssueFails_StatusUnchanged`)
- [x] Ticket-level order completion is atomic (order row locked with `SELECT ... FOR UPDATE`)
- [x] `frontend/src/theme.ts` untouched
- [x] Zero new NuGet or npm packages added
