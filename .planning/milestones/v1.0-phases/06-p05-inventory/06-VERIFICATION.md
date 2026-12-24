---
phase: 06-p05-inventory
status: passed
score: 3/3
verified: "2026-12-19T16:10:00Z"
head_commit: 5dcba26
behavior_unverified: 0
overrides_applied: 0
covered_files:
  - ".planning/phases/06-p05-inventory/06-01-PLAN.md"
  - ".planning/phases/06-p05-inventory/06-01-SUMMARY.md"
  - ".planning/phases/06-p05-inventory/06-02-PLAN.md"
  - ".planning/phases/06-p05-inventory/06-02-SUMMARY.md"
  - ".planning/phases/06-p05-inventory/06-03-PLAN.md"
  - ".planning/phases/06-p05-inventory/06-03-SUMMARY.md"
  - "backend/src/Taza.Api/Endpoints/NotificationsEndpoints.cs"
  - "backend/src/Taza.Api/Endpoints/StockEndpoints.cs"
  - "backend/src/Taza.Api/Program.cs"
  - "backend/src/Taza.Application/DependencyInjection.cs"
  - "backend/src/Taza.Application/Features/Files/FileHandlers.cs"
  - "backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs"
  - "backend/src/Taza.Application/Features/Notifications/NotificationHandlers.cs"
  - "backend/src/Taza.Application/Features/Stock/IStockRepository.cs"
  - "backend/src/Taza.Application/Features/Stock/StockAccess.cs"
  - "backend/src/Taza.Application/Features/Stock/StockCommands.cs"
  - "backend/src/Taza.Application/Features/Stock/StockDtos.cs"
  - "backend/src/Taza.Application/Features/Stock/StockHandlers.cs"
  - "backend/src/Taza.Application/Features/Stock/StockValidators.cs"
  - "backend/src/Taza.Domain/Inventory/DamageRequest.cs"
  - "backend/src/Taza.Domain/Inventory/ItemLocation.cs"
  - "backend/src/Taza.Domain/Inventory/StockAlert.cs"
  - "backend/src/Taza.Domain/Inventory/StockCount.cs"
  - "backend/src/Taza.Domain/Inventory/StockCountLine.cs"
  - "backend/src/Taza.Domain/Inventory/StockEnums.cs"
  - "backend/src/Taza.Domain/Inventory/StockLedger.cs"
  - "backend/src/Taza.Domain/Inventory/StockMovement.cs"
  - "backend/src/Taza.Domain/Inventory/StockTransfer.cs"
  - "backend/src/Taza.Domain/Notifications/Notification.cs"
  - "backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs"
  - "backend/src/Taza.Infrastructure/DependencyInjection.cs"
  - "backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Migrations/20261219150223_P05_Inventory.Designer.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Migrations/20261219150223_P05_Inventory.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Migrations/TazaDbContextModelSnapshot.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs"
  - "backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs"
  - "backend/tests/Taza.Application.Tests/Features/Stock/StockPermissionTests.cs"
  - "backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs"
  - "docs/phases/P05-inventory.md"
  - "frontend/e2e/tests/p05-inventory.spec.ts"
  - "frontend/src/App.tsx"
  - "frontend/src/api/notifications.ts"
  - "frontend/src/api/schema.d.ts"
  - "frontend/src/api/stock.ts"
  - "frontend/src/components/AppHeader.tsx"
  - "frontend/src/components/AppLayout.tsx"
  - "frontend/src/components/ResponsiveList.tsx"
  - "frontend/src/index.css"
  - "frontend/src/pages/stock/index.tsx"
  - "frontend/src/providers/accessControl.ts"
  - "frontend/src/providers/locales/am.json"
  - "frontend/src/providers/locales/en.json"
covered_digest: "v4:sha256:07bae65b1eb4eb5cdc9279c38176ff0d98a3ac6ddd8e03c105aaf5d7a5a0ad7a"
---

# Phase 6 (`P05`) Goal-Backward Verification

