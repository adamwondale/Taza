# Phase 11: P10 - Delivery and Closure - Pattern Map

**Mapped:** 2026-12-23
**Files analyzed:** 24 (new + modified across Domain, Application, Infrastructure, Api, Tests, Frontend, E2E)
**Analogs found:** 24 / 24 (all git-tracked sources verified via `git ls-files`)

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|-------------------|------|-----------|----------------|---------------|
| `backend/src/Taza.Domain/Orders/Delivery.cs` (new) | model | CRUD | `backend/src/Taza.Domain/Orders/ProductionTicket.cs` | exact |
| `backend/src/Taza.Domain/Orders/Order.cs` (mod) | model | CRUD | `backend/src/Taza.Domain/Orders/Order.cs` | exact |
| `backend/src/Taza.Domain/Orders/OrderEnums.cs` (mod) | model | transform | `backend/src/Taza.Domain/Orders/OrderEnums.cs` | exact |
| `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` (mod) | service | transform | `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` | exact |
| `backend/src/Taza.Domain/Orders/ProductionTicket.cs` (mod) | model | CRUD | `backend/src/Taza.Domain/Orders/ProductionTicket.cs` | exact |
| `backend/src/Taza.Domain/Billing/BillingEnums.cs` (ref) | model | transform | `backend/src/Taza.Domain/Billing/BillingEnums.cs` | exact |
| `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` (mod) | service | CRUD | `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` (`CancelOrderHandler`, `UpdateOrderHandler`) | exact |
| `backend/src/Taza.Application/Features/Billing/BillingHandlers.cs` (mod/ref) | service | CRUD | `backend/src/Taza.Application/Features/Billing/BillingHandlers.cs` (`RecordPaymentHandler`) | exact |
| `backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs` (ref) | service | CRUD | `backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs` | exact |
| `backend/src/Taza.Application/Features/Files/FileHandlers.cs` (ref) | service | file-I/O | `backend/src/Taza.Application/Features/Files/FileHandlers.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` (mod) | config | CRUD | `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Migrations/*_P10_DeliveryClosure.cs` (new) | migration | CRUD | `backend/src/Taza.Infrastructure/Persistence/Migrations/20261222184640_P09_BillingPayments.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs` (mod) | service | CRUD | `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/TicketRepository.cs` (mod/ref) | service | CRUD | `backend/src/Taza.Infrastructure/Persistence/Repositories/TicketRepository.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` (mod) | service | batch | `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | exact |
| `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` (ref) | service | batch | `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | exact |
| `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` (mod) | controller | request-response | `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | exact |
| `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` (ref) | utility | transform | `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` | exact |
| `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineDeliveryTests.cs` (new) | test | transform | `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineMassProductionTests.cs` | exact |
| `backend/tests/Taza.Application.Tests/Features/Orders/OrderLockTests.cs` (new) | test | CRUD | `backend/tests/Taza.Application.Tests/Features/Materials/MaterialEditTests.cs` | exact |
| `backend/tests/Taza.Application.Tests/Features/Orders/CancellationTests.cs` (new) | test | CRUD | `backend/tests/Taza.Application.Tests/Features/Materials/MaterialEditTests.cs` | role-match |
| `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` (mod) | test | CRUD | `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` | exact |
| `frontend/src/components/AllowedActions.tsx` (mod) | component | request-response | `frontend/src/components/AllowedActions.tsx` | exact |
| `frontend/src/components/OrderBillingTab.tsx` (ref) | component | CRUD | `frontend/src/components/OrderBillingTab.tsx` (`ResponsiveFormSheet` bottom `Drawer`) | exact |
| `frontend/src/pages/orders/show.tsx` (mod) | component | CRUD | `frontend/src/pages/orders/show.tsx` | exact |
| `frontend/src/pages/floor/index.tsx` (mod) | component | CRUD | `frontend/src/pages/floor/index.tsx` | exact |
| `frontend/e2e/tests/p10-delivery.spec.ts` (new) | test | request-response | `frontend/e2e/tests/p09-billing.spec.ts` | exact |

## Pattern Assignments

### Domain: `Order.cs`, `OrderEnums.cs`, `ProductionTicket.cs`, `OrderStateMachine.cs`

**Analogs:**
- `backend/src/Taza.Domain/Orders/Order.cs` (lines 6–66, 143–189, 398–448)
- `backend/src/Taza.Domain/Orders/OrderEnums.cs` (lines 98–111)
- `backend/src/Taza.Domain/Orders/ProductionTicket.cs` (lines 6–45, 292–333)
- `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` (lines 6–34, 91–194, 622–672, 876–888)

**Key observations & concrete patterns:**
- **`OrderEnums.cs` (lines 104–111):** `ProductionTicketStatus` currently has `Queued`, `InProgress`, `Paused`, `Ready`, `Completed` — **`Closed` does NOT exist yet**. Add `Closed` to satisfy `T10-05` / `UT-10-09` ("ticket Closed; no Return movements") and `E2E-10-07`.
- **`ProductionTicket.cs`:** Follow `MarkComplete(DateTimeOffset at)` (lines 292–307) to add a `Close(DateTimeOffset at)` method that transitions non-terminal tickets (`Queued`, `InProgress`, `Paused`, `Ready`) to `ProductionTicketStatus.Closed`, clears `PauseReason`, updates `UpdatedAt`, and increments `RowVersion`.
- **`Order.cs` (lines 156–161):** `Update(...)` already returns `ORDER_LOCKED` whenever `Status != OrderStatus.PendingReview`. `CanEditMaterials()` (lines 426–432) already excludes `DeliveredAndClosed` and `Cancelled`. Add a helper `public bool IsLocked => Status is OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled;` and reuse it across write guards (`T10-04`).
- **`Order.cs` collections (lines 60–66):** Follow `public List<OrderLine> Lines { get; private set; } = [];` / `Proofs` / `ApprovalLogs` pattern if attaching `Deliveries`, using `Guid.CreateVersion7()` for IDs and `Result<T>` factory methods (no `Guid.NewGuid()` or `DateTime.UtcNow`).
- **`OrderStateMachine.cs`:**
  - `BuildTransitions()` (lines 876–888) **already declares** metadata for both P10 actions:
    ```csharp
    ["record-delivery"] = new(
        "record-delivery",
        OrderStatus.ReadyForDelivery,
        OrderStatus.DeliveredAndClosed,
        Roles(Role.FirstManager, Role.SecondManager),
        IsSystemAction: false),

    ["close-order"] = new(
        "close-order",
        OrderStatus.ReadyForDelivery,
        OrderStatus.DeliveredAndClosed,
        Roles(Role.SecondManager),
        IsSystemAction: false),
    ```
  - Activate both in `BuildActiveRules()` following the `report-production-complete` / `cancel` `ActiveRule` pattern (lines 612–672):
    - `record-delivery`: `EvaluateStateGuard` checks `order.PaymentStatus is PaymentStatus.Paid or PaymentStatus.CreditAuthorized` → otherwise `ORDER_DELIVERY_NOT_ALLOWED`. `EvaluateInputGuard` checks receiver name/phone → `ORDER_DELIVERY_DETAILS_REQUIRED`. `ComputeTarget` transitions to `OrderStatus.DeliveredAndClosed` only when every production line's delivered qty >= ordered qty; otherwise stays `OrderStatus.ReadyForDelivery`.
    - `close-order`: `EvaluateInputGuard` checks non-empty `ctx.Reason` → `ORDER_REASON_REQUIRED`. `ComputeTarget` transitions to `OrderStatus.DeliveredAndClosed`.

---

### Application: `OrderHandlers.cs` & `BillingHandlers.cs`

**Analogs:**
- `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs`
  - `OrderHandlerSupport.BuildDetailDtoAsync` (lines 85–160)
  - `UpdateOrderHandler` (lines 307–380)
  - `CancelOrderHandler` (lines 533–600)
- `backend/src/Taza.Application/Features/Billing/BillingHandlers.cs`
  - `RecordPaymentHandler` (lines 267–336)

**Key observations & concrete patterns:**
- **`CancelOrderHandler` (lines 533–600):** Already performs two of three P10 `T10-05` side effects:
  1. Recalculates `PaymentStatus` via `PaymentRules.Calculate(...)` (lines 579–583) → sets `RefundDue` if money was received.
  2. Calls `await materialAllocator.ReleaseAllForOrderAsync(order, actorId, now, ct);` (line 585) → releases reservations without touching issued stock.
  - **Missing piece for `T10-05`:** Inject `ITicketRepository` and close all open `ProductionTicket` rows for the order (`ticket.Close(now)`).
- **`RecordPaymentHandler` (lines 296–334):** Uses `await orders.LockByIdAsync(command.OrderId, ct);` inside `unitOfWork.WithTransactionAsync(...)` and does **not** reject `DeliveredAndClosed` orders when an open credit balance exists — verify `ORDER_LOCKED` exemption (`T10-04`, `UT-10-08`) is preserved.
- **`UpdateOrderHandler` (lines 330–365):** Checks `command.RowVersion` concurrency first (`CONCURRENCY_CONFLICT`), then delegates to `order.Update(...)` which returns `ORDER_LOCKED` (409).

---

### Infrastructure: `TazaDbContext.cs`, Migration, Repositories, Seed

**Analogs:**
- `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` (lines 18–120)
- `backend/src/Taza.Infrastructure/Persistence/Migrations/20261222184640_P09_BillingPayments.cs` (lines 9–120)
- `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs` (lines 9–28)
- `backend/src/Taza.Infrastructure/Persistence/Repositories/TicketRepository.cs` (lines 12–42)
- `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` (lines 47–67)

**Key observations & concrete patterns:**
- **`TazaDbContext.cs`:**
  - Add `DbSet<Delivery> Deliveries` and `DbSet<DeliveryLine> DeliveryLines`.
  - Snake-case table/column naming via `UseSnakeCaseNamingConvention()`.
  - `ValueGeneratedNever()` for UUID v7 primary keys, `.HasConversion<string>().HasMaxLength(32)` for enums, `ReferentialAction.Restrict` on FKs to `orders` / `order_lines` / `stored_files`.
- **Migration pattern (`20261222184640_P09_BillingPayments.cs` lines 14–60):** Generate via EF Core migrations matching `P10_DeliveryClosure` naming; snake_case PK `pk_<table>` and FK `fk_<table>_<principal>_<col>` constraints with `onDelete: ReferentialAction.Restrict`.
- **`OrderRepository.LockByIdAsync` (lines 18–27):** Uses PostgreSQL `SELECT * FROM orders WHERE id = {id} FOR UPDATE` followed by `FindByIdAsync(id)` (which uses `AsSplitQuery()`). Use `LockByIdAsync` in `RecordDeliveryHandler` and `CloseOrderHandler` to prevent concurrent over-delivery races.
- **`MasterDataSeedService.SeedScenarioAsync` (lines 47–67):** Add `order-ready-for-delivery` (and optionally mixed/credit variants) to the `switch` expression for E2E specs (`E2E-10-01`..`E2E-10-10`).

---

### Api: `OrdersEndpoints.cs`, `ProblemDetailsMapper.cs`, `Program.cs`

**Analogs:**
- `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` (lines 13–172, 211–270)
- `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` (lines 59–79)
- `backend/src/Taza.Api/Program.cs` (lines 71–81, verified via `.planning/phases/10-p09-billing-payments/PATTERNS.md`)

**Error-code HTTP status mappings (verified in `ProblemDetailsMapper.cs` lines 59–79):**
```csharp
if (code == "VALIDATION_FAILED" || code.EndsWith("_REQUIRED", StringComparison.Ordinal))
{
    return StatusCodes.Status400BadRequest;
}

