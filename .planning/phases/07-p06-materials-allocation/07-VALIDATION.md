---
phase: "7"
slug: "p06-materials-allocation"
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-19"
---

# Phase 7 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P06 - Materials and Stock Allocation`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10, `FakeTimeProvider`), Vitest (frontend utils + i18n parity), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vitest.config.ts` + `frontend/playwright.config.ts` |
| **Quick run command** | `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P06"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P06` |
| **Concurrency stress command** | `npx --prefix frontend playwright test e2e/tests/p06-materials.spec.ts -g "E2E-06-08" --repeat-each=10` |
| **Estimated runtime** | ~10 seconds (unit + Vitest) / ~180 seconds (Docker + 4-viewport Playwright + repeat-10) |

---

## Sampling Rate

- **After every task:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P06"` (backend tasks) or `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` (Waves 1–2) and `npm --prefix frontend run build` (Wave 3)
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P06` AND `E2E-06-08 --repeat-each=10` must exit `0`
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Spec Tasks / Test IDs Covered | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| `07-01-01` | 01 | 1 | `MATL-01`, `MATL-02` | `T-07-01` | `T06-01`, `T06-03`, `UT-06-01`..`05` | `MaterialSource`/`MaterialStage`, `MaterialRequirement` invariants, `ClientMaterialReceipt`, exact SRS §4.3 `MaterialStatusCalculator` | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "FullyQualifiedName~MaterialStatusTests"` | ✅ | ✅ green |
| `07-01-02` | 01 | 1 | `MATL-01`, `MATL-02` | `T-07-02` | `T06-01`, `UT-06-16` | `Order.CanEditMaterials()` lock guard, `Order.SetMaterialStatus(...)`, cumulative client receipt equality check | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P06|Phase=P05|Phase=P04|Phase=P03|Phase=P02|Phase=P01|Phase=P00"` | ✅ | ✅ green |
| `07-02-01` | 02 | 2 | `MATL-01`, `MATL-02` | `T-07-03`, `T-07-04`, `T-07-05`, `T-07-06`, `T-07-07` | `T06-02`, `T06-04`, `T06-05`, `T06-06`, `T06-07`, `UT-06-06`..`15` | Deadlock-free sorted `(ItemId, LocationId)` lock order, Release-before-Reserve deltas, SM+FM shortage notifications, `StockIn` auto-complete (`Deadline ASC`), cancel release, `AUTH_FORBIDDEN` & `ORDER_LOCKED` | unit | `dotnet test backend/tests/Taza.Application.Tests --disable-build-servers -m:1 --filter "Phase=P06"` | ✅ | ✅ green |
| `07-02-02` | 02 | 2 | `MATL-01`, `MATL-02` | `T-07-03`, `T-07-04`, `T-07-06`, `T-07-SC` | `T06-04`, `T06-05`, `T06-06`, `T06-07` | `P06_MaterialsAllocation` migration, `GetManagerRecipientIdsAsync`, `order-pending-garment` seed, FK-safe `ResetAsync`, `/api/orders/{id}/materials` endpoints, zero new packages | build + unit + format | `dotnet build backend/Taza.sln --disable-build-servers -m:1; dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` | ✅ | ✅ green |
| `07-03-01` | 03 | 3 | `MATL-01`, `MATL-02` | `T-07-08`, `T-07-09`, `T-07-SC` | `VT-01-03` (parity), `E2E-06-01`..`09` (spec) | `gen:api`, `api/materials.ts`, `en.json`/`am.json` parity, TDD E2E spec `p06-materials.spec.ts` | unit + lint + typecheck | `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` | ✅ | ✅ green |
| `07-03-02` | 03 | 3 | `MATL-01`, `MATL-02` | `T-07-08`, `T-07-09`, `T-07-10` | `T06-08` | `OrderShowPage` `<Tabs>` (Overview + Materials), `OrderMaterialsTab.tsx` (responsive Cards + `<Progress>` bars on `<992px`, FM read-only, all 7 `data-testid`s, `theme.ts` untouched) | lint + typecheck + build | `npm --prefix frontend run lint; npm --prefix frontend run typecheck; npm --prefix frontend run test:unit; npm --prefix frontend run build` | ✅ | ✅ green |
| `07-03-03` | 03 | 3 | `MATL-01`, `MATL-02` | `T-07-04`, `T-07-07`, `T-07-08` | `E2E-06-01`..`09` + `P00`..`P05` + `--repeat-each=10` | 4-viewport Playwright pass, zero horizontal scroll, `E2E-06-08` 10/10 concurrency pass, full regression gate | full gate | `./scripts/verify-phase.ps1 -Phase P06; npm --prefix frontend run test:e2e -- e2e/tests/p06-materials.spec.ts --grep "E2E-06-08" --repeat-each=10` | ✅ | ✅ green |