**Phase Goal:** Build the append-only `StockLedger` per store (`STORE_2F`, `STORE_6F`) with row-locked balance updates, stock-in, photo-backed damage approvals, two-step inter-store transfers, physical stock counts, and state-transition alerts.

**Verdict:** `PASSED` — All 3 roadmap success criteria, all 20 plan must-have truths across `06-01`..`06-03`, both phase requirements (`INVT-01`, `INVT-02`), all 10 spec tasks (`T05-01`..`T05-10`), all 21 backend unit tests (`UT-05-01`..`21`, `21/21` `Phase=P05` and `144/144` full backend), all 11 E2E tests (`E2E-05-01`..`11`, `38/38` `@P05` and `220/220` full suite across all 4 viewports), all 12 required `data-testid`s (13 hooks counting `stock-balance-row`/`stock-balance-card`), all 7 threat mitigations (`T-06-01`..`T-06-07`), immutable `/api/stock/movements` (zero `PUT`/`PATCH`/`DELETE`), `[property: PriceField]` redaction on `UnitCost`, PostgreSQL `SELECT ... FOR UPDATE` row locking with ascending `ItemId` lock ordering, and all plan prohibitions are verified directly against on-disk code and live command runs on `HEAD 5dcba26`.

---

## 1. Roadmap Success Criteria Verification

| # | Success Criterion | Status | Evidence |
|---|---|---|---|
| 1 | `StockLedger.Post` appends immutable `StockMovement` rows (no PUT/PATCH/DELETE API routes) and updates cached `ItemLocation.OnHand`/`Reserved` inside explicit `SELECT ... FOR UPDATE` transactions, rejecting any movement that drives balance negative with `409 STOCK_NEGATIVE_NOT_ALLOWED`. | ✓ VERIFIED | `StockMovement.cs` has a `private` constructor, `private set` properties only, `Guid.CreateVersion7()`, and zero update/delete methods; `ItemLocation.cs#L19-L21,L37-L41` keeps `OnHand`/`Reserved` `private set` with `internal void ApplyBalances`; `StockLedger.cs` handles all 9 `StockMovementType` cases, returning `STOCK_NEGATIVE_NOT_ALLOWED` for negative resulting balances and `STOCK_INSUFFICIENT` when `Reserve`/`TransferOut` exceeds `Available`; `StockRepository.cs#L48-L72` executes `SELECT * FROM item_locations WHERE item_id = ... AND location_id = ... FOR UPDATE` with `INSERT ... ON CONFLICT (item_id, location_id) DO NOTHING` fallback inside `IUnitOfWork.WithTransactionAsync`; `SubmitStockCountHandler` (`StockHandlers.cs#L689-L715`) sorts lines ascending by `ItemId` before locking; `StockCountLineValidator` (`StockValidators.cs#L98-L108`) intentionally allows negative `CountedQty` through to `StockLedger.Post` (`E2E-05-05`); `StockEndpoints.cs` has 0 `MapPut`/`MapPatch`/`MapDelete` routes (`UT-05-01..07`, `E2E-05-02`, `E2E-05-05`). |
| 2 | `SecondManager` and store-scoped floor leads (`PrintLead` for `STORE_2F`, `GarmentLead` for `STORE_6F`, `403` across stores) can record `StockIn`, initiate/receive two-step `STORE_2F` ↔ `STORE_6F` transfers, submit photo-backed `DamageRequest`s for SM approval, and run SM physical stock counts. | ✓ VERIFIED | `StockAccess.cs#L10-L29` restricts `PrintLead` to `FloorRules.PrintingFloor` (`STORE_2F`), `GarmentLead` to `FloorRules.GarmentFloor` (`STORE_6F`), and allows `SecondManager` on both stores (`AUTH_FORBIDDEN` -> `403`); `FileHandlers.cs#L21-L44` enables `Permissions.StockRequestDamage` in `CanUpload` and `StockApproveDamage`/`StockView` in `CanAccess` for damage photos (`OrderId is null`); `DamageRequest.cs` requires `PhotoFileId != Guid.Empty` (`VALIDATION_FAILED`), posts one `Damage` movement only on `Approve`, posts nothing on `Reject`, and rejects duplicate decisions with `STOCK_DAMAGE_NOT_PENDING`; `StockTransfer.cs` tracks `InTransit` -> `Received` with duplicate guard `STOCK_TRANSFER_NOT_PENDING`; `StockCount.cs` posts `Adjustment` movements only for non-zero variance lines; `StockMovementDto.UnitCost` carries `[property: PriceField]` (`StockDtos.cs#L32`) so floor roles receive zero cost fields (`UT-05-15..21`, `E2E-05-01`, `E2E-05-03..04`, `E2E-05-06`, `E2E-05-09..10`). |
| 3 | Crossing `Ok`/`Low`/`Out` thresholds raises `StockAlert` notifications exactly once per state transition, and all stock screens (including mobile camera damage upload and numeric inputs) pass on all 4 viewports. | ✓ VERIFIED | `StockStateCalculator.Compute` (`StockAlert.cs#L13-L29`) evaluates `available <= 0m` (`Out`) before `available <= reorderLevel` (`Low`), else `Ok`; `StockLedger.Post` (`StockLedger.cs#L131-L159`) emits `StockAlert` strictly when `newState != previousState`; `StockAlertNotifier.PersistAlertAsync` (`StockHandlers.cs#L19-L69`) creates `Notification` rows titled `"Low stock {itemCode}"`, `"Out of stock {itemCode}"`, and `"Stock recovered {itemCode}"` for active `SecondManager`, `FirstManager`, and matching floor leads (`NotificationRepository.cs#L38-L49`); `NotificationsEndpoints.cs` serves `GET /api/notifications` and `POST /api/notifications/{id}/read` (owner-checked in `NotificationHandlers.cs#L50-L54`); `AppHeader.tsx` renders `notifications-button` badge + responsive `Drawer` (`notifications-list`); `pages/stock/index.tsx` renders all 12 `data-testid`s, `inputMode="numeric"` on `<Input type="text" />`, `capture="environment"` camera input wired to `uploadFile`, and full-width bottom drawers on `< 768px` (`UT-05-08..14`, `E2E-05-07..08`, `E2E-05-11`, `38/38` `@P05` and `220/220` full E2E). |

