# Phase 10: P09 - Billing and Payments - Research

**Researched:** 2026-12-22
**Domain:** Billing, append-only payments ledger, cheque lifecycle, deposit gates, credit authorization, receivables, refunds, and RBAC price redaction on .NET 10 / EF Core 10 / PostgreSQL 17 + React 19 / Refine / Ant Design v5
**Confidence:** HIGH

## Summary

Phase 10 (`P09 - Billing and Payments`) implements `docs/phases/P09-billing-payments.md` across 11 tasks (`T09-01..11`), 32 backend unit tests (`UT-09-01..32`), 15 E2E tests (`E2E-09-01..15`), and 21 required `data-testid` attributes. The existing codebase already anticipates almost every integration point: `PaymentStatus` has all six states, `Permissions` has all five billing/price permissions, `OrderStateMachine.Transitions` already declares `auto-ready-for-delivery` (`IsSystemAction: true`), `ProblemDetailsMapper` already maps `*_REQUIRED` → `400` and `PAYMENT_*` → `409`, `Client.CreditLimit` is already persisted with precision `(14, 2)` and `[PriceField]`-redacted, and `PriceFieldJsonTypeInfoModifier` already enforces zero-leak redaction across JSON serialization.

Zero new NuGet or npm packages are required. `frontend/src/theme.ts` must remain untouched.

**Primary recommendation:** Build pure domain billing entities (`Invoice`, `Payment`, `ChequeEvent`, `CreditAuthorization`, `RefundDecision`) and calculators (`PaymentRules`, `DepositPolicy`) in `Taza.Domain.Billing`, persist them with an EF Core migration `P09_BillingAndPayments` (append-only `payments` and `cheque_events`), replace the stub `DefaultDepositPolicy` evaluation in order handlers with real `paidAmount`-backed `DepositPolicy.IsSatisfied(order, paidAmount)`, activate the `auto-ready-for-delivery` system rule in `OrderStateMachine`, wire `INotificationRepository` for bounced-cheque alerts to `Accountant` and `SecondManager`, add billing endpoints strictly gated by `prices.view` / `invoices.create` / `payments.record` / `payments.reverse` / `orders.authorize-credit`, and add the responsive Billing tab, Credit dialog, Receivables page, and Client balance summary in the frontend.

## Project Constraints (from GEMINI.md)

- **Tech stack**: .NET 10 / ASP.NET Core Web API, PostgreSQL + EF Core, Hangfire, SignalR, MinIO (S3), ClosedXML, QuestPDF; React + Vite + Refine + Ant Design (`antd` v5 pinned) + react-i18next (`am`/`en`).
- **TDD mandatory**: Write `UT-09-01..32` and `E2E-09-01..15` first (or test-first per wave) so they fail before implementation code.
- **Mobile-first**: Every E2E test runs across desktop (`1366x768`), tablet (`768x1024`), mobile (`393x851`), and small (`360x640`) with zero horizontal scroll.
- **API-owned rules**: All business logic, state transitions, permissions, formulas, and price redaction live in the C# API.
- **Append-only ledgers**: Payments and cheque events are never edited or deleted; payment corrections use negative reversal rows with `ReversalOfPaymentId` and required `Reason`.
- **Zero new dependencies**: No new NuGet or npm packages for P09. Leave `frontend/src/theme.ts` untouched.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| `PaymentRules` formulas (`Paid`, `Pending`, `Balance`, `Collectable`, `PaymentStatus`) | Domain (`Taza.Domain.Billing`) | — | Pure deterministic calculation testable without DB or HTTP. |
| `DepositPolicy` real evaluation | Domain (`Taza.Domain.Orders`) | API/Application (`IOrderBillingReader`/`IPaymentRepository`) | Domain owns formula (`FullUpfront` 100%, `Deposit` `DepositPercent%`, `OnDelivery`/`Credit` always true); Application loads counted `paidAmount` from DB. |
| Invoice, Payment, ChequeEvent, CreditAuthorization, RefundDecision persistence & invariants | API / Backend (`Taza.Application` + `Taza.Infrastructure`) | Database (`PostgreSQL`) | Transactional row-locking (`LockByIdAsync`) on `Order` prevents concurrent double-collection, double final invoice, or credit-limit overrun. |
| `auto-ready-for-delivery` transition | Domain (`OrderStateMachine`) | API / Backend (billing mutation handlers) | State machine owns rule; payment/cheque-clear/credit handlers invoke `Apply("auto-ready-for-delivery", ...)` when `Order.Status == ProductionCompleted` and `PaymentStatus ∈ {Paid, CreditAuthorized}`. |
| Bounced cheque notifications | API / Backend (`INotificationRepository`) | Database (`notifications`) | Persisted in same transaction as `ChequeEvent(Bounced)` for `Accountant` and `SecondManager`. |
| Price & billing endpoint RBAC (`AT-12`) | API / Backend (`RequireAuthorization` + `[PriceField]`) | Browser / Client (UI tab hiding) | Security boundary is strictly server-side (`403` on billing endpoints; omitted JSON keys on order/client DTOs). |
| Billing tab, Credit dialog, Receivables page, Client balances | Browser / Client (React + AntD v5) | — | Displays API-computed summaries; uses bottom `Drawer` on mobile/small viewports (`E2E-09-12`). |