return code switch
{
    ...
    "CONCURRENCY_CONFLICT" or "USER_DUPLICATE_USERNAME" => StatusCodes.Status409Conflict,
    _ when code.StartsWith("ORDER_", StringComparison.Ordinal)
        || code.StartsWith("STOCK_", StringComparison.Ordinal)
        || code.StartsWith("PAYMENT_", StringComparison.Ordinal) => StatusCodes.Status409Conflict,
    _ => StatusCodes.Status400BadRequest
};
```

| Error Code | Rule Matched | HTTP Status |
|------------|-------------|-------------|
| `ORDER_DELIVERY_DETAILS_REQUIRED` | ends with `_REQUIRED` (line 61) | **400 Bad Request** |
| `ORDER_REASON_REQUIRED` | ends with `_REQUIRED` (line 61) | **400 Bad Request** |
| `VALIDATION_FAILED` | exact match (line 61) | **400 Bad Request** |
| `ORDER_DELIVERY_NOT_ALLOWED` | starts with `ORDER_` (line 74) | **409 Conflict** |
| `ORDER_LOCKED` | starts with `ORDER_` (line 74) | **409 Conflict** |
| `ORDER_INVALID_TRANSITION` | starts with `ORDER_` (line 74) | **409 Conflict** |
| `CONCURRENCY_CONFLICT` | switch match (line 73) | **409 Conflict** |

**`RespectRequiredConstructorParameters = true` rule (`Program.cs:75`):**
- All new minimal API request records (e.g., `RecordDeliveryRequest`, `RecordDeliveryLineRequest`, `CloseOrderRequest`) **MUST** declare default values (`= null`, `= 0m`, `= []`) for every optional constructor parameter so omitted JSON fields bind cleanly instead of failing deserialization with 400.

**Endpoint route pattern (`OrdersEndpoints.cs` lines 61–68):**
- `POST /api/orders/{id:guid}/actions/record-delivery`
- `POST /api/orders/{id:guid}/actions/close-order`
- Follow `.Produces<OrderDetailDto>()`, `.ProducesProblem(400/403/404/409)`, and `ProblemDetailsMapper.ToResult(result.Error!)`.

---

### Tests: Domain, Application, Fakes

**Analogs:**
- `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineMassProductionTests.cs` (lines 7–105): `partial class OrderStateMachineTests` with shared builder helpers (`CreateSampleApprovedOrder`, `CreateMassProductionActiveOrder`) and `[Trait("Phase", "P10")]` + Shouldly assertions.
- `backend/tests/Taza.Application.Tests/Features/Materials/MaterialEditTests.cs` (lines 12–61): Handler test pattern using `TestCurrentUser`, `FakeOrderRepository`, `FakeUnitOfWork`, `FakeTimeProvider(Now)`, asserting `result.Error!.Code.ShouldBe("ORDER_LOCKED")`.
- `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs`: Add in-memory delivery storage to `FakeOrderRepository` (or `FakeDeliveryRepository`) matching existing `FakeStockRepository` / `FakeBillingRepository` patterns.

---

### Frontend: `AllowedActions.tsx`, `OrderBillingTab.tsx`, `orders/show.tsx`, `floor/index.tsx`, E2E

**Analogs:**
- `frontend/src/components/AllowedActions.tsx` (lines 48–64, 162–180): Add `'record-delivery'` and `'close-order'` to `modalActions`, using `useMediaQuery('(min-width: 768px)')` to render `<Modal>` on desktop and bottom `<Drawer>` on mobile/small viewports.
- `frontend/src/components/OrderBillingTab.tsx` (lines 114–175): Reuse the `ResponsiveFormSheet` bottom `<Drawer placement="bottom" height="auto" destroyOnHidden>` pattern for mobile delivery capture (`E2E-10-08`).
- `frontend/src/pages/orders/show.tsx` (lines 40–66, 105–116): Show read-only banner when `order.status === 'deliveredAndClosed'` or `'cancelled'`; display per-line `delivery-progress` when deliveries exist or order is `readyForDelivery` / `deliveredAndClosed`.
- `frontend/src/pages/floor/index.tsx` (lines 46–59): Add `case 'closed':` to `ticketStatusColor(...)` and ensure closed tickets are excluded from active floor lists (`E2E-10-07`).
- `frontend/e2e/tests/p09-billing.spec.ts` (lines 1–100): Reuse `apiAs`, `loginAs`, `logout`, `expectNoHorizontalScroll`, `expectProblem`, `resetDb`, `seed`, and `TINY_PNG` upload helpers for `p10-delivery.spec.ts`.

**Exact `data-testid` conventions (from `docs/phases/P10-delivery-closure.md`):**
- `action-record-delivery`
- `delivery-qty-<lineNo>`
- `delivery-receiver`
- `delivery-phone`
- `delivery-photo` (use `capture` attribute for camera on mobile)
- `delivery-progress`
- `action-close-order`
- `order-readonly-banner`

## Shared Patterns

### Concurrency & Transaction Locking
**Source:** `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs` (lines 18–27) + `backend/src/Taza.Application/Features/Billing/BillingHandlers.cs` (lines 296–302)
**Apply to:** `RecordDeliveryHandler`, `CloseOrderHandler`, `CancelOrderHandler`
- Wrap mutations in `unitOfWork.WithTransactionAsync(...)`.
- Call `orders.LockByIdAsync(id, ct)` (`SELECT ... FOR UPDATE`) before validating undelivered quantities or transitioning state.
- Validate `command.RowVersion` when supplied → `CONCURRENCY_CONFLICT` (409).

### Error Mapping & Validation
**Source:** `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` (lines 59–79)
**Apply to:** All P10 domain errors and FluentValidation validators
- Suffix missing-input domain errors with `_REQUIRED` to guarantee HTTP 400 (`ORDER_DELIVERY_DETAILS_REQUIRED`, `ORDER_REASON_REQUIRED`).
- Prefix state/guard conflicts with `ORDER_` to guarantee HTTP 409 (`ORDER_DELIVERY_NOT_ALLOWED`, `ORDER_LOCKED`, `ORDER_INVALID_TRANSITION`).

### Mobile-First Bottom Drawer & Camera Capture
**Source:** `frontend/src/components/OrderBillingTab.tsx` (lines 158–174) & `frontend/src/pages/floor/index.tsx`
**Apply to:** `record-delivery` dialog (`E2E-10-08`)
- Render `<Modal>` when `desktop` (`min-width: 768px`), `<Drawer placement="bottom" height="auto" destroyOnHidden>` otherwise.
- File input carries `capture` attribute for mobile signed delivery note photos.

## No Analog Found

| File | Role | Data Flow | Reason |
|------|------|-----------|--------|
| _(none)_ | — | — | All P10 files have direct tracked analogs in the codebase. |

## Metadata

**Analog search scope:** `backend/src/Taza.{Domain,Application,Infrastructure,Api}`, `backend/tests/Taza.{Domain,Application}.Tests`, `frontend/src`, `frontend/e2e/tests`, `docs/phases/P10-delivery-closure.md`
**Files scanned:** 27 (graphify-first lookup + targeted reads)
**Pattern extraction date:** 2026-12-23