---

## 2. Verification Commands & Live Evidence

### Independent Verification Commands Executed Directly During This Verification

| Check | Command | Result | Observed Output Summary |
|---|---|---|---|
| `gsd-tools` artifact & link checks | `node .../gsd-tools.cjs query verify.artifacts` / `verify.key-links` on `06-01`, `06-02`, `06-03` | PASS | Artifacts: `8/8` (`06-01`), `6/6` (`06-02`), `5/5` (`06-03`) = **`19/19` passed**; Key links: `3/3`, `3/3`, `3/3` = **`9/9` verified** |
| `StockEndpoints.cs` mutation route check | `Select-String -Path backend/src/Taza.Api/Endpoints/StockEndpoints.cs -Pattern "MapPut\|MapPatch\|MapDelete"` | PASS | **0 matches** (append-only ledger enforced) |
| `theme.ts` untouched check | `git diff -- frontend/src/theme.ts` | PASS | **Empty diff** (untouched) |
| `data-testid` verification | `Select-String` across `pages/stock/index.tsx` & `AppHeader.tsx` | PASS | **All 12 required IDs present** (13 hooks including both `stock-balance-row` and `stock-balance-card`) |
| `UT-05` & `E2E-05` ID check | `Select-String` across test files | PASS | **`UT-05-01..21` (21/21)** and **`E2E-05-01..11` (11/11)** present with **0** `Skip`/`test.skip`/`test.fixme` |
| Anti-pattern & debt-marker scan | `Select-String` across all 23 P05 backend files & 4 frontend files | PASS | **0** `TBD`/`FIXME`/`XXX`/`TODO`/`HACK`, **0** `DateTime.Now`/`UtcNow`/`Guid.NewGuid()`, **0** hex color literals (only pre-existing variable `emptyPlaceholder` in `FileHandlers.cs:113` and i18n `placeholder={t(...)}` props) |
| Mobile input & camera check | `Select-String` in `pages/stock/index.tsx` | PASS | `inputMode="numeric"` on lines `955, 1157, 1161, 1210, 1271`; `capture="environment"` on line `1223` |
| Verification fingerprint | `node .../gsd-tools.cjs query verification.fingerprint ".planning/phases/06-p05-inventory" ...` | PASS | `covered_digest: "v4:sha256:07bae65b1eb4eb5cdc9279c38176ff0d98a3ac6ddd8e03c105aaf5d7a5a0ad7a"` |

