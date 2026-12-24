---
phase: "8"
slug: "p07-samples-and-gate2"
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-21"
---

# Phase 8 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P07 - Samples and Client Sample Approval (Gate 2)`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10, `FakeTimeProvider`), Vitest (frontend utils + i18n parity), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vitest.config.ts` + `frontend/playwright.config.ts` |
| **Quick run command** | `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P07"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P07` |
| **Estimated runtime** | ~10 seconds (unit + Vitest) / ~20 minutes (Docker + full 4-viewport Playwright `P00`–`P07`) |

---

## Sampling Rate

- **After every task:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P07"` (backend tasks) or `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` (Waves 1–2) and `npm --prefix frontend run build` (Wave 3)
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P07` must exit `0`
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Spec Tasks / Test IDs Covered | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| `08-01-01` | 01 | 1 | `SMPL-01`, `SMPL-02` | `T-08-01` | `T07-01`, `T07-02`, `UT-07-01`..`04`, `UT-07-18` | `ProductionTicket` entity, `Order.SampleRevisions`, `auto-start-sample` system transition creating floor-routed tickets per line (`2F`/`6F`), `skip-sample` SM-only with reason | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P07"` | ✅ | ✅ green |
| `08-01-02` | 01 | 1 | `SMPL-01`, `SMPL-02` | `T-08-02`, `T-08-03` | `T07-04`, `T07-05`, `UT-07-05`..`13`, `UT-07-15`, `UT-07-19`..`20` | Photo-required & floor/assignment guards on `mark-sample-ready`, Gate 2 transitions (`approved`, `changesRequested` sample/design, `rejected`), AT-03 blocks on `authorize-mass-production` & premature sample actions, `Pause` requires reason | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P07|Phase=P06|Phase=P05|Phase=P04|Phase=P03|Phase=P02|Phase=P01|Phase=P00"` | ✅ | ✅ green |
| `08-02-01` | 02 | 2 | `SMPL-01`, `SMPL-02` | `T-08-04`, `T-08-05` | `T07-03`, `T07-04`, `T07-05`, `T07-06`, `UT-07-14`, `UT-07-16`, `UT-07-17` | Floor isolation (`floor=mine`), `TicketDto` zero money keys, `MaterialAllocator.IssueSampleMaterialsAsync` (Sample-stage Taza only, idempotent), `FileAuthorization.CanUpload` for floor sample photos | unit | `dotnet test backend/tests/Taza.Application.Tests --disable-build-servers -m:1 --filter "Phase=P07"` | ✅ | ✅ green |
| `08-02-02` | 02 | 2 | `SMPL-01`, `SMPL-02` | `T-08-06`, `T-08-SC` | `T07-01`..`07` | EF Core migration (`production_tickets` + sample photo/revision columns), `TicketsEndpoints` + `SampleEndpoints` + stub `authorize-mass-production` (`409`), `order-design-approved-printing/garment/mixed` seeds, FK-safe `ResetAsync`, zero new packages | build + unit + format | `dotnet build backend/Taza.sln --disable-build-servers -m:1; dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` | ✅ | ✅ green |
| `08-03-01` | 03 | 3 | `SMPL-01`, `SMPL-02` | `T-08-07`, `T-08-SC` | `VT-01-03` (parity), `E2E-07-01`..`13` (spec) | `gen:api`, `api/tickets.ts`, `en.json`/`am.json` parity, TDD E2E spec `p07-samples.spec.ts` | unit + lint + typecheck | `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` | ✅ | ✅ green |
| `08-03-02` | 03 | 3 | `SMPL-01`, `SMPL-02` | `T-08-07`, `T-08-08` | `T07-08`, `T07-09` | `/floor` queue & detail (`>=44px` buttons, `capture="environment"`, reason Modal, lead assign), Order Show Sample panel (photos, revisions, present, Gate 2 decision scope + lineIds), all 11 `data-testid`s, `theme.ts` untouched | lint + typecheck + build | `npm --prefix frontend run lint; npm --prefix frontend run typecheck; npm --prefix frontend run test:unit; npm --prefix frontend run build` | ✅ | ✅ green |
| `08-03-03` | 03 | 3 | `SMPL-01`, `SMPL-02` | `T-08-04`, `T-08-07` | `E2E-07-01`..`13` + `P00`..`P06` | 4-viewport Playwright pass (`@floor` mandatory on mobile & small), zero horizontal scroll, full regression gate | full gate | `./scripts/verify-phase.ps1 -Phase P07` | ✅ | ✅ green |

