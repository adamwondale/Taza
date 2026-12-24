# Phase 11 (P10): Delivery and Closure - Research

**Researched:** 2026-12-23
**Domain:** .NET 10 / EF Core / PostgreSQL order delivery tracking, partial delivery completion, terminal-order locking, cancellation side effects, React + Ant Design delivery drawer/progress UI, and full-lifecycle Playwright E2E smoke testing
**Confidence:** HIGH

## Summary

Phase 11 (`P10 - Delivery and Closure`) completes the order lifecycle by activating the final two order state-machine transitions already declared in `OrderStateMachine.BuildTransitions()` (`record-delivery` and `close-order`), adding persistent `Delivery` and `DeliveryLine` entities, enforcing `ORDER_LOCKED` on terminal orders while keeping credit payments open, completing cancellation side effects (closing open floor `ProductionTicket`s so `/floor` no longer lists them as active), adding the delivery UI with mobile camera capture and per-line progress, and adding the full UI-only end-to-end smoke test `E2E-10-09 full order lifecycle printing @P10`.

Zero new NuGet or npm packages are needed. `ProblemDetailsMapper.MapStatusCode()` already maps `VALIDATION_FAILED` and `*_REQUIRED` (including `ORDER_DELIVERY_DETAILS_REQUIRED` and `ORDER_REASON_REQUIRED`) to HTTP `400`, and all other `ORDER_*` codes (`ORDER_DELIVERY_NOT_ALLOWED`, `ORDER_LOCKED`, `ORDER_INVALID_TRANSITION`) to HTTP `409`. `FileAuthorization.CanUpload()` already permits `FirstManager` and `SecondManager` (both have `Permissions.OrdersCreate` and `Permissions.OrdersLogDecision`) to upload delivery-note photos. `CancelOrderHandler` already releases unissued reservations via `MaterialAllocator.ReleaseAllForOrderAsync(...)` and recalculates `PaymentStatus` (including `RefundDue`) via `PaymentRules.Calculate(...)`; it only needs `ITicketRepository` injected to close open floor tickets on cancel.

**Primary recommendation:** Implement `Delivery` + `DeliveryLine` as child collections on `Order` (mirroring `Proofs` and `ApprovalLogs`), add `ProductionTicketStatus.Closed` + `ProductionTicket.CloseOnCancel(...)`, activate `record-delivery` and `close-order` inside `OrderStateMachine.BuildActiveRules()`, wire `ITicketRepository` into `CancelOrderHandler`, add `order-ready-for-delivery` seed + FK-safe `TRUNCATE` ordering, and build the delivery UI inside `AllowedActions.tsx` and `orders/show.tsx` using a bottom `Drawer` on mobile/small viewports (`< 768px`) and `Modal` on desktop.

## Project Constraints (from GEMINI.md & Phase Prompt)

- **Zero new packages:** No new NuGet or npm packages.
- **Leave `frontend/src/theme.ts` untouched.**
- **Tech stack:** .NET 10 / ASP.NET Core Web API, PostgreSQL + EF Core, React + Vite + Refine + Ant Design v5 + react-i18next (`am`/`en`).
- **TDD mandatory:** Tests listed in `docs/phases/P10-delivery-closure.md` (`UT-10-01..14`, `E2E-10-01..10`) must be written first and fail before implementation code.
- **Mobile-first:** Every E2E test runs across desktop (`1366x768`), tablet (`768x1024`), mobile (`393x851`), and small (`360x640`) with zero horizontal scroll.
- **API-owned rules:** All business logic, state transitions, permissions, and price redaction live in the C# API; frontend only displays data and calls endpoints.
- **Append-only ledgers:** Stock movements and payments are never edited or deleted; cancellation leaves issued stock untouched (zero `Return` movements).
- **Clock & IDs:** Inject `TimeProvider` and use `Guid.CreateVersion7()`.
- **No hard-coded UI strings:** Use `react-i18next` keys in both `en` and `am`.
- **Graphify:** Update graph (`graphify update .`) after modifying code files.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| `Delivery` / `DeliveryLine` validation & auto-close rules | API / Backend (`Taza.Domain`) | — | Pure state-machine invariants (`record-delivery`, `close-order`, `ORDER_DELIVERY_DETAILS_REQUIRED`, `ORDER_DELIVERY_NOT_ALLOWED`, `VALIDATION_FAILED`) belong in `Order` and `OrderStateMachine`. |
| `ORDER_LOCKED` enforcement & open credit payment exception | API / Backend (`Taza.Domain` + `Taza.Application`) | — | Handlers reject edits on `DeliveredAndClosed`/`Cancelled` with `ORDER_LOCKED` while `RecordPaymentHandler` remains open for credit balances (`UT-10-08`). |
| Cancellation side effects (release reservations, close tickets, recalc `RefundDue`) | API / Backend (`Taza.Application`) | Database / Storage (EF Core transaction) | `CancelOrderHandler` orchestrates `Order.Apply("cancel", ...)`, `PaymentRules.Calculate`, `MaterialAllocator.ReleaseAllForOrderAsync`, and `ProductionTicket.CloseOnCancel` inside a single DB transaction. |
| Delivery-note photo upload & attachment | API / Backend (`Taza.Application`) | Storage (MinIO via `IFileStore`) | Existing `/api/files` endpoint + `OrderHandlerSupport.AttachOrderFilesAsync` validate ownership and attach `photoId` to the order. |
| Delivery dialog, mobile camera capture, progress display, read-only banner | Browser / Client (`frontend/`) | — | Renders `AllowedActions`, `delivery-progress`, `action-close-order`, and `order-readonly-banner` using API-returned DTOs and `allowedActions`. |