### Full Stack & 4-Viewport Docker E2E Evidence (Coordinator Run Post-Final Edit)

| Check | Command | Result | Observed Output Summary |
|---|---|---|---|
| Full phase verification gate | `./scripts/verify-phase.ps1 -Phase P05` | PASS | Exited `0`: `dotnet build` (`0` warnings/errors), `dotnet format --verify-no-changes` (`0`), `Phase=P05` (`21/21` = 19 Domain + 2 Application), full backend (`144/144` = 70 Domain + 74 Application), Vitest (`4/4`), `npm run lint` + `typecheck` (`0`), `@P05` E2E (`38/38` across `desktop`, `tablet`, `mobile`, `small`), full `P00`–`P05` E2E regression (`220/220` across all 4 viewports) |

---

## 3. Artifacts, Wiring & Data-Flow Verification (Levels 1–4)

| Artifact | Level 1 (Exists) | Level 2 (Substantive) | Level 3 (Wired) | Level 4 (Data Flow) | Status |
|---|---|---|---|---|---|
| `backend/src/Taza.Domain/Inventory/StockEnums.cs` | ✓ | `StockMovementType`, `StockState`, `DamageRequestStatus`, `StockTransferStatus` | Used by `StockLedger`, `DamageRequest`, `StockTransfer`, `TazaDbContext` | String-converted enums persisted in PostgreSQL | ✓ VERIFIED |
| `backend/src/Taza.Domain/Inventory/StockMovement.cs` | ✓ | Immutable entity (`private` ctor, `private set`, no edit/delete methods, `Guid.CreateVersion7()`) | Created by `StockLedger.Post`, stored in `stock_movements` | Flows from handlers to `StockRepository.AddMovementAsync` | ✓ VERIFIED |
| `backend/src/Taza.Domain/Inventory/StockAlert.cs` | ✓ | `StockAlert` record + `StockStateCalculator.Compute` (`Out` <= 0, `Low` <= reorder, else `Ok`) | Called by `StockLedger.Post`, `StockRepository.ListBalancesAsync`, `StockInHandler` | Drives transition-only alerts & balance `state` projection | ✓ VERIFIED |
| `backend/src/Taza.Domain/Inventory/StockLedger.cs` | ✓ | Pure `Post(ItemLocation, StockPostRequest)` for all 9 movement types | Called by `StockInHandler`, `DamageRequest.Approve`, `CreateTransferHandler`, `ReceiveTransferHandler`, `StockCount.AddLine`, `MasterDataSeedService` | Mutates `ItemLocation` via `internal ApplyBalances` and emits `StockMovement` + optional `StockAlert` | ✓ VERIFIED |
| `backend/src/Taza.Domain/Inventory/ItemLocation.cs` | ✓ | `OnHand`/`Reserved` `private set`, `internal ApplyBalances` | Invoked exclusively by `StockLedger.Post` | Locked & persisted via `item_locations` | ✓ VERIFIED |
| `backend/src/Taza.Domain/Inventory/DamageRequest.cs` | ✓ | Photo guard (`VALIDATION_FAILED`), `Approve` -> `Damage`, `Reject` -> noop, `STOCK_DAMAGE_NOT_PENDING` | Used by `CreateDamageRequestHandler`, `DecideDamageRequestHandler`, `TazaDbContext` | Persisted in `damage_requests` | ✓ VERIFIED |
| `backend/src/Taza.Domain/Inventory/StockTransfer.cs` | ✓ | `Create` (`from != to`, `qty > 0`), `MarkReceived` (`STOCK_TRANSFER_NOT_PENDING`) | Used by `CreateTransferHandler`, `ReceiveTransferHandler`, `TazaDbContext` | Persisted in `stock_transfers` | ✓ VERIFIED |
| `backend/src/Taza.Domain/Inventory/StockCount.cs` & `StockCountLine.cs` | ✓ | Variance-only `Adjustment` postings; zero variance posts nothing | Used by `SubmitStockCountHandler`, `GetStockCountHandler`, `TazaDbContext` | Persisted in `stock_counts` & `stock_count_lines` | ✓ VERIFIED |
| `backend/src/Taza.Domain/Notifications/Notification.cs` | ✓ | `Create(...)`, `MarkRead()`, `Guid.CreateVersion7()` | Used by `StockAlertNotifier`, `NotificationHandlers`, `TazaDbContext` | Persisted in `notifications` | ✓ VERIFIED |
| `backend/src/Taza.Application/Features/Files/FileHandlers.cs` | ✓ | `CanUpload` includes `StockRequestDamage`; `CanAccess` (`OrderId is null`) allows uploader, SM, `StockApproveDamage`, `StockView` | Mapped by `FilesEndpoints` | Enables floor leads to upload/view damage photos | ✓ VERIFIED |
| `backend/src/Taza.Application/Features/Stock/StockAccess.cs` | ✓ | Store-scoped floor check (`SM` -> both, `PrintLead` -> `STORE_2F`, `GarmentLead` -> `STORE_6F`) | Called by `StockInHandler`, `CreateDamageRequestHandler`, `CreateTransferHandler`, `ReceiveTransferHandler`, `SubmitStockCountHandler` | Enforces `403 AUTH_FORBIDDEN` across stores | ✓ VERIFIED |
| `backend/src/Taza.Application/Features/Stock/StockDtos.cs` | ✓ | `[property: PriceField]` on `StockMovementDto.UnitCost` | Returned by `StockEndpoints` & `NotificationsEndpoints` | Server-omits `UnitCost` for roles without `prices.view` | ✓ VERIFIED |
| `backend/src/Taza.Application/Features/Stock/StockValidators.cs` | ✓ | FluentValidation rules; `StockCountLineValidator` allows negative `CountedQty` | Invoked by Stock handlers | Ensures `409 STOCK_NEGATIVE_NOT_ALLOWED` on negative count | ✓ VERIFIED |
| `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` | ✓ | All stock handlers + `StockAlertNotifier` + ascending `ItemId` lock order in counts | Registered in `Application/DependencyInjection.cs`, mapped by `StockEndpoints` | Transactional `WithTransactionAsync` + `TimeProvider` | ✓ VERIFIED |
| `backend/src/Taza.Application/Features/Notifications/NotificationHandlers.cs` | ✓ | Owner-scoped `ListNotificationsHandler` & `MarkNotificationReadHandler` | Registered in DI, mapped by `NotificationsEndpoints` | Queries/mutates user's own notifications | ✓ VERIFIED |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs` | ✓ | `LockOrCreateItemLocationAsync` (`SELECT ... FOR UPDATE` + `INSERT ... ON CONFLICT DO NOTHING`) | Registered in `Infrastructure/DependencyInjection.cs` | Serializes concurrent stock posts on PostgreSQL | ✓ VERIFIED |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs` | ✓ | Active `SM`, `FM`, and matching floor lead alert recipients | Registered in `Infrastructure/DependencyInjection.cs` | Persists & queries `notifications` | ✓ VERIFIED |
| `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | ✓ | Idempotent `stock-paper-1200` scenario (`1200` `PAPER-A4-80` at `STORE_2F`, `SEED-001`) | Exposed via `/api/test/seed` in Testing | Uses `StockLedger.Post` directly | ✓ VERIFIED |
| `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | ✓ | `ResetAsync` truncates all 6 P05 tables in FK-safe order | Exposed via `/api/test/reset` in Testing | Clean state per E2E test | ✓ VERIFIED |
| `backend/src/Taza.Api/Endpoints/StockEndpoints.cs` | ✓ | 11 routes under `/api/stock`, `Guid? = null` request records, 0 `PUT`/`PATCH`/`DELETE` | Mapped in `Program.cs` | Full RBAC + ProblemDetails mapping | ✓ VERIFIED |
| `backend/src/Taza.Api/Endpoints/NotificationsEndpoints.cs` | ✓ | `GET /api/notifications`, `POST /api/notifications/{id}/read` | Mapped in `Program.cs` | Authenticated user-scoped alerts | ✓ VERIFIED |
| `frontend/src/api/stock.ts` & `notifications.ts` | ✓ | Typed `authenticatedFetch` + `readProblem` wrappers | Imported by `pages/stock/index.tsx` & `AppHeader.tsx` | Connects UI to `/api/stock` & `/api/notifications` | ✓ VERIFIED |
| `frontend/src/components/ResponsiveList.tsx` | ✓ | Optional `rowTestId` prop on desktop `<Table onRow>` | Used by `pages/stock/index.tsx` | Exposes `stock-balance-row` / `stock-balance-card` | ✓ VERIFIED |
| `frontend/src/components/AppHeader.tsx` | ✓ | Notification bell badge + responsive `Drawer` (`notifications-list`) + mark read | Rendered in `AppLayout.tsx` | Displays live `listNotifications()` alerts | ✓ VERIFIED |
| `frontend/src/pages/stock/index.tsx` | ✓ | Balances, Stock In, Damage Request/Approvals, Transfers, Stock Count, Movements | Registered at `/stock` in `App.tsx` & `AppLayout.tsx` | Live API data, camera upload via `uploadFile`, all 12 `data-testid`s | ✓ VERIFIED |
| `frontend/e2e/tests/p05-inventory.spec.ts` | ✓ | All 11 `E2E-05-01..11` tests across 4 viewports | Executed by `verify-phase.ps1 -Phase P05` | `38/38` passing with zero horizontal scroll | ✓ VERIFIED |

