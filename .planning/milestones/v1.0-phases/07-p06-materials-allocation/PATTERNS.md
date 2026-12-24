# Phase 7: P06 - Materials & Allocation - Pattern Map

**Mapped:** 2026-12-19
**Files analyzed:** 24
**Analogs found:** 21 / 24

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|-------------------|------|-----------|----------------|---------------|
| `backend/src/Taza.Domain/Orders/MaterialRequirement.cs` | model | CRUD | `backend/src/Taza.Domain/Inventory/DamageRequest.cs` / `backend/src/Taza.Domain/Orders/OrderLine.cs` | role-match |
| `backend/src/Taza.Domain/Orders/MaterialStatusCalculator.cs` | utility | transform | `backend/src/Taza.Domain/Inventory/StockStateCalculator.cs` | exact |
| `backend/src/Taza.Domain/Inventory/StockLedger.cs` (reuse) | utility | CRUD | `backend/src/Taza.Domain/Inventory/StockLedger.cs` | exact (already has Reserve/Release) |
| `backend/src/Taza.Domain/Orders/Order.cs` (modify) | model | CRUD | `backend/src/Taza.Domain/Orders/Order.cs` | exact |
| `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` (modify) | service | event-driven | `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` | exact |
| `backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs` | service | CRUD | `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` | role-match |
| `backend/src/Taza.Application/Features/Materials/MaterialCommands.cs` | config/dto | request-response | `backend/src/Taza.Application/Features/Stock/StockCommands.cs` | exact |
| `backend/src/Taza.Application/Features/Materials/MaterialDtos.cs` | config/dto | request-response | `backend/src/Taza.Application/Features/Orders/OrderDtos.cs` | exact |
| `backend/src/Taza.Application/Features/Materials/MaterialValidators.cs` | utility | request-response | `backend/src/Taza.Application/Features/Stock/StockValidators.cs` | exact |
| `backend/src/Taza.Application/Features/Materials/MaterialHandlers.cs` | service | CRUD | `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` | exact |
| `backend/src/Taza.Application/Features/Materials/IMaterialRepository.cs` | repository contract | CRUD | `backend/src/Taza.Application/Features/Stock/IStockRepository.cs` | exact |
| `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` (modify `StockInHandler`) | service | CRUD | `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` | exact |
| `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` (modify `CancelOrderHandler`) | service | CRUD | `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` | exact |
| `backend/src/Taza.Application/DependencyInjection.cs` (modify) | config | — | `backend/src/Taza.Application/DependencyInjection.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` (modify) | config | CRUD | `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Migrations/*_P06_MaterialsAllocation.cs` | migration | CRUD | `backend/src/Taza.Infrastructure/Persistence/Migrations/20261219150223_P05_Inventory.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/MaterialRepository.cs` | service | CRUD | `backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs` | exact |
| `backend/src/Taza.Infrastructure/DependencyInjection.cs` (modify) | config | — | `backend/src/Taza.Infrastructure/DependencyInjection.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` (modify) | utility | batch | `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | exact |
| `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` (modify) | utility | batch | `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | exact |
| `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` or `MaterialsEndpoints.cs` | controller | request-response | `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` / `backend/src/Taza.Api/Endpoints/StockEndpoints.cs` | exact |
| `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` (verify/no change needed) | middleware/utility | request-response | `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` | exact |
| `frontend/src/api/materials.ts` | utility | request-response | `frontend/src/api/stock.ts` | exact |
| `frontend/src/pages/orders/show.tsx` + `OrderMaterialsTab.tsx` | component | CRUD | `frontend/src/pages/orders/show.tsx` & `frontend/src/pages/stock/index.tsx` | role-match |
| `frontend/src/providers/locales/{en,am}.json` (modify) | config | — | `frontend/src/providers/locales/en.json` | exact |
| `frontend/e2e/tests/p06-materials.spec.ts` | test | request-response | `frontend/e2e/tests/p05-inventory.spec.ts` | exact |

## Pattern Assignments

### 1. Domain Layer

#### `StockLedger` Reserve / Release (already implemented)
**Source:** `backend/src/Taza.Domain/Inventory/StockLedger.cs` (lines 48–70)

No new ledger methods are required unless you add a convenience wrapper. `StockLedger.Post` already implements `Reserve` and `Release` with exact domain error codes and balance updates:

