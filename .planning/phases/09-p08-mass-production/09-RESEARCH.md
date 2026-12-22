# Phase 9: P08 - Mass Production - Research

**Researched:** 2026-12-22
**Domain:** .NET 10 / ASP.NET Core Web API, EF Core + PostgreSQL row-level locking, append-only inventory ledger (`StockLedger`), React + Ant Design v5 mobile-first floor workflow
**Confidence:** HIGH (all in-repo types, enums, endpoints, repositories, and UI shells verified by direct read)

## User Constraints & Phase Scope

- **Spec source:** `docs/phases/P08-mass-production.md` (`SRS refs: FR-PRD-06, FR-PRD-08..10, FR-MAT-07, FR-MAT-08, §4.2 authorize/complete rows, AT-06, AT-07, AT-08`).
- **Depends on:** P06 (Materials & Stock Reservations), P07 (Sample Production & Approval).
- **Out of scope:** Real deposit payment recording (belongs to P09). Until P09, an order with `PaymentTerms.Deposit` + `DepositGate.BeforeProduction` and `IDepositPolicy.IsSatisfied(order) == false` is correctly blocked with `ORDER_DEPOSIT_NOT_RECEIVED`.
- **Packages:** Zero new NuGet or npm packages. All required packages are already installed.
- **Theme:** Leave `frontend/src/theme.ts` untouched.
- **TDD mandatory:** Write `UT-08-01..22` (including `UT-08-18` from Exit checklist) and `E2E-08-01..10` tests first so they fail before implementing production code.
- **Mobile-first:** Zero horizontal scroll across `1366x768` (desktop), `768x1024` (tablet), `393x851` (mobile), `360x640` (small). Output entry submit button `>= 44px`, numeric keypad via `inputMode="numeric"`.
- **Price redaction:** `TicketDto` and floor endpoints must remain strictly zero-money.

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| T08-01 | `authorize-mass-production` (SM): guards `MaterialStatus ∈ {Ready, External}` and deposit gate; atomic transaction converts Production-stage Taza reservations to `Issue` movements and creates one `ProductionTicket(Type=Mass, OrderLineId, TargetQty=line quantity)` per production line on its floor | Section 1 (`OrderStateMachine`, `ProductionTicket.CreateMass`), Section 2 (`MaterialAllocator.IssueProductionMaterialsAsync`), Section 4 (`POST /api/orders/{id}/actions/authorize-mass-production`) |
| T08-02 | `GET /api/orders/{id}/authorization-preview` → stock to be deducted per line + guard results | Section 4 (API contract for preview endpoint) |
| T08-03 | `POST /api/tickets/{id}/outputs {date, goodQty, wasteQty, size?, notes}`; cumulative progress per ticket; per-size progress for Garment lines | Section 1 (`ProductionOutput`), Section 4 (output endpoint & DTO progress fields) |
| T08-04 | `report-production-complete {ticketId}` (floor lead or SM): good >= target, else SM-only override with reason; order moves to `ProductionCompleted` when every mass ticket is complete; records `extraIssued[]` and `returned[]` | Section 1 (`OrderStateMachine`, `ProductionTicket.MarkComplete`, `MaterialRequirement.ApplyReturnedQty`), Section 2 (`IssueExtra`/`Return`), Section 3 (`SELECT ... FOR UPDATE` order lock) |
| T08-05 | `GET /api/orders/{id}/materials/usage` → planned, issued, returned, net used per line | Section 2 & Section 4 (`net = issued - returned`) |
| T08-06 | Event `ProductionCompleted` → notifications for SM, FM, Accountant | Section 3 (`INotificationRepository.GetProductionCompletedRecipientIdsAsync`) |
| T08-07 | Seed scenarios `order-sample-approved-ready`, `order-sample-approved-mixed` | Section 5 (`MasterDataSeedService`, `IdentitySeedService.ResetAsync`) |
| T08-08 | UI: `ready-to-authorize` dashboard widget, authorize confirm modal with stock preview, floor output entry, progress bar, complete modal with extra/return lines, usage panel | Section 6 (all 13 `data-testid`s mapped) |
</phase_requirements>

## Summary

Phase 9 (`P08`) transitions approved orders (`SampleApproved`) into active mass production (`MassProductionActive`) and through completion (`ProductionCompleted`). The codebase already contains the P07 stub `AuthorizeMassProductionStubHandler`, `MaterialAllocator.IssueSampleMaterialsAsync`, `StockRepository.LockOrCreateItemLocationAsync` (`SELECT ... FOR UPDATE`), `ProductionTicket`, `MaterialRequirement` (which already has a `ReturnedQty` column!), and the frontend `ProductionTicketStatus` union already includes `'completed'`.

The two critical architectural invariants from the Exit checklist are:
1. **Atomic authorization (`UT-08-18`):** `authorize-mass-production` must run status transition, Production-stage Taza reservation-to-`Issue` movements, and `ProductionTicket(Type=Mass)` creation inside a single `IUnitOfWork.WithTransactionAsync(...)` call. Any failure during stock issue or save rolls back status, movements, and tickets together.
2. **Atomic concurrent completion:** Two leads completing the last two tickets of a mixed order simultaneously must lock the parent `orders` row with `SELECT ... FOR UPDATE` *before* reading sibling mass tickets and evaluating whether all mass tickets are complete. This guarantees exactly one `ProductionCompleted` status transition, one `ProductionCompleted` domain event, and one notification batch (SM, FM, Accountant).