---

## 4. Requirement, Task, Test ID & `data-testid` Coverage Matrix

### Requirements (`INVT-01`, `INVT-02`)

| Requirement | Plan(s) | Key Implementation Artifacts | Test Evidence | Status |
|---|---|---|---|---|
| `INVT-01` | `06-01`, `06-02`, `06-03` | `StockEnums.cs`, `StockMovement.cs`, `ItemLocation.cs`, `StockLedger.cs`, `StockRepository.cs`, `StockHandlers.cs`, `StockDtos.cs`, `StockValidators.cs`, `StockEndpoints.cs`, `20261219150223_P05_Inventory.cs`, `MasterDataSeedService.cs`, `IdentitySeedService.cs`, `stock.ts`, `pages/stock/index.tsx` | `UT-05-01..07`, `UT-05-20..21`, `E2E-05-01..02`, `E2E-05-05`, `E2E-05-10`, 0 `PUT`/`PATCH`/`DELETE` routes | ✓ SATISFIED |
| `INVT-02` | `06-01`, `06-02`, `06-03` | `StockAlert.cs`, `DamageRequest.cs`, `StockTransfer.cs`, `StockCount.cs`, `StockCountLine.cs`, `Notification.cs`, `FileHandlers.cs`, `NotificationHandlers.cs`, `NotificationRepository.cs`, `NotificationsEndpoints.cs`, `notifications.ts`, `AppHeader.tsx`, `pages/stock/index.tsx` | `UT-05-08..19`, `E2E-05-03..04`, `E2E-05-06..09`, `E2E-05-11` | ✓ SATISFIED |