```csharp
case StockMovementType.Reserve:
    if (request.Quantity > available)
    {
        return Result.Failure<StockPostResult>(
            new DomainError("STOCK_INSUFFICIENT", "Insufficient available stock to reserve."));
    }

    newOnHand = onHand;
    newReserved = reserved + request.Quantity;
    storedQuantity = request.Quantity;
    break;

case StockMovementType.Release:
    if (request.Quantity > reserved)
    {
        return Result.Failure<StockPostResult>(
            new DomainError("STOCK_NEGATIVE_NOT_ALLOWED", "Release quantity exceeds reserved stock."));
    }

    newOnHand = onHand;
    newReserved = reserved - request.Quantity;
    storedQuantity = -request.Quantity;
    break;
```

- `StockPostRequest` already accepts `Guid? OrderId = null`, `string? Reference = null`, `string? Reason = null`, `Guid? ApprovedBy = null`, `DateOnly? MovementDate = null`.
- `StockMovement.Create(...)` assigns `Id = Guid.CreateVersion7()`.

#### `Order` / `OrderStateMachine` Locking & Status
**Analog:** `backend/src/Taza.Domain/Orders/Order.cs` (lines 32, 143–161, 341–362)

`Order` already has `public MaterialStatus MaterialStatus { get; private set; }` initialized to `MaterialStatus.NotDefined` in `Order.Create`. The `MaterialStatus` enum already exists in `backend/src/Taza.Domain/Orders/OrderEnums.cs` (lines 17–24):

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

Locking pattern from `Order.Update` (lines 156–161):
```csharp
if (Status != OrderStatus.PendingReview)
{
    return Result.Failure(new DomainError(
        "ORDER_LOCKED",
        "Order can only be edited while pending review."));
}
```
For P06 (`T06-01`, `UT-06-14`): material lines are editable until mass production is authorized — i.e., reject with `new DomainError("ORDER_LOCKED", ...)` when `Status is OrderStatus.MassProductionActive or OrderStatus.ProductionCompleted or OrderStatus.ReadyForDelivery or OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled`.

Add a method on `Order` such as `public void SetMaterialStatus(MaterialStatus status)` (or `internal`/`public`) and keep `RowVersion++` if concurrency tracking on order updates is desired.

`OrderStateMachine` (`backend/src/Taza.Domain/Orders/OrderStateMachine.cs`, lines 335–345):
```csharp
new ActiveRule(
    Action: "cancel",
    CanApplyFrom: static order => order.Status is not (
        OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled),
    AllowedRoles: Transitions["cancel"].AllowedRoles,
    EvaluateStateGuard: null,
    EvaluateInputGuard: static ctx => string.IsNullOrWhiteSpace(ctx.Reason)
        ? new DomainError("ORDER_REASON_REQUIRED", "A reason is required to cancel an order.")
        : null,
    ExecuteSideEffects: null,
    ComputeTarget: static (_, ctx) => (OrderStatus.Cancelled, null, ctx.Reason!.Trim())),
```
Note: `OrderStateMachine` is pure domain with no repository access. Keep `StockLedger` release execution in `CancelOrderHandler` inside the same `unitOfWork.WithTransactionAsync(...)` block (see Section 2 below).

#### `MaterialRequirement` & Client Receipts
- Use `private MaterialRequirement() { }` parameterless constructor for EF Core and `Guid.CreateVersion7()` for IDs (matches `StockMovement`, `Order`, `Notification`).
- Follow `Result<T>` factory method pattern (`public static Result<MaterialRequirement> Create(...)`).
- Never call `DateTime.UtcNow` / `DateTime.Now` — always accept `DateTimeOffset at` from `TimeProvider`.
- Client-supplied lines (`Source == Client`) allow free-text description (nullable `ItemId`) and MUST never post `StockMovement`s (`UT-06-11`).
- Receipt accumulation (`UT-06-16`): sum of `ClientMaterialReceipt.Quantity` >= `NeededQty` → line is fully received.

#### `MaterialStatus` Derivation Rules (`T06-03`, `UT-06-01..05`)
Pure static function mirroring `StockStateCalculator.Compute`:
1. No lines → `MaterialStatus.NotDefined`
2. Any Taza line short (`ReservedQty < NeededQty`) → `MaterialStatus.Shortage` (even if client line is also missing)
3. Else any Client line not fully received (`ReceivedQty < NeededQty`) → `MaterialStatus.AwaitingClientMaterial`
4. Else all lines are Client → `MaterialStatus.External`
5. Else → `MaterialStatus.Ready`