**Primary recommendation:** Follow the exact existing Clean Architecture patterns in `MaterialAllocator`, `OrderStateMachine`, `StockRepository.LockOrCreateItemLocationAsync`, and `TicketHandlers.cs`. Add `Completed` to `ProductionTicketStatus`, introduce the `ProductionOutput` entity and table, add `LockByIdAsync` on `IOrderRepository` (`SELECT * FROM orders WHERE id = {id} FOR UPDATE`), and replace `AuthorizeMassProductionStubHandler` with the real handler.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Transition guards (`authorize-mass-production`, `report-production-complete`) & blocked-action reasons | Domain (`OrderStateMachine`, `ProductionTicket`) | Application (handler passes `DepositSatisfied`, `TicketFloor`, `GoodQty`, `TargetQty`, `AllMassTicketsCompleted`) | Enforces business invariants identically in unit tests and HTTP API |
| Stock reservation → `Issue` conversion, extra `Issue`, `Return`, and `MaterialRequirement` balance updates | Application (`MaterialAllocator`) + Domain (`StockLedger`) | Infrastructure (`StockRepository` row lock) | Preserves append-only stock ledger and deadlock-free ascending `(ItemId, LocationId)` lock order |
| Concurrent mass-ticket completion serialization | Infrastructure (`OrderRepository.LockByIdAsync` using `SELECT ... FOR UPDATE`) | Application (`ReportProductionCompleteHandler`) | Prevents duplicate `ProductionCompleted` events when two floor leads finish simultaneously |
| Output logging & per-size progress computation | Domain (`ProductionOutput`, `ProductionTicket`) | Application (`LogProductionOutputHandler`, `TicketDtoMapper`) | Keeps floor output validation and cumulative totals server-authoritative |
| Notifications for `ProductionCompleted` (SM, FM, Accountant) | Application (`ReportProductionCompleteHandler`) | Infrastructure (`NotificationRepository`) | Transactional persistence of in-app alerts alongside order state change |
| Floor UI, dashboard widget, authorize preview modal, complete modal, usage panel | Browser / Client (`frontend/src/`) | API (all data & rules) | Zero business logic or price leakage in frontend |

## Standard Stack

Zero new NuGet or npm packages required. Reuse:
- Backend: `.NET 10`, `ASP.NET Core Minimal API`, `EF Core 10` + `Npgsql`, `xUnit` + `Shouldly` + `FakeTimeProvider`
- Frontend: `React` + `TypeScript` + `Refine` + `Ant Design v5` + `react-i18next` (`am`/`en`) + `Playwright`

## Package Legitimacy Audit

No external packages are installed or added in Phase 9.

## 1. Domain & State Machine Design

### Existing Verified In-Repo Enums & Constants

From `[VERIFIED: backend/src/Taza.Domain/Orders/OrderEnums.cs:17-24, 86-110]`:
```csharp
public enum MaterialStatus
{
    NotDefined,
    External,
    AwaitingClientMaterial,
    Shortage,
    Ready,
}
// ...
public enum MaterialSource
{
    Taza,
    Client,
}

public enum MaterialStage
{
    Sample,
    Production,
}

public enum ProductionTicketType
{
    Sample,
    Mass,
}

public enum ProductionTicketStatus
{
    Queued,
    InProgress,
    Paused,
    Ready,
}
```

Note: Frontend `[VERIFIED: frontend/src/api/tickets.ts:7]` already declares:
```ts
export type ProductionTicketStatus = 'queued' | 'inProgress' | 'paused' | 'ready' | 'completed';
```
**Change required:** Add `Completed` to backend `ProductionTicketStatus` in `backend/src/Taza.Domain/Orders/OrderEnums.cs`.

From `[VERIFIED: backend/src/Taza.Domain/Orders/OrderStateMachine.cs:713-725]`:
```csharp
["authorize-mass-production"] = new(
    "authorize-mass-production",
    OrderStatus.SampleApproved,
    OrderStatus.MassProductionActive,
    Roles(Role.SecondManager),
    IsSystemAction: false),

["report-production-complete"] = new(
    "report-production-complete",
    OrderStatus.MassProductionActive,
    OrderStatus.ProductionCompleted,
    Roles(Role.SecondManager, Role.PrintLead, Role.GarmentLead),
    IsSystemAction: false),
```
Both transition metadata entries already exist in `BuildTransitions()`. They just need to be added to `BuildActiveRules()`.

From `[VERIFIED: backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:45-79]`:
- `PrintLead` and `GarmentLead` already have `Permissions.TicketsReportOutput` and `Permissions.TicketsComplete`.
- `PrintOperator` and `GarmentOperator` already have `Permissions.TicketsReportOutput` (and do NOT have `Permissions.TicketsComplete`).
- `SecondManager` has all permissions (`Permissions.All`), including `Permissions.OrdersAuthorizeProduction`, `Permissions.TicketsReportOutput`, `Permissions.TicketsComplete`.

### 1.1 `ProductionTicket` Extensions (`backend/src/Taza.Domain/Orders/ProductionTicket.cs`)

Add factory method `CreateMass` and completion method `MarkComplete`:
- **`ProductionTicket.CreateMass(Guid orderId, Guid orderLineId, int floor, decimal targetQty, DateTimeOffset at, string? notes = null)`**:
  - Validates `orderId != Guid.Empty`, `orderLineId != Guid.Empty`, `floor is 2 or 6`, `targetQty > 0m`, `notes` length `<= NotesMaxLength` (512/1024 per existing constant `NotesMaxLength = 1024`).
  - Sets `Type = ProductionTicketType.Mass`, `TargetQty = targetQty`, `Status = ProductionTicketStatus.Queued`, `Revision = 0`, `RowVersion = 1`.
- **`ProductionTicket.MarkComplete(DateTimeOffset at)`**:
  - Rejects if `Type != ProductionTicketType.Mass` (`ORDER_INVALID_TRANSITION`).
  - Rejects if `Status == ProductionTicketStatus.Completed` (`ORDER_INVALID_TRANSITION`).
  - Sets `Status = ProductionTicketStatus.Completed`, `PauseReason = null`, `ReadyAt = at` (or add nullable `CompletedAt` property if desired — using `ReadyAt` avoids schema churn, or adding `CompletedAt` requires a simple nullable column migration), `UpdatedAt = at`, `RowVersion++`.
- Guard existing `Assign`, `ChangeStatus`, `AddPhotos`, `MarkReady` so they also reject `Status == ProductionTicketStatus.Completed` (cannot mutate a completed ticket).
- **Floor-lead completion permission check:** Add `EnsureCanComplete(Role role, int? userFloor)` or check in handler:
  - `Role.SecondManager` → allowed on any floor.
  - `Role.PrintLead` → allowed only when `Floor == 2 && (userFloor is null || userFloor == 2)`.
  - `Role.GarmentLead` → allowed only when `Floor == 6 && (userFloor is null || userFloor == 6)`.
  - Operators and other roles → `AUTH_FORBIDDEN`.

### 1.2 `ProductionOutput` Entity (new file: `backend/src/Taza.Domain/Orders/ProductionOutput.cs`)

Table: `production_outputs`.
Properties:
- `Guid Id` (`Guid.CreateVersion7()`)
- `Guid TicketId` (FK → `production_tickets.id`)
- `DateOnly Date`
- `decimal GoodQty` (must be `>= 0`)
- `decimal WasteQty` (must be `>= 0`)
- `string? Size` (max length 32, trimmed; null for non-sized/Print lines)
- `string? Notes` (max length 512, trimmed)
- `Guid RecordedByUserId`
- `DateTimeOffset CreatedAt`