### Spec Tasks (`T05-01`..`T05-10`), Test IDs & Exit Checklist (`docs/phases/P05-inventory.md`)

- **Tasks `T05-01`..`T05-10`:** All 10 tasks verified in live code (`StockLedger` + row lock, `POST /api/stock/in`, `GET /api/stock`, `DamageRequest` + decision, `StockTransfer` + receive, `StockCount` + variance report, `GET /api/stock/movements`, `StockAlert` -> `Notification` + `GET /api/notifications`, `stock-paper-1200` seed, and full mobile-first Stock UI).
- **All 21 `UT-05-01`..`21`:** Verified exact test markers and `[Trait("Phase", "P05")]` across `StockLedgerTests.cs` (`UT-05-01..07`), `StockStateTests.cs` (`UT-05-08..10`), `StockAlertTests.cs` (`UT-05-11..14`), `DamageRequestTests.cs` (`UT-05-15..18`), `StockCountTests.cs` (`UT-05-19`), and `StockPermissionTests.cs` (`UT-05-20..21`). All 21 passing with zero `Skip` attributes.
- **All 11 `E2E-05-01`..`11`:** Verified exact test names and tags (`@P05`, `@floor`, `@api`) in `frontend/e2e/tests/p05-inventory.spec.ts` with zero `test.fixme` or `test.skip`, all passing (`38/38` `@P05` / `220/220` full suite across all 4 viewports).
- **All 12 required `data-testid`s (13 hooks):** Verified verbatim on disk:
  - `stock-in` (`frontend/src/pages/stock/index.tsx#L1085,#L1148`)
  - `stock-balance-row` (`frontend/src/pages/stock/index.tsx#L812` via `ResponsiveList.tsx#L33`)
  - `stock-balance-card` (`frontend/src/pages/stock/index.tsx#L813` via `ResponsiveList.tsx#L47`)
  - `stock-state-tag` (`frontend/src/pages/stock/index.tsx#L540,#L555`)
  - `damage-request` (`frontend/src/pages/stock/index.tsx#L1100,#L1201`)
  - `damage-approvals` (`frontend/src/pages/stock/index.tsx#L822-L825`)
  - `damage-approve` (`frontend/src/pages/stock/index.tsx#L660,#L851`)
  - `damage-reject` (`frontend/src/pages/stock/index.tsx#L670,#L861`)
  - `stock-transfer` (`frontend/src/pages/stock/index.tsx#L1118,#L1259`)
  - `transfer-receive` (`frontend/src/pages/stock/index.tsx#L730,#L911`)
  - `stock-count` (`frontend/src/pages/stock/index.tsx#L929,#L933`)
  - `movement-history` (`frontend/src/pages/stock/index.tsx#L1006`)
  - `notifications-list` (`frontend/src/components/AppHeader.tsx#L112`)