---

### 2. Application Layer

#### Feature Folder Structure
Follow `backend/src/Taza.Application/Features/Stock/`:
- `IMaterialRepository.cs`
- `MaterialCommands.cs` (records)
- `MaterialDtos.cs` (records + mapper)
- `MaterialValidators.cs` (`FluentValidation` `AbstractValidator<T>`, **never** `FluentValidation.AspNetCore`)
- `MaterialAllocator.cs` (reusable allocation + shortage-completion + release-on-cancel service)
- `MaterialHandlers.cs` (explicit handler classes injected into Minimal API endpoints; no MediatR)

Register all handlers and `MaterialAllocator` as `AddScoped<...>()` in `backend/src/Taza.Application/DependencyInjection.cs` (lines 64–76).

#### RBAC Checks (Already in `Permissions.cs` & `PermissionMatrix.cs`)
`Permissions.OrdersDefineMaterials` and `Permissions.OrdersReceiveClientMaterial` are **already defined** (`backend/src/Taza.Application/Common/Auth/Permissions.cs`, lines 13–14) and wired in `PermissionMatrix.cs`:
- `Permissions.OrdersView`: `FirstManager`, `SecondManager`, `Designer`, `Accountant`
- `Permissions.OrdersDefineMaterials`: `SecondManager` **only** (`UT-06-15`, `E2E-06-07`)
- `Permissions.OrdersReceiveClientMaterial`: `FirstManager`, `SecondManager`, `PrintLead`, `GarmentLead`

Handler guard pattern from `StockHandlers.cs` (lines 119–122):
```csharp
if (!currentUser.HasPermission(Permissions.OrdersDefineMaterials))
{
    return Result.Failure<OrderMaterialsDto>(MaterialErrors.Forbidden);
}
```

#### Deadlock-Free Locking Order (`E2E-06-08`)
**Analog:** `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` (lines 688–714)

```csharp
// Lock rows in ascending ItemId order to prevent deadlocks on concurrent counts.
var sortedLines = command.Lines
    .OrderBy(l => l.ItemId)
    .ToList();

var itemIds = sortedLines.Select(l => l.ItemId).Distinct().ToList();
...
return await unitOfWork.WithTransactionAsync(async ct =>
{
    foreach (var line in sortedLines)
    {
        var item = itemsMap[line.ItemId];
        var itemLocation = await stock.LockOrCreateItemLocationAsync(item.Id, location.Id, ct);
        ...
    }
    ...
    await unitOfWork.SaveChangesAsync(ct);
    ...
}, cancellationToken);
```
For P06:
- When allocating/re-allocating an order, collect all distinct `(ItemId, LocationId)` pairs (both new Taza lines and any previously reserved lines being reduced or removed), sort by `(ItemId, LocationId)` ascending, and lock every row via `stock.LockOrCreateItemLocationAsync(itemId, locationId, ct)` inside `unitOfWork.WithTransactionAsync(...)`.
- Default store mapping (`T06-02`, `UT-06-08`): `OrderCategory.Printing` → `Location.Store2F`, `OrderCategory.Garment` → `Location.Store6F`.

#### Shortage Alert Notification Pattern (`T06-05`, `E2E-06-02`)
**Analog:** `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` (lines 19–69) and `backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs` (lines 38–49)

`StockAlertNotifier.PersistAlertAsync` creates `Notification.Create(userId, type, title, body, entityType, entityId, createdAt)` and calls `await notifications.AddRangeAsync(records, cancellationToken)`.
- Note: `INotificationRepository.GetAlertRecipientIdsAsync(locationFloor)` returns SM, FM, and the floor's lead. For material shortages (`T06-05`: "notify SM and FM with item and missing quantity"), either add a method targeting `SecondManager` + `FirstManager` only (or reuse `GetAlertRecipientIdsAsync` if floor lead should also receive it — verify against `E2E-06-02`: `sm and fm notifications "Shortage … 500"`).
- Ensure notification `Title` / `Body` contains `"Shortage"` and the missing quantity so `E2E-06-02` assertion matches directly.

