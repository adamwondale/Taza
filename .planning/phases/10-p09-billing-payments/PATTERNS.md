# Phase 10: P09 - Billing and Payments - Pattern Map

**Mapped:** 2026-12-22
**Files analyzed:** 29 new/modified files (Backend Domain, Application, Infrastructure, Api, Tests + Frontend UI & E2E)
**Analogs found:** 28 / 29 (1 new cross-cutting domain module: `PaymentRules` / billing entities with `StockMovement` append-only analog)

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|-------------------|------|-----------|----------------|---------------|
| `backend/src/Taza.Domain/Billing/*` (`Invoice`, `Payment`, `ChequeEvent`, `CreditAuthorization`, `RefundDecision`, `PaymentRules`) | model | CRUD / append-only ledger | `backend/src/Taza.Domain/Inventory/StockMovement.cs` | exact (append-only) |
| `backend/src/Taza.Domain/Orders/IDepositPolicy.cs` | service (policy) | transform | `backend/src/Taza.Domain/Orders/IDepositPolicy.cs` | exact (modify in place) |
| `backend/src/Taza.Domain/Orders/Order.cs` | model | CRUD | `backend/src/Taza.Domain/Orders/Order.cs` | exact (modify in place) |
| `backend/src/Taza.Domain/Orders/OrderEnums.cs` | model (enum) | — | `backend/src/Taza.Domain/Orders/OrderEnums.cs` | exact (already has `PaymentTerms`, `DepositGate`, `PaymentStatus`) |
| `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` | service (state machine) | event-driven | `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` | exact (already defines `auto-ready-for-delivery`!) |
| `backend/src/Taza.Domain/Clients/Client.cs` | model | CRUD | `backend/src/Taza.Domain/Clients/Client.cs` | exact (already has `decimal? CreditLimit`) |
| `backend/src/Taza.Application/Features/Billing/*` (`IBillingRepository`, commands, DTOs, validators, handlers) | service (vertical slice) | CRUD / request-response | `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs`, `backend/src/Taza.Application/Features/Materials/MaterialHandlers.cs` | exact |
| `backend/src/Taza.Application/Features/Clients/ClientHandlers.cs` | service | request-response | `backend/src/Taza.Application/Features/Clients/ClientHandlers.cs` | exact (modify `GetClientHandler` for balances) |
| `backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs` | interface | event-driven | `backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs` | exact (add cheque-bounced recipients) |
| `backend/src/Taza.Application/Common/Auth/PriceFieldAttribute.cs` | attribute | transform | `backend/src/Taza.Application/Common/Auth/PriceFieldAttribute.cs` | exact (apply to money DTO props) |
| `backend/src/Taza.Application/DependencyInjection.cs` | config (DI) | — | `backend/src/Taza.Application/DependencyInjection.cs` | exact (register handlers & real `IDepositPolicy`) |
| `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | config (ORM) | CRUD | `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Migrations/*_P09_BillingPayments.cs` | migration | — | `backend/src/Taza.Infrastructure/Persistence/Migrations/20261222134140_P08_MassProduction.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/BillingRepository.cs` | repository | CRUD / locking | `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs` (`LockByIdAsync`) | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs` | repository | CRUD | `backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | utility (seed) | batch | `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | exact (add `order-production-completed-unpaid`) |
| `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | utility (seed/reset) | batch | `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | exact (add new tables to `TRUNCATE`) |
| `backend/src/Taza.Api/Endpoints/BillingEndpoints.cs` | controller (minimal API) | request-response | `backend/src/Taza.Api/Endpoints/StockEndpoints.cs` (no PUT/PATCH/DELETE), `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | exact |
| `backend/src/Taza.Api/Endpoints/ClientsEndpoints.cs` | controller | request-response | `backend/src/Taza.Api/Endpoints/ClientsEndpoints.cs` | exact |
| `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` | utility (error mapping) | transform | `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` | exact (`PAYMENT_*` already mapped!) |
| `backend/src/Taza.Api/Program.cs` | config (startup) | — | `backend/src/Taza.Api/Program.cs` | exact (map endpoints; `RespectRequiredConstructorParameters = true`) |
| `backend/tests/Taza.Domain.Tests/Billing/*Tests.cs` | test | unit | `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineMassProductionTests.cs` | exact |
| `backend/tests/Taza.Application.Tests/Features/Billing/*Tests.cs` | test | unit | `backend/tests/Taza.Application.Tests/Features/Materials/MaterialEditTests.cs`, `backend/tests/Taza.Application.Tests/Common/Auth/PriceFieldSerializationTests.cs` | exact |
| `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` | test support | — | `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` | exact (add `FakeBillingRepository`) |
| `frontend/src/components/OrderBillingTab.tsx` | component | request-response | `frontend/src/components/OrderMaterialsTab.tsx` | exact |
| `frontend/src/pages/orders/show.tsx` | page | request-response | `frontend/src/pages/orders/show.tsx` | exact (add `tab-billing` hidden without `prices.view` / role) |
| `frontend/src/pages/clients/show.tsx` | page | request-response | `frontend/src/pages/clients/show.tsx` | exact (add balances + credit exposure) |
| `frontend/src/pages/receivables/index.tsx` | page | request-response | `frontend/src/App.tsx` + `frontend/src/providers/accessControl.ts` | role-match |
| `frontend/src/components/AllowedActions.tsx` | component | request-response | `frontend/src/components/AllowedActions.tsx` | exact (credit dialog / modal/drawer pattern) |
| `frontend/e2e/tests/p09-billing.spec.ts` | test (E2E) | — | `frontend/e2e/tests/p08-mass-production.spec.ts` | exact |

---

## Pattern Assignments

### Domain: Append-Only Ledger & Entities

**Analog:** `backend/src/Taza.Domain/Inventory/StockMovement.cs` (lines 1-64)
- Private parameterless constructor for EF Core.
- Private setters on all properties (never mutated after creation).
- `Guid.CreateVersion7()` for `Id`.
- Trim optional string fields to `null` when whitespace.
- Use `TimeProvider` passed as `DateTimeOffset at` (never `DateTime.UtcNow`).

```csharp
public sealed class StockMovement
{
    private StockMovement() { }
    public Guid Id { get; private set; }
    // ... all private set properties
    internal static StockMovement Create(..., DateTimeOffset at) => new()
    {
        Id = Guid.CreateVersion7(),
        Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
        At = at,
    };
}
```
Apply to: `Payment`, `ChequeEvent`, `Invoice`, `CreditAuthorization`, `RefundDecision`.

---

### Domain: `IDepositPolicy` & `OrderStateMachine`

**Analog:** `backend/src/Taza.Domain/Orders/IDepositPolicy.cs` (lines 1-13)
```csharp
public interface IDepositPolicy
{
    bool IsSatisfied(Order order);
}

public sealed class DefaultDepositPolicy : IDepositPolicy
{
    public bool IsSatisfied(Order order) =>
        order.PaymentTerms is PaymentTerms.OnDelivery or PaymentTerms.Credit
        || order.DepositGate != DepositGate.BeforeDesign;
}
```
- **DI registration:** `backend/src/Taza.Application/DependencyInjection.cs` line 99:
  `services.AddSingleton<IDepositPolicy, DefaultDepositPolicy>();`
- **Call sites:**
  - `OrderHandlers.cs:1505` (`AuthorizeMassProductionHandler`) passes `DepositSatisfied: depositPolicy.IsSatisfied(order)`.
  - `OrderHandlers.cs:1591` calls `OrderStateMachine.Actions(order, role, actorId, depositPolicy)`.
  - `OrderStateMachine.cs:209` **already has** an overload `Actions(Order order, Role role, Guid? userId, bool depositSatisfied)`! So handlers that load real counted payments from `IBillingRepository` can compute `depositSatisfied` via `PaymentRules` / real `IDepositPolicy` and pass the `bool`.
- **Existing `auto-ready-for-delivery` transition:** `OrderStateMachine.cs` lines 854-859:
```csharp
["auto-ready-for-delivery"] = new(
    "auto-ready-for-delivery",
    OrderStatus.ProductionCompleted,
    OrderStatus.ReadyForDelivery,
    Roles(),
    IsSystemAction: true),
```
- **`OrderEnums.cs` lines 26-48** already define:
  - `PaymentTerms`: `FullUpfront`, `Deposit`, `OnDelivery`, `Credit`
  - `DepositGate`: `BeforeDesign`, `BeforeProduction`
  - `PaymentStatus`: `Unpaid`, `Partial`, `Paid`, `CreditAuthorized`, `Overdue`, `RefundDue`
- **`Client.cs` line 35** already has `public decimal? CreditLimit { get; private set; }` (nullable, validated `>= 0m` at line 120).

---

### Api: `ProblemDetailsMapper.cs` — Exact `PAYMENT_*` Status Codes

**Source:** `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` (lines 59-79)
```csharp
private static int MapStatusCode(string code)
{
    if (code == "VALIDATION_FAILED" || code.EndsWith("_REQUIRED", StringComparison.Ordinal))
    {
        return StatusCodes.Status400BadRequest;
    }

    return code switch
    {
        "AUTH_INVALID_CREDENTIALS" or "AUTH_UNAUTHENTICATED" => StatusCodes.Status401Unauthorized,
        "AUTH_FORBIDDEN" or "ORDER_NOT_ASSIGNED" => StatusCodes.Status403Forbidden,
        "NOT_FOUND" or "USER_NOT_FOUND" => StatusCodes.Status404NotFound,
        "AUTH_RATE_LIMITED" => StatusCodes.Status429TooManyRequests,
        "SERVICE_UNAVAILABLE" => StatusCodes.Status503ServiceUnavailable,
        "CONCURRENCY_CONFLICT" or "USER_DUPLICATE_USERNAME" => StatusCodes.Status409Conflict,
        _ when code.StartsWith("ORDER_", StringComparison.Ordinal)
            || code.StartsWith("STOCK_", StringComparison.Ordinal)
            || code.StartsWith("PAYMENT_", StringComparison.Ordinal) => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest
    };
}
```
- **No changes needed** in `ProblemDetailsMapper.cs` for `PAYMENT_*`!
  - `PAYMENT_REASON_REQUIRED` ends with `_REQUIRED` → **400 Bad Request**.
  - All other `PAYMENT_*` codes (`PAYMENT_FINAL_INVOICE_LOCKED`, `PAYMENT_FINAL_INVOICE_EXISTS`, `PAYMENT_INVOICE_TOTAL_EXCEEDED`, `PAYMENT_EXCEEDS_BALANCE`, `PAYMENT_CHEQUE_INVALID_STATUS`, `PAYMENT_CREDIT_EXCEEDS_BALANCE`, `PAYMENT_CREDIT_LIMIT_EXCEEDED`, `PAYMENT_IMMUTABLE`) → **409 Conflict**.
  - Unmapped `PUT`/`PATCH`/`DELETE` on `/api/payments/{id}` automatically return **405 Method Not Allowed** (matches `StockEndpoints.cs` append-only pattern and satisfies `E2E-09-07` "405 or 409 `PAYMENT_IMMUTABLE`").

---

### Api: `Program.cs` — `RespectRequiredConstructorParameters` & Endpoints

**Source:** `backend/src/Taza.Api/Program.cs` (lines 71-81, 162-177)
- Line 75: `options.SerializerOptions.RespectRequiredConstructorParameters = true;`
  - **CRITICAL:** Every request record used in minimal API endpoints (e.g., `RecordPaymentRequest`, `CreateInvoiceRequest`, `ChequeEventRequest`, `AuthorizeCreditRequest`, `RefundDecisionRequest`) must provide default values (`= null`, `= 0m`) for optional parameters, matching `StockEndpoints.cs` lines 245-273.
- Line 76: `JsonStringEnumConverter(JsonNamingPolicy.CamelCase)` — all enums serialize as camelCase strings.
- Line 77-80: `PriceFieldJsonTypeInfoModifier` strips `[PriceField]` properties for callers lacking `prices.view`.
- Register new endpoint extension: `app.MapBillingEndpoints();` alongside `app.MapStockEndpoints();` (line 173).

---

### Auth: Existing Billing/Payment Permissions in `Permissions.cs` & `PermissionMatrix.cs`

**Sources:** `backend/src/Taza.Application/Common/Auth/Permissions.cs` (lines 33-37), `PermissionMatrix.cs` (lines 12-43)
- **Already defined — reuse directly, do NOT rename:**
  - `Permissions.InvoicesCreate` (`"invoices.create"`) → `Accountant`, `SecondManager`
  - `Permissions.PaymentsRecord` (`"payments.record"`) → `Accountant`, `SecondManager`
  - `Permissions.PaymentsReverse` (`"payments.reverse"`) → `Accountant`, `SecondManager`
  - `Permissions.OrdersAuthorizeCredit` (`"orders.authorize-credit"`) → `SecondManager` only
  - `Permissions.PricesView` (`"prices.view"`) → `FirstManager`, `SecondManager`, `Accountant`
  - `Permissions.ReportsFinance` (`"reports.finance"`) → `FirstManager`, `SecondManager`, `Accountant`
- `PrintOperator`, `GarmentOperator`, `PrintLead`, `GarmentLead`, `Designer`, `SystemAdmin` have **none** of these permissions (so `/api/orders/{id}/payments` returns `403` and `[PriceField]` properties are omitted).

---

### Clock & TimeProvider (for `Overdue` and `E2E-09-06` `setClock +31 days`)

**Sources:**
- `backend/src/Taza.Domain/Common/TimeProviderExtensions.cs` (lines 8-16):
  `timeProvider.GetAddisAbabaToday()` converts `timeProvider.GetUtcNow()` to `Africa/Addis_Ababa` (fallback `E. Africa Standard Time`) and returns `DateOnly`.
- `backend/src/Taza.Api/Testing/MutableTimeProvider.cs` (lines 3-17):
  Thread-safe singleton registered only in `Testing` environment (`Program.cs:36-40`).
- `backend/src/Taza.Api/Endpoints/TestSupportEndpoints.cs` (lines 29, 57-75):
  `POST /api/test/clock` accepts `{ isoDate }` or `{ utcNow }` and returns `{ serverToday }`.
- In unit tests, inject `FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing` into handlers and `PaymentRules`.
- In `PaymentRules`, compare `creditDueDate < today` (using `timeProvider.GetAddisAbabaToday()`), never `DateTime.UtcNow`.

---

### Infrastructure: EF Core, Locking, Notifications, Seeding

- **`TazaDbContext.cs`:**
  - All money columns use `.HasPrecision(14, 2)` (matching `Client.CreditLimit`, `Order.Subtotal`, `Order.Discount`, `Order.TotalAmount`).
  - All enums use `.HasConversion<string>().HasMaxLength(32)`.
  - All keys use `ValueGeneratedNever()` (UUID v7 generated in domain).
  - Add `DbSet<Invoice>`, `DbSet<Payment>`, `DbSet<ChequeEvent>`, `DbSet<CreditAuthorization>`, `DbSet<RefundDecision>` (following `TazaDbContext.cs` lines 22-43).
- **Latest migration analog:** `backend/src/Taza.Infrastructure/Persistence/Migrations/20261222134140_P08_MassProduction.cs` (snake_case table/column/constraint/index names via `EFCore.NamingConventions`).
- **Row locking:** `OrderRepository.cs` lines 18-27:
  ```csharp
  var locked = await db.Orders
      .FromSqlInterpolated($"SELECT * FROM orders WHERE id = {id} FOR UPDATE")
      .SingleOrDefaultAsync(cancellationToken);
  return locked is null ? null : await FindByIdAsync(id, cancellationToken);
  ```
  Always lock the `Order` row inside `unitOfWork.WithTransactionAsync(...)` before checking invoice totals, collectable balance, credit limit exposure, or triggering `auto-ready-for-delivery`.
- **Notifications (`INotificationRepository` / `NotificationRepository.cs`):**
  Follow `GetProductionCompletedRecipientIdsAsync` (lines 59-68) to add `GetChequeBouncedRecipientIdsAsync` returning active `Role.Accountant` and `Role.SecondManager` IDs.
- **Seeding:**
  - `MasterDataSeedService.cs` lines 50-64: add `"order-production-completed-unpaid"` scenario.
  - `IdentitySeedService.cs` lines 55-61: **must add all new P09 tables** to the `TRUNCATE TABLE ... RESTART IDENTITY;` list so `POST /api/test/reset` cleans them!

---

### Tests

- **Domain unit tests:** `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineMassProductionTests.cs` — `Shouldly` assertions, `[Trait("Phase","P09")]`, deterministic `CreatedAt`/`ActionAt` constants.
- **Serialization tests:** `backend/tests/Taza.Application.Tests/Common/Auth/PriceFieldSerializationTests.cs` — verify `[PriceField]` properties are omitted for `Designer`/`PrintOperator` and included for `Accountant`/`FirstManager`/`SecondManager`.
- **Application fakes:** `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` — `TestCurrentUser.For(Role.Accountant)` / `Role.SecondManager`, add in-memory `FakeBillingRepository`.
- **E2E tests:** `frontend/e2e/tests/p08-mass-production.spec.ts` — uses `apiAs`, `loginAs`, `logout`, `expectNoHorizontalScroll`, `resetDb`, `seed`, and `MONEY_TEXT_REGEX = /\bETB\b|\bBirr\b|\bBr\.?\b|\bብር\b/i`.

---

### Frontend

- **Order Billing Tab (`OrderBillingTab.tsx`):** Analog `frontend/src/components/OrderMaterialsTab.tsx` — tab component receiving `orderId` and `onOrderUpdated?: () => void`, fetching via dedicated `frontend/src/api/billing.ts`, using `useSession()` permissions + `useMediaQuery('(min-width: 768px)')` to render forms in `Modal` on desktop and bottom `Drawer` on mobile/small.
- **Order Show (`frontend/src/pages/orders/show.tsx`):**
  - Hide `tab-billing` entirely unless user has `prices.view` (FM read-only, Accountant/SM full actions).
  - Never expose money keys or render `Money` for Designer/Print/Garment roles.
- **AllowedActions (`frontend/src/components/AllowedActions.tsx`):**
  - Modal/Drawer responsive switch at line 682 (`desktop ? <Modal> : <Drawer placement="bottom" height="auto">`).
  - Action button `data-testid="action-authorize-credit"` for SM.
- **Client Show (`frontend/src/pages/clients/show.tsx`):**
  - Line 65 already displays `client.creditLimit` using `<Money value={client.creditLimit} />`.
  - Add `client-billed`, `client-paid`, `client-outstanding`, `client-credit-exposure`.
- **Receivables route:** Register in `frontend/src/App.tsx` (lines 33-44, 100-134) and `frontend/src/providers/accessControl.ts` (lines 5-16, gated by `reports.finance` or `prices.view`).

---

## Shared Patterns

### `[PriceField]` Zero-Leak Redaction
**Source:** `backend/src/Taza.Application/Common/Auth/PriceFieldAttribute.cs` + `PriceFieldJsonTypeInfoModifier`
**Apply to:** Every monetary property on DTOs exposed to roles without `prices.view` (order summary, billing summary if shared, client balances). Dedicated billing endpoints (`/api/orders/{id}/payments`, `/api/orders/{id}/invoices`, etc.) must also `.RequireAuthorization(Permissions.PricesView)` (or narrower write permissions).

### Append-Only Ledger Enforcement
**Source:** `StockMovement.cs` + `StockEndpoints.cs`
**Apply to:** `Payment`, `ChequeEvent`, `Invoice`, `CreditAuthorization`, `RefundDecision` — private setters, no update/delete methods in repository, no PUT/PATCH/DELETE endpoints mapped.

### Pessimistic Locking + Transaction
**Source:** `OrderRepository.cs:18-27` + `TazaDbContext.cs:57-69`
**Apply to:** All P09 write handlers (`CreateInvoice`, `RecordPayment`, `ReversePayment`, `AppendChequeEvent`, `AuthorizeCredit`, `RecordRefundDecision`) — lock `Order` row (`FOR UPDATE`) inside `WithTransactionAsync`.

## No Analog Found

| File | Role | Data Flow | Reason |
|------|------|-----------|--------|
| `backend/src/Taza.Domain/Billing/PaymentRules.cs` | domain service | transform (pure calculation) | No prior financial ledger calculation module exists; follow `docs/phases/P09-billing-payments.md` T09-04 specification strictly. |

## Metadata

**Analog search scope:** `backend/src/`, `backend/tests/`, `frontend/src/`, `frontend/e2e/tests/`, `docs/phases/P09-billing-payments.md`
**Files scanned:** 26
**Pattern extraction date:** 2026-12-22