## Existing Codebase Anchors (Verified)

### Enums & Permissions

From `backend/src/Taza.Domain/Orders/OrderEnums.cs:26-48` `[VERIFIED: backend/src/Taza.Domain/Orders/OrderEnums.cs:26-48]`:
```csharp
public enum PaymentTerms
{
    FullUpfront,
    Deposit,
    OnDelivery,
    Credit,
}

public enum DepositGate
{
    BeforeDesign,
    BeforeProduction,
}

public enum PaymentStatus
{
    Unpaid,
    Partial,
    Paid,
    CreditAuthorized,
    Overdue,
    RefundDue,
}
```

From `backend/src/Taza.Application/Common/Auth/Permissions.cs:33-37` `[VERIFIED: backend/src/Taza.Application/Common/Auth/Permissions.cs:33-37]`:
```csharp
public const string InvoicesCreate = "invoices.create";
public const string PaymentsRecord = "payments.record";
public const string PaymentsReverse = "payments.reverse";
public const string OrdersAuthorizeCredit = "orders.authorize-credit";
public const string PricesView = "prices.view";
```

From `backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:12-43` `[VERIFIED: backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:12-43]`:
- `Role.FirstManager`: holds `Permissions.PricesView` and `Permissions.ReportsFinance` (view-only billing, no `InvoicesCreate`, `PaymentsRecord`, `PaymentsReverse`, `OrdersAuthorizeCredit`).
- `Role.SecondManager`: holds all `Permissions.All` (full billing + `OrdersAuthorizeCredit`).
- `Role.Accountant`: holds `Permissions.InvoicesCreate`, `Permissions.PaymentsRecord`, `Permissions.PaymentsReverse`, `Permissions.PricesView`, `Permissions.ReportsFinance` (no `OrdersAuthorizeCredit`).
- `Role.Designer`, `Role.PrintLead`, `Role.PrintOperator`, `Role.GarmentLead`, `Role.GarmentOperator`, `Role.SystemAdmin`: hold NONE of the billing or `PricesView` permissions.

### Error Code → HTTP Status Mapping

From `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs:59-79` `[VERIFIED: backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs:59-79]`:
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

Exact P09 error codes (NO edits needed to `ProblemDetailsMapper.cs`):

| Code | HTTP Status | Rule |
|------|-------------|------|
| `PAYMENT_FINAL_INVOICE_LOCKED` | `409 Conflict` | Final invoice attempted before `OrderStatus.ProductionCompleted` (or `ReadyForDelivery` / `DeliveredAndClosed`). |
| `PAYMENT_FINAL_INVOICE_EXISTS` | `409 Conflict` | Second `Final` invoice on same order. |
| `PAYMENT_INVOICE_TOTAL_EXCEEDED` | `409 Conflict` | `Σ Invoice.Amount > Order.TotalAmount`. |
| `PAYMENT_EXCEEDS_BALANCE` | `409 Conflict` | Payment `Amount > Collectable` (`Balance - Pending`). |
| `PAYMENT_REASON_REQUIRED` | `400 Bad Request` | Matched by `code.EndsWith("_REQUIRED")`. Missing/blank reason on payment reversal or `ChequeEvent(Bounced)`. |
| `PAYMENT_CHEQUE_INVALID_STATUS` | `409 Conflict` | Invalid cheque transition (anything other than `Received → Deposited`, `Deposited → Cleared`, `Deposited → Bounced`). |
| `PAYMENT_IMMUTABLE` | `409 Conflict` (or `405 Method Not Allowed`) | If `PATCH`/`PUT`/`DELETE /api/payments/{id}` are mapped to explicitly return `409 PAYMENT_IMMUTABLE`, or omitted for ASP.NET Core `405`. Mapping explicit handlers returning `409 PAYMENT_IMMUTABLE` guarantees deterministic JSON problem responses; P09 `E2E-09-07` accepts either `405` or `409 PAYMENT_IMMUTABLE`. |
| `PAYMENT_CREDIT_EXCEEDS_BALANCE` | `409 Conflict` | Credit `Amount > Order Balance`. |
| `PAYMENT_CREDIT_LIMIT_EXCEEDED` | `409 Conflict` | Client has non-null `CreditLimit` and `otherExposure + amount > CreditLimit`. |
| `AUTH_FORBIDDEN` | `403 Forbidden` | Missing required permission (e.g., `Accountant` attempting `authorize-credit`, or `printop`/`designer1` hitting billing endpoints). |

### Existing `IDepositPolicy` & State Machine Hooks

