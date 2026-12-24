# Phase 9: P08 – Mass Production - Pattern Map

**Mapped:** 2026-12-22
**Files analyzed:** 32 (backend domain, application, infrastructure, API, tests, frontend, E2E)
**Analogs found:** 31 / 32

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|---|---|---|---|---|
| `backend/src/Taza.Domain/Orders/ProductionTicket.cs` | model | CRUD | Self (extend with `CreateMass`, `Complete`) | exact |
| `backend/src/Taza.Domain/Orders/ProductionOutput.cs` *(new)* | model | append-only | `backend/src/Taza.Domain/Orders/ProductionTicket.cs` | role-match |
| `backend/src/Taza.Domain/Orders/MaterialRequirement.cs` | model | CRUD | Self (extend `ApplyReturnedQty`) | exact |
| `backend/src/Taza.Domain/Orders/Order.cs` | model | CRUD | Self (`Apply`, `TransitionTo`, `CanEditMaterials`) | exact |
| `backend/src/Taza.Domain/Orders/OrderEnums.cs` | config | static enum | Self (`ProductionTicketStatus` add `Completed`) | exact |
| `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` | service | event-driven | Self (`BuildActiveRules`, `BuildSampleTicketEvents`) | exact |
| `backend/src/Taza.Domain/Inventory/StockLedger.cs` | service | append-only | Self (`Post` `Issue`/`Return` cases) | exact |
| `backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs` | service | CRUD + locking | Self (`IssueSampleMaterialsAsync`, `ReleaseAllForOrderAsync`) | exact |
| `backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs` | handler | request-response | Self (`MarkSampleReadyHandler`, `TicketHandlerSupport`) | exact |
| `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` | handler | request-response | Self (`AuthorizeMassProductionStubHandler`) | exact |
| `backend/src/Taza.Application/Features/Tickets/TicketDtos.cs` | dto | transform | Self (`TicketDto`, `TicketSummaryDto`) | exact |
| `backend/src/Taza.Application/Features/Orders/OrderDtos.cs` | dto | transform | Self (`OrderDetailDto`) | exact |
| `backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs` | repository interface | CRUD | Self (`GetManagerRecipientIdsAsync`, `GetAlertRecipientIdsAsync`) | exact |
| `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | config | ORM mapping | Self (`ProductionTicket` entity config, lines 492–529) | exact |
| `backend/src/Taza.Infrastructure/Persistence/Migrations/*_P08_MassProduction.cs` *(new)* | migration | schema | `backend/src/Taza.Infrastructure/Persistence/Migrations/20261221193959_P07_SamplesAndGate2.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs` | repository | CRUD + row-lock | Self (`LockOrCreateItemLocationAsync`, lines 48–72) | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs` | repository | CRUD + row-lock | `StockRepository.cs` (`FromSqlInterpolated(... FOR UPDATE)`) | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/MaterialRepository.cs` | repository | CRUD | Self (`GetByOrderIdAsync`, lines 9–16) | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/TicketRepository.cs` | repository | CRUD | Self (`GetByOrderIdAsync`, `ListAsync`) | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs` | repository | CRUD | Self (`GetAlertRecipientIdsAsync`, `GetManagerRecipientIdsAsync`) | exact |
| `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | seed | batch | Self (`SeedScenarioAsync`, `EnsureDesignApprovedOrderAsync`) | exact |
| `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | seed | batch | Self (`ResetAsync` `TRUNCATE TABLE` list, lines 54–61) | exact |
| `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | controller | request-response | Self (replace `AuthorizeMassProductionAsync` stub, lines 137–143, 367–377) | exact |
| `backend/src/Taza.Api/Endpoints/TicketsEndpoints.cs` | controller | request-response | Self (`MarkSampleReadyAsync`, lines 60–67, 138–148) | exact |
| `backend/src/Taza.Api/Endpoints/MaterialsEndpoints.cs` | controller | request-response | Self (`GetMaterialsAsync`, lines 15–20, 43–50) | exact |
| `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineMassProductionTests.cs` *(new)* | test | unit | `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` | exact |
| `backend/tests/Taza.Application.Tests/Features/Tickets/MassProductionTests.cs` *(new)* | test | unit | `backend/tests/Taza.Application.Tests/Features/Tickets/SampleMaterialIssueTests.cs` | exact |
| `backend/tests/Taza.Application.Tests/Features/Materials/MaterialAllocatorTests.cs` | test | unit | Self (`CreateContext`, `TestContext`) | exact |
| `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` | test support | in-memory | Self (`FakeNotificationRepository`, `FakeStockRepository`, `FakeOrderRepository`) | exact |
| `frontend/src/pages/floor/index.tsx` | component | request-response | Self (mobile-safe `<Modal>`, `minHeight: 44`, `size="large"`) | exact |
| `frontend/src/components/AllowedActions.tsx` | component | request-response | Self (`forceModalActions`, `Modal`/`Drawer` switch) | exact |
| `frontend/src/components/OrderMaterialsTab.tsx` | component | CRUD | Self (`useMediaQuery('(min-width: 992px)')`, `Progress`) | exact |
| `frontend/src/components/OrderSamplesPanel.tsx` | component | read | Self (`useMediaQuery('(min-width: 992px)')`, `<Table>` vs mobile `<Card>`) | exact |
| `frontend/src/pages/orders/show.tsx` | page | read | Self (`Tabs`, `Steps`, `AllowedActions`) | exact |
| `frontend/src/pages/dashboard/index.tsx` | page | read | Self (`useQuery` card stack) | exact |
| `frontend/src/api/tickets.ts` | api client | request-response | Self (`markSampleReady`, `request` helper) | exact |
| `frontend/src/api/materials.ts` | api client | request-response | Self (`getOrderMaterials`, `request` helper) | exact |
| `frontend/e2e/tests/p08-mass-production.spec.ts` *(new)* | test | E2E | `frontend/e2e/tests/p07-samples.spec.ts` | exact |

---

## Pattern Assignments

### Domain Layer

#### `ProductionTicket.cs` (model, CRUD)
**Analog:** `backend/src/Taza.Domain/Orders/ProductionTicket.cs`

- **Factory pattern** (lines 47–103): validates `orderId != Guid.Empty`, `orderLineId != Guid.Empty`, `floor is 2 or 6`, uses `Guid.CreateVersion7()`, sets `RowVersion = 1`. Add `CreateMass(Guid orderId, Guid orderLineId, int floor, decimal targetQty, DateTimeOffset at, string? notes = null)` with `Type = ProductionTicketType.Mass`, `TargetQty = targetQty`.
- **Floor/assignment guard** (lines 220–234):
```csharp
public Result EnsureCanWork(Role role, Guid userId, int? userFloor) => role switch
{
    Role.SecondManager => Result.Success(),
    Role.PrintLead when Floor == 2 && (userFloor is null || userFloor == 2) => Result.Success(),
    Role.GarmentLead when Floor == 6 && (userFloor is null || userFloor == 6) => Result.Success(),
    Role.PrintOperator when Floor == 2
        && (userFloor is null || userFloor == 2)
        && AssignedUserIds.Contains(userId) => Result.Success(),
    Role.GarmentOperator when Floor == 6
        && (userFloor is null || userFloor == 6)
        && AssignedUserIds.Contains(userId) => Result.Success(),
    _ => Result.Failure(new DomainError(
        "AUTH_FORBIDDEN",
        "User is not permitted to work on this production ticket.")),
};
```
- **Terminal status note:** `ChangeStatus` and `Assign` currently check `Status == ProductionTicketStatus.Ready`; update guards to also treat `ProductionTicketStatus.Completed` as terminal for mass tickets.

#### `MaterialRequirement.cs` (model, CRUD)
**Analog:** `backend/src/Taza.Domain/Orders/MaterialRequirement.cs`

- **Existing balance update pattern** (lines 135–151):
```csharp
public Result ApplyIssuedQty(decimal issuedQty, decimal? newReservedQty = null)
{
    if (issuedQty < 0m)
    {
        return Result.Failure(new DomainError(
            "STOCK_NEGATIVE_NOT_ALLOWED",
            "Issued quantity cannot be negative."));
    }

    IssuedQty = issuedQty;
    if (newReservedQty.HasValue)
    {
        ReservedQty = Math.Max(0m, newReservedQty.Value);
    }

    return Result.Success();
}
```
- Add matching `ApplyReturnedQty(decimal returnedQty)` following the exact same non-negative check (`STOCK_NEGATIVE_NOT_ALLOWED`). Note `ReturnedQty` property already exists at line 40.

#### `OrderEnums.cs` (config, static enum)
**Analog:** `backend/src/Taza.Domain/Orders/OrderEnums.cs` (lines 98–110)

- `ProductionTicketType` already has `Sample` and `Mass`.
- `ProductionTicketStatus` currently has `Queued`, `InProgress`, `Paused`, `Ready` — **add `Completed`** (frontend `frontend/src/api/tickets.ts:7` already lists `'completed'`).

#### `OrderStateMachine.cs` (service, event-driven)
**Analog:** `backend/src/Taza.Domain/Orders/OrderStateMachine.cs`

- **Domain event declarations** (lines 33–58): extend `abstract record OrderDomainEvent` with `MassTicketCreatedEvent(Guid OrderId, Guid OrderLineId, int Floor, decimal TargetQty)` and `ProductionCompletedEvent(Guid OrderId, Guid UserId, DateTimeOffset At)`.
- **Transition table already declared** (lines 713–725):
  - `authorize-mass-production`: `SampleApproved` → `MassProductionActive`, `Roles(Role.SecondManager)`
  - `report-production-complete`: `MassProductionActive` → `ProductionCompleted`, `Roles(Role.SecondManager, Role.PrintLead, Role.GarmentLead)`
- **Existing `DepositGate` guard pattern** (lines 227–234):
```csharp
EvaluateStateGuard: static (order, guard) =>
    !guard.DepositSatisfied
    && order.PaymentTerms is not (PaymentTerms.OnDelivery or PaymentTerms.Credit)
    && order.DepositGate == DepositGate.BeforeDesign
        ? new DomainError(
            "ORDER_DEPOSIT_NOT_RECEIVED",
            "Deposit payment must be received before starting design.")
        : null,
```
  Copy this exact pattern for `authorize-mass-production`, checking `order.MaterialStatus is not (MaterialStatus.Ready or MaterialStatus.External)` → `ORDER_MATERIALS_NOT_READY`, and `order.DepositGate == DepositGate.BeforeProduction` → `ORDER_DEPOSIT_NOT_RECEIVED`.
- **Note on `ORDER_TARGET_NOT_REACHED`:** In `report-production-complete`, if ticket good output `< ticket.TargetQty` and actor is not `Role.SecondManager` (or SM provides no reason), return `ORDER_TARGET_NOT_REACHED` / `ORDER_REASON_REQUIRED`.
- **Ticket event emitter** (lines 549–577): `BuildSampleTicketEvents` maps `OrderLineKind.Print` → floor `2`, `OrderLineKind.Garment` → floor `6`, skips `OrderLineKind.Service`. Copy this for `BuildMassTicketEvents`, setting `TargetQty = line.Quantity`.
- **Action context flags** (lines 6–25): add optional fields on `OrderActionContext` (e.g., `bool TargetReached = true`, `bool AllMassTicketsCompleted = true`), mirroring `AllSampleTicketsReady`.

#### `StockLedger.cs` (service, append-only)
**Analog:** `backend/src/Taza.Domain/Inventory/StockLedger.cs`

- **`StockMovementType.Return` behavior** (lines 41–46): adds `+request.Quantity` to `onHand`, leaves `reserved` unchanged, stores positive `request.Quantity`.
- **`StockMovementType.Issue` behavior** (lines 72–82):
```csharp
case StockMovementType.Issue:
    if (onHand - request.Quantity < 0m)
    {
        return Result.Failure<StockPostResult>(
            new DomainError("STOCK_NEGATIVE_NOT_ALLOWED", "Issue would result in negative on-hand stock."));
    }

    newOnHand = onHand - request.Quantity;
    newReserved = reserved - Math.Min(request.Quantity, reserved);
    storedQuantity = -request.Quantity;
    break;
```
  **Important:** Calling `StockLedger.Post` with `Issue` automatically reduces `reserved` by `Math.Min(request.Quantity, reserved)` and stores negative `storedQuantity`. For `AT-06` (`OnHand=1200, Reserved=1000, Issue 1000`), result is `OnHand=200, Reserved=0, storedQuantity=-1000`.

---

### Application Layer

#### `MaterialAllocator.cs` (service, CRUD + locking)
**Analog:** `backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs` (`IssueSampleMaterialsAsync`, lines 400–482)

- **Deadlock-safe row-locking pattern** (lines 422–434):
```csharp
// Lock distinct (ItemId, LocationId) pairs in strictly ascending order to prevent deadlocks
var lockKeys = pendingLines
    .Select(l => (ItemId: l.ItemId!.Value, LocationId: l.LocationId!.Value))
    .Distinct()
    .OrderBy(k => k.ItemId)
    .ThenBy(k => k.LocationId)
    .ToList();

var lockedLocations = new Dictionary<(Guid ItemId, Guid LocationId), ItemLocation>();
foreach (var key in lockKeys)
{
    lockedLocations[key] = await stock.LockOrCreateItemLocationAsync(key.ItemId, key.LocationId, cancellationToken);
}
```
- Copy this pattern for `IssueProductionMaterialsAsync` (filtering `Source == MaterialSource.Taza && Stage == MaterialStage.Production && ReservedQty > 0m`) and for posting `extraIssued[]` / `returned[]` entries during completion. Always call `StockAlertNotifier.PersistAlertAsync(posted.Value.Alert, location.Floor, now, notifications, cancellationToken)`.

#### `TicketHandlers.cs` (handler, request-response)
**Analog:** `backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs` (`MarkSampleReadyHandler`, lines 499–648)

- **Transaction + RowVersion + permission + notification pattern**:
  1. Check `currentUser.HasPermission(Permissions.TicketsUpdateOwn)`, `UserId`, `Role`.
  2. Wrap in `unitOfWork.WithTransactionAsync(async ct => { ... }, cancellationToken)`.
  3. Check `ticket.EnsureCanWork(role, actorId, currentUser.Floor)`.
  4. Check `command.RowVersion is { } expectedVersion && ticket.RowVersion != expectedVersion` → `TicketErrors.ConcurrencyConflict`.
  5. **For P08 completion atomicity:** lock the `orders` row with `SELECT * FROM orders WHERE id = {orderId} FOR UPDATE` (via a new `IOrderRepository.LockByIdAsync` method) before checking `AllMassTicketsCompleted` so two leads completing the last two tickets concurrently produce exactly **one** `ProductionCompleted` event and notification batch.
  6. Catch `ConcurrencyConflictException` around `unitOfWork.SaveChangesAsync(ct)`.

#### `OrderHandlers.cs` (handler, request-response)
**Analog:** `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` (`AuthorizeMassProductionStubHandler`, lines 1460–1510)

- Replace `AuthorizeMassProductionStubHandler` with the real handler that:
  1. Checks `Permissions.OrdersAuthorizeProduction`.
  2. Calls `order.Apply("authorize-mass-production", new OrderActionContext(role, actorId, now, DepositSatisfied: depositPolicy.IsSatisfied(order)))`.
  3. Issues all `Production`-stage Taza reservations in the same transaction via `MaterialAllocator`.
  4. Creates one `ProductionTicket(Type=Mass, OrderLineId, TargetQty=line.Quantity)` per emitted `MassTicketCreatedEvent` and saves via `tickets.AddRangeAsync`.
  5. Commits atomically (if issuing stock fails, returning `Result.Failure` rolls back the transaction in `TazaDbContext.WithTransactionAsync`, lines 62–65).

#### `INotificationRepository.cs` & `NotificationRepository.cs`
**Analogs:**
- `backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs`
- `backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs` (lines 38–57)

- Existing role recipient lookup helpers:
```csharp
public async Task<IReadOnlyList<Guid>> GetAlertRecipientIdsAsync(
    int locationFloor,
    CancellationToken cancellationToken = default) =>
    await db.Users
        .AsNoTracking()
        .Where(u => u.IsActive && (
            u.Role == Role.SecondManager
            || u.Role == Role.FirstManager
            || (u.Role == Role.PrintLead && locationFloor == FloorRules.PrintingFloor)
            || (u.Role == Role.GarmentLead && locationFloor == FloorRules.GarmentFloor)))
        .Select(u => u.Id)
        .ToListAsync(cancellationToken);

public async Task<IReadOnlyList<Guid>> GetManagerRecipientIdsAsync(
    CancellationToken cancellationToken = default) =>
    await db.Users
        .AsNoTracking()
        .Where(u => u.IsActive && (u.Role == Role.SecondManager || u.Role == Role.FirstManager))
        .Select(u => u.Id)
        .ToListAsync(cancellationToken);
```
- **For P08 `T08-06` (`ProductionCompleted` alert):** add a role-based helper (e.g., `GetRecipientIdsByRolesAsync(IReadOnlyCollection<Role> roles, CancellationToken ct)` or `GetProductionCompletedRecipientIdsAsync(CancellationToken ct)`) querying `u.IsActive && (u.Role == Role.SecondManager || u.Role == Role.FirstManager || u.Role == Role.Accountant)`.

#### `TicketDtos.cs` (dto, transform)
**Analog:** `backend/src/Taza.Application/Features/Tickets/TicketDtos.cs` (lines 36–69)

- **Strict zero-money rule:** `TicketDto` XML doc explicitly forbids `price`, `cost`, `amount`, `total`, `subtotal`, `discount`, or `credit` fields. Keep any new output/progress DTOs strictly money-free.

---

### Infrastructure Layer

#### `StockRepository.cs` (`SELECT ... FOR UPDATE` syntax)
**Analog:** `backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs` (lines 48–72)

```csharp
var existing = await db.ItemLocations
    .FromSqlInterpolated(
        $"SELECT * FROM item_locations WHERE item_id = {itemId} AND location_id = {locationId} FOR UPDATE")
    .SingleOrDefaultAsync(cancellationToken);
```
Use the same `FromSqlInterpolated` pattern in `OrderRepository.FindByIdForUpdateAsync(Guid id, CancellationToken ct)` (locking `orders` row with `SELECT * FROM orders WHERE id = {id} FOR UPDATE`).

#### `TazaDbContext.cs` & Latest Migration
**Analogs:**
- `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` (lines 492–529)
- `backend/src/Taza.Infrastructure/Persistence/Migrations/20261221193959_P07_SamplesAndGate2.cs`

- Conventions: snake_case table/column names, `ValueGeneratedNever()` on `Guid` PKs, `HasConversion<string>().HasMaxLength(32)` for enums, `HasPrecision(14, 3)` for quantities, `IsConcurrencyToken()` on `RowVersion`, `OnDelete(DeleteBehavior.Cascade)` for parent-child.

#### `MasterDataSeedService.cs` & `IdentitySeedService.cs`
**Analogs:**
- `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` (lines 46–63): add `"order-sample-approved-ready"` and `"order-sample-approved-mixed"` to the `switch` in `SeedScenarioAsync`.
- `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` (lines 51–61): add any new P08 table (e.g., `production_outputs`) to the `TRUNCATE TABLE` list in `ResetAsync`.

---

### API Layer

#### `OrdersEndpoints.cs`, `TicketsEndpoints.cs`, `MaterialsEndpoints.cs`
**Analogs:**
- `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` (lines 137–143, 367–377): replace `AuthorizeMassProductionStubHandler` parameter with the real handler, add `GET /api/orders/{id:guid}/authorization-preview`.
- `backend/src/Taza.Api/Endpoints/TicketsEndpoints.cs` (lines 60–67, 138–148): follow `MarkSampleReadyAsync` pattern for `POST /api/tickets/{id:guid}/outputs` and `POST /api/tickets/{id:guid}/complete`.
- `backend/src/Taza.Api/Endpoints/MaterialsEndpoints.cs` (lines 15–20, 43–50): follow `GetMaterialsAsync` pattern for `GET /api/orders/{id:guid}/materials/usage`.

#### Error Codes & `ProblemDetailsMapper.cs`
**Analog:** `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` (lines 59–79)

| Error Code | HTTP Status | Existing Status |
|---|---|---|
| `ORDER_DEPOSIT_NOT_RECEIVED` | `409 Conflict` | Exists in `OrderStateMachine.cs:232`, `en.json:683`, `am.json:683` |
| `ORDER_MATERIALS_NOT_READY` | `409 Conflict` (via `ORDER_*` prefix) | **New for P08** — add to `OrderStateMachine.cs`, `en.json`, `am.json` |
| `ORDER_TARGET_NOT_REACHED` | `409 Conflict` (via `ORDER_*` prefix) | **New for P08** — add to `OrderStateMachine.cs` / handler, `en.json`, `am.json` |
| `VALIDATION_FAILED` | `400 Bad Request` | Exists (`ProblemDetailsMapper.cs:61`) |
| `AUTH_FORBIDDEN` | `403 Forbidden` | Exists (`ProblemDetailsMapper.cs:69`) |

---

### Tests Layer

- **Domain unit tests:** `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` — `public sealed partial class OrderStateMachineTests` using `Shouldly` and deterministic static `Guid`s + `CreatedAt`/`ActionAt`.
- **Application unit tests:** `backend/tests/Taza.Application.Tests/Features/Tickets/SampleMaterialIssueTests.cs` — `[Trait("Phase", "P07")]` (use `"P08"`), instantiating `FakeOrderRepository`, `FakeMaterialRepository`, `FakeStockRepository`, `FakeNotificationRepository` from `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs`.
- **Allocator tests:** `backend/tests/Taza.Application.Tests/Features/Materials/MaterialAllocatorTests.cs` — `CreateContext()` / `TestContext` helper.
- **E2E tests:** `frontend/e2e/tests/p07-samples.spec.ts` — imports `apiAs`, `loginAs`, `logout` from `../support/auth` and `expectNoHorizontalScroll`, `resetDb`, `seed` from `../support/helpers`.

---

### Frontend Layer

- **Mobile-safe `<Modal>` + touch targets (`frontend/src/pages/floor/index.tsx`, lines 620–713):**
  - `open={modalTicket !== null}`, `footer={null}`, `destroyOnHidden`, `layout="vertical"`.
  - Submit buttons: `size="large" block style={{ minHeight: 44 }}`.
  - Add `inputMode="numeric"` on output quantity inputs for `E2E-08-09`.
- **Action dialog pattern (`frontend/src/components/AllowedActions.tsx`, lines 46–60, 564–585):**
  - Renders `<Modal>` on desktop (`min-width: 768px`) or for actions in `forceModalActions`; `<Drawer placement="bottom" height="auto">` on mobile.
  - Blocked actions automatically render disabled button + `data-testid="action-blocked-reason"` reading `t('errors.' + blocked.code)`.
- **Responsive table-to-card pattern (`frontend/src/components/OrderSamplesPanel.tsx:106`, `frontend/src/components/OrderMaterialsTab.tsx:36`):**
  - `const wide = useMediaQuery('(min-width: 992px)');`
  - Renders `<Table>` inside `<div className="responsive-table">` when `wide`, stacked `<Card size="small">` list on mobile.
- **API clients (`frontend/src/api/tickets.ts`, `frontend/src/api/materials.ts`):**
  - Local `request(path, method, body)` wrapper around `authenticatedFetch` + `readProblem(response)`.
  - `ProductionTicketStatus` in `tickets.ts:7` already includes `'completed'`.
- **Dashboard widget (`frontend/src/pages/dashboard/index.tsx`):**
  - Uses `@tanstack/react-query` `useQuery` inside `<section className="page-stack">`; add SM "Ready to authorize" card (`data-testid="ready-to-authorize"`).
- **Order detail (`frontend/src/pages/orders/show.tsx`):**
  - Uses `<Tabs>`, `<Steps>`, `<AllowedActions order={order} onCompleted={() => { void query.refetch(); }} />`.

---

## Shared Patterns

### Atomic Transactions & Rollback
**Source:** `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` (lines 56–68)
`WithTransactionAsync` begins a DB transaction and only commits when the returned value is NOT `Result { IsSuccess: false }`. Returning `Result.Failure(...)` automatically rolls back status changes, ticket inserts, and stock movements.

### Zero-Money Floor Security
**Source:** `backend/src/Taza.Application/Features/Tickets/TicketDtos.cs` (lines 36–40)
Floor endpoints and DTOs must never include any price/cost/amount/total/discount fields.

### Deadlock-Safe Row Locking
**Source:** `backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs` (lines 422–434) & `StockRepository.cs` (lines 48–72)
Always sort `(ItemId, LocationId)` lock keys in strictly ascending order before issuing `SELECT ... FOR UPDATE`.

---

## No Analog Found

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `backend/src/Taza.Domain/Orders/ProductionOutput.cs` | model | append-only | First cumulative/per-size output log entity; follow `ProductionTicket.cs` + `ClientMaterialReceipt.cs` conventions. |

## Metadata

**Analog search scope:** `backend/src/`, `backend/tests/`, `frontend/src/`, `frontend/e2e/tests/`
**Files scanned:** 20 core analog files verified via `graphify` and `read_file`
**Pattern extraction date:** 2026-12-22
