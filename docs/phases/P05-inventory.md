# P05 – Inventory

**Goal:** an append-only stock ledger per item per store, with stock in, damage approval, transfers, physical counts and low/out-of-stock alerts.

**SRS refs:** FR-INV-02..09, §6 StockMovement rules. **Depends on:** P02. **Out of scope:** reservations for orders (P06), issue to production (P08), valuation report (later).

## Tasks

| ID | Task | Detail |
|---|---|---|
| T05-01 | StockLedger | Domain service per [02-backend-guide §6](../02-backend-guide.md#6-stock-ledger-rules); cached OnHand/Reserved on ItemLocation; row lock in Infrastructure |
| T05-02 | Stock in | `POST /api/stock/in {itemId, locationCode, quantity, unitCost, supplierId?, reference, date}`; SM or that store's lead (PrintLead → STORE_2F, GarmentLead → STORE_6F) |
| T05-03 | Balances | `GET /api/stock?location=&item=&state=low|out` → onHand, reserved, available, state |
| T05-04 | Damage | `POST /api/stock/damage-requests` (lead of that store; quantity, reason, photo required); `POST /api/stock/damage-requests/{id}/decision {approve|reject}` (SM). Only approval posts a Damage movement |
| T05-05 | Transfer | `POST /api/stock/transfers {itemId, from, to, quantity}` → TransferOut posted; receiving lead `POST /api/stock/transfers/{id}/receive` → TransferIn posted |
| T05-06 | Stock count | `POST /api/stock/counts {locationCode, lines:[{itemId, countedQty, reason}]}` (SM) → Adjustment per difference; `GET /api/stock/counts/{id}` variance report |
| T05-07 | Movement history | `GET /api/stock/movements?itemId=&location=&from=&to=` |
| T05-08 | Alerts | State change Ok→Low→Out (and back) raises `StockAlert` domain event; stored as in-app notification records for SM, FM and the store lead (delivery mechanism fully in P11; here a simple `GET /api/notifications` list) |
| T05-09 | Seed | `stock-paper-1200` |
| T05-10 | UI | Stock page (balances, filters, state tags), Stock in drawer, Damage request (camera photo on mobile), Damage approvals list (SM), Transfer + receive, Stock count entry (numeric inputs), Movement history |

## Backend unit tests (`[Trait("Phase","P05")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-05-01 | `StockLedgerTests` | `StockIn_IncreasesOnHand` | 0 + StockIn 1200 → OnHand 1200, Available 1200 |
| UT-05-02 | `StockLedgerTests` | `Damage_DecreasesOnHand` | 1200, Damage 20 → 1180 |
| UT-05-03 | `StockLedgerTests` | `Damage_MoreThanOnHand_ReturnsNegativeNotAllowed` | 10, Damage 11 → `STOCK_NEGATIVE_NOT_ALLOWED`, OnHand unchanged |
| UT-05-04 | `StockLedgerTests` | `Adjustment_Negative_BelowZero_Fails` | → `STOCK_NEGATIVE_NOT_ALLOWED` |
| UT-05-05 | `StockLedgerTests` | `TransferOut_ThenIn_MovesQuantityBetweenStores` | 2F 100 → transfer 30 → 2F 70; after receive 6F 30 |
| UT-05-06 | `StockLedgerTests` | `TransferOut_ExceedingAvailable_Fails` | available 20 (OnHand 100, Reserved 80), transfer 30 → `STOCK_INSUFFICIENT` |
| UT-05-07 | `StockLedgerTests` | `Available_IsOnHandMinusReserved` | OnHand 100, Reserved 40 → 60 |
| UT-05-08 | `StockStateTests` | `State_AvailableAtReorderLevel_IsLow` | reorder 200, available 200 → Low |
| UT-05-09 | `StockStateTests` | `State_AvailableZero_IsOut` | → Out |
| UT-05-10 | `StockStateTests` | `State_AboveReorder_IsOk` | 201 → Ok |
| UT-05-11 | `StockAlertTests` | `Post_CrossingIntoLow_RaisesOneAlert` | 250 → damage 60 → one `StockAlert(Low)` |
| UT-05-12 | `StockAlertTests` | `Post_StayingLow_RaisesNoAlert` | 190 → damage 10 → no alert |
| UT-05-13 | `StockAlertTests` | `Post_LowToOut_RaisesOutAlert` | 5 → damage 5 → `StockAlert(Out)` |
| UT-05-14 | `StockAlertTests` | `Post_BackAboveReorder_RaisesRecoveredAlert` | Low → StockIn → `StockAlert(Ok)` |
| UT-05-15 | `DamageRequestTests` | `Approve_PostsDamageMovement` | pending → approve → one Damage movement, status Approved |
| UT-05-16 | `DamageRequestTests` | `Reject_PostsNothing` | → no movement, status Rejected |
| UT-05-17 | `DamageRequestTests` | `DecideTwice_ReturnsNotPending` | → `STOCK_DAMAGE_NOT_PENDING` |
| UT-05-18 | `DamageRequestTests` | `Create_WithoutPhoto_Fails` | → `VALIDATION_FAILED` |
| UT-05-19 | `StockCountTests` | `Count_PostsAdjustmentForDifferenceOnly` | system 100 counted 97; system 50 counted 50 → one Adjustment −3 |
| UT-05-20 | `StockPermissionTests` | `PrintLead_StockInToStore6F_ReturnsForbidden` | → `AUTH_FORBIDDEN` |
| UT-05-21 | `StockPermissionTests` | `GarmentLead_StockInToStore6F_Allowed` | ok |

## E2E tests (`e2e/tests/p05-inventory.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-05-01 | `print lead records stock in` | seed items-basic, supplier; printlead → Stock → `stock-in`; PAPER-A4-80, 1200, cost 2.5, reference "INV-001" | balance row: on hand 1200, available 1200, state Ok | `@P05 @floor` |
| E2E-05-02 | `balances derive from ledger` | seed stock-paper-1200; `apiAs(sm)` adjustment −200 via count | stock page 1000; movement history shows StockIn +1200 and Adjustment −200 | `@P05` |
| E2E-05-03 | `damage needs approval before stock changes` | stock-paper-1200; printlead requests damage 50 with photo | balance still 1200; sm approves in `damage-approvals` → 1150 | `@P05` |
| E2E-05-04 | `rejected damage leaves stock unchanged` | as above, sm rejects | 1200 | `@P05` |
| E2E-05-05 | `stock never goes negative` | stock-paper-1200; `apiAs(sm)` count line counted −5 or damage 5000 approved | 409 `STOCK_NEGATIVE_NOT_ALLOWED`; balance 1200 | `@P05 @api` |
| E2E-05-06 | `transfer between stores needs receipt` | seed items-basic + `apiAs(sm)` StockIn 300 FABRIC-COTTON at STORE_6F; sm transfers 100 from STORE_6F to STORE_2F; printlead opens `transfer-receive` and confirms | 6F 200 immediately; 2F 0 until received then 100 | `@P05` |
| E2E-05-07 | `low stock alert raised once` | stock-paper-1200 (reorder 200); approve damage 1000 → available 200 → Low; approve damage 10 | notifications for sm: exactly one "Low stock PAPER-A4-80" | `@P05` |
| E2E-05-08 | `out of stock alert` | continue to 0 | one "Out of stock" notification; balance state Out tag | `@P05` |
| E2E-05-09 | `stock count shows variance` | sm count STORE_2F PAPER counted 1190 | variance report −10; balance 1190 | `@P05` |
| E2E-05-10 | `print lead cannot stock in to 6th floor store` | `apiAs(printlead)` stock in STORE_6F | 403 | `@P05 @api` |
| E2E-05-11 | `stock screens usable on small phones` | small: printlead opens Stock, stock-in drawer, damage request with camera input | drawer full width; numeric input `inputmode=numeric`; submit ≥44px; no horizontal scroll | `@P05 @floor` |

**data-testid:** `stock-in`, `stock-balance-row`/`stock-balance-card`, `stock-state-tag`, `damage-request`, `damage-approvals`, `damage-approve`, `damage-reject`, `stock-transfer`, `transfer-receive`, `stock-count`, `movement-history`, `notifications-list`.

## Exit checklist

- [ ] All UT-05, E2E-05 pass on 4 viewports + full regression
- [ ] No API path allows editing or deleting a StockMovement (checked: no PUT/PATCH/DELETE routes under `/api/stock/movements`)

## Open questions

_(none yet)_
