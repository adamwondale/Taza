---
phase: "4"
slug: "p03-order-intake-state-machine-core"
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-18"
---

# Phase 4 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P03 - Order Intake & State Machine Core`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10, `FakeTimeProvider`), Vitest (frontend utils + i18n parity), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vitest.config.ts` + `frontend/playwright.config.ts` |
| **Quick run command** | `dotnet test backend/Taza.sln --filter "Phase=P03"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P03` |
| **Estimated runtime** | ~10 seconds (unit + Vitest) / ~120 seconds (Docker + 4-viewport Playwright) |

---

## Sampling Rate

- **After every task commit:** Run `dotnet test backend/Taza.sln --filter "Phase=P03"` (backend tasks) or `npm --prefix frontend run test:unit && npm --prefix frontend run lint && npm --prefix frontend run typecheck` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln && dotnet format backend/Taza.sln --verify-no-changes` (Waves 1–2) and `npm --prefix frontend run build` (Wave 3)
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P03` (`UT-03-01..27`, Vitest, `E2E-03-01..14` on all 4 viewports + `P00`–`P02` regression) must exit `0`
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Test IDs Covered | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| `04-01-01` | 01 | 1 | `ORDR-01` | `T-04-01` | `UT-03-01`, `UT-03-02`, `UT-03-25` | `Order.Create` initializes defaults, writes initial `create` history row, and derives `OrderCategory` (`Printing`/`Garment`/`Mixed`) from lines | unit | `dotnet test backend/Taza.sln --filter "FullyQualifiedName~OrderTests"` | ✅ | ✅ green |
| `04-01-02` | 01 | 1 | `ORDR-01`, `ORDR-02` | `T-04-01` | `UT-03-03`..`06`, `UT-03-23`, `UT-03-24` | `MidpointRounding.AwayFromZero` quotation totals, `Discount <= Subtotal` guard, `Order.Update` `ORDER_LOCKED` check, and `IsOverdue(today)` | unit | `dotnet test backend/Taza.sln --filter "FullyQualifiedName~QuotationTests\|FullyQualifiedName~OverdueTests"` | ✅ | ✅ green |
| `04-01-03` | 01 | 1 | `ORDR-02` | `T-04-02` | `UT-03-11`..`19`, `UT-03-27` | `OrderStateMachine.Apply` & `Actions` scoped to `{hold, resume, cancel}`, `AUTH_FORBIDDEN` for FM cancel, `ORDER_REASON_REQUIRED` input-only, P01 `Transitions` intact | unit | `dotnet test backend/Taza.sln --filter "Phase=P03\|Phase=P02\|Phase=P01\|Phase=P00" && dotnet format backend/Taza.sln --verify-no-changes` | ✅ | ✅ green |
| `04-02-01` | 02 | 2 | `ORDR-01`, `ORDR-02` | `T-04-03` | `UT-03-07`..`10`, `UT-03-20`..`22`, `UT-03-26` | `CreateOrderValidator` (`TimeProvider` deadline, qty, deposit %, garment size sum, non-Service-only), `TZ-YYYY-NNNNN` formatting, `ConcurrencyConflictException`, `ActorName` DTO, and `[PriceField]` JSON omission for `Designer` | unit | `dotnet test backend/Taza.sln --filter "FullyQualifiedName~CreateOrderValidatorTests\|FullyQualifiedName~OrderNumberGeneratorTests\|FullyQualifiedName~OrderDtoMapperTests"` | ✅ | ✅ green |
| `04-02-02` | 02 | 2 | `ORDR-01`, `ORDR-02` | `T-04-04`, `T-04-05` | `T03-03`, `T03-05`, `T03-07`, `T03-08` | `TazaDbContext` `jsonb` `ValueComparer` mappings + `ConcurrencyConflictException` translation, `P03_OrdersIntake` migration, `PostgresOrderYearSequence` bounded DDL, `GetUserNamesAsync`, `order-pending-printing` seed, and `ResetAsync` `order_no_seq_*` cleanup | build + unit | `dotnet build backend/Taza.sln && dotnet test backend/Taza.sln --no-build --filter "Phase=P03\|Phase=P02\|Phase=P01\|Phase=P00"` | ✅ | ✅ green |
| `04-02-03` | 02 | 2 | `ORDR-01`, `ORDR-02` | `T-04-05` | `UT-03-01`..`27`, `T03-05` | `OrdersEndpoints` & `OrderHandlers` belt-and-suspenders RBAC, `RowVersion` -> `409 CONCURRENCY_CONFLICT`, `ActorName` hydration, `duplicate` endpoint, and all 27 unit tests + regression | unit + format | `dotnet test backend/Taza.sln --filter "Phase=P03" && dotnet test backend/Taza.sln --no-build && dotnet format backend/Taza.sln --verify-no-changes` | ✅ | ✅ green |
| `04-03-01` | 03 | 3 | `ORDR-01`, `ORDR-02` | `T-04-06` | `VT-01-03` (parity), `E2E-03-01`..`14` (RED) | Regenerated `schema.d.ts` optional price fields, `orders.ts`, `dataProvider.ts`, 100% `en.json`/`am.json` key parity, ESLint `no-literal-string`, and TDD E2E spec scaffold | unit + lint + typecheck | `npm --prefix frontend run test:unit && npm --prefix frontend run lint && npm --prefix frontend run typecheck` | ✅ | ✅ green |
| `04-03-02` | 03 | 3 | `ORDR-01`, `ORDR-02` | `T-04-06`, `T-04-07` | `T03-09`, `T03-10`, `T03-11` | `MobileActionBar` `testId`, `StatusBadge` (`palette.card`), `DualDatePicker`, `AllowedActions`, `OrderForm` (`order-save` inline `>= md` + `MobileActionBar` `< md`), `OrdersPage`, `OrderShowPage` (no `order-total` for `Designer`), `orders.create` route guard, `theme.ts` untouched | lint + typecheck + build | `npm --prefix frontend run lint && npm --prefix frontend run typecheck && npm --prefix frontend run test:unit && npm --prefix frontend run build` | ✅ | ✅ green |
| `04-03-03` | 03 | 3 | `ORDR-01`, `ORDR-02` | `T-04-06`, `T-04-07` | `E2E-03-01`..`14` + `P00`..`P02` | Full 4-viewport (`desktop`, `tablet`, `mobile`, `small`) Playwright verification, zero horizontal scroll, `order-save` >= 44x44 px on `small`, and full regression gate | full gate | `./scripts/verify-phase.ps1 -Phase P03` | ✅ | ✅ green |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Complete Test ID Coverage Matrix

