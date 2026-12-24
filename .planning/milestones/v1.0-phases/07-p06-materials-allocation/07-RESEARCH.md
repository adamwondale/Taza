# Phase 7: P06 – Materials and Stock Allocation — Research

**Researched:** 2026-12-19  
**Domain:** .NET 10 / EF Core / PostgreSQL row-locked stock reservation + React/Refine/AntD order materials UI  
**Confidence:** HIGH (all in-repo types, enums, permissions, seed keys, and repository locking patterns verified directly from source files)

## Summary

Phase 7 (`P06`) builds on the existing P03/P04 order aggregate, P05 `StockLedger` + `ItemLocation` row-locking infrastructure, and P05 `Notification` persistence. The domain already declares `MaterialStatus` (`NotDefined`, `External`, `AwaitingClientMaterial`, `Shortage`, `Ready`), `StockMovementType.Reserve`/`Release`, `Permissions.OrdersDefineMaterials`, and `Permissions.OrdersReceiveClientMaterial`, as well as `StockRepository.LockOrCreateItemLocationAsync` with PostgreSQL `SELECT ... FOR UPDATE`.

The core engineering work is:
1. Adding `MaterialRequirement` and `ClientMaterialReceipt` entities + EF Core migration + `IdentitySeedService.ResetAsync` truncate entries.
2. Implementing pure `MaterialStatusCalculator` and `MaterialAllocator` (with deterministic ascending `(ItemId, LocationId)` lock ordering, delta Reserve/Release movements, shortage alerts to FM/SM, and zero stock movements for client-supplied lines).
3. Wiring `StockInHandler` to auto-complete `Shortage` orders oldest-deadline-first inside the same transaction, and wiring `CancelOrderHandler` to release all open reservations atomically.
4. Adding Materials endpoints (`GET/PUT /api/orders/{id}/materials`, `POST /api/orders/{id}/materials/{lineId}/receipts`) and introducing AntD `<Tabs>` on `OrderShowPage` with a responsive mobile-first Materials tab (`tab-materials`).

**Primary recommendation:** Put all allocation/diff/lock-ordering/status logic in a single reusable `MaterialAllocator` service invoked by (a) `PutOrderMaterialsHandler`, (b) `StockInHandler`, and (c) `CancelOrderHandler`, so row-locking and `MaterialStatus` invariants have one source of truth.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| `MaterialStatus` calculation & edit-lock guard | Domain (`Taza.Domain`) | Application (`Taza.Application`) | Pure rules testable without DB (`UT-06-01..05`, `UT-06-14`) |
| `MaterialRequirement` & `ClientMaterialReceipt` entities | Domain (`Taza.Domain`) | Infrastructure (`TazaDbContext`) | Invariants on quantities, sources, stages, and receipt sums (`UT-06-16`) |
| Row-locked reservation/release (`MaterialAllocator`) | Application + Infrastructure | Database (`SELECT ... FOR UPDATE`) | Prevents overselling under concurrent `PUT` calls (`E2E-06-08`) |
| Shortage auto-completion on `StockIn` | Application (`StockInHandler`) | Database (same transaction) | Re-allocates `Shortage` orders ordered by `Deadline ASC` (`UT-06-12`) |
| Reservation release on order cancel | Application (`CancelOrderHandler`) | Database (same transaction) | Atomic with `OrderStatus.Cancelled` transition (`UT-06-13`) |
| Materials API & RBAC enforcement | API (`OrdersEndpoints`) | Application handlers | Server-owned `orders.define-materials` and `orders.receive-client-material` checks |
| Order Materials tab, progress bars, receipt dialog | Browser / Client (React + AntD) | — | Displays API state; read-only for `FirstManager` (`E2E-06-07`, `E2E-06-09`) |

## Standard Stack

No new NuGet or npm packages are required for P06. Existing verified workspace toolchain:
- **.NET SDK:** `10.0.403` [VERIFIED: `dotnet --version`]
- **Node.js / npm:** `v24.16.0` / `12.0.2` [VERIFIED: `node --version; npm --version`]
- **Backend:** EF Core + Npgsql (`TazaDbContext`), FluentValidation, xUnit + Shouldly, `TimeProvider`
- **Frontend:** React + Vite + Refine + Ant Design v5 + `react-i18next` (`am`/`en`), Playwright (4 viewports)

## Codebase Baseline & Verbatim Findings