---

## Complete Traceability Matrix

### Spec Tasks (`T07-01..09`) — 9 / 9 Mapped

| Task | Description | Plan / Task |
|---|---|---|
| `T07-01` | Auto start sample on `DesignApproved` (`SampleRequired=true`) creating floor-routed `ProductionTicket` per line | `08-01` / `08-01-01`, `08-02` / `08-02-02` |
| `T07-02` | `skip-sample` (SM, reason) when `SampleRequired=false`; toggle editable until `DesignApproved` | `08-01` / `08-01-01`, `08-02` / `08-02-02` |
| `T07-03` | Tickets API (`GET /api/tickets?floor=mine&status=`, assign, status) | `08-02` / `08-02-01`, `08-02` / `08-02-02` |
| `T07-04` | `mark-sample-ready` per ticket (>=1 photo), order → `SampleReady` when all ready, Sample-stage Taza material issue | `08-01` / `08-01-02`, `08-02` / `08-02-01`, `08-02` / `08-02-02` |
| `T07-05` | `mark-sample-presented` + `log-sample-decision` (`approved`/`changesRequested(scope, lineIds)`/`rejected`) | `08-01` / `08-01-02`, `08-02` / `08-02-02` |
| `T07-06` | Ticket DTO redaction (no money fields) | `08-02` / `08-02-01` |
| `T07-07` | Seed scenarios (`order-design-approved-printing`, `garment`, `mixed`) | `08-02` / `08-02-02` |
| `T07-08` | Floor UI (`/floor` queue + detail, `>=44px` buttons, camera, pause reason, assign) | `08-03` / `08-03-01`, `08-03` / `08-03-02` |
| `T07-09` | Manager UI (Order page sample panel, photos, present, decision dialog with scope & lineIds) | `08-03` / `08-03-01`, `08-03` / `08-03-02` |

### Backend Unit Tests (`[Trait("Phase", "P07")]`) — 20 / 20 Mapped

| Test ID | Class | Method | Plan / Task |
|---|---|---|---|
| `UT-07-01` | `OrderStateMachineTests` | `DesignApproved_SampleRequired_AutoStartsSampleOnFloor2ForPrinting` | `08-01` / `08-01-01` |
| `UT-07-02` | `OrderStateMachineTests` | `DesignApproved_Garment_TicketOnFloor6` | `08-01` / `08-01-01` |
| `UT-07-03` | `OrderStateMachineTests` | `SkipSample_SampleNotRequired_BySecondManager_MovesToSampleApproved` | `08-01` / `08-01-01` |
| `UT-07-04` | `OrderStateMachineTests` | `SkipSample_WhenSampleRequired_ReturnsInvalidTransition` | `08-01` / `08-01-01` |
| `UT-07-05` | `OrderStateMachineTests` | `MarkSampleReady_WithoutPhoto_ReturnsPhotoRequired` | `08-01` / `08-01-02` |
| `UT-07-06` | `OrderStateMachineTests` | `MarkSampleReady_ByPrintLeadOnGarmentOrder_ReturnsForbidden` | `08-01` / `08-01-02` |
| `UT-07-07` | `OrderStateMachineTests` | `MarkSampleReady_ByAssignedOperator_Allowed` | `08-01` / `08-01-02` |
| `UT-07-08` | `OrderStateMachineTests` | `MarkSampleReady_ByUnassignedOperator_ReturnsForbidden` | `08-01` / `08-01-02` |
| `UT-07-09` | `OrderStateMachineTests` | `SampleDecisionApproved_MovesToSampleApproved` | `08-01` / `08-01-02` |
| `UT-07-10` | `OrderStateMachineTests` | `SampleChangesSampleScope_ReturnsToSampleInProductionWithNewTickets` | `08-01` / `08-01-02` |
| `UT-07-11` | `OrderStateMachineTests` | `SampleChangesDesignScope_ReturnsToDesignAndResetsApproval` | `08-01` / `08-01-02` |
| `UT-07-12` | `OrderStateMachineTests` | `AuthorizeMassProduction_FromAwaitingSampleApproval_ReturnsInvalidTransition` | `08-01` / `08-01-02` |
| `UT-07-13` | `OrderStateMachineTests` | `StartSampleActions_FromAwaitingDesignApproval_ReturnInvalidTransition` | `08-01` / `08-01-02` |
| `UT-07-14` | `TicketQueryTests` | `FloorRole_SeesOnlyOwnFloorTickets` | `08-02` / `08-02-01` |
| `UT-07-15` | `TicketStatusTests` | `Pause_WithoutReason_Fails` | `08-01` / `08-01-02` |
| `UT-07-16` | `TicketDtoMapperTests` | `Map_ContainsNoMoneyFields` | `08-02` / `08-02-01` |
| `UT-07-17` | `SampleMaterialIssueTests` | `MarkSampleReady_IssuesSampleStageTazaLinesOnly` | `08-02` / `08-02-01` |
| `UT-07-18` | `OrderStateMachineTests` | `DesignApproved_MixedOrder_CreatesTicketPerLineOnEachFloor` | `08-01` / `08-01-01` |
| `UT-07-19` | `OrderStateMachineTests` | `MarkSampleReady_FirstOfTwoTickets_OrderStaysSampleInProduction` | `08-01` / `08-01-02` |
| `UT-07-20` | `OrderStateMachineTests` | `MarkSampleReady_LastTicket_MovesOrderToSampleReady` | `08-01` / `08-01-02` |