---

## Complete Traceability Matrix

### Spec Tasks (`T06-01..08`) — 8 / 8 Mapped

| Task | Description | Plan / Task |
|---|---|---|
| `T06-01` | `MaterialRequirement` entity + editable until mass production authorized (`ORDER_LOCKED`) | `07-01` / `07-01-01`, `07-01` / `07-01-02`, `07-02` / `07-02-01` |
| `T06-02` | `MaterialAllocator.Allocate(order)` (`STORE_2F` / `STORE_6F`, Reserve/Release deltas, recompute status) | `07-02` / `07-02-01`, `07-02` / `07-02-02` |
| `T06-03` | `MaterialStatus` rules (exact SRS §4.3 precedence) | `07-01` / `07-01-01` |
| `T06-04` | Materials API (`GET/PUT /api/orders/{id}/materials`, `POST /api/orders/{id}/materials/{lineId}/receipts`) | `07-02` / `07-02-01`, `07-02` / `07-02-02` |
| `T06-05` | Shortage alert notifying SM and FM with item and missing quantity | `07-02` / `07-02-01`, `07-02` / `07-02-02` |
| `T06-06` | Auto-complete reservations after any `StockIn`, oldest deadline first (FR-MAT-04) | `07-02` / `07-02-01` |
| `T06-07` | Release all open reservations on order cancel | `07-02` / `07-02-01` |
| `T06-08` | UI Materials tab on order (editable lines, status chip, progress bars, client receipt dialog, FM read-only) | `07-03` / `07-03-01`, `07-03` / `07-03-02` |

### Backend Unit Tests (`[Trait("Phase", "P06")]`) — 16 / 16 Mapped

| Test ID | Class | Method | Plan / Task | Automated Filter |
|---|---|---|---|---|
| `UT-06-01` | `MaterialStatusTests` | `NoLines_IsNotDefined` | `07-01` / `07-01-01` | `FullyQualifiedName~MaterialStatusTests` |
| `UT-06-02` | `MaterialStatusTests` | `AllClientLinesReceived_IsExternal` | `07-01` / `07-01-01` | `FullyQualifiedName~MaterialStatusTests` |
| `UT-06-03` | `MaterialStatusTests` | `ClientLineNotReceived_IsAwaitingClientMaterial` | `07-01` / `07-01-01` | `FullyQualifiedName~MaterialStatusTests` |
| `UT-06-04` | `MaterialStatusTests` | `TazaLineShort_IsShortage_EvenIfClientMissing` | `07-01` / `07-01-01` | `FullyQualifiedName~MaterialStatusTests` |
| `UT-06-05` | `MaterialStatusTests` | `AllTazaReservedAndClientReceived_IsReady` | `07-01` / `07-01-01` | `FullyQualifiedName~MaterialStatusTests` |
| `UT-06-06` | `MaterialAllocatorTests` | `Allocate_EnoughStock_ReservesFullQuantity` | `07-02` / `07-02-01` | `FullyQualifiedName~MaterialAllocatorTests` |
| `UT-06-07` | `MaterialAllocatorTests` | `Allocate_PartialStock_ReservesAvailableAndFlagsShortage` | `07-02` / `07-02-01` | `FullyQualifiedName~MaterialAllocatorTests` |
| `UT-06-08` | `MaterialAllocatorTests` | `Allocate_GarmentOrder_UsesStore6F` | `07-02` / `07-02-01` | `FullyQualifiedName~MaterialAllocatorTests` |
| `UT-06-09` | `MaterialAllocatorTests` | `Reallocate_QuantityReduced_ReleasesDifference` | `07-02` / `07-02-01` | `FullyQualifiedName~MaterialAllocatorTests` |
| `UT-06-10` | `MaterialAllocatorTests` | `Reallocate_LineRemoved_ReleasesAll` | `07-02` / `07-02-01` | `FullyQualifiedName~MaterialAllocatorTests` |
| `UT-06-11` | `MaterialAllocatorTests` | `ClientLines_NeverPostStockMovements` | `07-02` / `07-02-01` | `FullyQualifiedName~MaterialAllocatorTests` |
| `UT-06-12` | `MaterialAllocatorTests` | `AfterStockIn_ShortageOrdersCompletedOldestDeadlineFirst` | `07-02` / `07-02-01` | `FullyQualifiedName~MaterialAllocatorTests` |
| `UT-06-13` | `MaterialAllocatorTests` | `Cancel_ReleasesAllReservations` | `07-02` / `07-02-01` | `FullyQualifiedName~MaterialAllocatorTests` |
| `UT-06-14` | `MaterialEditTests` | `EditLines_AfterMassProductionAuthorized_ReturnsLocked` | `07-02` / `07-02-01` | `FullyQualifiedName~MaterialEditTests` |
| `UT-06-15` | `MaterialEditTests` | `EditLines_ByFirstManager_ReturnsForbidden` | `07-02` / `07-02-01` | `FullyQualifiedName~MaterialEditTests` |
| `UT-06-16` | `ClientReceiptTests` | `Receipts_SumToNeeded_LineReceived` | `07-01` / `07-01-02` | `FullyQualifiedName~ClientReceiptTests` |