- `backend/src/Taza.Domain/Orders/IDepositPolicy.cs:3-13` `[VERIFIED: backend/src/Taza.Domain/Orders/IDepositPolicy.cs:3-13]` currently has a stub `DefaultDepositPolicy`:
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
- Registered as singleton in `backend/src/Taza.Application/DependencyInjection.cs:99` `[VERIFIED: backend/src/Taza.Application/DependencyInjection.cs:99]`:
  `services.AddSingleton<IDepositPolicy, DefaultDepositPolicy>();`
- Current callers:
  - `StartDesignHandler.HandleAsync` (`backend/src/Taza.Application/Features/Orders/OrderHandlers.cs:706`)
  - `AuthorizeMassProductionHandler.HandleAsync` (`backend/src/Taza.Application/Features/Orders/OrderHandlers.cs:1505`)
  - `GetAuthorizationPreviewHandler.HandleAsync` (`backend/src/Taza.Application/Features/Orders/OrderHandlers.cs:1591`)
  - `OrderDtoMapper.ToDetailDto` (`backend/src/Taza.Application/Features/Orders/OrderDtos.cs:206`)
  - `OrderStateMachine.Actions(order, role, userId, depositPolicy)` (`backend/src/Taza.Domain/Orders/OrderStateMachine.cs:199-207`)
- **`OrderStateMachine` guard detail (`OrderStateMachine.cs:246-253` & `544-551`):**
  - `start-design` checks: `!guard.DepositSatisfied && order.PaymentTerms is not (PaymentTerms.OnDelivery or PaymentTerms.Credit) && order.DepositGate == DepositGate.BeforeDesign`
  - `authorize-mass-production` currently checks: `!guard.DepositSatisfied && order.PaymentTerms == PaymentTerms.Deposit && order.DepositGate == DepositGate.BeforeProduction` — update to `order.PaymentTerms is not (PaymentTerms.OnDelivery or PaymentTerms.Credit)` so `FullUpfront` orders with `DepositGate.BeforeProduction` are also enforced consistently!
- **`OrderStateMachine.Transitions` (`OrderStateMachine.cs:854-859`)** `[VERIFIED: backend/src/Taza.Domain/Orders/OrderStateMachine.cs:854-859]`:
  ```csharp
  ["auto-ready-for-delivery"] = new(
      "auto-ready-for-delivery",
      OrderStatus.ProductionCompleted,
      OrderStatus.ReadyForDelivery,
      Roles(),
      IsSystemAction: true),
  ```
  It is already in `Transitions` but NOT yet in `BuildActiveRules()`. Adding it to `BuildActiveRules()` with `IsSystemAction: true` and `CanApplyFrom: order => order.Status == OrderStatus.ProductionCompleted && order.PaymentStatus is PaymentStatus.Paid or PaymentStatus.CreditAuthorized` activates it cleanly.
- **`Order.cs`** currently has `public PaymentStatus PaymentStatus { get; private set; }` (`Order.cs:40`). Add `public void SetPaymentStatus(PaymentStatus status)` (matching existing `SetMaterialStatus(MaterialStatus status)` at `Order.cs:434-440`).

### E2E Regression Verification (`E2E-04-08` and `E2E-08-02`)

- `E2E-04-08` (`frontend/e2e/tests/p04-design.spec.ts:279-310`): creates a `Deposit` 50%, `BeforeDesign` order with NO payment and asserts `action-start-design` is disabled with `Deposit must be received before design can begin.` and `POST /api/orders/{id}/actions/start-design` returns `409 ORDER_DEPOSIT_NOT_RECEIVED`. With the real `DepositPolicy`, `paidAmount == 0m < 50%`, so `IsSatisfied` returns `false` — **stays green!**
- `E2E-08-02` (`frontend/e2e/tests/p08-mass-production.spec.ts:281-311`): creates a `SampleApproved` order with `PaymentTerms.OnDelivery` and insufficient stock (`Shortage`). With real `DepositPolicy`, `OnDelivery` is always satisfied, so shortage still drives the block — **stays green!**

### Price Redaction (`[PriceField]` & `AT-12`)

- `backend/src/Taza.Api/Serialization/PriceFieldJsonTypeInfoModifier.cs:11-34` `[VERIFIED: backend/src/Taza.Api/Serialization/PriceFieldJsonTypeInfoModifier.cs:11-34]` omits any property marked `[PriceField]` unless `currentUser` holds `Permissions.PricesView`.
- Already applied to `ClientDto.CreditLimit` (`ClientDtos.cs:17`), `ClientDetailDto.CreditLimit` (`ClientDtos.cs:55`), `OrderLineDto.UnitPrice`/`LineTotal` (`OrderDtos.cs:17-18`), `OrderDto.Subtotal`/`Discount`/`TotalAmount` (`OrderDtos.cs:117-119`), `OrderDetailDto.Subtotal`/`Discount`/`TotalAmount` (`OrderDtos.cs:146-148`).
- Any new money fields added to `ClientDetailDto` (`TotalBilled`, `TotalPaid`, `Outstanding`, `CreditExposure`) MUST carry `[property: PriceField]`.
- All `/api/orders/{id}/billing`, `/api/orders/{id}/invoices`, `/api/orders/{id}/payments`, `/api/payments/{id}/*`, `/api/orders/{id}/credit`, `/api/orders/{id}/refund-decision`, and `/api/receivables` endpoints MUST enforce `.RequireAuthorization(Permissions.PricesView)` (or the stricter write permission: `InvoicesCreate`, `PaymentsRecord`, `PaymentsReverse`, `OrdersAuthorizeCredit`) so `printop` and `designer1` always receive `403`.