### E2E Tests (`frontend/e2e/tests/p07-samples.spec.ts`) — 13 / 13 Mapped

| Test ID | Title | Tags | Plan / Task |
|---|---|---|---|
| `E2E-07-01` | `AT-05 garment design approval opens a 6th-floor ticket only` | `@P07 @floor` | `08-03` / `08-03-01`, `08-03-03` |
| `E2E-07-02` | `printing sample routed to 2nd floor` | `@P07 @floor` | `08-03` / `08-03-01`, `08-03-03` |
| `E2E-07-03` | `lead assigns operator who completes sample with photo` | `@P07 @floor` | `08-03` / `08-03-01`, `08-03-03` |
| `E2E-07-04` | `sample ready without photo is blocked` | `@P07 @floor` | `08-03` / `08-03-01`, `08-03-03` |
| `E2E-07-05` | `pause requires reason` | `@P07 @floor` | `08-03` / `08-03-01`, `08-03-03` |
| `E2E-07-06` | `manager presents sample and client approves` | `@P07` | `08-03` / `08-03-01`, `08-03-03` |
| `E2E-07-07` | `sample changes reopen a sample ticket` | `@P07` | `08-03` / `08-03-01`, `08-03-03` |
| `E2E-07-08` | `design-scope changes return to design` | `@P07` | `08-03` / `08-03-01`, `08-03-03` |
| `E2E-07-09` | `AT-03 gate blocks mass production` | `@P07 @api` | `08-03` / `08-03-01`, `08-03-03` |
| `E2E-07-10` | `second manager skips sample for repeat order` | `@P07` | `08-03` / `08-03-01`, `08-03-03` |
| `E2E-07-11` | `floor ticket shows no prices` | `@P07 @floor` | `08-03` / `08-03-01`, `08-03-03` |
| `E2E-07-12` | `floor screens fit small phones` | `@P07 @floor` | `08-03` / `08-03-01`, `08-03-03` |
| `E2E-07-13` | `mixed order opens a sample ticket on each floor` | `@P07 @floor` | `08-03` / `08-03-01`, `08-03-03` |

### Required `data-testid`s — 11 / 11 Mapped

| `data-testid` | Component |
|---|---|
| `floor-queue` | `frontend/src/pages/floor/index.tsx` |
| `ticket-card` | `frontend/src/pages/floor/index.tsx` |
| `ticket-assign` | `frontend/src/pages/floor/index.tsx` (or `TicketDetailDrawer`/page) |
| `ticket-start` | `frontend/src/pages/floor/index.tsx` |
| `ticket-pause` | `frontend/src/pages/floor/index.tsx` |
| `pause-reason` | `frontend/src/pages/floor/index.tsx` |
| `ticket-mark-ready` | `frontend/src/pages/floor/index.tsx` |
| `sample-photo-input` | `frontend/src/pages/floor/index.tsx` |
| `sample-photos` | `frontend/src/components/OrderSamplesTab.tsx` (or panel on `orders/show.tsx`) |
| `sample-revisions` | `frontend/src/components/OrderSamplesTab.tsx` |
| `decision-scope` | `frontend/src/components/OrderSamplesTab.tsx` |

---

## Exit Checklist

- [x] All `UT-07-01..20`, `E2E-07-01..13` pass on 4 viewports (`@floor` tests mandatory on mobile and small) + full `P00`–`P06` regression
- [x] `frontend/src/theme.ts` untouched
- [x] Zero new NuGet or npm packages added