- **Exit checklist (`docs/phases/P05-inventory.md#L68-L69`):** Both checkboxes ticked `[x]`.

---

## 5. Threat Mitigation Verification (`T-06-01`..`T-06-07`)

| Threat ID | Mitigation Verified in Code | Verification Evidence |
|---|---|---|
| `T-06-01` | `StockMovement` has no update/delete methods; `ItemLocation.OnHand`/`Reserved` are `private set` with `internal ApplyBalances` callable only by `StockLedger`; negative balances return `STOCK_NEGATIVE_NOT_ALLOWED`. | `StockMovement.cs`, `ItemLocation.cs`, `StockLedger.cs`, `UT-05-01..07`. |
| `T-06-02` | `DamageRequest` enforces `PhotoFileId != Guid.Empty` (`VALIDATION_FAILED`), rejects double decisions (`STOCK_DAMAGE_NOT_PENDING`), records `RequestedBy`/`DecidedBy`/`At`; `StockTransfer` rejects duplicate receive (`STOCK_TRANSFER_NOT_PENDING`); `StockCount` records `SystemQty`, `CountedQty`, `Variance`, `AdjustmentMovementId`. | `DamageRequest.cs`, `StockTransfer.cs`, `StockCount.cs`, `UT-05-15..19`. |
| `T-06-03` | `StockEndpoints` enforces `PermissionMatrix` (`stock.*`) and handlers enforce floor scope via `StockAccess` (`PrintLead` -> `STORE_2F`, `GarmentLead` -> `STORE_6F`, `403 AUTH_FORBIDDEN`); `FileAuthorization.CanUpload` adds only `Permissions.StockRequestDamage`. | `StockAccess.cs`, `StockEndpoints.cs`, `FileHandlers.cs`, `UT-05-20..21`, `E2E-05-10`. |
| `T-06-04` | `StockMovementDto.UnitCost` carries `[property: PriceField]` so `PriceFieldJsonTypeInfoModifier` omits it completely for roles without `prices.view`. | `StockDtos.cs#L32`, `frontend/src/api/stock.ts#L37` (`unitCost?: number`). |
| `T-06-05` | `StockRepository.LockOrCreateItemLocationAsync` serializes balance updates via `INSERT ... ON CONFLICT DO NOTHING` + `SELECT ... FOR UPDATE`; `SubmitStockCountHandler` locks rows sorted ascending by `ItemId`; zero `PUT`/`PATCH`/`DELETE` routes exist in `StockEndpoints.cs`. | `StockRepository.cs#L48-L72`, `StockHandlers.cs#L689-L715`, `StockEndpoints.cs`. |
| `T-06-06` | UI renders `unitCost` only when present in API JSON; `NotificationsEndpoints` and `NotificationHandlers` scope reads and mark-read mutations strictly to `currentUser.UserId`. | `pages/stock/index.tsx`, `NotificationHandlers.cs#L16-L54`, `AppHeader.tsx`. |
| `T-06-07` | UI hides SM-only controls when lacking permissions while the API enforces all authorization rules independently (`403 AUTH_FORBIDDEN`). | `accessControl.ts`, `pages/stock/index.tsx`, `E2E-05-10`. |