### Backend Unit Tests (`[Trait("Phase", "P03")]`) — 27 / 27 Mapped

| Test ID | Class | Method | Plan / Task | Automated Filter |
|---|---|---|---|---|
| `UT-03-01` | `OrderTests` | `Create_ValidInput_StartsPendingReviewWithDefaults` | `04-01` / `04-01-01` | `FullyQualifiedName~OrderTests` |
| `UT-03-02` | `OrderTests` | `Create_WritesInitialHistoryRow` | `04-01` / `04-01-01` | `FullyQualifiedName~OrderTests` |
| `UT-03-03` | `QuotationTests` | `LineTotal_IsQuantityTimesUnitPrice` | `04-01` / `04-01-02` | `FullyQualifiedName~QuotationTests` |
| `UT-03-04` | `QuotationTests` | `LineTotal_RoundsHalfAwayFromZero` | `04-01` / `04-01-02` | `FullyQualifiedName~QuotationTests` |
| `UT-03-05` | `QuotationTests` | `Total_IsSubtotalMinusDiscount` | `04-01` / `04-01-02` | `FullyQualifiedName~QuotationTests` |
| `UT-03-06` | `QuotationTests` | `Discount_GreaterThanSubtotal_Fails` | `04-01` / `04-01-02` | `FullyQualifiedName~QuotationTests` |
| `UT-03-07` | `CreateOrderValidatorTests` | `Deadline_InPast_Fails` | `04-02` / `04-02-01` | `FullyQualifiedName~CreateOrderValidatorTests` |
| `UT-03-08` | `CreateOrderValidatorTests` | `LineQuantity_Zero_Fails` | `04-02` / `04-02-01` | `FullyQualifiedName~CreateOrderValidatorTests` |
| `UT-03-09` | `CreateOrderValidatorTests` | `DepositPercent_Outside1To100_FailsWhenTermsDeposit` | `04-02` / `04-02-01` | `FullyQualifiedName~CreateOrderValidatorTests` |
| `UT-03-10` | `CreateOrderValidatorTests` | `GarmentLineSizeBreakdown_MustSumToLineQuantity` | `04-02` / `04-02-01` | `FullyQualifiedName~CreateOrderValidatorTests` |
| `UT-03-11` | `OrderStateMachineTests` | `Hold_FromPendingReview_StoresPreviousStatus` | `04-01` / `04-01-03` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-03-12` | `OrderStateMachineTests` | `Hold_WithoutReason_ReturnsReasonRequired` | `04-01` / `04-01-03` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-03-13` | `OrderStateMachineTests` | `Resume_FromOnHold_ReturnsToPreviousStatus` | `04-01` / `04-01-03` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-03-14` | `OrderStateMachineTests` | `Resume_WhenNotOnHold_ReturnsInvalidTransition` | `04-01` / `04-01-03` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-03-15` | `OrderStateMachineTests` | `Cancel_BySecondManager_MovesToCancelled` | `04-01` / `04-01-03` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-03-16` | `OrderStateMachineTests` | `Cancel_ByFirstManager_ReturnsForbidden` | `04-01` / `04-01-03` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-03-17` | `OrderStateMachineTests` | `AnyAction_OnCancelledOrder_ReturnsInvalidTransition` | `04-01` / `04-01-03` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-03-18` | `OrderStateMachineTests` | `AllowedActions_ForFirstManagerOnPendingReview_IsHoldOnly` | `04-01` / `04-01-03` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-03-19` | `OrderStateMachineTests` | `AllowedActions_ForPrintOperator_IsEmpty` | `04-01` / `04-01-03` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-03-20` | `OrderNumberGeneratorTests` | `Next_FormatsYearAndFiveDigitSequence` | `04-02` / `04-02-01` | `FullyQualifiedName~OrderNumberGeneratorTests` |
| `UT-03-21` | `OrderDtoMapperTests` | `Map_ForDesigner_OmitsAllMoneyFields` | `04-02` / `04-02-01` | `FullyQualifiedName~OrderDtoMapperTests` |
| `UT-03-22` | `OrderDtoMapperTests` | `Map_ForAccountant_IncludesMoneyFields` | `04-02` / `04-02-01` | `FullyQualifiedName~OrderDtoMapperTests` |
| `UT-03-23` | `OverdueTests` | `IsOverdue_DeadlinePassedAndOpen_True` | `04-01` / `04-01-02` | `FullyQualifiedName~OverdueTests` |
| `UT-03-24` | `OverdueTests` | `IsOverdue_Cancelled_False` | `04-01` / `04-01-02` | `FullyQualifiedName~OverdueTests` |
| `UT-03-25` | `OrderTests` | `Category_DerivedFromLines` | `04-01` / `04-01-01` | `FullyQualifiedName~OrderTests` |
| `UT-03-26` | `CreateOrderValidatorTests` | `ServiceLinesOnly_Fails` | `04-02` / `04-02-01` | `FullyQualifiedName~CreateOrderValidatorTests` |
| `UT-03-27` | `OrderStateMachineTests` | `Actions_ReturnsAllowedAndBlockedLists` | `04-01` / `04-01-03` | `FullyQualifiedName~OrderStateMachineTests` |

### Playwright E2E Tests (`frontend/e2e/tests/p03-orders.spec.ts`) — 14 / 14 Mapped

| Test ID | Spec Title & Tags | Viewports | Automated Command |
|---|---|---|---|
| `E2E-03-01` | `E2E-03-01 manager creates a printing order with quotation @P03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-01"` |
| `E2E-03-02` | `E2E-03-02 garment line requires size breakdown summing to its quantity @P03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-02"` |
| `E2E-03-03` | `E2E-03-03 order list filters by category and status @P03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-03"` |
| `E2E-03-04` | `E2E-03-04 overdue orders are highlighted @P03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-04"` |
| `E2E-03-05` | `E2E-03-05 board view groups orders by status @P03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-05"` |
| `E2E-03-06` | `E2E-03-06 manager puts order on hold and resumes @P03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-06"` |
| `E2E-03-07` | `E2E-03-07 hold without reason is blocked @P03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-07"` |
| `E2E-03-08` | `E2E-03-08 first manager has no cancel button; second manager cancels @P03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-08"` |
| `E2E-03-09` | `E2E-03-09 api rejects resume on non-held order @P03 @api` | desktop | `npx --prefix frontend playwright test --grep "E2E-03-09"` |
| `E2E-03-10` | `E2E-03-10 designer sees order without prices @P03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-10"` |
| `E2E-03-11` | `E2E-03-11 re-order duplicates specifications @P03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-11"` |
| `E2E-03-12` | `E2E-03-12 order form is single column and save bar sticky on small screens @P03 @floor` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-12"` |
| `E2E-03-13` | `E2E-03-13 mixed order with print, garment and service lines @P03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-13"` |
| `E2E-03-14` | `E2E-03-14 order lines editor works on small phones @P03 @floor` | all 4 | `npx --prefix frontend playwright test --grep "E2E-03-14"` |