## Standard Stack

Zero new packages required. Existing stack verified in `GEMINI.md` and current repo files:
- Backend: `.NET 10` (`net10.0`), `EF Core 10` + `Npgsql.EntityFrameworkCore.PostgreSQL`, `FluentValidation`, `xUnit` + `Shouldly` + `FakeTimeProvider`.
- Frontend: `React`, `Vite`, `TypeScript`, `@refinedev/core`, `@refinedev/antd`, `antd` v5, `react-i18next`, `@playwright/test`.

## Package Legitimacy Audit

Not applicable — zero external packages are installed in Phase 11 (`P10`).

## Codebase Findings & Architecture Patterns

### 1. Pure Domain Model: `Delivery`, `DeliveryLine`, `ProductionTicketStatus.Closed`, and `OrderStateMachine`

#### Verified Existing State (read this session)

- **`OrderStateMachine.BuildTransitions()`** already declares both `record-delivery` and `close-order` with their exact roles `[VERIFIED: backend/src/Taza.Domain/Orders/OrderStateMachine.cs:876-888]`:
  > `["record-delivery"] = new("record-delivery", OrderStatus.ReadyForDelivery, OrderStatus.DeliveredAndClosed, Roles(Role.FirstManager, Role.SecondManager), IsSystemAction: false),`
  > `["close-order"] = new("close-order", OrderStatus.ReadyForDelivery, OrderStatus.DeliveredAndClosed, Roles(Role.SecondManager), IsSystemAction: false),`
  Neither action is currently wired in `BuildActiveRules()` (`OrderStateMachine.cs:240-672`).

- **`ProductionTicketStatus`** currently has only five values `[VERIFIED: backend/src/Taza.Domain/Orders/OrderEnums.cs:104-111]`:
  > `public enum ProductionTicketStatus { Queued, InProgress, Paused, Ready, Completed, }`
  There is no `Closed` (or `Cancelled`) value yet. `UT-10-09` explicitly specifies `ticket Closed; no Return movements`.

- **`Order`** already stores child collections `Lines`, `History`, `Proofs`, and `ApprovalLogs` `[VERIFIED: backend/src/Taza.Domain/Orders/Order.cs:60-66]`:
  > `public List<OrderLine> Lines { get; private set; } = [];`
  > `public List<OrderStatusHistory> History { get; private set; } = [];`
  > `public List<Proof> Proofs { get; private set; } = [];`
  > `public List<ApprovalLog> ApprovalLogs { get; private set; } = [];`

- **`OrderStatus` terminal/cancellation guards** in `OrderStateMachine.cs:661-671` already block `cancel` from `DeliveredAndClosed` and `Cancelled` `[VERIFIED: backend/src/Taza.Domain/Orders/OrderStateMachine.cs:661-665]`:
  > `Action: "cancel", CanApplyFrom: static order => order.Status is not (OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled),`
  So `UT-10-11` (`CancelDelivered_ReturnsInvalidTransition`) already evaluates to `ORDER_INVALID_TRANSITION`.

- **`ProblemDetailsMapper.MapStatusCode()`** already handles all P10 error codes with zero changes `[VERIFIED: backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs:59-78]`:
  > `if (code == "VALIDATION_FAILED" || code.EndsWith("_REQUIRED", StringComparison.Ordinal)) { return StatusCodes.Status400BadRequest; }`
  > `_ when code.StartsWith("ORDER_", StringComparison.Ordinal) || code.StartsWith("STOCK_", StringComparison.Ordinal) || code.StartsWith("PAYMENT_", StringComparison.Ordinal) => StatusCodes.Status409Conflict,`
  - `ORDER_DELIVERY_DETAILS_REQUIRED` → `400 Bad Request`
  - `ORDER_REASON_REQUIRED` → `400 Bad Request`
  - `VALIDATION_FAILED` → `400 Bad Request`
  - `ORDER_DELIVERY_NOT_ALLOWED` → `409 Conflict`
  - `ORDER_LOCKED` → `409 Conflict`
  - `ORDER_INVALID_TRANSITION` → `409 Conflict`

- **`PermissionMatrix`** already grants `Permissions.OrdersDeliver` to `FirstManager` and `SecondManager` `[VERIFIED: backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:12-28]`.

#### Required Domain Additions

1. **`backend/src/Taza.Domain/Orders/Delivery.cs`** (new file — `Delivery` and `DeliveryLine` entities):
   - `DeliveryLine`:
     - `Id` (`Guid`, `Guid.CreateVersion7()`)
     - `DeliveryId` (`Guid`)
     - `OrderLineId` (`Guid`)
     - `Quantity` (`decimal`, precision `(14, 3)` matching `OrderLine.Quantity`)
   - `Delivery`:
     - `Id` (`Guid`, `Guid.CreateVersion7()`)
     - `OrderId` (`Guid`)
     - `ReceiverName` (`string`, max length 256, required)
     - `ReceiverPhone` (`string`, max length 64, required)
     - `DeliveredAt` (`DateTimeOffset`)
     - `PhotoId` (`Guid?`, optional FK/reference to `StoredFile.Id`)
     - `Notes` (`string?`, max length 2000)
     - `RecordedByUserId` (`Guid`)
     - `CreatedAt` (`DateTimeOffset`)
     - `Lines` (`List<DeliveryLine>`)
   - Add `public sealed record DeliveryLineInput(Guid OrderLineId, decimal Quantity);`
   - `Delivery.Create(...)` validates:
     - `receiverName` non-blank and `receiverPhone` non-blank → else `ORDER_DELIVERY_DETAILS_REQUIRED`
     - `lines` non-empty, each `quantity > 0` → else `VALIDATION_FAILED`
     - `deliveredAt` defaulted to `at` when `default`

