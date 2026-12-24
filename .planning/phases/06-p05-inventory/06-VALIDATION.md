---
phase: "6"
slug: "p05-inventory"
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-19"
validated: "2026-12-24"
---

# Phase 6 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P05 - Inventory`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10, `FakeTimeProvider`), Vitest (frontend utils + i18n parity), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vitest.config.ts` + `frontend/playwright.config.ts` |
| **Quick run command** | `dotnet test backend/Taza.sln --filter "Phase=P05"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P05` |
| **Estimated runtime** | ~10 seconds (unit + Vitest) / ~160 seconds (Docker + 4-viewport Playwright) |

---

## Sampling Rate

- **After every task commit:** Run `dotnet test backend/Taza.sln --filter "Phase=P05"` (backend tasks) or `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln; dotnet format backend/Taza.sln --verify-no-changes` (Waves 1–2) and `npm --prefix frontend run build` (Wave 3)
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P05` (`UT-05-01..21`, Vitest, `E2E-05-01..11` on all 4 viewports + `P00`–`P04` regression) must exit `0`
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Spec Tasks / Test IDs Covered | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| `06-01-01` | 01 | 1 | `INVT-01`, `INVT-02` | `T-06-01` | `T05-01`, `T05-08`, `UT-05-01`..`14` | Append-only `StockMovement`, `ItemLocation.ApplyBalances` internal mutator, `StockLedger` non-negative / available checks, `StockStateCalculator`, single-fire `StockAlert`, `Notification` entity | unit | `dotnet test backend/Taza.sln --no-restore --disable-build-servers -m:1 --filter "FullyQualifiedName~StockLedgerTests|FullyQualifiedName~StockStateTests|FullyQualifiedName~StockAlertTests"` | ✅ | ✅ green |
| `06-01-02` | 01 | 1 | `INVT-01`, `INVT-02` | `T-06-02` | `T05-04`, `T05-05`, `T05-06`, `UT-05-15`..`19` | `DamageRequest` photo required + single-decision guard, `StockTransfer` (`InTransit` -> `Received`), `StockCount` variance-only `Adjustment` postings | unit | `dotnet test backend/Taza.sln --no-restore --disable-build-servers -m:1 --filter "Phase=P05|Phase=P04|Phase=P03|Phase=P02|Phase=P01|Phase=P00"` | ✅ | ✅ green |
| `06-02-01` | 02 | 2 | `INVT-01`, `INVT-02` | `T-06-03`, `T-06-04` | `T05-02`..`08`, `UT-05-20`, `UT-05-21` | Floor-scoped `StockAccess`, `FileAuthorization.CanUpload` adding `StockRequestDamage`, `[property: PriceField]` on `UnitCost`, negative `countedQty` routed to `StockLedger.Post` (`409 STOCK_NEGATIVE_NOT_ALLOWED`), alert `Notification` persistence | unit | `dotnet test backend/Taza.sln --no-restore --disable-build-servers -m:1 --filter "Phase=P05"` | ✅ | ✅ green |
| `06-02-02` | 02 | 2 | `INVT-01`, `INVT-02` | `T-06-05` | `T05-01`..`09` | `INSERT ... ON CONFLICT DO NOTHING` + `SELECT ... FOR UPDATE` row locking sorted by `itemId`, `P05_Inventory` migration, `stock-paper-1200` seed, `ResetAsync` FK-safe truncation, `/api/stock` + `/api/notifications`, zero `PUT`/`PATCH`/`DELETE` under `/api/stock/movements` | build + unit + format | `dotnet build backend/Taza.sln --disable-build-servers -m:1; dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` | ✅ | ✅ green |
| `06-03-01` | 03 | 3 | `INVT-01`, `INVT-02` | `T-06-06` | `VT-01-03` (parity), `E2E-05-01`..`11` (RED) | `gen:api`, `api/stock.ts`, `api/notifications.ts`, `accessControl.ts`, `en.json`/`am.json` 100% parity, TDD E2E spec `p05-inventory.spec.ts` | unit + lint + typecheck | `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` | ✅ | ✅ green |
| `06-03-02` | 03 | 3 | `INVT-01`, `INVT-02` | `T-06-06`, `T-06-07` | `T05-10` | `pages/stock/index.tsx` (`ResponsiveList`, mobile bottom full-width drawers, `capture="environment"` camera photo, `inputmode="numeric"`), `AppHeader` notifications bell/drawer, all 12 `data-testid`s, `theme.ts` untouched | lint + typecheck + build | `npm --prefix frontend run lint; npm --prefix frontend run typecheck; npm --prefix frontend run test:unit; npm --prefix frontend run build` | ✅ | ✅ green |
| `06-03-03` | 03 | 3 | `INVT-01`, `INVT-02` | `T-06-05`, `T-06-06` | `E2E-05-01`..`11` + `P00`..`P04` | 4-viewport Playwright pass, zero horizontal scroll, `theme.ts` untouched, no mutation routes under `/api/stock/movements`, full regression gate | full gate | `./scripts/verify-phase.ps1 -Phase P05` | ✅ | ✅ green |

---

## Complete Traceability Matrix

### Spec Tasks (`T05-01..10`) — 10 / 10 Mapped

| Task | Description | Plan / Task |
|---|---|---|
| `T05-01` | StockLedger domain service + cached `OnHand`/`Reserved` + row lock | `06-01` / `06-01-01`, `06-02` / `06-02-02` |
| `T05-02` | Stock in (`POST /api/stock/in`) | `06-02` / `06-02-01`, `06-02` / `06-02-02` |
| `T05-03` | Balances (`GET /api/stock?location=&item=&state=`) | `06-02` / `06-02-01`, `06-02` / `06-02-02` |
| `T05-04` | Damage request + SM decision (`POST /api/stock/damage-requests`) | `06-01` / `06-01-02`, `06-02` / `06-02-01`, `06-02` / `06-02-02` |
| `T05-05` | Transfer + receive (`POST /api/stock/transfers`) | `06-01` / `06-01-02`, `06-02` / `06-02-01`, `06-02` / `06-02-02` |
| `T05-06` | Stock count + variance report (`POST /api/stock/counts`) | `06-01` / `06-01-02`, `06-02` / `06-02-01`, `06-02` / `06-02-02` |
| `T05-07` | Movement history (`GET /api/stock/movements`) | `06-02` / `06-02-01`, `06-02` / `06-02-02` |
| `T05-08` | Alerts (`StockAlert` -> `Notification`, `GET /api/notifications`) | `06-01` / `06-01-01`, `06-02` / `06-02-01`, `06-02` / `06-02-02` |
| `T05-09` | Seed (`stock-paper-1200`) | `06-02` / `06-02-02` |
| `T05-10` | UI (Stock page, drawers, camera photo, approvals, transfer, count, history, notifications) | `06-03` / `06-03-02` |

### Backend Unit Tests (`[Trait("Phase", "P05")]`) — 21 / 21 Mapped

| Test ID | Class | Method | Plan / Task | Automated Filter |
|---|---|---|---|---|
| `UT-05-01` | `StockLedgerTests` | `StockIn_IncreasesOnHand` | `06-01` / `06-01-01` | `FullyQualifiedName~StockLedgerTests` |
| `UT-05-02` | `StockLedgerTests` | `Damage_DecreasesOnHand` | `06-01` / `06-01-01` | `FullyQualifiedName~StockLedgerTests` |
| `UT-05-03` | `StockLedgerTests` | `Damage_MoreThanOnHand_ReturnsNegativeNotAllowed` | `06-01` / `06-01-01` | `FullyQualifiedName~StockLedgerTests` |
| `UT-05-04` | `StockLedgerTests` | `Adjustment_Negative_BelowZero_Fails` | `06-01` / `06-01-01` | `FullyQualifiedName~StockLedgerTests` |
| `UT-05-05` | `StockLedgerTests` | `TransferOut_ThenIn_MovesQuantityBetweenStores` | `06-01` / `06-01-01` | `FullyQualifiedName~StockLedgerTests` |
| `UT-05-06` | `StockLedgerTests` | `TransferOut_ExceedingAvailable_Fails` | `06-01` / `06-01-01` | `FullyQualifiedName~StockLedgerTests` |
| `UT-05-07` | `StockLedgerTests` | `Available_IsOnHandMinusReserved` | `06-01` / `06-01-01` | `FullyQualifiedName~StockLedgerTests` |
| `UT-05-08` | `StockStateTests` | `State_AvailableAtReorderLevel_IsLow` | `06-01` / `06-01-01` | `FullyQualifiedName~StockStateTests` |
| `UT-05-09` | `StockStateTests` | `State_AvailableZero_IsOut` | `06-01` / `06-01-01` | `FullyQualifiedName~StockStateTests` |
| `UT-05-10` | `StockStateTests` | `State_AboveReorder_IsOk` | `06-01` / `06-01-01` | `FullyQualifiedName~StockStateTests` |
| `UT-05-11` | `StockAlertTests` | `Post_CrossingIntoLow_RaisesOneAlert` | `06-01` / `06-01-01` | `FullyQualifiedName~StockAlertTests` |
| `UT-05-12` | `StockAlertTests` | `Post_StayingLow_RaisesNoAlert` | `06-01` / `06-01-01` | `FullyQualifiedName~StockAlertTests` |
| `UT-05-13` | `StockAlertTests` | `Post_LowToOut_RaisesOutAlert` | `06-01` / `06-01-01` | `FullyQualifiedName~StockAlertTests` |
| `UT-05-14` | `StockAlertTests` | `Post_BackAboveReorder_RaisesRecoveredAlert` | `06-01` / `06-01-01` | `FullyQualifiedName~StockAlertTests` |
| `UT-05-15` | `DamageRequestTests` | `Approve_PostsDamageMovement` | `06-01` / `06-01-02` | `FullyQualifiedName~DamageRequestTests` |
| `UT-05-16` | `DamageRequestTests` | `Reject_PostsNothing` | `06-01` / `06-01-02` | `FullyQualifiedName~DamageRequestTests` |
| `UT-05-17` | `DamageRequestTests` | `DecideTwice_ReturnsNotPending` | `06-01` / `06-01-02` | `FullyQualifiedName~DamageRequestTests` |
| `UT-05-18` | `DamageRequestTests` | `Create_WithoutPhoto_Fails` | `06-01` / `06-01-02` | `FullyQualifiedName~DamageRequestTests` |
| `UT-05-19` | `StockCountTests` | `Count_PostsAdjustmentForDifferenceOnly` | `06-01` / `06-01-02` | `FullyQualifiedName~StockCountTests` |
| `UT-05-20` | `StockPermissionTests` | `PrintLead_StockInToStore6F_ReturnsForbidden` | `06-02` / `06-02-01` | `FullyQualifiedName~StockPermissionTests` |
| `UT-05-21` | `StockPermissionTests` | `GarmentLead_StockInToStore6F_Allowed` | `06-02` / `06-02-01` | `FullyQualifiedName~StockPermissionTests` |

### Playwright E2E Tests (`frontend/e2e/tests/p05-inventory.spec.ts`) — 11 / 11 Mapped

| Test ID | Spec Title & Tags | Plan / Task | Viewports | Automated Command |
|---|---|---|---|---|
| `E2E-05-01` | `print lead records stock in @P05 @floor` | `06-03` / `06-03-01`, `06-03-03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-05-01"` |
| `E2E-05-02` | `balances derive from ledger @P05` | `06-03` / `06-03-01`, `06-03-03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-05-02"` |
| `E2E-05-03` | `damage needs approval before stock changes @P05` | `06-03` / `06-03-01`, `06-03-03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-05-03"` |
| `E2E-05-04` | `rejected damage leaves stock unchanged @P05` | `06-03` / `06-03-01`, `06-03-03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-05-04"` |
| `E2E-05-05` | `stock never goes negative @P05 @api` | `06-03` / `06-03-01`, `06-03-03` | desktop | `npx --prefix frontend playwright test --grep "E2E-05-05"` |
| `E2E-05-06` | `transfer between stores needs receipt @P05` | `06-03` / `06-03-01`, `06-03-03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-05-06"` |
| `E2E-05-07` | `low stock alert raised once @P05` | `06-03` / `06-03-01`, `06-03-03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-05-07"` |
| `E2E-05-08` | `out of stock alert @P05` | `06-03` / `06-03-01`, `06-03-03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-05-08"` |
| `E2E-05-09` | `stock count shows variance @P05` | `06-03` / `06-03-01`, `06-03-03` | all 4 | `npx --prefix frontend playwright test --grep "E2E-05-09"` |
| `E2E-05-10` | `print lead cannot stock in to 6th floor store @P05 @api` | `06-03` / `06-03-01`, `06-03-03` | desktop | `npx --prefix frontend playwright test --grep "E2E-05-10"` |
| `E2E-05-11` | `stock screens usable on small phones @P05 @floor` | `06-03` / `06-03-01`, `06-03-03` | all 4 / small | `npx --prefix frontend playwright test --grep "E2E-05-11"` |