---

## Wave 0 Requirements

- [x] `backend/tests/Taza.Domain.Tests/Orders/OrderTests.cs` (`UT-03-01`, `UT-03-02`, `UT-03-25`)
- [x] `backend/tests/Taza.Domain.Tests/Orders/QuotationTests.cs` (`UT-03-03`..`UT-03-06`)
- [x] `backend/tests/Taza.Domain.Tests/Orders/OverdueTests.cs` (`UT-03-23`, `UT-03-24`)
- [x] `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineTests.cs` (`UT-03-11`..`UT-03-19`, `UT-03-27`)
- [x] `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` (`FakeOrderYearSequence`, `FakeOrderNumberGenerator`, `FakeOrderRepository`, `OrderBuilder`)
- [x] `backend/tests/Taza.Application.Tests/Features/Orders/CreateOrderValidatorTests.cs` (`UT-03-07`..`UT-03-10`, `UT-03-26`)
- [x] `backend/tests/Taza.Application.Tests/Features/Orders/OrderNumberGeneratorTests.cs` (`UT-03-20`)
- [x] `backend/tests/Taza.Application.Tests/Features/Orders/OrderDtoMapperTests.cs` (`UT-03-21`, `UT-03-22`)
- [x] `frontend/e2e/tests/p03-orders.spec.ts` (`E2E-03-01`..`E2E-03-14`)

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Visual Amharic Ge'ez rendering & tactile ergonomics of `DualDatePicker` and `orders-board` on `360x640` | `ORDR-01`, `ORDR-02` | Automated tests verify DOM strings, `>= 44px` bounding box, and zero horizontal overflow, not visual typography balance | Switch to Amharic (`am`), open `/orders`, `/orders/create`, and `/orders/:id` at `360x640` and inspect `StatusBadge`, `DualDatePicker`, and `orders-board` segmented pills |

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify and TDD Wave 0 test files defined
- [x] Sampling continuity: every task ends with an automated verify command
- [x] All 27 backend unit tests (`UT-03-01`..`27`) and 14 E2E tests (`E2E-03-01`..`14`) mapped explicitly
- [x] No watch-mode flags
- [x] Feedback latency < 15s for unit/Vitest checks
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** validated — Waves 1–3 complete, `./scripts/verify-phase.ps1 -Phase P03` exited 0 (28 P03 unit executions, 96 total backend unit tests, 4 Vitest unit tests, 53 P03 Playwright tests, 140 full P00–P03 Playwright tests across 4 viewports)