2. **`Order.cs`** additions:
   - Add `public List<Delivery> Deliveries { get; private set; } = [];`
   - Add helper `public decimal GetDeliveredQtyForLine(Guid orderLineId)` returning `Deliveries.SelectMany(d => d.Lines).Where(l => l.OrderLineId == orderLineId).Sum(l => l.Quantity)`.
   - Add helper `public bool AreAllProductionLinesFullyDelivered()`: checks every line with `Kind is OrderLineKind.Print or OrderLineKind.Garment` has `GetDeliveredQtyForLine(line.Id) >= line.Quantity`.
   - Add `internal Result<Delivery> RecordDelivery(...)` invoked by `OrderStateMachine`:
     1. Checks payment guard: `PaymentStatus is not (PaymentStatus.Paid or PaymentStatus.CreditAuthorized)` → `ORDER_DELIVERY_NOT_ALLOWED`.
     2. Checks `receiverName` & `receiverPhone` non-blank → `ORDER_DELIVERY_DETAILS_REQUIRED`.
     3. Checks `lines` non-empty; for each line:
        - Must exist on `order.Lines` and have `Kind is OrderLineKind.Print or OrderLineKind.Garment` (`Service` line → `VALIDATION_FAILED`, `UT-10-14`).
        - Duplicate `orderLineId` in the same request → sum or reject with `VALIDATION_FAILED`.
        - `qty > 0` and `qty <= line.Quantity - GetDeliveredQtyForLine(line.Id)` (undelivered remaining qty) → else `VALIDATION_FAILED` (`UT-10-13`).
     4. Adds `Delivery` (with `DeliveryLine` rows) to `Deliveries`.