### Required `data-testid`s — 12 / 12 Mapped

| `data-testid` | Location | Plan / Task |
|---|---|---|
| `stock-in` | `frontend/src/pages/stock/index.tsx` (Stock In button / drawer) | `06-03` / `06-03-02` |
| `stock-balance-row` / `stock-balance-card` | `frontend/src/pages/stock/index.tsx` (`ResponsiveList` desktop row / mobile card) | `06-03` / `06-03-02` |
| `stock-state-tag` | `frontend/src/pages/stock/index.tsx` (Ok / Low / Out tag) | `06-03` / `06-03-02` |
| `damage-request` | `frontend/src/pages/stock/index.tsx` (Damage Request trigger / drawer with `capture="environment"`) | `06-03` / `06-03-02` |
| `damage-approvals` | `frontend/src/pages/stock/index.tsx` (SM Damage Approvals tab/section) | `06-03` / `06-03-02` |
| `damage-approve` | `frontend/src/pages/stock/index.tsx` (Approve button on pending damage request) | `06-03` / `06-03-02` |
| `damage-reject` | `frontend/src/pages/stock/index.tsx` (Reject button on pending damage request) | `06-03` / `06-03-02` |
| `stock-transfer` | `frontend/src/pages/stock/index.tsx` (Transfer trigger / drawer) | `06-03` / `06-03-02` |
| `transfer-receive` | `frontend/src/pages/stock/index.tsx` (Incoming transfer confirm receipt control) | `06-03` / `06-03-02` |
| `stock-count` | `frontend/src/pages/stock/index.tsx` (SM Stock Count entry & variance report) | `06-03` / `06-03-02` |
| `movement-history` | `frontend/src/pages/stock/index.tsx` (Append-only movement ledger tab/list) | `06-03` / `06-03-02` |
| `notifications-list` | `frontend/src/components/AppHeader.tsx` (Notifications drawer list) | `06-03` / `06-03-02` |

