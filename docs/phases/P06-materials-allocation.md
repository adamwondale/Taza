# P06 – Materials and Stock Allocation

**Goal:** the Second Manager defines the materials an order needs; Taza stock is reserved (fully or partly), shortages raise alerts, client-supplied material is recorded, and `MaterialStatus` is always correct.

**SRS refs:** FR-MAT-01..06, FR-MAT-10 (release part), §4.3, AT-01, AT-02. **Depends on:** P03, P05. **Out of scope:** issuing stock at mass production (P08), sample-stage issue (P07/P08).

## Tasks

| ID | Task | Detail |
|---|---|---|
| T06-01 | MaterialRequirement | Entity per backend guide; lines editable until mass production is authorized (afterwards `ORDER_LOCKED`) |
| T06-02 | Allocation service | `MaterialAllocator.Allocate(order)`: for each Taza line at the order's store (Printing → STORE_2F, Garment → STORE_6F) reserve `min(needed − reserved, available)`; post Reserve/Release movements to reach the target; recompute MaterialStatus |
| T06-03 | MaterialStatus rules | Exactly SRS §4.3: no lines → NotDefined; any Taza line short → Shortage; else any Client line not fully received → AwaitingClientMaterial; else all lines Client → External; else Ready |
| T06-04 | Materials API | `GET /api/orders/{id}/materials`, `PUT /api/orders/{id}/materials` (replace all lines, re-allocate), `POST /api/orders/{id}/materials/{lineId}/receipts` |
| T06-05 | Shortage alert | When an order enters Shortage, notify SM and FM with item and missing quantity |
| T06-06 | Auto-complete reservations | After any StockIn, re-allocate orders in Shortage that need that item, oldest deadline first (FR-MAT-04) |
| T06-07 | Release on cancel | Cancelling an order releases all its open reservations |
| T06-08 | UI | Materials tab on order: editable lines (item search or free text for client items, qty, source, stage), status chip, per-line reserved/needed bar, client receipt dialog; read-only for FM |

## Backend unit tests (`[Trait("Phase","P06")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-06-01 | `MaterialStatusTests` | `NoLines_IsNotDefined` | → NotDefined |
| UT-06-02 | `MaterialStatusTests` | `AllClientLinesReceived_IsExternal` | → External |
| UT-06-03 | `MaterialStatusTests` | `ClientLineNotReceived_IsAwaitingClientMaterial` | → AwaitingClientMaterial |
| UT-06-04 | `MaterialStatusTests` | `TazaLineShort_IsShortage_EvenIfClientMissing` | Taza short + client missing → Shortage |
| UT-06-05 | `MaterialStatusTests` | `AllTazaReservedAndClientReceived_IsReady` | → Ready |
| UT-06-06 | `MaterialAllocatorTests` | `Allocate_EnoughStock_ReservesFullQuantity` | AT-01: available 1200, need 1000 → reserved 1000, available 200, status Ready |
| UT-06-07 | `MaterialAllocatorTests` | `Allocate_PartialStock_ReservesAvailableAndFlagsShortage` | AT-02: available 500, need 1000 → reserved 500, status Shortage, event `MaterialShortage(missing 500)` |
| UT-06-08 | `MaterialAllocatorTests` | `Allocate_GarmentOrder_UsesStore6F` | Garment → reservation at STORE_6F |
| UT-06-09 | `MaterialAllocatorTests` | `Reallocate_QuantityReduced_ReleasesDifference` | reserved 1000, line changed to 600 → Release 400 |
| UT-06-10 | `MaterialAllocatorTests` | `Reallocate_LineRemoved_ReleasesAll` | → Release full |
| UT-06-11 | `MaterialAllocatorTests` | `ClientLines_NeverPostStockMovements` | client line → zero movements |
| UT-06-12 | `MaterialAllocatorTests` | `AfterStockIn_ShortageOrdersCompletedOldestDeadlineFirst` | 2 orders short 300 each (deadlines D+5, D+2); StockIn 300 → D+2 order Ready, D+5 still Shortage |
| UT-06-13 | `MaterialAllocatorTests` | `Cancel_ReleasesAllReservations` | → reserved 0 for that order |
| UT-06-14 | `MaterialEditTests` | `EditLines_AfterMassProductionAuthorized_ReturnsLocked` | status MassProductionActive → `ORDER_LOCKED` |
| UT-06-15 | `MaterialEditTests` | `EditLines_ByFirstManager_ReturnsForbidden` | → `AUTH_FORBIDDEN` |
| UT-06-16 | `ClientReceiptTests` | `Receipts_SumToNeeded_LineReceived` | need 50, receipts 30 + 20 → received |

## E2E tests (`e2e/tests/p06-materials.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-06-01 | `AT-01 enough stock is reserved` | seed stock-paper-1200 + order-pending-printing; sm Materials tab: PAPER-A4-80 1000, Taza, Production; save | `material-status` Ready; line reserved 1000/1000; Stock page available 200, reserved 1000 | `@P06` |
| E2E-06-02 | `AT-02 shortage reserves partially and alerts` | seed items-basic + StockIn 500 + order; sm adds 1000 | `material-status` Shortage; line 500/1000; sm and fm notifications "Shortage … 500" | `@P06` |
| E2E-06-03 | `stock in completes the shortage` | after 06-02: printlead stock in 600 | order material-status Ready; line 1000/1000 | `@P06` |
| E2E-06-04 | `client material order waits for receipt` | Garment order; line "Client fabric" 50 m, Client source | AwaitingClientMaterial; record receipt 50 → External; Stock page unchanged | `@P06` |
| E2E-06-05 | `reducing quantity releases stock` | after 06-01: change to 600 | available 600 | `@P06` |
| E2E-06-06 | `cancel releases reservations` | after 06-01: sm cancels order | available 1200, reserved 0 | `@P06` |
| E2E-06-07 | `first manager sees materials read-only` | fm opens Materials tab | no edit controls; `apiAs(fm)` PUT materials → 403 | `@P06` |
| E2E-06-08 | `concurrent reservations never oversell` | stock 1000; 2 orders; fire both PUT materials (900 each) in parallel via `apiAs(sm)` | total reserved ≤ 1000; one Ready, other Shortage; on hand 1000 | `@P06 @api` |
| E2E-06-09 | `materials tab readable on phones` | small: sm opens Materials | lines as cards with progress bar; no horizontal scroll | `@P06` |

**data-testid:** `tab-materials`, `material-status`, `material-line`, `material-add`, `material-save`, `material-reserved-<lineIndex>`, `client-receipt`.

## Exit checklist

- [ ] All UT-06, E2E-06 pass on 4 viewports + full regression
- [ ] Reservation uses row locks (E2E-06-08 green 10 runs in a row: `--repeat-each=10`)

## Open questions

_(none yet)_