3. **`OrderEnums.cs` & `ProductionTicket.cs`**:
   - Add `Closed` to `ProductionTicketStatus` (`Queued`, `InProgress`, `Paused`, `Ready`, `Completed`, `Closed`).
   - Add `public Result CloseOnCancel(DateTimeOffset at, string? reason = null)` on `ProductionTicket`:
     - If already `Ready`, `Completed`, or `Closed`, return `Result.Success()` (no-op — don't regress finished tickets).
     - Otherwise set `Status = ProductionTicketStatus.Closed`, `PauseReason = string.IsNullOrWhiteSpace(reason) ? "Order cancelled" : reason.Trim()`, `UpdatedAt = at`, `RowVersion++`.
   - Guard existing mutating methods (`Assign`, `ChangeStatus`, `AddPhotos`, `MarkReady`, `MarkComplete`) against `ProductionTicketStatus.Closed` so closed tickets cannot be mutated after order cancellation.

4. **`OrderStateMachine.cs`**:
   - Extend `OrderActionContext` with optional delivery fields:
     - `IReadOnlyList<DeliveryLineInput>? DeliveryLines = null`
     - `string? ReceiverName = null`
     - `string? ReceiverPhone = null`
     - `DateTimeOffset? DeliveredAt = null`
     - `Guid? DeliveryPhotoId = null`
   - Add `record-delivery` to `BuildActiveRules()`:
     - `CanApplyFrom`: `order.Status == OrderStatus.ReadyForDelivery`
     - `AllowedRoles`: `Transitions["record-delivery"].AllowedRoles` (`FirstManager`, `SecondManager`)
     - `EvaluateStateGuard`: `order.PaymentStatus is not (PaymentStatus.Paid or PaymentStatus.CreditAuthorized)` → `new DomainError("ORDER_DELIVERY_NOT_ALLOWED", ...)` (`T10-03`, `UT-10-05`)
     - `EvaluateInputGuard`: checks `ReceiverName` and `ReceiverPhone` non-blank → `ORDER_DELIVERY_DETAILS_REQUIRED` (`UT-10-04`)
     - `ExecuteSideEffects`: calls `order.RecordDelivery(...)` (validates production-only lines & `qty <= undelivered` → `VALIDATION_FAILED`, appends `Delivery` + `DeliveryLine`s)
     - `ComputeTarget`: if `order.AreAllProductionLinesFullyDelivered()` → `OrderStatus.DeliveredAndClosed`, else stay `OrderStatus.ReadyForDelivery` (`UT-10-01..03`, `UT-10-12`).
   - Add `close-order` to `BuildActiveRules()`:
     - `CanApplyFrom`: `order.Status == OrderStatus.ReadyForDelivery`
     - `AllowedRoles`: `Transitions["close-order"].AllowedRoles` (`SecondManager`)
     - `EvaluateInputGuard`: `string.IsNullOrWhiteSpace(ctx.Reason)` → `ORDER_REASON_REQUIRED` (`UT-10-06`)
     - `ComputeTarget`: `(OrderStatus.DeliveredAndClosed, null, ctx.Reason!.Trim())`

### 2. `ORDER_LOCKED` Enforcement (`T10-04`)

Verified existing guards across the codebase:
- **`Order.Update(...)`** `[VERIFIED: backend/src/Taza.Domain/Orders/Order.cs:156-161]`:
  > `if (Status != OrderStatus.PendingReview) { return Result.Failure(new DomainError("ORDER_LOCKED", "Order can only be edited while pending review.")); }`
  So `PATCH /api/orders/{id}` already returns HTTP `409` with `ORDER_LOCKED` on `DeliveredAndClosed` and `Cancelled` (`UT-10-07`, `E2E-10-05`).
- **`Order.UpdateSampleRequired(...)`** `[VERIFIED: backend/src/Taza.Domain/Orders/Order.cs:302-311]`:
  Already returns `ORDER_LOCKED` for any status past `AwaitingDesignApproval` (including `DeliveredAndClosed` and `Cancelled`).
- **`Order.CanEditMaterials()`** `[VERIFIED: backend/src/Taza.Domain/Orders/Order.cs:426-432]`:
  > `Status is not (OrderStatus.MassProductionActive or OrderStatus.ProductionCompleted or OrderStatus.ReadyForDelivery or OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled);`
  Already returns `ORDER_LOCKED` in `MaterialHandlers.cs`.
- **`RecordPaymentHandler`** (`POST /api/orders/{id}/payments`) `[VERIFIED: backend/src/Taza.Application/Features/Billing/BillingHandlers.cs:296-334]`:
  Has NO `ORDER_LOCKED` guard, so recording a payment against an open credit balance on a `DeliveredAndClosed` order is already allowed (`UT-10-08`, `E2E-10-05`).
  - **Edge case to tighten:** In `RecordPaymentHandler`, reject `order.Status == OrderStatus.Cancelled` with `ORDER_LOCKED` (currently it relies on `collectable == 0` returning a validation/payment error), while keeping `DeliveredAndClosed` open whenever there is an open credit balance.
  - Also verify `CreateInvoiceHandler` (`BillingHandlers.cs:231-263`) and `AuthorizeCreditHandler` (`BillingHandlers.cs:511-554`): `Invoice.Create` allows `Final` invoice on `DeliveredAndClosed` (`Invoice.cs:80-83`), while rejecting on `Cancelled` with `PAYMENT_FINAL_INVOICE_LOCKED`; consider adding `ORDER_LOCKED` on `Cancelled` for consistency.

### 3. Complete Cancellation Side Effects (`T10-05`)

Inspected `CancelOrderHandler.HandleAsync()` `[VERIFIED: backend/src/Taza.Application/Features/Orders/OrderHandlers.cs:533-599]`:
- Already transitions order to `Cancelled` via `order.Apply("cancel", ...)` (`ORDER_INVALID_TRANSITION` from `DeliveredAndClosed`/`Cancelled`, `UT-10-11`).
- Already recalculates `PaymentStatus` (including `RefundDue` if money was received) via `PaymentRules.Calculate(...)` (`lines 579-583`).
- Already releases all unissued reservations via `materialAllocator.ReleaseAllForOrderAsync(order, actorId, now, ct)` (`line 585`, `UT-10-10`, `E2E-10-06`).
- Leaves issued stock untouched — zero `StockMovementType.Return` movements posted.
- **MISSING (must add in P10):** Closing open floor `ProductionTicket`s!
  - Inject `ITicketRepository tickets` into `CancelOrderHandler` (registered in `backend/src/Taza.Application/DependencyInjection.cs`).
  - Note: Update test fixtures that construct `CancelOrderHandler` directly (e.g. `MaterialAllocatorTests.CreateContext()`).
  - After `order.Apply("cancel", ...)`, load `var orderTickets = await tickets.GetByOrderIdAsync(order.Id, ct);` and call `ticket.CloseOnCancel(now, command.Reason)` on each non-terminal ticket (`Queued`, `InProgress`, `Paused`).
  - Pass `tickets: tickets` to `OrderHandlerSupport.BuildDetailDtoAsync(...)` so the response DTO stays consistent.

**Floor queue visibility (`E2E-10-07`):**
- In `TicketRepository.ListAsync()` `[VERIFIED: backend/src/Taza.Infrastructure/Persistence/Repositories/TicketRepository.cs:21-41]`:
  When `status` is `null`, it currently returns **all** statuses (`Queued`, `InProgress`, `Paused`, `Ready`, `Completed`).
  - Exclude `ProductionTicketStatus.Closed` when `status is null` (default active/floor listing) so `printlead`'s `/floor` page no longer displays cancelled/closed tickets unless explicitly filtered with `?status=Closed`.
  - In `frontend/src/pages/floor/index.tsx`:
    - Add `'closed'` to `ProductionTicketStatus` in `frontend/src/api/tickets.ts`.
    - Update `ticketStatusColor` switch (`case 'closed': return 'default';`).
    - Update `isTerminal` check (`line 538`): `const isTerminal = ticket.status === 'ready' || ticket.status === 'completed' || ticket.status === 'closed';`.
    - Optionally add `{ label: t('floor.status.closed'), value: 'closed' }` to the `Segmented` filter.

### 4. `FileAuthorization.CanUpload` for Delivery-Note Photo

Verified `[VERIFIED: backend/src/Taza.Application/Features/Files/FileHandlers.cs:21-27]`:
> `public static bool CanUpload(ICurrentUser currentUser) => currentUser.IsAuthenticated && (currentUser.HasPermission(Permissions.OrdersCreate) || currentUser.HasPermission(Permissions.OrdersUploadProof) || currentUser.HasPermission(Permissions.OrdersLogDecision) || currentUser.HasPermission(Permissions.StockRequestDamage) || currentUser.HasPermission(Permissions.TicketsUpdateOwn));`

Both `FirstManager` and `SecondManager` hold `Permissions.OrdersCreate` and `Permissions.OrdersLogDecision`, so **no change to `FileAuthorization.CanUpload` is needed** for uploading a delivery-note photo (`photoId`). Optionally `|| currentUser.HasPermission(Permissions.OrdersDeliver)` can be added for defense-in-depth clarity.
When recording a delivery in `RecordDeliveryHandler`, call `OrderHandlerSupport.AttachOrderFilesAsync(order.Id, photoIds, files, "photoId", ct)` so `photoId` is validated and attached to the order (`StoredFile.OrderId = order.Id`), enabling download via `FileAuthorization.CanAccess`.

### 5. Seed Scenario & FK-Safe `ResetAsync`

1. **`MasterDataSeedService.cs`** (`backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs:47-67`):
   - Add `"order-ready-for-delivery" => await SeedOrderReadyForDeliveryAsync(cancellationToken),`
   - Create a Printing order for `"Abebe Printing Buyer"` with 1 `Print` line of qty `1000` (matching `E2E-10-01`, `E2E-10-02`, `E2E-10-03`, `E2E-10-04`), walk it through `start-design` → `upload-proof` → `mark-proof-shared` → `log-design-decision` → `auto-start-sample` → `mark-sample-ready` → `mark-sample-presented` → `log-sample-decision` → `SetMaterialStatus(External)` → `authorize-mass-production` → `report-production-complete` → full `Payment` + `Invoice` → `order.Apply("auto-ready-for-delivery", ...)`.
   - Return `{ clientId, orderId, orderNo }`.
2. **`IdentitySeedService.ResetAsync()`** `[VERIFIED: backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs:54-62]`:
   - Current `TRUNCATE TABLE` line 58 has `refund_decisions, credit_authorizations, cheque_events, payments, invoices, orders,`.
   - Place `delivery_lines, deliveries,` **before** `orders` so FK constraints never fail on reset:
     `delivery_lines, deliveries, refund_decisions, credit_authorizations, cheque_events, payments, invoices, orders,`
3. **`TazaDbContext.cs` & EF Migration**:
   - Add `public DbSet<Delivery> Deliveries => Set<Delivery>();` and `public DbSet<DeliveryLine> DeliveryLines => Set<DeliveryLine>();`.
   - Configure `deliveries` and `delivery_lines` tables (`HasMany(x => x.Deliveries)` with `OnDelete(DeleteBehavior.Cascade)`).
   - Update `OrderRepository.FindByIdAsync` (`backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs:9-16`) to include `.Include(x => x.Deliveries.OrderBy(d => d.DeliveredAt)).ThenInclude(d => d.Lines)`.
   - Add EF Core migration `P10_DeliveryClosure`.

### 6. API Endpoints & DTOs

- **`OrderDtos.cs`**:
  - Add `DeliveryLineDto(Guid Id, Guid OrderLineId, int LineNo, string Description, decimal Quantity, string Unit)`
  - Add `DeliveryDto(Guid Id, Guid OrderId, string ReceiverName, string ReceiverPhone, DateTimeOffset DeliveredAt, Guid? PhotoId, StoredFileSummaryDto? Photo, string? Notes, Guid RecordedByUserId, string RecordedByName, DateTimeOffset CreatedAt, IReadOnlyList<DeliveryLineDto> Lines)`
  - Extend `OrderLineDto` with `decimal DeliveredQty = 0m` (and/or compute `deliveredQty` / `remainingQty` on the client from `order.lines` + `order.deliveries`).
  - Extend `OrderDetailDto` with `IReadOnlyList<DeliveryDto>? Deliveries = null` (optional trailing parameter matching `SampleTickets` convention).
  - Include `order.Deliveries.Where(d => d.PhotoId is not null).Select(d => d.PhotoId!.Value)` in `fileIds` and `order.Deliveries.Select(d => d.RecordedByUserId)` in `userIds` in `OrderHandlerSupport.BuildDetailDtoAsync(...)`.
- **`OrdersEndpoints.cs`**:
  - `POST /api/orders/{id:guid}/actions/record-delivery` (`Permissions.OrdersDeliver`, name `RecordDelivery`) → calls `RecordDeliveryHandler`
  - `POST /api/orders/{id:guid}/actions/close-order` (`Permissions.OrdersClose`, or check existing `Permissions` constants; let's verify exact permission name before coding — `SecondManager` has all permissions) → calls `CloseOrderHandler`
  - Use `orders.LockByIdAsync(command.Id, ct)` inside `RecordDeliveryHandler` to prevent concurrent over-delivery races!

### 7. Frontend (`T10-06`)

Files to update (no changes to `frontend/src/theme.ts`):
- `frontend/src/api/contracts.ts`:
  - Add `DeliveryLineDto`, `DeliveryDto`, `DeliveryLineInput`.
  - Add `deliveredQty?: number` on `OrderLine` and `deliveries?: DeliveryDto[]` on `OrderDetail`.
  - Extend `OrderActionRequest` with `lines?: DeliveryLineInput[]`, `receiverName?: string | null`, `receiverPhone?: string | null`, `deliveredAt?: string | null`, `photoId?: string | null`.
- `frontend/src/api/tickets.ts`:
  - Add `'closed'` to `ProductionTicketStatus` union.
- `frontend/src/components/AllowedActions.tsx`:
  - Add `'record-delivery'` and `'close-order'` to `modalActions`.
  - Do **NOT** add `'record-delivery'` to `forceModalActions` — on mobile/small (`< 768px`), `AllowedActions.tsx:693-702` automatically renders a bottom `Drawer` (`placement="bottom" height="auto"`), satisfying `E2E-10-08`!
  - In `renderDialogContent()`:
    - For `'close-order'`: reuse the existing reason form (`reason-input`, `reason-confirm`).
    - For `'record-delivery'`: render one numeric input per **undelivered production line** (`line.kind === 'print' || line.kind === 'garment'` with `remaining > 0`), pre-filled with the remaining quantity, with `data-testid={`delivery-qty-${line.lineNo}`}`; `delivery-receiver` (`Input`); `delivery-phone` (`Input`); optional `deliveredAt` date input (default today); optional notes; delivery-note photo file input `<input type="file" accept="image/*" capture="environment" data-testid="delivery-photo" />` that uploads via `uploadFile(...)`.
    - Map `ORDER_DELIVERY_DETAILS_REQUIRED` to field errors on `receiverName` / `receiverPhone` (`E2E-10-03`).
    - Make `record-delivery` a `type="primary"` button in `visibleAllowedActions.map(...)`.
- `frontend/src/pages/orders/show.tsx`:
  - When `order.status === 'deliveredAndClosed' || order.status === 'cancelled'`, render `<Alert type="info" showIcon data-testid="order-readonly-banner" ... />` (`E2E-10-01`).
  - When `order.status === 'readyForDelivery' || order.status === 'deliveredAndClosed' || (order.deliveries?.length ?? 0) > 0`, render a Delivery Progress card with `data-testid="delivery-progress"` showing each production line's `delivered / ordered` (e.g. `Banner: 2 / 2`, `T-shirt: 0 / 100`, or `600 / 1000`), plus the list of recorded deliveries with receiver name, phone, date, and optional photo download button.
- `frontend/src/pages/floor/index.tsx`:
  - Handle `closed` ticket status in `ticketStatusColor`, `isTerminal`, and `Segmented` filter.
- `frontend/src/locales/en/common.json` & `frontend/src/locales/am/common.json` (verify exact locale filenames during implementation):
  - Add all delivery, close-order, read-only banner, and `floor.status.closed` keys in both `en` and `am`.

### 8. `E2E-10-09 full order lifecycle printing @P10`

From `docs/phases/P10-delivery-closure.md` Exit checklist:
> Full happy path (create → delivered) runs green as one E2E smoke test `E2E-10-09 full order lifecycle printing @P10` (add it; uses only UI)

Path: `frontend/e2e/tests/p10-delivery.spec.ts` (matching `p00..p09` convention).
Steps (UI only, using existing testids from P02–P10):
1. Seed `client-basic` (or create client via UI) and login as `fm`.
2. Create a Printing order (e.g., 1000 A4 flyers, `Deposit` or `FullUpfront`, `sampleRequired: true`).
3. Login as `sm` → `action-start-design` assigning `designer1`.
4. Login as `designer1` → `action-upload-proof` with `fixtures/proof.jpg`.
5. Login as `fm` → `action-mark-proof-shared` → `action-log-design-decision` (`Approved`).
6. Login as `printlead` → `/floor` → upload sample photo + mark sample ready.
7. Login as `fm` → `action-mark-sample-presented` → `action-log-sample-decision` (`Approved`).
8. Set materials to `External` (or reserve/ready from `stock-paper-1200`) on Materials tab.
9. Login as `sm` → `action-authorize-mass-production`.
10. Login as `printlead` → `/floor` → log full output + complete mass ticket.
11. Login as `accountant` → Billing tab → issue final invoice + record full payment → order auto-transitions to `ReadyForDelivery`.
12. Login as `fm` → `action-record-delivery` full qty, receiver, phone → assert `order-status-badge` is Delivered and closed, `order-readonly-banner` visible, no action buttons.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| HTTP status mapping for domain errors | Custom `if/switch` in endpoints | Existing `ProblemDetailsMapper.ToResult(error)` | Already maps `*_REQUIRED` / `VALIDATION_FAILED` → 400 and `ORDER_*` → 409. |
| Mobile bottom-sheet vs desktop dialog | Custom CSS modal | Existing `Modal` / `Drawer` switch in `AllowedActions.tsx:682-703` | Already tested across 4 viewports in P03–P09. |
| Delivery photo storage & auth | Custom upload endpoint | Existing `/api/files` + `OrderHandlerSupport.AttachOrderFilesAsync` | Reuses magic-byte validation, thumbnails, and MinIO storage. |
| Reservation release on cancel | Manual stock movement loop | Existing `MaterialAllocator.ReleaseAllForOrderAsync` | Uses `SELECT ... FOR UPDATE` ordered locking and `StockLedger.Post`. |

## Common Pitfalls

### Pitfall 1: Concurrent over-delivery race condition
**What goes wrong:** Two simultaneous `record-delivery` calls read `deliveredQty = 600` and both accept `qty = 400`, totaling `1200 > 1000`.
**How to avoid:** Use `orders.LockByIdAsync(command.Id, ct)` (`SELECT ... FOR UPDATE`) inside `RecordDeliveryHandler`.

### Pitfall 2: Cancelled order tickets still showing on `/floor`
**What goes wrong:** `CancelOrderHandler` sets `ticket.Status = Closed`, but `TicketRepository.ListAsync` returns all tickets when `status == null`, so `printlead` still sees it on `/floor`.
**How to avoid:** Filter out `ProductionTicketStatus.Closed` when `status is null` in `TicketRepository.ListAsync`, and handle `'closed'` as terminal in `floor/index.tsx`.

### Pitfall 3: `IdentitySeedService.ResetAsync` FK violation
**What goes wrong:** Truncating `orders` before `deliveries` or `delivery_lines` crashes test resets.
**How to avoid:** Add `delivery_lines, deliveries,` before `orders` in `IdentitySeedService.ResetAsync()`.

### Pitfall 4: `Service` lines appearing in delivery dialog or accepted by API
**What goes wrong:** Orders with a `Service` line (design fee, rush fee) stay stuck in `ReadyForDelivery` or fail validation if included in delivery checks.
**How to avoid:** Filter strictly to `OrderLineKind.Print or OrderLineKind.Garment` in both `Order.RecordDelivery`, `Order.AreAllProductionLinesFullyDelivered`, and the frontend delivery dialog.

### Pitfall 5: `record-delivery` added to `forceModalActions`
**What goes wrong:** `E2E-10-08` expects a bottom `Drawer` on mobile/small viewports.
**How to avoid:** Add `'record-delivery'` to `modalActions` only, NOT `forceModalActions`.

### Pitfall 6: `delivery-photo` missing `capture="environment"`
**What goes wrong:** `E2E-10-08` explicitly checks for photo input `capture` attribute on mobile/small.
**How to avoid:** Use `<input type="file" accept="image/*" capture="environment" data-testid="delivery-photo" />`.

## Environment Availability

Step 2.6: SKIPPED (no new external dependencies; uses existing .NET 10, PostgreSQL, MinIO, Node/Playwright test environment).

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Backend Unit Tests | `dotnet test backend/Taza.sln --filter "Phase=P10"` |
| Frontend E2E Tests | `npx playwright test e2e/tests/p10-delivery.spec.ts` (from `frontend/`) |
| Regression | Full `dotnet test` + Playwright regression across 4 viewports |

### Requirements → Task & Test Map

| ID | Behavior / Requirement | Task | Automated Test | File |
|----|------------------------|------|----------------|------|
| UT-10-01 | qty 1000, deliver 1000 → `DeliveredAndClosed` | T10-01, T10-02 | `OrderStateMachineTests.RecordDelivery_FullQuantity_ClosesOrder` | `backend/tests/Taza.Domain.Tests/Orders/` |
| UT-10-02 | deliver 600 → `ReadyForDelivery`, delivered 600 | T10-02 | `OrderStateMachineTests.RecordDelivery_Partial_StaysReadyForDelivery` | `backend/tests/Taza.Domain.Tests/Orders/` |
| UT-10-03 | 600 + 400 → `DeliveredAndClosed` | T10-02 | `OrderStateMachineTests.RecordDelivery_SecondPartialCompletes_Closes` | `backend/tests/Taza.Domain.Tests/Orders/` |
| UT-10-04 | missing receiver → `ORDER_DELIVERY_DETAILS_REQUIRED` | T10-01 | `OrderStateMachineTests.RecordDelivery_WithoutReceiver_ReturnsDetailsRequired` | `backend/tests/Taza.Domain.Tests/Orders/` |
| UT-10-05 | forced unpaid no credit → `ORDER_DELIVERY_NOT_ALLOWED` | T10-03 | `OrderStateMachineTests.RecordDelivery_UnpaidNoCredit_ReturnsDeliveryNotAllowed` | `backend/tests/Taza.Domain.Tests/Orders/` |
| UT-10-06 | SM `close-order` with reason → `DeliveredAndClosed` | T10-02 | `OrderStateMachineTests.CloseEarly_BySecondManagerWithReason_Closes` | `backend/tests/Taza.Domain.Tests/Orders/` |
| UT-10-07 | PATCH title on closed order → `ORDER_LOCKED` | T10-04 | `OrderLockTests.EditClosedOrder_ReturnsLocked` | `backend/tests/Taza.Application.Tests/Features/Orders/` |
| UT-10-08 | payment on closed credit order allowed; balance reduced | T10-04 | `OrderLockTests.PaymentOnClosedCreditOrder_Allowed` | `backend/tests/Taza.Application.Tests/Features/Orders/` |
| UT-10-09 | cancel during mass production closes tickets; no Return movements | T10-05 | `CancellationTests.CancelDuringMassProduction_ClosesTicketsAndKeepsIssuedStock` | `backend/tests/Taza.Application.Tests/Features/Orders/` |
| UT-10-10 | AT-13 cancel with reservations releases all (`reserved 0`) | T10-05 | `CancellationTests.CancelWithReservations_ReleasesAll` | `backend/tests/Taza.Application.Tests/Features/Orders/` |
| UT-10-11 | cancel `DeliveredAndClosed` → `ORDER_INVALID_TRANSITION` | T10-05 | `CancellationTests.CancelDelivered_ReturnsInvalidTransition` | `backend/tests/Taza.Application.Tests/Features/Orders/` |
| UT-10-12 | Banner 2 + T-shirt 100; Banner 2 → Ready; T-shirt 100 → Closed | T10-02 | `OrderStateMachineTests.RecordDelivery_MixedOrder_ClosesOnlyWhenEveryLineDelivered` | `backend/tests/Taza.Domain.Tests/Orders/` |
| UT-10-13 | line 1000, delivered 600, deliver 500 → `VALIDATION_FAILED` | T10-01 | `OrderStateMachineTests.RecordDelivery_QtyAboveUndelivered_Fails` | `backend/tests/Taza.Domain.Tests/Orders/` |
| UT-10-14 | service line delivery → `VALIDATION_FAILED` | T10-01 | `OrderStateMachineTests.RecordDelivery_ServiceLine_Fails` | `backend/tests/Taza.Domain.Tests/Orders/` |
| E2E-10-01 | manager delivers full quantity and order closes | T10-06 | `p10-delivery.spec.ts` (`@P10`) | `frontend/e2e/tests/p10-delivery.spec.ts` |
| E2E-10-02 | partial deliveries close on the last one | T10-06 | `p10-delivery.spec.ts` (`@P10`) | `frontend/e2e/tests/p10-delivery.spec.ts` |
| E2E-10-03 | missing receiver blocks delivery | T10-06 | `p10-delivery.spec.ts` (`@P10`) | `frontend/e2e/tests/p10-delivery.spec.ts` |
| E2E-10-04 | second manager closes early with reason | T10-06 | `p10-delivery.spec.ts` (`@P10`) | `frontend/e2e/tests/p10-delivery.spec.ts` |
| E2E-10-05 | closed order rejects edits but accepts credit payment | T10-04 | `p10-delivery.spec.ts` (`@P10 @api`) | `frontend/e2e/tests/p10-delivery.spec.ts` |
| E2E-10-06 | AT-13 cancel releases reservations | T10-05 | `p10-delivery.spec.ts` (`@P10`) | `frontend/e2e/tests/p10-delivery.spec.ts` |
| E2E-10-07 | cancel during production closes floor ticket | T10-05 | `p10-delivery.spec.ts` (`@P10 @floor`) | `frontend/e2e/tests/p10-delivery.spec.ts` |
| E2E-10-08 | delivery dialog with photo on phone (bottom drawer + `capture`) | T10-06 | `p10-delivery.spec.ts` (`@P10`) | `frontend/e2e/tests/p10-delivery.spec.ts` |
| E2E-10-09 | full order lifecycle printing (UI-only smoke test) | Exit | `p10-delivery.spec.ts` (`@P10`) | `frontend/e2e/tests/p10-delivery.spec.ts` |
| E2E-10-10 | mixed order delivers line by line | T10-06 | `p10-delivery.spec.ts` (`@P10`) | `frontend/e2e/tests/p10-delivery.spec.ts` |

### Required `data-testid`s (all 8)
| `data-testid` | Location | Purpose |
|---------------|----------|---------|
| `action-record-delivery` | `AllowedActions.tsx` | Opens Record Delivery modal/drawer |
| `delivery-qty-<lineNo>` | `AllowedActions.tsx` | Numeric input per undelivered production line, pre-filled with remaining qty |
| `delivery-receiver` | `AllowedActions.tsx` | Receiver name input |
| `delivery-phone` | `AllowedActions.tsx` | Receiver phone input |
| `delivery-photo` | `AllowedActions.tsx` | `<input type="file" accept="image/*" capture="environment" />` |
| `delivery-progress` | `orders/show.tsx` | Per-line `delivered / ordered` progress card/table |
| `action-close-order` | `AllowedActions.tsx` | SM-only early close action button (opens reason dialog) |
| `order-readonly-banner` | `orders/show.tsx` | Read-only alert banner shown on `deliveredAndClosed` / `cancelled` orders |

### Wave 0 Gaps
- New test files needed: `OrderStateMachineDeliveryTests.cs` (or added to `OrderStateMachineTests.cs` in `Taza.Domain.Tests`), `OrderLockTests.cs`, `CancellationTests.cs` in `Taza.Application.Tests/Features/Orders/`, and `frontend/e2e/tests/p10-delivery.spec.ts`.

## Security Domain

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V4 Access Control | yes | `Permissions.OrdersDeliver` on `record-delivery` (FM/SM); `SecondManager`-only on `close-order` and `cancel`. |
| V5 Input Validation | yes | Receiver name/phone required, qty `> 0` and `<= undelivered`, production lines only; `photoId` validated via `AttachOrderFilesAsync`. |
| V6 Race Conditions | yes | `orders.LockByIdAsync` (`SELECT ... FOR UPDATE`) in `RecordDeliveryHandler` prevents concurrent over-delivery. |

## Open Questions

1. **Permission constant for `close-order` endpoint:** Confirm whether `Permissions.OrdersClose` already exists in `Permissions.cs` or if `close-order` should use `Permissions.OrdersDeliver` / `Permissions.OrdersCancel` plus the `OrderStateMachine` `SecondManager`-only role check. (Low risk — `OrderStateMachine.Transitions["close-order"].AllowedRoles` already enforces `Role.SecondManager`.)
2. **Closed tickets filter UX on `/floor`:** Excluding `ProductionTicketStatus.Closed` when `status == null` in `TicketRepository.ListAsync` guarantees `E2E-10-07` passes cleanly without breaking the existing `'all'` segmented tab for active/finished tickets; confirm whether a `'closed'` tab option should also be added to `/floor`.

## Metadata

**Confidence breakdown:**
- Domain model & state machine: HIGH — read `OrderStateMachine.cs`, `Order.cs`, `OrderEnums.cs`, `ProductionTicket.cs` directly.
- Handlers, locks & cancellation: HIGH — read `OrderHandlers.cs`, `BillingHandlers.cs`, `FileHandlers.cs`, `TicketRepository.cs`, `MaterialAllocator.cs` directly.
- Seed & persistence: HIGH — read `MasterDataSeedService.cs`, `IdentitySeedService.cs`, `OrderRepository.cs`, `TazaDbContext.cs` directly.
- Frontend: HIGH — read `AllowedActions.tsx`, `orders/show.tsx`, `floor/index.tsx`, `tickets.ts`, `contracts.ts` directly.

**Research date:** 2026-12-23
**Valid until:** 2027-01-22