---

## Wave 0 Requirements

- [x] `backend/tests/Taza.Domain.Tests/Inventory/StockLedgerTests.cs` (`UT-05-01`..`UT-05-07`)
- [x] `backend/tests/Taza.Domain.Tests/Inventory/StockStateTests.cs` (`UT-05-08`..`UT-05-10`)
- [x] `backend/tests/Taza.Domain.Tests/Inventory/StockAlertTests.cs` (`UT-05-11`..`UT-05-14`)
- [x] `backend/tests/Taza.Domain.Tests/Inventory/DamageRequestTests.cs` (`UT-05-15`..`UT-05-18`)
- [x] `backend/tests/Taza.Domain.Tests/Inventory/StockCountTests.cs` (`UT-05-19`)
- [x] `backend/tests/Taza.Application.Tests/Features/Stock/StockPermissionTests.cs` (`UT-05-20`..`UT-05-21`)
- [x] `frontend/e2e/tests/p05-inventory.spec.ts` (`E2E-05-01`..`E2E-05-11`)

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify and TDD Wave 0 test files defined
- [x] Sampling continuity: every task ends with an automated verify command
- [x] All 10 spec tasks (`T05-01`..`10`), 21 backend unit tests (`UT-05-01`..`21`), 11 E2E tests (`E2E-05-01`..`11`), and 12 `data-testid`s mapped explicitly
- [x] No watch-mode flags
- [x] `nyquist_compliant: true` set after execution verification passes

**Approval:** validated (2026-12-24 — `Phase=P05` `21/21` unit tests passing, `38/38` `p05-inventory.spec.ts` E2E passing across all 4 viewports inside `task-1799`)