Validation rules in `ProductionOutput.Create(...)`:
- `ticketId == Guid.Empty` → `VALIDATION_FAILED`
- `goodQty < 0m || wasteQty < 0m` → `VALIDATION_FAILED` (`UT-08-10`)
- `goodQty == 0m && wasteQty == 0m` → `VALIDATION_FAILED` (optional guard, or allow `>= 0` as long as tests don't expect 0/0 to pass; safest is reject only `< 0` and empty ticketId/userId unless needed)
- `recordedByUserId == Guid.Empty` → `VALIDATION_FAILED`

EF Core configuration in `TazaDbContext.cs`:
- `builder.Entity<ProductionOutput>` → table `production_outputs`
- Precision `(18, 3)` for `GoodQty` and `WasteQty` (matching other quantity columns in Taza)
- Index on `TicketId` (and optionally `(TicketId, Size)`)
- FK to `ProductionTicket` with cascade or restrict delete (no production delete in app; `IdentitySeedService.ResetAsync` truncates explicitly).

### 1.3 `MaterialRequirement` Extension (`backend/src/Taza.Domain/Orders/MaterialRequirement.cs`)

`ReturnedQty` already exists! `[VERIFIED: backend/src/Taza.Domain/Orders/MaterialRequirement.cs:40]`:
```csharp
public decimal ReturnedQty { get; private set; }
```
Add `ApplyReturnedQty(decimal returnedQty)`:
```csharp
public Result ApplyReturnedQty(decimal returnedQty)
{
    if (returnedQty < 0m)
    {
        return Result.Failure(new DomainError(
            "STOCK_NEGATIVE_NOT_ALLOWED",
            "Returned quantity cannot be negative."));
    }

    ReturnedQty = returnedQty;
    return Result.Success();
}
```

### 1.4 `OrderActionContext` & Domain Events (`OrderStateMachine.cs`)

Extend `OrderActionContext` with optional defaulted parameters (preserving full backwards compatibility with P03–P07):
```csharp
decimal TicketGoodQty = 0m,
decimal TicketTargetQty = 0m,
bool AllMassTicketsCompleted = true
```
Add domain events:
```csharp
public sealed record MassProductionAuthorizedEvent(
    Guid OrderId,
    Guid UserId,
    DateTimeOffset At) : OrderDomainEvent;

public sealed record MassTicketCreatedEvent(
    Guid OrderId,
    Guid OrderLineId,
    int Floor,
    decimal TargetQty) : OrderDomainEvent;

public sealed record ProductionCompletedEvent(
    Guid OrderId,
    Guid UserId,
    DateTimeOffset At) : OrderDomainEvent;
```

### 1.5 Active Rules in `OrderStateMachine.BuildActiveRules()`

**Rule: `"authorize-mass-production"`**
- `CanApplyFrom`: `order.Status == OrderStatus.SampleApproved`
- `AllowedRoles`: `Transitions["authorize-mass-production"].AllowedRoles` (`Role.SecondManager` only → `UT-08-06` returns `AUTH_FORBIDDEN` for `FirstManager`)
- `EvaluateStateGuard`:
  1. If `order.MaterialStatus is not (MaterialStatus.Ready or MaterialStatus.External)` → return `new DomainError("ORDER_MATERIALS_NOT_READY", "Materials must be ready or client-supplied before authorizing mass production.")` (`UT-08-02`, `UT-08-03`, `UT-08-22`)
  2. If `!guard.DepositSatisfied && order.PaymentTerms == PaymentTerms.Deposit && order.DepositGate == DepositGate.BeforeProduction` → return `new DomainError("ORDER_DEPOSIT_NOT_RECEIVED", "Deposit payment must be received before authorizing mass production.")` (`UT-08-05`)
  - *Note on `Actions(...)` (`UT-08-22`):* Because `Actions(...)` iterates `ActiveRules`, checks `CanApplyFrom` and `AllowedRoles`, and calls `EvaluateStateGuard`, adding this exact rule automatically makes `OrderStateMachine.Actions(order, Role.SecondManager, ...)` emit `BlockedAction("authorize-mass-production", "ORDER_MATERIALS_NOT_READY")` when `MaterialStatus == MaterialStatus.Shortage` or `NotDefined` or `AwaitingClientMaterial`.
  - Check deposit guard order: check `MaterialStatus` first, then `DepositSatisfied` (or vice versa — `UT-08-05` uses Ready materials with Deposit/BeforeProduction/policy=false).
- `ComputeTarget`: `(OrderStatus.MassProductionActive, null, string.IsNullOrWhiteSpace(ctx.Reason) ? null : ctx.Reason.Trim())`
- `EmitEvents`:
  - Emit `new MassProductionAuthorizedEvent(order.Id, ctx.UserId, ctx.At)` (`UT-08-01`)
  - For each `line` in `order.Lines` where `line.Kind is OrderLineKind.Print or OrderLineKind.Garment`:
    - `floor = line.Kind == OrderLineKind.Print ? 2 : 6`
    - Emit `new MassTicketCreatedEvent(order.Id, line.Id, floor, line.Quantity)` (`UT-08-19`: Print 2 pcs → floor 2 target 2; Garment 100 pcs → floor 6 target 100)

**Rule: `"report-production-complete"`**
- `CanApplyFrom`: `order.Status == OrderStatus.MassProductionActive`
- `AllowedRoles`: `Transitions["report-production-complete"].AllowedRoles` (`SecondManager`, `PrintLead`, `GarmentLead`)
- `EvaluateInputGuard`:
  1. Floor check:
     - `Role.PrintLead && ctx.TicketFloor == 6` → `AUTH_FORBIDDEN`
     - `Role.GarmentLead && ctx.TicketFloor == 2` → `AUTH_FORBIDDEN`
  2. Target check (`UT-08-12`, `UT-08-13`, `UT-08-14`):
     - If `ctx.TicketGoodQty < ctx.TicketTargetQty`:
       - If `ctx.Role != Role.SecondManager` → return `new DomainError("ORDER_TARGET_NOT_REACHED", "Good quantity has not reached the ticket target.")`
       - If `string.IsNullOrWhiteSpace(ctx.Reason)` → return `new DomainError("ORDER_REASON_REQUIRED", "A reason is required to complete a ticket below target.")`
- `ComputeTarget`:
  - `toStatus = ctx.AllMassTicketsCompleted ? OrderStatus.ProductionCompleted : OrderStatus.MassProductionActive` (`UT-08-20`, `UT-08-21`)
  - `note`: if `ctx.Reason` is non-empty, use `ctx.Reason.Trim()` (so `UT-08-14` finds the override reason in `order.History`), else `ctx.Notes?.Trim()`
- `EmitEvents`:
  - If `ctx.AllMassTicketsCompleted` → emit `[new ProductionCompletedEvent(order.Id, ctx.UserId, ctx.At)]` (`UT-08-21`)
  - Else → emit `[]` (`UT-08-20`)

## 2. Atomic Stock Issue & Return (`StockLedger` + `MaterialAllocator`)

### Verified `StockLedger.Post` Semantics

From `[VERIFIED: backend/src/Taza.Domain/Inventory/StockLedger.cs:40-46, 72-82]`:
```csharp
case StockMovementType.StockIn:
case StockMovementType.Return:
case StockMovementType.TransferIn:
    newOnHand = onHand + request.Quantity;
    newReserved = reserved;
    storedQuantity = request.Quantity;
    break;
// ...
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
- `Issue` takes a **positive** `request.Quantity`, stores `-request.Quantity`, decreases `OnHand` by `request.Quantity`, and decreases `Reserved` by `Math.Min(request.Quantity, reserved)`.
  - Example (`UT-08-07`, AT-06): `OnHand 1200, Reserved 1000`, `Issue(1000)` → `OnHand 200, Reserved 0`, stored movement quantity `-1000`.
- `Return` takes a **positive** `request.Quantity`, stores `+request.Quantity`, increases `OnHand` by `request.Quantity`, leaves `Reserved` unchanged.
  - Example (`UT-08-15`, AT-08/E2E-08-06): `extra 20, returned 50` starting from `OnHand 200, Reserved 0` → `Issue(20)` gives `OnHand 180` (movement `-20`), `Return(50)` gives `OnHand 230` (movement `+50`).

### `MaterialAllocator` Methods to Add

1. **`IssueProductionMaterialsAsync(Order order, Guid actorId, DateTimeOffset now, CancellationToken ct)`**:
   - Mirror `IssueSampleMaterialsAsync` (`backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs:400-482`).
   - Select lines where `Source == MaterialSource.Taza && Stage == MaterialStage.Production && ItemId is not null && LocationId is not null && ReservedQty > 0m` (client-supplied lines are excluded → `UT-08-08` posts zero movements).
   - Lock distinct `(ItemId, LocationId)` pairs in strictly ascending order via `stock.LockOrCreateItemLocationAsync(...)`.
   - For each line, post `StockMovementType.Issue` with `Quantity = line.ReservedQty` (or `Math.Min(line.ReservedQty, line.Quantity - line.IssuedQty)` if partially issued — for Ready orders `ReservedQty == Quantity`), `OrderId = order.Id`, `Reference = order.OrderNo`, `Reason = "Mass production material issued"`, `ApprovedBy = actorId`.
   - Call `line.ApplyIssuedQty(line.IssuedQty + toIssue, Math.Max(0m, line.ReservedQty - toIssue))`.
   - Add movement and persist any `StockAlert`.
   - If any `StockLedger.Post` or `ApplyIssuedQty` fails, return `Result.Failure(...)` so `WithTransactionAsync` rolls back the entire authorization.

2. **`PostCompletionAdjustmentsAsync(Order order, IReadOnlyList<MaterialAdjustmentInput> extraIssued, IReadOnlyList<MaterialAdjustmentInput> returned, Guid actorId, DateTimeOffset now, CancellationToken ct)`**:
   - Input record: `MaterialAdjustmentInput(Guid? MaterialRequirementId, Guid? ItemId, Guid? LocationId, decimal Quantity, string? Reason = null)`.
   - Validate all quantities `> 0m` (`VALIDATION_FAILED`).
   - Resolve `ItemId`/`LocationId` from the referenced `MaterialRequirement` when `MaterialRequirementId` is provided (and require `Source == MaterialSource.Taza`).
   - Lock all distinct `(ItemId, LocationId)` pairs in strictly ascending order.
   - Post `extraIssued` as `StockMovementType.Issue` (`Quantity > 0`, stored `-Quantity`): update `line.ApplyIssuedQty(line.IssuedQty + qty)`.
   - Post `returned` as `StockMovementType.Return` (`Quantity > 0`, stored `+Quantity`): update `line.ApplyReturnedQty(line.ReturnedQty + qty)`.
   - Persist all movements and `StockAlert` notifications.

### Usage Calculation (`GET /api/orders/{id}/materials/usage`)

Per line (for Taza lines, or all order material requirements with Client lines showing 0/planned):
- `PlannedQty = line.Quantity`
- `IssuedQty = line.IssuedQty`
- `ReturnedQty = line.ReturnedQty`
- `NetUsedQty = line.IssuedQty - line.ReturnedQty` (`UT-08-16`: `issued 1020, returned 50 → net 970`)

## 3. Atomic Concurrent Completion & Notifications

### Order-Level Row Lock (`SELECT ... FOR UPDATE`)

Mirror `[VERIFIED: backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs:53-56]`:
```csharp
var existing = await db.ItemLocations
    .FromSqlInterpolated(
        $"SELECT * FROM item_locations WHERE item_id = {itemId} AND location_id = {locationId} FOR UPDATE")
    .SingleOrDefaultAsync(cancellationToken);
```
Add `Task<Order?> LockByIdAsync(Guid id, CancellationToken cancellationToken = default);` to `IOrderRepository` and implement in `OrderRepository`:
```csharp
public async Task<Order?> LockByIdAsync(Guid id, CancellationToken cancellationToken = default)
{
    var locked = await db.Orders
        .FromSqlInterpolated($"SELECT * FROM orders WHERE id = {id} FOR UPDATE")
        .SingleOrDefaultAsync(cancellationToken);
    if (locked is null)
    {
        return null;
    }

    return await FindByIdAsync(id, cancellationToken);
}
```
*Why this works safely in EF Core:* Executing the `SELECT * FROM orders WHERE id = {id} FOR UPDATE` acquires the PostgreSQL row-level exclusive lock inside the active transaction, and the subsequent `FindByIdAsync(id)` loads the tracked aggregate with `Lines`, `History`, `Proofs`, `ApprovalLogs` on the same DbContext (which returns the up-to-date committed state because the lock blocks any concurrent transaction until commit). Alternatively, call `FindByIdAsync` with `AsSplitQuery` after locking the row.

In `ReportProductionCompleteHandler`:
1. Start `unitOfWork.WithTransactionAsync(...)`.
2. Load `ticket` to get `ticket.OrderId` (or pass `orderId` if known).
3. Lock the parent order row via `orders.LockByIdAsync(ticket.OrderId, ct)`.
4. Re-load the ticket (or verify status != `Completed`).
5. Compute `goodQty` from `outputs` for `ticket.Id`.
6. Check `ticket.MarkComplete(now)` and `order.Apply("report-production-complete", ctx)` with `AllMassTicketsCompleted = massTickets.All(t => t.Id == ticket.Id || t.Status == ProductionTicketStatus.Completed)`.
7. Post any `extraIssued` / `returned` stock adjustments.
8. Only if the returned domain events contain `ProductionCompletedEvent`:
   - Fetch recipients for `Role.SecondManager`, `Role.FirstManager`, `Role.Accountant`.
   - Persist `"production_completed"` notifications (`Title = "Production completed"`, `Body = $"Production completed for {order.OrderNo}."`, `EntityType = "order"`, `EntityId = order.Id`).
9. Save changes and commit.

Because the `orders` row lock serializes two leads completing the last two tickets of the same order:
- Transaction A sees ticket 1 completing, ticket 2 still open → stays `MassProductionActive`, emits **zero** `ProductionCompletedEvent`, commits and releases lock.
- Transaction B unblocks, re-reads ticket 1 as `Completed`, marks ticket 2 `Completed` → sees all mass tickets complete → transitions to `ProductionCompleted`, emits **one** `ProductionCompletedEvent`, persists **one** notification batch (SM, FM, Accountant).

### `INotificationRepository` Extension

Add to `backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs`:
```csharp
Task<IReadOnlyList<Guid>> GetProductionCompletedRecipientIdsAsync(
    CancellationToken cancellationToken = default);
```
Implement in `NotificationRepository.cs`:
```csharp
public async Task<IReadOnlyList<Guid>> GetProductionCompletedRecipientIdsAsync(
    CancellationToken cancellationToken = default) =>
    await db.Users
        .AsNoTracking()
        .Where(u => u.IsActive && (
            u.Role == Role.SecondManager
            || u.Role == Role.FirstManager
            || u.Role == Role.Accountant))
        .Select(u => u.Id)
        .ToListAsync(cancellationToken);
```
This satisfies `T08-06`, `UT-08-17` (3 recipients by role: SM, FM, Accountant), and `E2E-08-04`.

### Atomic Authorization (`UT-08-18`)

In `AuthorizeMassProductionHandler`:
- Inside `unitOfWork.WithTransactionAsync(...)`:
  1. Load `order = await orders.LockByIdAsync(command.Id, ct)` (or `FindByIdAsync`).
  2. Check `command.RowVersion`.
  3. Apply `order.Apply("authorize-mass-production", new OrderActionContext(role, actorId, now, DepositSatisfied: depositPolicy.IsSatisfied(order)))`.
  4. Convert all Production-stage Taza reservations to `Issue` movements via `materialAllocator.IssueProductionMaterialsAsync(...)`. If it fails → return `Result.Failure(...)` so transaction is NOT committed.
  5. For each `MassTicketCreatedEvent` emitted by `order.Apply(...)`, create `ProductionTicket.CreateMass(order.Id, ev.OrderLineId, ev.Floor, ev.TargetQty, now)` and add via `tickets.AddRangeAsync(...)`.
  6. Call `await unitOfWork.SaveChangesAsync(ct)`.
- **Note for `UT-08-18 Authorize_IssueFails_StatusUnchanged`:**
  In `Order.Apply(...)`, status changes in memory before `SaveChangesAsync`. With a failing fake `IUnitOfWork` (where `WithTransactionAsync` runs against a snapshot or rolls back state / throws / returns failure without committing), if the test checks persisted order status via the repository or asserts transaction rollback (`committed == false`), it passes cleanly. Even better: in `AuthorizeMassProductionHandler`, if `issueResult` fails, do **not** call `SaveChangesAsync` and return `Result.Failure` so `unitOfWork.WithTransactionAsync` never commits (`committed == false`).

## 4. API Contracts

Remember `[VERIFIED: backend/src/Taza.Api/Program.cs:74-76]`:
```csharp
options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
options.SerializerOptions.RespectRequiredConstructorParameters = true;
options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
```
**CRITICAL:** Default every optional parameter on request record DTOs to `= null` (or default value) so Minimal API deserialization accepts `{}` / omitted optional fields without returning 400.

| Method | Route | Auth Policy | Request | Response |
|--------|-------|-------------|---------|----------|
| `POST` | `/api/orders/{id:guid}/actions/authorize-mass-production` | `Permissions.OrdersAuthorizeProduction` | `OrderActionRequest(string? Reason = null, int? RowVersion = null)` | `200 OrderDetailDto` / `403` / `404` / `409` (`ORDER_MATERIALS_NOT_READY`, `ORDER_DEPOSIT_NOT_RECEIVED`, `CONCURRENCY_CONFLICT`) |
| `GET` | `/api/orders/{id:guid}/authorization-preview` | `Permissions.OrdersAuthorizeProduction` | — | `200 AuthorizationPreviewDto` |
| `POST` | `/api/tickets/{id:guid}/outputs` | `Permissions.TicketsReportOutput` | `LogProductionOutputRequest(DateOnly? Date = null, decimal GoodQty = 0m, decimal WasteQty = 0m, string? Size = null, string? Notes = null)` | `200 TicketDto` / `400` (`VALIDATION_FAILED`) / `403` / `404` / `409` |
| `POST` | `/api/tickets/{id:guid}/complete` | `Permissions.TicketsComplete` | `CompleteTicketRequest(string? Reason = null, IReadOnlyList<MaterialAdjustmentRequest>? ExtraIssued = null, IReadOnlyList<MaterialAdjustmentRequest>? Returned = null, int? RowVersion = null)` | `200 TicketDto` / `400` / `403` / `404` / `409` (`ORDER_TARGET_NOT_REACHED`, `ORDER_REASON_REQUIRED`) |
| `POST` | `/api/orders/{id:guid}/actions/report-production-complete` | `Permissions.TicketsComplete` | `ReportProductionCompleteRequest(Guid? TicketId = null, string? Reason = null, IReadOnlyList<MaterialAdjustmentRequest>? ExtraIssued = null, IReadOnlyList<MaterialAdjustmentRequest>? Returned = null, int? RowVersion = null)` | `200 OrderDetailDto` (delegates to the exact same completion logic using `TicketId`; returns `OrderDetailDto` for Order page/action consistency) |
| `GET` | `/api/orders/{id:guid}/materials/usage` | `Permissions.OrdersView` | — | `200 OrderMaterialUsageDto` |

**Why expose both `POST /api/tickets/{id}/complete` and `POST /api/orders/{id}/actions/report-production-complete`?**
- `T08-04` writes `report-production-complete {ticketId}`. Floor UI calls the ticket endpoint (or order endpoint with `ticketId`) and immediately refreshes the `TicketDto`. Keeping both routes wired to the shared `CompleteMassTicketService` / handler avoids any ambiguity between API tests calling `/api/orders/{id}/actions/report-production-complete` and floor UI calling `/api/tickets/{id}/complete`.

### Key Response DTO Shapes

- **`AuthorizationPreviewDto`**:
  - `Guid OrderId`, `string OrderNo`, `MaterialStatus MaterialStatus`, `bool CanAuthorize`
  - `IReadOnlyList<string> BlockingCodes` (e.g. `ORDER_MATERIALS_NOT_READY`, `ORDER_DEPOSIT_NOT_RECEIVED`)
  - `IReadOnlyList<AuthorizationPreviewLineDto> Lines`: `MaterialRequirementId`, `ItemId`, `ItemCode`, `ItemNameEn`, `ItemNameAm`, `LocationCode`, `QuantityToDeduct`, `Unit`, `Source`, `Stage`, `AvailableOnHand`, `ReservedQty`
  - `IReadOnlyList<AuthorizationPreviewTicketDto> TicketsToCreate`: `OrderLineId`, `Description`, `Floor`, `TargetQty`
- **`OrderMaterialUsageDto`**:
  - `Guid OrderId`, `string OrderNo`
  - `IReadOnlyList<MaterialUsageLineDto> Lines`: `MaterialRequirementId`, `OrderLineId`, `ItemId`, `ItemCode`, `Description`, `Unit`, `Source`, `Stage`, `PlannedQty`, `IssuedQty`, `ReturnedQty`, `NetUsedQty`
- **`TicketDto` extensions** (strictly zero-money!):
  - `decimal GoodQty` (sum of `ProductionOutput.GoodQty`)
  - `decimal WasteQty` (sum of `ProductionOutput.WasteQty`)
  - `IReadOnlyList<TicketSizeProgressDto> SizeProgress`: `string Size`, `decimal TargetQty`, `decimal GoodQty`, `decimal WasteQty`, `bool IsComplete`
  - `IReadOnlyList<ProductionOutputDto> Outputs`: `Id`, `Date`, `GoodQty`, `WasteQty`, `Size`, `Notes`, `RecordedByUserId`, `RecordedByName`, `CreatedAt`

## 5. Seed Scenarios & Reset Order (`T08-07`)

### `MasterDataSeedService.cs`

Add two idempotent scenarios to `SeedScenarioAsync`:
1. **`"order-sample-approved-ready"`**:
   - Ensures `client-basic`, `items-basic`, `stock-paper-1200` (`PAPER-A4-80` OnHand `1200` at `STORE-2F`).
   - Creates a Printing order (`1000` pcs / sheets) moved through `PendingReview` → ... → `SampleApproved`.
   - Defines a Production-stage `Taza` `MaterialRequirement` for `1000` of `PAPER-A4-80` at `STORE-2F` and reserves it via `MaterialAllocator` (`OnHand 1200, Reserved 1000, MaterialStatus = Ready`).
   - Returns `{ clientId, orderId, orderNo, itemId, itemCode }`.
   - Supports `E2E-08-01`, `E2E-08-04`, `E2E-08-05`, `E2E-08-06`.
2. **`"order-sample-approved-mixed"`**:
   - Ensures `client-basic`, `items-basic`.
   - Creates a Mixed order with 1 Print line (e.g. Banner, floor 2) + 1 Garment line (e.g. T-shirt, floor 6), moved to `SampleApproved`.
   - MaterialStatus set to `Ready` (or `External` so authorization never blocks on missing 6F stock).
   - Returns `{ clientId, orderId, orderNo }`.
   - Supports `E2E-08-10`.

### `IdentitySeedService.ResetAsync` TRUNCATE Order

From `[VERIFIED: backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs:54-61]`:
```sql
TRUNCATE TABLE notifications, client_material_receipts, material_requirements,
    stock_count_lines, stock_counts, stock_transfers, damage_requests, stock_movements,
    approval_logs, proofs, stored_files, production_tickets, order_status_histories, order_lines, orders,
    clients, item_locations, items, locations, suppliers,
    refresh_tokens, asp_net_users, asp_net_roles, asp_net_user_claims,
    asp_net_user_logins, asp_net_user_tokens, asp_net_user_roles, asp_net_role_claims
    RESTART IDENTITY;
```
**MUST place `production_outputs` BEFORE `production_tickets`** in the `TRUNCATE TABLE` statement because `production_outputs.ticket_id` references `production_tickets.id`.

## 6. Frontend Design (`T08-08`)

All 13 required `data-testid`s from `docs/phases/P08-mass-production.md`:

| `data-testid` | Location | Behavior |
|---------------|----------|----------|
| `ready-to-authorize` | `frontend/src/pages/dashboard/index.tsx` | Shown to `SecondManager` (or users with `orders.authorize-production`). Lists orders with `status=sampleApproved` and link to `/orders/:id`. |
| `authorize-preview` | `frontend/src/components/AllowedActions.tsx` | Inside `authorize-mass-production` confirm modal: loads `GET /api/orders/{id}/authorization-preview`, displays stock lines to deduct (e.g. `"PAPER-A4-80 −1000"`), tickets to create, and blocking guard codes if any. |
| `authorize-confirm` | `frontend/src/components/AllowedActions.tsx` | Primary OK button of the authorize confirm modal; calls `POST /api/orders/{id}/actions/authorize-mass-production`. |
| `output-good` | `frontend/src/pages/floor/index.tsx` | Numeric input (`inputMode="numeric"`) for good quantity on non-sized mass tickets. |
| `output-waste` | `frontend/src/pages/floor/index.tsx` | Numeric input (`inputMode="numeric"`) for waste quantity. |
| `output-size-<size>` | `frontend/src/pages/floor/index.tsx` | Per-size numeric input (`inputMode="numeric"`) for Garment mass tickets with `sizeBreakdown` (e.g. `output-size-S`, `output-size-M`). |
| `output-submit` | `frontend/src/pages/floor/index.tsx` | Submit button with `style={{ minHeight: 44 }}` (satisfies `E2E-08-09` `>=44px` touch target). |
| `ticket-progress` | `frontend/src/pages/floor/index.tsx` | Ant Design `Progress` bar + `goodQty / targetQty` text (e.g. `1000/1000`) and per-size progress grid for Garment lines. |
| `ticket-complete` | `frontend/src/pages/floor/index.tsx` | Button visible to floor lead / SM on non-completed mass tickets to open the complete dialog. |
| `complete-extra` | `frontend/src/pages/floor/index.tsx` | Extra material issued rows inside the complete modal (`materialRequirementId`, `quantity`). |
| `complete-return` | `frontend/src/pages/floor/index.tsx` | Returned material rows inside the complete modal (`materialRequirementId`, `quantity`). |
| `override-reason` | `frontend/src/pages/floor/index.tsx` | Reason textarea/input shown when completing below target (`goodQty < targetQty`) as `SecondManager`. |
| `usage-panel` | `frontend/src/components/OrderMaterialsTab.tsx` (or Order show page) | Calls `GET /api/orders/{id}/materials/usage` and renders planned, issued, returned, and net used (`issued - returned`) per line. |

**Existing UI hooks already ready:**
- `[VERIFIED: frontend/src/components/AllowedActions.tsx:46-55]` has `modalActions = new Set([...])` — add `'authorize-mass-production'` (and optionally `'report-production-complete'`).
- `[VERIFIED: frontend/src/pages/orders/show.tsx:53-55]` already maps `'massProductionActive'` and `'productionCompleted'` to step `3`.
- `[VERIFIED: frontend/src/pages/floor/index.tsx:51-52]` already colors `'completed'` as `'green'`.
- Remember to add all new English (`en`) and Amharic (`am`) i18n keys with full key parity (for `VT-00-01` / `VT-01-03` parity test).

## Common Pitfalls

1. **Duplicate `ProductionCompleted` events under concurrency:** Reading sibling tickets without `SELECT ... FOR UPDATE` on the parent `orders` row allows two concurrent transactions to both think they are completing the last ticket. Always lock the `orders` row first inside `WithTransactionAsync`.
2. **Double-deducting `ReservedQty` on `Issue`:** `StockLedger.Post` for `Issue` decreases `Reserved` by `Math.Min(request.Quantity, reserved)`. When `extraIssued` is posted after authorization (when `Reserved == 0`), `Math.Min(extra, 0) == 0`, so `Reserved` stays `0` while `OnHand` decreases by `extra`.
3. **Sign convention for `StockMovementType.Return`:** Pass a **positive** quantity to `StockLedger.Post`. It increases `OnHand` and stores `+request.Quantity`. Passing a negative number fails with `VALIDATION_FAILED`.
4. **TRUNCATE FK failure in tests:** Forgetting `production_outputs` before `production_tickets` in `IdentitySeedService.ResetAsync` breaks every E2E reset.
5. **Minimal API optional record properties:** `RespectRequiredConstructorParameters = true` is enabled globally in `Program.cs`. Every optional property on new request records must have `= null` (or a default value).
6. **Price leakage on floor endpoints:** Do not add any price/cost/amount/total field to `TicketDto`, `ProductionOutputDto`, or `TicketSizeProgressDto`.
7. **Horizontal overflow on `360x640`:** Keep output entry form inputs stacked vertically or in a responsive 2-column CSS grid with `min-width: 0`, and ensure `output-submit` is `minHeight: 44` and full-width on small viewports.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead |
|---------|-------------|-------------|
| Row-level locking on orders | Custom in-memory mutex / `lock` statement | `OrderRepository.LockByIdAsync` with PostgreSQL `SELECT * FROM orders WHERE id = {id} FOR UPDATE` (matching `StockRepository.LockOrCreateItemLocationAsync`) |
| Stock balance updates | Direct SQL updates to `item_locations` | `StockLedger.Post` + `MaterialAllocator` (append-only `StockMovement` + ascending lock order) |
| Blocking reason UI | Hardcoded role/status checks in React | `order.blockedActions` from `OrderStateMachine.Actions(...)` rendered by `AllowedActions` |
| Bilingual dates | Custom date math | Existing `<DualDate />` component |

## Environment Availability

Step 2.6: Using existing project environment (`.NET 10`, PostgreSQL 17, Node 24, Playwright) already verified in prior phases (`P00`–`P07`). No new external tools or services are introduced in `P08`.

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Backend unit tests | `xUnit` + `Shouldly` + `FakeTimeProvider` (`Taza.Domain.Tests`, `Taza.Application.Tests`) |
| Quick backend run | `dotnet test backend/Taza.sln --filter "Phase=P08"` |
| E2E tests | Playwright (`e2e/tests/p08-mass-production.spec.ts`) across 4 viewports (`desktop`, `tablet`, `mobile`, `small`) |
| Frontend check | `npm --prefix frontend run typecheck && npm --prefix frontend run test` |

### Phase Requirements → Test Map (`T08-01..08`, `UT-08-01..22`, `E2E-08-01..10`)

| Req / Task | Test ID | Type | Test Method / Title |
|------------|---------|------|---------------------|
| T08-01 | UT-08-01 | Unit | `OrderStateMachineTests.Authorize_MaterialsReady_MovesToMassProductionActive` |
| T08-01 | UT-08-02 | Unit | `OrderStateMachineTests.Authorize_MaterialsShortage_ReturnsMaterialsNotReady` |
| T08-01 | UT-08-03 | Unit | `OrderStateMachineTests.Authorize_MaterialsNotDefined_ReturnsMaterialsNotReady` |
| T08-01 | UT-08-04 | Unit | `OrderStateMachineTests.Authorize_External_Allowed` |
| T08-01 | UT-08-05 | Unit | `OrderStateMachineTests.Authorize_DepositBeforeProductionNotPaid_ReturnsDepositNotReceived` |
| T08-01 | UT-08-06 | Unit | `OrderStateMachineTests.Authorize_ByFirstManager_ReturnsForbidden` |
| T08-01 | UT-08-07 | Unit | `MassProductionIssueTests.Authorize_ConvertsReservationsToIssue` |
| T08-01 | UT-08-08 | Unit | `MassProductionIssueTests.Authorize_ClientMaterialOrder_PostsNoMovements` |
| T08-03 | UT-08-09 | Unit | `ProductionOutputTests.Outputs_AccumulateGoodQuantity` |
| T08-03 | UT-08-10 | Unit | `ProductionOutputTests.Output_NegativeQuantity_Fails` |
| T08-03 | UT-08-11 | Unit | `ProductionOutputTests.GarmentOutput_PerSizeProgress` |
| T08-04 | UT-08-12 | Unit | `OrderStateMachineTests.Complete_GoodReachesTarget_ByLead_MovesToProductionCompleted` |
| T08-04 | UT-08-13 | Unit | `OrderStateMachineTests.Complete_BelowTarget_ByLead_ReturnsTargetNotReached` |
| T08-04 | UT-08-14 | Unit | `OrderStateMachineTests.Complete_BelowTarget_BySecondManagerWithReason_Allowed` |
| T08-04 | UT-08-15 | Unit | `CompletionMaterialTests.Complete_WithExtraAndReturn_PostsIssueAndReturn` |
| T08-05 | UT-08-16 | Unit | `CompletionMaterialTests.Usage_NetUsedIsIssuedMinusReturned` |
| T08-06 | UT-08-17 | Unit | `CompletionNotificationTests.Complete_NotifiesSecondManagerFirstManagerAccountant` |
| T08-01 (Exit) | UT-08-18 | Unit | `MassProductionIssueTests.Authorize_IssueFails_StatusUnchanged` (failing fake `IUnitOfWork`) |
| T08-01 | UT-08-19 | Unit | `OrderStateMachineTests.Authorize_MixedOrder_CreatesMassTicketPerLine` |
| T08-04 | UT-08-20 | Unit | `OrderStateMachineTests.CompleteFirstOfTwoTickets_OrderStaysMassProductionActive` |
| T08-04 | UT-08-21 | Unit | `OrderStateMachineTests.CompleteLastTicket_MovesOrderToProductionCompleted` |
| T08-02 | UT-08-22 | Unit | `OrderStateMachineTests.Actions_MaterialsShortage_ReportsAuthorizeBlocked` |
| T08-01,02,07,08 | E2E-08-01 | E2E | `AT-06 authorization deducts reserved stock` |
| T08-01,08 | E2E-08-02 | E2E | `shortage blocks authorization with message` |
| T08-01 | E2E-08-03 | E2E | `AT-07 client material order leaves stock untouched` |
| T08-03,04,06,08 | E2E-08-04 | E2E | `AT-08 floor logs output and completes` |
| T08-04,08 | E2E-08-05 | E2E | `completion below target needs supervisor override` |
| T08-04,05,08 | E2E-08-06 | E2E | `extra usage and returns update stock and usage report` |
| T08-03,08 | E2E-08-07 | E2E | `garment output tracked per size` |
| T08-01 | E2E-08-08 | E2E | `first manager cannot authorize` |
| T08-03,08 | E2E-08-09 | E2E | `output entry usable on small phones` |
| T08-04,07,08 | E2E-08-10 | E2E | `mixed order completes only when both floors finish` |

### Wave 0 Gaps
- `backend/tests/Taza.Application.Tests/Orders/MassProductionIssueTests.cs` (`UT-08-07`, `UT-08-08`, `UT-08-18`)
- `backend/tests/Taza.Domain.Tests/Orders/ProductionOutputTests.cs` (`UT-08-09`, `UT-08-10`, `UT-08-11`)
- `backend/tests/Taza.Application.Tests/Orders/CompletionMaterialTests.cs` (`UT-08-15`, `UT-08-16`)
- `backend/tests/Taza.Application.Tests/Orders/CompletionNotificationTests.cs` (`UT-08-17`)
- `e2e/tests/p08-mass-production.spec.ts` (`E2E-08-01..10`)

## Security Domain

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V4 Access Control | Yes | `Permissions.OrdersAuthorizeProduction` (SM only), `Permissions.TicketsReportOutput` (floor-scoped), `Permissions.TicketsComplete` (lead of ticket's floor or SM), zero-money `TicketDto` |
| V5 Input Validation | Yes | Non-negative `goodQty`/`wasteQty`, positive `extraIssued`/`returned` quantities, required reason on SM below-target override |
| Concurrency Integrity | Yes | `SELECT * FROM orders WHERE id = {id} FOR UPDATE` on completion; ascending `(ItemId, LocationId)` lock order on stock issue/return |

## Open Questions

None blocking planning. Minor choice for planner:
1. Whether to add a nullable `CompletedAt` column on `ProductionTicket` or reuse `ReadyAt` when `Status == ProductionTicketStatus.Completed` (adding `CompletedAt` is cleaner semantically and can be included in the same EF migration as `production_outputs`).

## Sources

### Primary (HIGH confidence — verified in repo this session)
- `docs/phases/P08-mass-production.md`
- `backend/src/Taza.Domain/Orders/OrderEnums.cs:17-24, 86-110`
- `backend/src/Taza.Domain/Orders/OrderStateMachine.cs:1-771`
- `backend/src/Taza.Domain/Orders/ProductionTicket.cs:1-235`
- `backend/src/Taza.Domain/Orders/MaterialRequirement.cs:1-230`
- `backend/src/Taza.Domain/Inventory/StockLedger.cs:1-163`
- `backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs:1-531`
- `backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs:1-648`
- `backend/src/Taza.Application/Features/Tickets/TicketDtos.cs:1-183`
- `backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs:1-22`
- `backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:1-97`
- `backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs:48-72`
- `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs:1-151`
- `backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs:1-58`
- `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs:51-80`
- `backend/src/Taza.Api/Program.cs:71-81`
- `frontend/src/api/tickets.ts:6-8`
- `frontend/src/pages/floor/index.tsx:41-54`
- `frontend/src/components/AllowedActions.tsx:46-60`
- `frontend/src/pages/dashboard/index.tsx:1-33`
- `frontend/src/pages/orders/show.tsx:39-65`

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH (zero new packages)
- Architecture: HIGH (all integration points read verbatim)
- Pitfalls: HIGH (directly verified from `StockLedger.cs`, `IdentitySeedService.cs`, `Program.cs`)

**Research date:** 2026-12-22
**Valid until:** Until `docs/phases/P08-mass-production.md` or core order/stock entities change.