### 1. Existing Order & Enums
`Order.cs` already stores `MaterialStatus` (`[VERIFIED: backend/src/Taza.Domain/Orders/Order.cs:32]`), initialized to `MaterialStatus.NotDefined` (`[VERIFIED: backend/src/Taza.Domain/Orders/Order.cs:112]`), and currently has **no setter method**:
```csharp
public MaterialStatus MaterialStatus { get; private set; }
```
`MaterialStatus` enum values (`[VERIFIED: backend/src/Taza.Domain/Orders/OrderEnums.cs:17-24]`):
```csharp
public enum MaterialStatus
{
    NotDefined,
    External,
    AwaitingClientMaterial,
    Shortage,
    Ready,
}
```
`OrderStatus` enum values (`[VERIFIED: backend/src/Taza.Domain/Orders/OrderStatus.cs:3-20]`):
```csharp
public enum OrderStatus
{
    PendingReview,
    DesignInProgress,
    ProofUploaded,
    AwaitingDesignApproval,
    DesignApproved,
    SampleInProduction,
    SampleReady,
    AwaitingSampleApproval,
    SampleApproved,
    MassProductionActive,
    ProductionCompleted,
    ReadyForDelivery,
    DeliveredAndClosed,
    OnHold,
    Cancelled,
}
```
`OrderCategory` enum values (`[VERIFIED: backend/src/Taza.Domain/Orders/OrderEnums.cs:3-8]`):
```csharp
public enum OrderCategory
{
    Printing,
    Garment,
    Mixed,
}
```
- **Action needed on `Order`:** Add `internal void SetMaterialStatus(MaterialStatus status)` (or `public void SetMaterialStatus(MaterialStatus status)`) and an edit-lock helper, e.g. `CanEditMaterials()`:
  locked (`ORDER_LOCKED`, HTTP 409) when `Status is OrderStatus.MassProductionActive or OrderStatus.ProductionCompleted or OrderStatus.ReadyForDelivery or OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled`.

### 2. Existing Stock Ledger & Row Locking
`ItemLocation` (`[VERIFIED: backend/src/Taza.Domain/Inventory/ItemLocation.cs:19-41]`):
```csharp
public decimal OnHand { get; private set; }
public decimal Reserved { get; private set; }
public decimal Available => OnHand - Reserved;
internal void ApplyBalances(decimal onHand, decimal reserved)
```
`Location` constants (`[VERIFIED: backend/src/Taza.Domain/Inventory/Location.cs:5-6]`):
```csharp
public const string Store2F = "STORE_2F";
public const string Store6F = "STORE_6F";
```
`StockLedger.Post` (`[VERIFIED: backend/src/Taza.Domain/Inventory/StockLedger.cs:48-70]`):
- `StockMovementType.Reserve`: fails with `STOCK_INSUFFICIENT` if `request.Quantity > available`; otherwise `newReserved = reserved + request.Quantity`, `storedQuantity = request.Quantity`.
- `StockMovementType.Release`: fails with `STOCK_NEGATIVE_NOT_ALLOWED` if `request.Quantity > reserved`; otherwise `newReserved = reserved - request.Quantity`, `storedQuantity = -request.Quantity`.
- Both keep `OnHand` unchanged and return `StockAlert` if `StockState` (`Ok`/`Low`/`Out`) changes.

`StockRepository.LockOrCreateItemLocationAsync` (`[VERIFIED: backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs:48-72]`):
- Already executes `SELECT * FROM item_locations WHERE item_id = {itemId} AND location_id = {locationId} FOR UPDATE`.
- If missing, inserts with `ON CONFLICT (item_id, location_id) DO NOTHING` and re-selects `FOR UPDATE`.
- **Deadlock prevention:** Always sort distinct `(ItemId, LocationId)` keys ascending before calling `LockOrCreateItemLocationAsync`.