#### Auto-Complete Reservations After StockIn (`T06-06`, `UT-06-12`, `E2E-06-03`)
**Hook location:** `StockInHandler.HandleAsync` in `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` (lines 151–193), inside the existing `unitOfWork.WithTransactionAsync` right after `StockLedger.Post` and `stock.AddMovementAsync`:
1. `itemLocation` is already row-locked (`FOR UPDATE`)!
2. Query orders with `MaterialStatus == MaterialStatus.Shortage` that have a Taza `MaterialRequirement` for `item.Id` at `location.Id`, ordered by `Deadline ASC, CreatedAt ASC, Id ASC` (oldest deadline first).
3. For each order while `itemLocation.Available > 0`, compute `delta = Math.Min(line.NeededQty - line.ReservedQty, itemLocation.Available)`, post `StockMovementType.Reserve` via `StockLedger.Post`, update `line.ReservedQty`, recompute `order.MaterialStatus`.
4. Save changes inside the same transaction so the returned `StockBalanceDto` reflects the updated `Reserved`/`Available`.

#### Release All Reservations on Cancel (`T06-07`, `UT-06-13`, `E2E-06-06`)
**Hook location:** `CancelOrderHandler.HandleAsync` in `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` (lines 497–521).
Currently it delegates directly to `OrderHandlerSupport.ExecuteActionAsync`. Update it to execute inside `unitOfWork.WithTransactionAsync` (matching `OrderHandlerSupport.ExecuteActionAsync` lines 151–191), and after `order.Apply("cancel", ...)` succeeds, call `materialAllocator.ReleaseAllAsync(order, actorId, now, ct)` before `SaveChangesAsync(ct)`.

---

### 3. Infrastructure Layer

#### `TazaDbContext` (`backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs`)
Follow `StockMovement` / `DamageRequest` / `OrderLine` configuration conventions:
- Add `public DbSet<MaterialRequirement> MaterialRequirements => Set<MaterialRequirement>();`
- Add `public DbSet<ClientMaterialReceipt> ClientMaterialReceipts => Set<ClientMaterialReceipt>();`
- Table names: `material_requirements`, `client_material_receipts` (snake_case).
- Keys: `ValueGeneratedNever()` (UUID v7 generated in domain).
- Quantities: `.HasPrecision(14, 3)`.
- Enums: `.HasConversion<string>().HasMaxLength(32).IsRequired()`.
- FKs:
  - `Order` → `DeleteBehavior.Cascade`
  - `Item` (nullable for Client lines) → `DeleteBehavior.Restrict`
  - `Location` (nullable for Client lines) → `DeleteBehavior.Restrict`
  - `ClientMaterialReceipt.MaterialRequirementId` → `DeleteBehavior.Cascade`
- Index for auto-allocation lookup: `HasIndex(x => new { x.ItemId, x.LocationId, x.Source })` and `HasIndex(x => x.OrderId)`.

#### Migration
Create `P06_MaterialsAllocation` following the existing sequence:
`20261219150223_P05_Inventory.cs` → `*_P06_MaterialsAllocation.cs`.

#### Repository & Row Locking
**Analog:** `backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs` (lines 48–72)

`StockRepository.LockOrCreateItemLocationAsync` already implements PostgreSQL `SELECT * FROM item_locations WHERE item_id = {itemId} AND location_id = {locationId} FOR UPDATE` with `INSERT ... ON CONFLICT DO NOTHING` fallback. Reuse it directly via `IStockRepository`.

Register `services.AddScoped<IMaterialRepository, MaterialRepository>();` in `backend/src/Taza.Infrastructure/DependencyInjection.cs` (near line 68).

#### `MasterDataSeedService` (`backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs`, lines 46–59)
Existing scenarios already cover most P06 needs:
- `"items-basic"` (includes `PAPER-A4-80` at `STORE_2F` and garment fabric at `STORE_6F`)
- `"stock-paper-1200"` (1200 of `PAPER-A4-80` at `STORE_2F`)
- `"order-pending-printing"` (`A4 Flyers` printing order)

Only add a new scenario (e.g., `"order-pending-garment"`) if E2E-06-04 prefers seeding rather than creating via API. Follow the idempotent `FirstOrDefaultAsync` check pattern in `SeedOrderPendingPrintingAsync` (lines 88–127).