## Pure Domain Model (`Taza.Domain.Billing`)

Create a new namespace `Taza.Domain.Billing` with pure domain entities, enums, and static calculators:

1. **Enums (`BillingEnums.cs`):**
   - `InvoiceType { Deposit, Final }`
   - `PaymentMethod { Cash, BankTransfer, Cheque }`
   - `ChequeStatus { Received, Deposited, Cleared, Bounced }`
   - `RefundDecisionType { Refund, Retain }`

2. **`Invoice` (`Invoice.cs`):**
   - Fields: `Id`, `OrderId`, `Type` (`InvoiceType`), `Amount` (`decimal(14,2)`), `VatAmount` (`decimal(14,2)`), `WithholdingAmount` (`decimal(14,2)`), `FiscalReceiptNo` (`string`, max 128), `CreatedByUserId` (`Guid`), `CreatedAt` (`DateTimeOffset`).
   - Validation rules (`Invoice.Create(...)`):
     - `Amount > 0m`, `VatAmount >= 0m`, `WithholdingAmount >= 0m`, non-empty `FiscalReceiptNo`.
     - If `Type == InvoiceType.Final`:
       - Order status must be `ProductionCompleted`, `ReadyForDelivery`, or `DeliveredAndClosed` → else `PAYMENT_FINAL_INVOICE_LOCKED`.
       - Order must not already have a `Final` invoice → else `PAYMENT_FINAL_INVOICE_EXISTS`.
     - `Deposit` invoice is allowed in any order status (including `PendingReview`, `UT-09-17`).
     - `existingInvoicesSum + amount <= order.TotalAmount` → else `PAYMENT_INVOICE_TOTAL_EXCEEDED`.

3. **`Payment` (`Payment.cs`, append-only):**
   - Fields: `Id`, `OrderId`, `Amount` (`decimal(14,2)` — positive for receipts, negative for reversals), `Method` (`PaymentMethod`), `Reference` (`string`, max 128), `BankName` (`string?`, max 128), `ChequeNo` (`string?`, max 128), `ReceivedAt` (`DateTimeOffset`), `AttachmentId` (`Guid?`), `ReversalOfPaymentId` (`Guid?`), `Reason` (`string?`, max 1000), `RecordedByUserId` (`Guid`), `CreatedAt` (`DateTimeOffset`).
   - `List<ChequeEvent> ChequeEvents` (populated when `Method == PaymentMethod.Cheque`).
   - Validation rules:
     - `Payment.CreateReceipt(...)`: `Amount > 0m`, `Amount <= summary.Collectable` → else `PAYMENT_EXCEEDS_BALANCE`. When `Method == PaymentMethod.Cheque`, automatically appends initial `ChequeEvent.Create(payment.Id, ChequeStatus.Received, null, recordedByUserId, createdAt)`.
     - `Payment.CreateReversal(original, reason, actorId, at)`: `reason` required (non-whitespace) → else `PAYMENT_REASON_REQUIRED`. Negates amount (`-original.Amount`, or partial negative amount if requested — note `UT-09-07` tests `50,000 then reversal -10,000 -> Partial 40,000`, so allow optional `decimal? amount` defaulting to `original.Amount` with validation `0 < revAmount <= original.Amount`). Sets `ReversalOfPaymentId = original.Id`. Never mutates `original`.

4. **`ChequeEvent` (`ChequeEvent.cs`, append-only):**
   - Fields: `Id`, `PaymentId`, `Status` (`ChequeStatus`), `Reason` (`string?`, max 1000), `RecordedByUserId` (`Guid`), `RecordedAt` (`DateTimeOffset`).
   - Allowed transitions (`Payment.AppendChequeEvent(nextStatus, reason, actorId, at)`):
     - Current status = latest event ordered by `RecordedAt`, then `Id`.
     - `Received → Deposited`
     - `Deposited → Cleared`
     - `Deposited → Bounced` (requires non-empty `reason` → else `PAYMENT_REASON_REQUIRED`)
     - Anything else → `PAYMENT_CHEQUE_INVALID_STATUS`.
     - Non-cheque payment → `PAYMENT_CHEQUE_INVALID_STATUS`.