### 3. Existing Permissions (`PermissionMatrix`)
`Permissions.cs` already defines both constants (`[VERIFIED: backend/src/Taza.Application/Common/Auth/Permissions.cs:13-14]`):
```csharp
public const string OrdersDefineMaterials = "orders.define-materials";
public const string OrdersReceiveClientMaterial = "orders.receive-client-material";
```
Role assignments (`[VERIFIED: backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:12-82]`):
- `orders.define-materials`: **SecondManager only** (FM lacks it → `403 AUTH_FORBIDDEN` for `PUT /api/orders/{id}/materials`, matching `UT-06-15` and `E2E-06-07`).
- `orders.receive-client-material`: `FirstManager`, `SecondManager`, `PrintLead`, `GarmentLead`.
- `orders.view`: `FirstManager`, `SecondManager`, `Designer`, `Accountant`.
- Note: `PrintLead`/`GarmentLead` do NOT have `orders.view` in `PermissionMatrix.cs`. For `GET /api/orders/{id}/materials`, require `Permissions.OrdersView` (and if floor roles ever call receipts in UI later, they have `orders.receive-client-material`).

### 4. Existing Notifications
`NotificationRepository.GetAlertRecipientIdsAsync` (`[VERIFIED: backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs:38-49]`) returns active `SecondManager`, `FirstManager`, **and** floor Lead for `locationFloor`.
- For P06 shortage alerts (`T06-05`, `E2E-06-02`: notify **SM and FM**), add `GetManagerRecipientIdsAsync(CancellationToken)` to `INotificationRepository` / `NotificationRepository` returning active `Role.SecondManager` and `Role.FirstManager` user IDs.
- Notification title/body format should contain `"Shortage"` and the missing quantity (e.g. Title: `$"Shortage {itemCode}"`, Body: `$"Shortage on {order.OrderNo}: {itemCode} missing {missingQty:0.###} {unit}."`) to satisfy `E2E-06-02`.

### 5. Existing Handlers to Hook
- **`StockInHandler`** (`[VERIFIED: backend/src/Taza.Application/Features/Stock/StockHandlers.cs:106-195]`):
  - Runs inside `unitOfWork.WithTransactionAsync`.
  - After `StockLedger.Post(StockIn)` and `stock.AddMovementAsync(...)`, call `materialAllocator.AutoCompleteShortageOrdersAsync(item.Id, location.Id, location.Code, now, currentUser.UserId, ct)` **before** `unitOfWork.SaveChangesAsync(ct)`.
  - Notice `StockInHandler` already holds the `FOR UPDATE` lock on `itemLocation` for `(item.Id, location.Id)`! Passing the already-locked `ItemLocation` avoids re-querying/re-locking inside the same transaction.
- **`CancelOrderHandler`** (`[VERIFIED: backend/src/Taza.Application/Features/Orders/OrderHandlers.cs:497-521]`):
  - Currently calls `OrderHandlerSupport.ExecuteActionAsync` directly.
  - Inject `MaterialAllocator` (or `IMaterialReservationReleaser`) and run `ReleaseAllForOrderAsync(order, actorId, now, ct)` inside the same `unitOfWork.WithTransactionAsync` when `cancel` succeeds.

### 6. Seed Scenarios & DB Truncate
`MasterDataSeedService.SeedScenarioAsync` (`[VERIFIED: backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs:46-59]`):
```csharp
"client-basic" => await SeedClientBasicAsync(cancellationToken),
"items-basic" => await SeedItemsBasicAsync(cancellationToken),
"stock-paper-1200" => await SeedStockPaper1200Async(cancellationToken),
"order-pending-printing" => await SeedOrderPendingPrintingAsync(cancellationToken),
"order-awaiting-design-approval" => await SeedOrderAwaitingDesignApprovalAsync(cancellationToken),
```
- `items-basic` seeds `PAPER-A4-80` (`STORE_2F`, reorder `200`, unit `sheet`) and `FABRIC-COTTON` (`STORE_6F`, reorder `50`, unit `metre`).
- `stock-paper-1200` seeds `PAPER-A4-80` with `StockIn 1200` at `STORE_2F`.
- `order-pending-printing` seeds a Printing order (`A4 Flyers`).
- **Add for P06 tests:** `order-pending-garment` (Garment order with a `Garment` line + `SizeBreakdown`, e.g. `{"M": 50}`, so `E2E-06-04` can seed a Garment order directly).
- **`IdentitySeedService.ResetAsync`** (`[VERIFIED: backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs:54-60]`): Must prepend `client_material_receipts, material_requirements,` to the `TRUNCATE TABLE` statement.

### 7. Latest EF Core Migration
`20261219150223_P05_Inventory.cs` [VERIFIED: directory listing]. Add a new migration `P06_MaterialsAndAllocation` for `material_requirements` and `client_material_receipts`.