#### `IdentitySeedService.ResetAsync` (`backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs`, lines 51–79)
Add the new child tables **before** `orders`, `items`, and `locations` in the `TRUNCATE TABLE` statement:
```sql
TRUNCATE TABLE notifications, client_material_receipts, material_requirements,
    stock_count_lines, stock_counts, stock_transfers, damage_requests, stock_movements,
    approval_logs, proofs, stored_files, order_status_histories, order_lines, orders,
    clients, item_locations, items, locations, suppliers,
    refresh_tokens, asp_net_users, asp_net_roles, asp_net_user_claims,
    asp_net_user_logins, asp_net_user_tokens, asp_net_user_roles, asp_net_role_claims
    RESTART IDENTITY;
```

---

### 4. API Layer

#### Endpoints
**Analog:** `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` (lines 9–111) and `backend/src/Taza.Api/Endpoints/StockEndpoints.cs` (lines 7–92)

Add a `MapMaterialsEndpoints` (or append to `OrdersEndpoints` group `/api/orders`):
- `GET /api/orders/{id:guid}/materials` → `.RequireAuthorization(Permissions.OrdersView)`
- `PUT /api/orders/{id:guid}/materials` → `.RequireAuthorization(Permissions.OrdersDefineMaterials)` (returns `403 AUTH_FORBIDDEN` for FM!)
- `POST /api/orders/{id:guid}/materials/{lineId:guid}/receipts` → `.RequireAuthorization(Permissions.OrdersReceiveClientMaterial)`

If creating a separate `MaterialsEndpoints.cs`, register `app.MapMaterialsEndpoints();` in `backend/src/Taza.Api/Program.cs` (lines 163–175).

#### `ProblemDetailsMapper` (`backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs`, lines 59–79)
No changes required! Existing rules already map every P06 error code correctly:
- `VALIDATION_FAILED` / `*_REQUIRED` → `400 Bad Request`
- `AUTH_FORBIDDEN` → `403 Forbidden`
- `NOT_FOUND` → `404 Not Found`
- `ORDER_LOCKED`, `STOCK_INSUFFICIENT`, `STOCK_NEGATIVE_NOT_ALLOWED`, `CONCURRENCY_CONFLICT` → `409 Conflict`

---

### 5. Frontend & E2E Layer

#### `frontend/src/api/materials.ts`
**Analog:** `frontend/src/api/stock.ts` (lines 152–176) and `frontend/src/api/orders.ts` (lines 14–23)

Use the local `request(path, method, body)` helper wrapping `authenticatedFetch` + `readProblem(response)`.
Export typed functions:
- `getOrderMaterials(orderId: string)`
- `replaceOrderMaterials(orderId: string, body: ReplaceOrderMaterialsInput)`
- `recordClientMaterialReceipt(orderId: string, lineId: string, body: RecordClientReceiptInput)`

#### Materials Tab on `frontend/src/pages/orders/show.tsx`
**Analog:** `frontend/src/pages/stock/index.tsx` (AntD `Tabs` + `ResponsiveList` + `Drawer`) and `frontend/src/pages/orders/show.tsx` (lines 332–375 desktop `Table` vs mobile `Card` stack).

- Currently `orders/show.tsx` renders stacked `<Card>` sections without `<Tabs>`. Introduce AntD `<Tabs>` with an Overview tab and a Materials tab (`data-testid="tab-materials"`).
- Required `data-testid` attributes from `docs/phases/P06-materials-allocation.md`:
  - `tab-materials`
  - `material-status`
  - `material-line`
  - `material-add`
  - `material-save`
  - `material-reserved-<lineIndex>`
  - `client-receipt`
- Read-only gating: show edit controls (`material-add`, `material-save`, remove/edit inputs) only when `user?.permissions.includes('orders.define-materials')` AND order is not locked. First Manager sees read-only table/cards with status chip and progress bars (`E2E-06-07`).
- Show client receipt button/dialog when `user?.permissions.includes('orders.receive-client-material')` and line `source === 'client'`.
- Mobile (`< 768px`, `useMediaQuery('(min-width: 768px)')`): render lines as stacked `<Card size="small">` with AntD `<Progress>` bar and zero horizontal scroll (`E2E-06-09`).
- Call `onOrderUpdated` / `query.refetch()` after save or receipt so the order header's `MaterialStatus` badge stays in sync.