5. **`CreditAuthorization` (`CreditAuthorization.cs`):**
   - Fields: `Id`, `OrderId`, `Amount` (`decimal(14,2)`), `DueDate` (`DateOnly`), `Note` (`string?`, max 1000), `AuthorizedByUserId` (`Guid`), `AuthorizedAt` (`DateTimeOffset`).
   - Validation: `Amount > 0m`, `Amount <= balance` → else `PAYMENT_CREDIT_EXCEEDS_BALANCE`. If `client.CreditLimit is { } limit` and `otherCreditExposure + amount > limit` → `PAYMENT_CREDIT_LIMIT_EXCEEDED`. If `CreditLimit` is `null` → no limit check (`UT-09-32`).

6. **`RefundDecision` (`RefundDecision.cs`):**
   - Fields: `Id`, `OrderId`, `Decision` (`RefundDecisionType`: `Refund` | `Retain`), `Reason` (`string`, max 1000), `RefundPaymentId` (`Guid?`), `DecidedByUserId` (`Guid`), `DecidedAt` (`DateTimeOffset`).
   - Validation: `Reason` required → `PAYMENT_REASON_REQUIRED`.

7. **`PaymentRules` (`PaymentRules.cs`, pure static):**
   - Input: `orderTotal`, `orderStatus`, `payments` (with `ChequeEvents`), `credit` (`CreditAuthorization?`), `refundDecision` (`RefundDecision?`), `today` (`DateOnly` in Addis Ababa time via `timeProvider.GetAddisAbabaToday()`).
   - Exact formulas:
     - `Paid`: sum of `p.Amount` where:
       - `p.Method` is `Cash` or `BankTransfer` (including negative reversals), OR
       - `p.Method == Cheque` and its latest `ChequeEvent.Status == Cleared` (or negative reversal row).
       - Note: `Received`, `Deposited`, and `Bounced` cheques contribute `0` to `Paid`.
     - `Pending`: sum of `p.Amount` where `p.Amount > 0 && p.Method == Cheque && latestStatus is ChequeStatus.Received or ChequeStatus.Deposited`.
     - `Balance = orderTotal - Paid`.
     - `Collectable = Balance - Pending`.
     - `PaymentStatus` precedence:
       1. If `orderStatus == OrderStatus.Cancelled && Paid > 0m && refundDecision is null` → `PaymentStatus.RefundDue`.
       2. Else if `Balance <= 0m` (and `orderTotal > 0m`, or `Paid >= orderTotal`) → `PaymentStatus.Paid`.
       3. Else if `credit is not null && credit.DueDate < today && Balance > 0m` → `PaymentStatus.Overdue`.
       4. Else if `credit is not null && Balance > 0m` → `PaymentStatus.CreditAuthorized`.
       5. Else if `Paid > 0m` → `PaymentStatus.Partial`.
       6. Else → `PaymentStatus.Unpaid`.

8. **Real `DepositPolicy` (`Taza.Domain.Orders/IDepositPolicy.cs`):**
   - Pure method:
     ```csharp
     public static bool IsSatisfied(Order order, decimal paidAmount) => order.PaymentTerms switch
     {
         PaymentTerms.OnDelivery or PaymentTerms.Credit => true,
         PaymentTerms.FullUpfront => paidAmount >= order.TotalAmount,
         PaymentTerms.Deposit => paidAmount >= Math.Round(order.TotalAmount * order.DepositPercent / 100m, 2, MidpointRounding.AwayFromZero),
         _ => false,
     };
     ```
   - Keep `IDepositPolicy.IsSatisfied(Order order)` (or add `DepositPolicy.IsSatisfied(order, paidAmount)` static helper + scoped `IBillingRepository`/`IPaymentRepository` lookup) so existing pure unit tests compile without breaking.
   - In `StartDesignHandler`, `AuthorizeMassProductionHandler`, `GetAuthorizationPreviewHandler`, and `OrderHandlerSupport.BuildDetailDtoAsync`: compute `paidAmount = await billing.GetPaidAmountAsync(order.Id, ct)` and pass `depositSatisfied = DepositPolicy.IsSatisfied(order, paidAmount)` into `OrderStateMachine.Apply(...)` and `OrderStateMachine.Actions(order, role, actorId, depositSatisfied)`.

## Database & Persistence (`TazaDbContext`, Migration, Seed, Reset)

- New `DbSet<>` entries in `TazaDbContext`:
  - `Invoices` → table `invoices` (`ix_invoices_order_id`, unique filtered index on `(order_id)` where `type = 'Final'`)
  - `Payments` → table `payments` (`ix_payments_order_id`, self-FK `reversal_of_payment_id` `Restrict`)
  - `ChequeEvents` → table `cheque_events` (`ix_cheque_events_payment_id_recorded_at`)
  - `CreditAuthorizations` → table `credit_authorizations` (unique index on `order_id` — or latest credit per order)
  - `RefundDecisions` → table `refund_decisions` (unique index on `order_id`)