### 8. Frontend Baseline
- `frontend/src/pages/orders/show.tsx` currently renders cards vertically with **no `<Tabs>` component** (`[VERIFIED: frontend/src/pages/orders/show.tsx:189-469]`).
  - Wrap order detail content in AntD `<Tabs>` with Overview (`tab-overview`) and Materials (`tab-materials`) tabs.
  - Keep existing cards intact inside the Overview tab so no P03/P04 E2E selectors regress.
- `frontend/src/api/contracts.ts` defines `Order`, `OrderDetail`, `OrderLine`, etc. Add `MaterialSource`, `MaterialStage`, `MaterialRequirementDto`, `ClientMaterialReceiptDto`, `OrderMaterialsDto`, `PutOrderMaterialsRequest`, `CreateClientReceiptRequest`.
- Add API helpers in `frontend/src/api/orders.ts`:
  - `getOrderMaterials(orderId)` → `GET /api/orders/{id}/materials`
  - `putOrderMaterials(orderId, body)` → `PUT /api/orders/{id}/materials`
  - `createClientMaterialReceipt(orderId, lineId, body)` → `POST /api/orders/{id}/materials/{lineId}/receipts`

## Architecture Patterns

### System Architecture Diagram

```mermaid
flowchart LR
    UI["OrderShowPage\nMaterials Tab (D+M)"] --> API["OrdersEndpoints\nGET/PUT /materials\nPOST /receipts"]
    StockUI["StockIn Page / API"] --> StockIn["StockInHandler"]
    CancelUI["Order Cancel Action"] --> Cancel["CancelOrderHandler"]

    API --> Handlers["PutOrderMaterialsHandler\nCreateClientReceiptHandler"]
    Handlers --> Alloc["MaterialAllocator"]
    StockIn -->|"auto-complete\nDeadline ASC"| Alloc
    Cancel -->|"release all"| Alloc

    Alloc --> Lock["StockRepository\nLockOrCreateItemLocationAsync\n(sorted ItemId, LocationId)"]
    Lock --> Ledger["StockLedger.Post\n(Reserve / Release)"]
    Alloc --> Status["MaterialStatusCalculator"]
    Alloc --> Notify["NotificationRepository\n(SM + FM Shortage Alert)"]
    Alloc --> DB[("PostgreSQL\nmaterial_requirements\nclient_material_receipts\nitem_locations\nstock_movements")]
```

### Domain Model (`Taza.Domain/Orders/`)
Add enums (camelCase JSON via global `JsonStringEnumConverter`):
- `MaterialSource { Taza, Client }`
- `MaterialStage { Sample, Production }`

Add entities:
- `MaterialRequirement`:
  - `Id` (`Guid`, v7)
  - `OrderId` (`Guid`)
  - `OrderLineId` (`Guid?`, null = whole order)
  - `ItemId` (`Guid?`, required for `Taza`, optional for `Client` free-text)
  - `Description` (`string`, max 512)
  - `Quantity` (`decimal(14,3)`, `> 0`)
  - `Unit` (`string`, max 64)
  - `Source` (`MaterialSource`)
  - `Stage` (`MaterialStage`)
  - `ReservedQty` (`decimal(14,3)`, default 0)
  - `IssuedQty` (`decimal(14,3)`, default 0)
  - `ReturnedQty` (`decimal(14,3)`, default 0)
  - `Receipts` (`List<ClientMaterialReceipt>`)
  - Computed/helper: `ReceivedQty => Receipts.Sum(r => r.QtyReceived)`
- `ClientMaterialReceipt`:
  - `Id` (`Guid`, v7)
  - `MaterialRequirementId` (`Guid`)
  - `QtyReceived` (`decimal(14,3)`, `> 0`)
  - `ReceivedBy` (`Guid`)
  - `ReceivedAt` (`DateTimeOffset`)
  - `ConditionNote` (`string?`, max 1000)

### Store Resolution Rule (`T06-02`, `UT-06-08`)
- If `line.OrderLineId` is set, find that `OrderLine`: `OrderLineKind.Garment` → `Location.Store6F`, `OrderLineKind.Print` → `Location.Store2F`.
- Else use `order.Category`: `OrderCategory.Garment` → `Location.Store6F`, otherwise (`Printing`/`Mixed`) → `Location.Store2F`.