#### `frontend/src/pages/stock/index.tsx`
No major structural changes required; the balances table/cards already display `onHand`, `reserved`, and `available` (referenced in `E2E-06-01`, `E2E-06-05`, `E2E-06-06`). Verify `reserved` is visible on desktop and mobile balance cards.

#### Localization (`frontend/src/providers/locales/en.json` & `am.json`)
Add matching keys under `orders.materials.*` (and `orders.materialStatuses.*` if any are missing) in **both** `en.json` and `am.json`. Parity is enforced by `frontend/src/providers/i18n.test.ts` (`VT-00-01`/`VT-01-03`).

#### E2E Tests (`frontend/e2e/tests/p06-materials.spec.ts`)
**Analog:** `frontend/e2e/tests/p05-inventory.spec.ts` (lines 1–65)
- `test.beforeEach(async ({ request }) => { await resetDb(request); });`
- Reuse `apiAs`, `loginAs`, `logout` from `../support/auth` and `expectNoHorizontalScroll`, `expectProblem`, `resetDb`, `seed` from `../support/helpers`.
- Note `E2E-06-08` concurrency test (`@P06 @api`): fire two `request.put('/api/orders/.../materials', ...)` calls with `Promise.all(...)` as `sm`, assert total reserved `<= 1000`, one `Ready`, one `Shortage`, `onHand === 1000`. Must pass `--repeat-each=10`.

## Shared Patterns

### Transactions & Concurrency
**Source:** `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` (lines 53–65) & `backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs` (lines 48–72)
**Apply to:** `ReplaceOrderMaterialsHandler`, `StockInHandler`, `CancelOrderHandler`, `RecordClientMaterialReceiptHandler`
Always wrap multi-step ledger/order mutations in `unitOfWork.WithTransactionAsync(async ct => { ... }, cancellationToken)`. Always lock `item_locations` rows in ascending `(ItemId, LocationId)` order using `LockOrCreateItemLocationAsync` to prevent deadlocks.

### TimeProvider & UUID v7
**Source:** `GEMINI.md` & `backend/src/Taza.Domain/Inventory/StockMovement.cs` (line 50)
**Apply to:** All new domain entities, handlers, and tests
Never call `DateTime.UtcNow`, `DateTime.Now`, or `Guid.NewGuid()`. Use injected `TimeProvider` and `Guid.CreateVersion7()`.

### Test Traits & Projects
**Source:** `backend/tests/Taza.Domain.Tests/Inventory/StockLedgerTests.cs` & `backend/tests/Taza.Application.Tests/Features/Stock/StockPermissionTests.cs`
**Apply to:** `UT-06-01..16`
- Put domain tests (`MaterialStatusTests`, `ClientReceiptTests`) in `backend/tests/Taza.Domain.Tests/Orders/` with `[Trait("Phase","P06")]`.
- Put handler/allocator tests (`MaterialAllocatorTests`, `MaterialEditTests`) in `backend/tests/Taza.Application.Tests/Features/Materials/` with `[Trait("Phase","P06")]`.

## No Analog Found

| File | Role | Data Flow | Reason |
|------|------|-----------|--------|
| `backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs` | service | batch/CRUD | First cross-order allocation service that both reconciles reserve/release deltas and sweeps `Shortage` orders oldest-deadline-first on `StockIn`. Combine `SubmitStockCountHandler` locking order + `StockLedger.Post` + `StockAlertNotifier`. |
| `frontend/src/pages/orders/OrderMaterialsTab.tsx` | component | CRUD | First editable line-item tab with per-line progress bar and client-receipt modal on `orders/show.tsx`. Combine `orders/OrderForm.tsx` dynamic list pattern + `stock/index.tsx` `Tabs`/`ResponsiveList`. |
| `backend/src/Taza.Domain/Orders/ClientMaterialReceipt.cs` | model | CRUD | First append-only receipt record tied to a non-stock order material line; model as minimal immutable entity like `StockMovement`. |

## Metadata

**Analog search scope:** `backend/src/Taza.Domain`, `backend/src/Taza.Application`, `backend/src/Taza.Infrastructure`, `backend/src/Taza.Api`, `backend/tests`, `frontend/src`, `frontend/e2e/tests`
**Files scanned:** 20+ source files + `graphify-out/graph.json` query
**Pattern extraction date:** 2026-12-19