- All FK deletes to `orders` use `DeleteBehavior.Cascade` (or `Restrict` if desired for ledger safety; note `IdentitySeedService.ResetAsync` truncates explicitly).
- **FK-safe `IdentitySeedService.ResetAsync` TRUNCATE order** (`backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs:54-61`):
  Add `refund_decisions, credit_authorizations, cheque_events, payments, invoices` **before** `orders` in the `TRUNCATE TABLE` list.
- **Seed scenario `order-production-completed-unpaid`** (`MasterDataSeedService.cs`):
  - Per `E2E-09-03` (`docs/phases/P09-billing-payments.md:66`): *"seed order-production-completed-unpaid (25,000 deposit paid); accountant final invoice; records 25,000 bank transfer ref "FT123" → badge Ready for delivery; balance 0.00"*.
  - Create order for `client-basic` (`Abebe Printing Buyer`) with:
    - `TotalAmount = 50,000.00m` (e.g. `1000` × `50.00m` print line)
    - `PaymentTerms = PaymentTerms.Deposit`, `DepositPercent = 50`, `DepositGate = DepositGate.BeforeProduction`
    - Transitioned through `SampleApproved` → `MassProductionActive` → `ProductionCompleted` (with `MaterialStatus.External` so no stock side effects interfere)
    - Seed 1 `Invoice` (`Deposit`, `25,000.00m`, `VatAmount = 0m`, `WithholdingAmount = 0m`, `FiscalReceiptNo = "FS-DEP-001"`)
    - Seed 1 `Payment` (`25,000.00m`, `Cash`, `Reference = "DEP-SEED-001"`)
    - `Order.PaymentStatus = PaymentStatus.Partial`, `Balance = 25,000.00m`.
  - Return `{ clientId, orderId, orderNo }`.
  - Note: Check `E2E-09-06` and `E2E-09-14` too:
    - `E2E-09-04`: record cheque `25,000` → stays `ProductionCompleted`, balance `25,000`, `order-pending-cheques` `25,000`. Matches perfectly!
    - `E2E-09-13`: completed order balance `25,000`; record cheque `25,000`; cash `25,000` → `PAYMENT_EXCEEDS_BALANCE`. Matches perfectly!
    - `E2E-09-11`: after `09-03` open client → billed `50,000`, paid `50,000`, outstanding `0`. Matches perfectly!

## Notifications & Client Balances

- **Bounced cheque notification** (`NotificationRepository.cs`):
  - Add `Task<IReadOnlyList<Guid>> GetBouncedChequeRecipientIdsAsync(CancellationToken ct)` querying active users with `u.Role == Role.Accountant || u.Role == Role.SecondManager`.
  - When `AddChequeEventHandler` records `ChequeStatus.Bounced`, create `Notification` rows for each recipient with `Type = "cheque_bounced"`, `Title = "Cheque bounced"`, body containing order number / payment reference / reason, `EntityType = "Order"`, `EntityId = order.Id`.