### `MaterialStatusCalculator` (`T06-03`, `UT-06-01..05`)
Exact SRS §4.3 precedence:
1. `lines.Count == 0` → `MaterialStatus.NotDefined`
2. Any `line.Source == MaterialSource.Taza && line.ReservedQty < line.Quantity` → `MaterialStatus.Shortage`
3. Else any `line.Source == MaterialSource.Client && line.ReceivedQty < line.Quantity` → `MaterialStatus.AwaitingClientMaterial`
4. Else all `line.Source == MaterialSource.Client` → `MaterialStatus.External`
5. Else → `MaterialStatus.Ready`

### Allocation Algorithm (`MaterialAllocator`)
1. **Replace lines (`PUT /api/orders/{id}/materials`):**
   - Check `order.CanEditMaterials()` → if false, return `ORDER_LOCKED` (409).
   - Match existing lines by `Id` (when supplied in request) to preserve `ReservedQty` and existing `ClientMaterialReceipt`s.
   - Any existing `Taza` line **not** retained in the new set: queue its full `ReservedQty` for `StockMovementType.Release`.
   - Sort all distinct `(ItemId, LocationId)` keys from removed + retained/new `Taza` lines ascending by `(ItemId, LocationId)` and lock each via `LockOrCreateItemLocationAsync`.
   - First execute all `Release` movements (removed lines + lines whose new `Quantity < ReservedQty` or switched `Taza` → `Client` / changed `ItemId`), freeing `Available` stock before reserving new demand.
   - Next, for each `Taza` line in order where `ReservedQty < Quantity`, reserve `min(Quantity - ReservedQty, itemLocation.Available)` via `StockLedger.Post(Reserve)` and increment `line.ReservedQty`.
   - Persist any `StockAlert` from `StockLedger.Post` via `StockAlertNotifier.PersistAlertAsync`.
   - Recompute `order.SetMaterialStatus(newStatus)`. If `previousStatus != MaterialStatus.Shortage && newStatus == MaterialStatus.Shortage` (or shortage occurred entering Shortage), persist shortage notifications for active `SecondManager` + `FirstManager` with item code and missing quantity.
2. **Auto-complete on `StockIn`:**
   - Inside `StockInHandler`'s transaction, after `StockIn` post, while `itemLocation.Available > 0`:
   - Query `Shortage` orders needing `(itemId, locationId)` ordered by `Order.Deadline ASC, Order.CreatedAt ASC, Order.Id ASC`.
   - For each matching line on each order, reserve `min(line.Quantity - line.ReservedQty, itemLocation.Available)`, recompute `order.SetMaterialStatus(...)`, save changes.
3. **Release on `Cancel`:**
   - Lock distinct `(ItemId, LocationId)` pairs for all order `Taza` lines with `ReservedQty > 0` in ascending order.
   - Post `StockMovementType.Release` for each `ReservedQty`, set `ReservedQty = 0`, persist any `StockAlert`.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Row-level stock lock | Optimistic retry loop / in-memory mutex | `StockRepository.LockOrCreateItemLocationAsync` | Already implements PostgreSQL `SELECT ... FOR UPDATE` with `ON CONFLICT DO NOTHING` |
| Stock balance updates | Manual `itemLocation.Reserved += qty` | `StockLedger.Post(...)` | Keeps ledger movements, balances, and `StockState` alert transitions consistent |
| Role checks | Hard-coded role strings in endpoints | `Permissions.OrdersDefineMaterials` / `OrdersReceiveClientMaterial` | Single source of truth in `PermissionMatrix` |
| Mobile layout | Custom media CSS hacks | `useMediaQuery('(min-width: 768px)')` + AntD `Card`/`Progress`/`Drawer` | Matches `OrderShowPage` and `StockPage` conventions |

## Common Pitfalls