---

## 6. Prohibitions & Anti-Pattern Scan

- **`frontend/src/theme.ts` untouched:** Verified `git diff -- frontend/src/theme.ts` returns empty output; zero hex color literals in P05 `.ts`/`.tsx` files.
- **Immutable ledger:** Verified 0 `MapPut`/`MapPatch`/`MapDelete` calls in `StockEndpoints.cs` and no edit/delete methods on `StockMovement.cs`.
- **Negative stock counts reach domain ledger:** Verified `StockCountLineValidator` intentionally omits `>= 0` on `CountedQty` so `E2E-05-05` receives `409 STOCK_NEGATIVE_NOT_ALLOWED`.
- **Price redaction:** Verified `[property: PriceField]` on `StockMovementDto.UnitCost`.
- **Time/ID & debt-marker hygiene:** Verified zero `DateTime.Now`, `DateTime.UtcNow`, `DateTimeOffset.UtcNow`, `Guid.NewGuid()`, `TBD`, `FIXME`, `XXX`, `TODO`, `HACK`, or `PLACEHOLDER` markers across all P05 files (`Guid.CreateVersion7()` and `TimeProvider` used throughout).
- **Zero skipped or weakened tests:** Verified zero `test.fixme`, `test.skip`, or `Skip =` in all P05 backend and Playwright test files.
- **Zero new packages:** No NuGet or npm packages added across `06-01`..`06-03`.
- **Locales & ESLint:** `npm run lint` (`i18next/no-literal-string`) and `npm run test:unit` (`i18n.test.ts` key parity between `en.json` and `am.json`) both passed via `verify-phase.ps1 -Phase P05`.

---

## 7. Optional Human Spot-Check Note

All functional, RBAC, price-redaction, i18n (`en`/`am`), append-only ledger, alert idempotency, touch-target (`>= 44x44` px), `inputmode="numeric"`, camera `capture="environment"`, and zero-horizontal-scroll requirements across all 4 viewports are verified by automated tests (`144/144` backend, `4/4` Vitest, `220/220` Playwright). Physical mobile ergonomics of the bottom-sheet stock drawers and wrapping 5-tab navigation on a `360x640` device remain an optional visual spot-check only (non-blocking).