- **Client balances** (`GetClientHandler` + `ClientDetailDto`):
  - Extend `ClientDetailDto` with `[property: PriceField]` properties:
    - `decimal? TotalBilled` (sum of `Invoice.Amount` across all client orders — or `Order.TotalAmount`? Note `E2E-09-11` says "after 09-03: open client → billed 50,000, paid 50,000, outstanding 0"; after 09-03 both deposit invoice `25,000` + final invoice `25,000` = `50,000`, and `TotalAmount` = `50,000`. Using `Σ Invoice.Amount` for `TotalBilled` and `Σ counted paid` for `TotalPaid` with `Outstanding = TotalBilled - TotalPaid` is standard accounting — or `Σ Order.TotalAmount` for non-cancelled orders. Documenting clearly: **use `Σ Invoice.Amount` for `TotalBilled` (fallback to `0` if none), `Σ counted paid` for `TotalPaid`, `Outstanding = TotalBilled - TotalPaid`** matches "billed" verbatim!)
    - `decimal? TotalPaid`
    - `decimal? Outstanding`
    - `decimal? CreditExposure` (`Σ Balance` of client's orders where `PaymentStatus is CreditAuthorized or Overdue`, open or closed)
  - Note: Client credit exposure calculation in `AuthorizeCreditHandler` excludes the current order (`o.Id != command.OrderId`) per `T09-06` and `UT-09-31`.

## Frontend Architecture (`T09-11`)

- **Navigation & Routing (`App.tsx`, `accessControl.ts`, `AppLayout.tsx`):**
  - Add resource `receivables: 'prices.view'` to `accessControl.ts` (visible to `FirstManager`, `SecondManager`, `Accountant`).
  - Route `/receivables` → `ReceivablesPage` wrapped in `<RequireResource resource="receivables">`.
- **API module (`frontend/src/api/billing.ts`):**
  - `getOrderBilling(orderId)` → `GET /api/orders/{id}/billing`
  - `createInvoice(orderId, body)` → `POST /api/orders/{id}/invoices`
  - `recordPayment(orderId, body)` → `POST /api/orders/{id}/payments`
  - `reversePayment(paymentId, body)` → `POST /api/payments/{id}/reverse`
  - `addChequeEvent(paymentId, body)` → `POST /api/payments/{id}/cheque-events`
  - `authorizeCredit(orderId, body)` → `POST /api/orders/{id}/credit`
  - `recordRefundDecision(orderId, body)` → `POST /api/orders/{id}/refund-decision`
  - `listReceivables()` → `GET /api/receivables`
- **Order Show (`frontend/src/pages/orders/show.tsx`):**
  - Add `Billing` tab (`data-testid="tab-billing"`) **only** when `user?.permissions.includes('prices.view')` (completely hidden for `Designer`, `PrintLead`, `PrintOperator`, `GarmentLead`, `GarmentOperator`, `SystemAdmin`).
  - Render `<OrderBillingTab order={order} onOrderUpdated={() => { void query.refetch(); }} />`.
  - Role visibility inside `OrderBillingTab`:
    - `FirstManager`: read-only summary, invoices, payments, cheque history.
    - `Accountant`: + create invoice, record payment, reverse payment, cheque next-status actions, refund decision.
    - `SecondManager`: all Accountant actions + `Authorize Credit` (`action-authorize-credit`).
  - Responsive forms: Use `<Modal>` on desktop (`>= 768px`) and bottom `<Drawer placement="bottom" height="auto">` on mobile/small (`< 768px`), matching `AllowedActions.tsx:693-702` and `E2E-09-12` ("form in bottom drawer; no horizontal scroll"). Use `virtual={false}` on `<Select>` elements inside drawers/modals for reliable Playwright clicks.
- **Client Show (`frontend/src/pages/clients/show.tsx`):**
  - When `client.totalBilled !== undefined`, render Billing Summary card with:
    - `client-billed` (`TotalBilled`)
    - `client-paid` (`TotalPaid`)
    - `client-outstanding` (`Outstanding`)
    - `client-credit-exposure` (`"{creditExposure} / {creditLimit}"` when `creditLimit != null`, else `creditExposure`)
- **Receivables Page (`frontend/src/pages/receivables/index.tsx`):**
  - `data-testid="receivables-list"` listing credit orders with order link, client name, balance, due date (`<DualDate />`), and `Overdue` tag (`<Tag color="error">`) when `paymentStatus === 'overdue'`.
  - Responsive cards on `< 768px`, `<Table>` on desktop.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Price redaction | Manual `if (role == ...)` DTO nulls | `[property: PriceField]` + `PriceFieldJsonTypeInfoModifier` | Existing single source of truth; omits JSON keys completely (zero leakage). |
| Error code → HTTP status | Custom status switch in endpoints | `ProblemDetailsMapper.ToResult(result.Error!)` | Already maps `*_REQUIRED` → `400` and `PAYMENT_*` → `409`. |
| Dual calendar dates | Custom JS date math | Existing `<DualDate />` & `timeProvider.GetAddisAbabaToday()` | Consistent across AM/EN and Ethiopian/Gregorian prefs. |
| Row locking | Optimistic-only checks | `orders.LockByIdAsync(orderId, ct)` | Already exists in `IOrderRepository`; prevents concurrent double-collection or double final invoice. |
| Notifications | Custom email/socket dispatch | `INotificationRepository.AddRangeAsync(...)` | Transactional persistence tested in P05/P08. |

## Common Pitfalls

1. **Pending cheque double-collection**: `Collectable = Balance - Pending` must be checked on `Payment.CreateReceipt` (not `Balance`), otherwise a cash payment can be recorded on top of a `Received`/`Deposited` cheque (`UT-09-23`, `E2E-09-13`).
2. **Stale `PaymentStatus` after cancellation**: When `CancelOrderHandler` cancels an order, recalculate `PaymentStatus` from actual payments/refundDecision so an order with money received immediately transitions to `PaymentStatus.RefundDue` (`E2E-09-10`).
3. **`PAYMENT_REASON_REQUIRED` status code**: Because `ProblemDetailsMapper` checks `code.EndsWith("_REQUIRED")` first, it returns `400 Bad Request` (not `409`). Keep tests consistent with `400`.
4. **`DepositPolicy` at `authorize-mass-production`**: Currently `OrderStateMachine.cs:545` checks `order.PaymentTerms == PaymentTerms.Deposit`, skipping `FullUpfront`. Update to `order.PaymentTerms is not (PaymentTerms.OnDelivery or PaymentTerms.Credit)`.
5. **Credit exposure scope**: Exclude the current order when checking `exposure + amount <= CreditLimit` (`T09-06`), and include both **open and closed** orders whose `PaymentStatus` is `CreditAuthorized` or `Overdue`.
6. **`CreditLimit == null`**: Must skip the limit check (`UT-09-32`). Flagged as open question OI-05 in P09 spec.
7. **Playwright mobile bottom Drawer**: Use `height="auto"` and `virtual={false}` on `<Select>` components so dropdowns and submit buttons stay clickable without horizontal scroll on `393x851` and `360x640`.

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Backend unit | xUnit + Shouldly + `FakeTimeProvider` (`[Trait("Phase","P09")]`) |
| Backend quick run | `dotnet test backend/Taza.sln --filter "Phase=P09"` |
| Frontend E2E | Playwright (`frontend/e2e/tests/p09-billing.spec.ts`) across 4 viewports (`desktop`, `tablet`, `mobile`, `small`) |
| Full suite gate | `dotnet test backend/Taza.sln` + `p09-billing.spec.ts` + `E2E-04-08` + `E2E-08-02` regression |

### Task & Unit Test Map (`T09-01..11`, `UT-09-01..32`)

| Task | Tests Covered | Notes |
|------|---------------|-------|
| `T09-01` Invoices | `UT-09-16`, `UT-09-17`, `UT-09-25`, `UT-09-26` | Deposit any status; Final locked before `ProductionCompleted`; max 1 Final; sum ≤ total. |
| `T09-02` Payments & Reversal | `UT-09-23`, `UT-09-29` | Append-only receipts & negative reversals; `Collectable` check; reason required on reverse. |
| `T09-03` Cheque lifecycle | `UT-09-15`, `UT-09-27`, `UT-09-28` | `Received → Deposited → Cleared` or `Deposited → Bounced`; reason required on bounce; alerts Accountant & SM. |
| `T09-04` PaymentRules | `UT-09-01..10`, `UT-09-22`, `UT-09-24` | Pure formulas: `Paid`, `Pending`, `Balance`, `Collectable`, all 6 `PaymentStatus` values. |
| `T09-05` Deposit policy (real) | `UT-09-11..14` | `FullUpfront` 100%, `Deposit` `DepositPercent%`, `OnDelivery` always true; counted payments only. |
| `T09-06` Credit | `UT-09-21`, `UT-09-30..32` | SM-only; `amount <= Balance`; client exposure + `CreditLimit` check; null limit skips check. |
| `T09-07` Ready for delivery | `UT-09-18..20` | `auto-ready-for-delivery` from `ProductionCompleted` when `Paid` or `CreditAuthorized`. |
| `T09-08` Cancel refund decision | `UT-09-10` (+ handler test) | Accountant records `Refund`/`Retain` decision; clears `RefundDue`. |
| `T09-09` Client balances | Client DTO + `E2E-09-11`, `E2E-09-14` | `TotalBilled`, `TotalPaid`, `Outstanding`, `CreditExposure`, `CreditLimit` (`[PriceField]`). |
| `T09-10` Seed | `order-production-completed-unpaid` | 50,000 total, 25,000 deposit paid, `ProductionCompleted`, `Partial`. |
| `T09-11` UI | `E2E-09-01..15` | Billing tab, Credit dialog, Receivables page, Client balances, mobile bottom Drawer. |

### Required `data-testid` Inventory (21 / 21)

`tab-billing`, `invoice-create`, `payment-create`, `payment-method`, `payment-amount`, `payment-reference`, `cheque-status`, `cheque-history`, `cheque-bounce-reason`, `order-pending-cheques`, `client-credit-exposure`, `payment-reverse`, `order-balance`, `payment-status-badge`, `action-authorize-credit`, `credit-due-date`, `receivables-list`, `refund-decision`, `client-billed`, `client-paid`, `client-outstanding`.

## Open Questions (from P09 spec)

1. **OI-04 (SRS):** First Manager can view billing/payments read-only but cannot record payments. Confirm with client.
2. **OI-05 (new):** A client with `CreditLimit == null` — current plan skips the limit check (`UT-09-32`). Confirm with client whether credit should instead be blocked until a limit is set.

## Sources

### Primary (HIGH confidence)
- `docs/phases/P09-billing-payments.md` — all 11 tasks, 32 UT, 15 E2E, 21 `data-testid`s, exit checklist.
- Direct reads of `IDepositPolicy.cs`, `Order.cs`, `OrderEnums.cs`, `OrderStateMachine.cs`, `OrderHandlers.cs`, `OrderDtos.cs`, `Client.cs`, `ClientDtos.cs`, `ClientHandlers.cs`, `ClientsEndpoints.cs`, `PermissionMatrix.cs`, `Permissions.cs`, `ProblemDetailsMapper.cs`, `PriceFieldJsonTypeInfoModifier.cs`, `NotificationRepository.cs`, `MasterDataSeedService.cs`, `IdentitySeedService.cs`, `TazaDbContext.cs`, `App.tsx`, `AppLayout.tsx`, `accessControl.ts`, `orders/show.tsx`, `clients/show.tsx`, `AllowedActions.tsx`, `contracts.ts`, `p04-design.spec.ts`, `p08-mass-production.spec.ts`.

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — zero new packages; all existing patterns verified.
- Architecture: HIGH — every integration hook read directly from source.
- Pitfalls: HIGH — derived from exact source guards and P09 test specs.

**Research date:** 2026-12-22
**Valid until:** 2027-01-21