1. **Deadlocks on concurrent multi-item `PUT /api/orders/{id}/materials`:** Always lock `(ItemId, LocationId)` in strictly ascending order before posting any movement.
2. **Losing `ReservedQty` on `PUT` full-list replace:** If the UI omits `line.id` when saving an edit, treating every line as "removed + re-added" works if releases run **before** reserves, **Wait:** on the same order with concurrent `PUT`s, matching by `Id` (and releasing removed/reduced lines first) avoids transiently dropping your own reservation to another waiting order. Ensure UI sends `id` for existing lines!
3. **Forgetting to update `MaterialStatus` when `ClientMaterialReceipt` completes a line:** `POST /api/orders/{id}/materials/{lineId}/receipts` must recompute `order.SetMaterialStatus(...)` after adding the receipt so `AwaitingClientMaterial` transitions to `External` or `Ready` (`E2E-06-04`).
4. **Re-alerting on every `StockIn`:** Only send `MaterialShortage` notification when an order **enters** `Shortage` (not when a partial `StockIn` leaves it still short).
5. **Allowing `Client` lines to touch stock:** Never call `LockOrCreateItemLocationAsync` or `StockLedger.Post` for `MaterialSource.Client` (`UT-06-11`).
6. **Horizontal scroll at `360x640`:** Never render an unwrapped AntD `Table` on `< md`; render stacked `Card` rows with AntD `<Progress>` bars (`E2E-06-09`).
7. **Missing `TRUNCATE` in `IdentitySeedService.ResetAsync`:** Forgetting `client_material_receipts, material_requirements` will cause E2E tests to fail with foreign-key errors on `resetDb`.

## Required `data-testid`s (`docs/phases/P06-materials-allocation.md`)

- `tab-materials` — Materials tab trigger on `OrderShowPage`
- `material-status` — `MaterialStatus` chip/tag
- `material-line` — Each material line row/card
- `material-add` — Button to add a new material line
- `material-save` — Save button calling `PUT /api/orders/{id}/materials`
- `material-reserved-<lineIndex>` — Per-line reserved/needed progress text/bar (0-based index)
- `client-receipt` — Button/trigger to open client material receipt dialog/drawer on a Client line

## Open Questions

None — all requirements, rules, error codes (`ORDER_LOCKED`, `AUTH_FORBIDDEN`, `STOCK_INSUFFICIENT`, `VALIDATION_FAILED`), permissions, and test assertions are fully specified in `docs/phases/P06-materials-allocation.md` and `docs/02-backend-guide.md`.

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Backend unit tests | xUnit + Shouldly (`dotnet test backend/Taza.sln --filter "Phase=P06"`) |
| Frontend unit tests | Vitest (`npm test` in `frontend/`) |
| E2E tests | Playwright 4 viewports (`desktop`, `tablet`, `mobile`, `small`) — `e2e/tests/p06-materials.spec.ts` |
| Concurrency stress gate | `npx playwright test e2e/tests/p06-materials.spec.ts -g "E2E-06-08" --repeat-each=10` |

### Phase Requirements → Test Map
| Test ID | Behavior | Type |
|---------|----------|------|
| `UT-06-01..05` | `MaterialStatusCalculator` exact SRS §4.3 rules | Unit (`Taza.Domain.Tests`) |
| `UT-06-06..13` | `MaterialAllocator` full/partial/6F/reduce/remove/client/StockIn-FIFO/cancel | Unit (`Taza.Application.Tests`) |
| `UT-06-14..15` | `ORDER_LOCKED` after mass production auth; `AUTH_FORBIDDEN` for FM | Unit (`Taza.Application.Tests`) |
| `UT-06-16` | Client receipts sum to needed → received | Unit (`Taza.Domain.Tests`) |
| `E2E-06-01..09` | AT-01, AT-02, StockIn completion, client receipt, reduce, cancel, FM read-only, concurrent race, small viewport | E2E (Playwright) |

## Sources

### Primary (HIGH confidence — read directly this session)
- `docs/phases/P06-materials-allocation.md`
- `docs/02-backend-guide.md`
- `docs/03-frontend-guide.md`
- `docs/05-ui-screens.md`
- `backend/src/Taza.Domain/Orders/Order.cs`
- `backend/src/Taza.Domain/Orders/OrderEnums.cs`
- `backend/src/Taza.Domain/Orders/OrderStatus.cs`
- `backend/src/Taza.Domain/Orders/OrderStateMachine.cs`
- `backend/src/Taza.Domain/Inventory/ItemLocation.cs`
- `backend/src/Taza.Domain/Inventory/Location.cs`
- `backend/src/Taza.Domain/Inventory/StockLedger.cs`
- `backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs`
- `backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs`
- `backend/src/Taza.Application/Common/Auth/Permissions.cs`
- `backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs`
- `backend/src/Taza.Application/Features/Stock/StockHandlers.cs`
- `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs`
- `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs`
- `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs`
- `frontend/src/pages/orders/show.tsx`
- `frontend/src/api/orders.ts`
- `frontend/src/api/stock.ts`
- `frontend/e2e/support/helpers.ts`
- `frontend/e2e/support/auth.ts`