### E2E Tests (`frontend/e2e/tests/p06-materials.spec.ts`) — 9 / 9 Mapped

| Test ID | Title | Tags | Plan / Task | Viewports |
|---|---|---|---|---|
| `E2E-06-01` | `AT-01 enough stock is reserved` | `@P06` | `07-03` / `07-03-01`, `07-03-03` | All 4 |
| `E2E-06-02` | `AT-02 shortage reserves partially and alerts` | `@P06` | `07-03` / `07-03-01`, `07-03-03` | All 4 |
| `E2E-06-03` | `stock in completes the shortage` | `@P06` | `07-03` / `07-03-01`, `07-03-03` | All 4 |
| `E2E-06-04` | `client material order waits for receipt` | `@P06` | `07-03` / `07-03-01`, `07-03-03` | All 4 |
| `E2E-06-05` | `reducing quantity releases stock` | `@P06` | `07-03` / `07-03-01`, `07-03-03` | All 4 |
| `E2E-06-06` | `cancel releases reservations` | `@P06` | `07-03` / `07-03-01`, `07-03-03` | All 4 |
| `E2E-06-07` | `first manager sees materials read-only` | `@P06` | `07-03` / `07-03-01`, `07-03-03` | All 4 |
| `E2E-06-08` | `concurrent reservations never oversell` | `@P06 @api` | `07-03` / `07-03-01`, `07-03-03` | API (`--repeat-each=10`) |
| `E2E-06-09` | `materials tab readable on phones` | `@P06` | `07-03` / `07-03-01`, `07-03-03` | `small` (`360x640`) |

### Required `data-testid`s — 7 / 7 Mapped

| `data-testid` | Component | Plan / Task |
|---|---|---|
| `tab-materials` | `frontend/src/pages/orders/show.tsx` | `07-03` / `07-03-02` |
| `material-status` | `frontend/src/pages/orders/OrderMaterialsTab.tsx` | `07-03` / `07-03-02` |
| `material-line` | `frontend/src/pages/orders/OrderMaterialsTab.tsx` | `07-03` / `07-03-02` |
| `material-add` | `frontend/src/pages/orders/OrderMaterialsTab.tsx` | `07-03` / `07-03-02` |
| `material-save` | `frontend/src/pages/orders/OrderMaterialsTab.tsx` | `07-03` / `07-03-02` |
| `material-reserved-<lineIndex>` | `frontend/src/pages/orders/OrderMaterialsTab.tsx` | `07-03` / `07-03-02` |
| `client-receipt` | `frontend/src/pages/orders/OrderMaterialsTab.tsx` | `07-03` / `07-03-02` |

---

## Exit Checklist

- [x] All `UT-06-01..16`, `E2E-06-01..09` pass on 4 viewports + full `P00`-`P05` regression
- [x] Reservation uses row locks (`E2E-06-08` green 10 runs in a row: `--repeat-each=10`)
- [x] `frontend/src/theme.ts` untouched
- [x] Zero new NuGet or npm packages added
