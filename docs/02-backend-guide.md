# Backend Guide (ASP.NET Core, .NET 10)

## 1. Solution layout

```
backend/
  Taza.sln
  src/
    Taza.Domain/            entities, value objects, enums, OrderStateMachine, StockLedger, PaymentRules, DomainError
    Taza.Application/       commands/queries + handlers, validators (FluentValidation), interfaces (IRepository, IClock, IFileStore, INotifier)
    Taza.Infrastructure/    EF Core DbContext + migrations, repositories, MinIO file store, Telegram, Hangfire jobs, Identity
    Taza.Api/               controllers/endpoints, auth policies, ProblemDetails mapping, SignalR hubs, test-support endpoints
  tests/
    Taza.Domain.Tests/       xUnit + Shouldly. Pure domain, no I/O.
    Taza.Application.Tests/  xUnit + Shouldly. Handlers with in-memory fakes, no database.
```

**Dependency rule:** Domain depends on nothing. Application depends on Domain. Infrastructure and Api depend on Application. Tests never touch a real database; database behaviour is proven by Playwright E2E against the running stack.

**Packages (pin exact versions in P00 and record them in `docs/decisions/versions.md`):** EF Core + Npgsql, ASP.NET Core Identity, JWT bearer, FluentValidation, Hangfire.PostgreSql, Telegram.Bot, Minio (or AWSSDK.S3), ClosedXML, QuestPDF, Serilog, xUnit, Shouldly.

## 2. Domain model

| Entity | Key fields (see SRS §6 for the full list) |
|---|---|
| `User` (Identity) | Name, Phone, UserName, Role, Language (`am`/`en`), CalendarPref (`ethiopian`/`gregorian`), TelegramChatId, Floor, IsActive |
| `Client` | Name, Type, ContactPerson, Phones, Telegram, WhatsApp, Email, Address, Tin, CreditLimit, Notes |
| `Order` | OrderNo, ClientId, Category, Title, Specifications (jsonb), Quantity, Unit, Deadline, Priority, Status, PreviousStatus, MaterialStatus, PaymentTerms, DepositPercent, DepositGate, PaymentStatus, SampleRequired, DesignRevisions, SampleRevisions, AssignedDesignerId, TotalAmount, RowVersion |
| `OrderLine` | OrderId, Description, Quantity, UnitPrice, LineTotal |
| `OrderStatusHistory` | OrderId, FromStatus, ToStatus, Action, UserId, Note, At |
| `MaterialRequirement` | OrderId, ItemId?, Description, Quantity, Unit, Source (`Taza`/`Client`), Stage (`Sample`/`Production`), ReservedQty, IssuedQty, ReturnedQty |
| `ClientMaterialReceipt` | MaterialRequirementId, QtyReceived, ReceivedBy, ReceivedAt, ConditionNote |
| `Proof` | OrderId, Version, UploadedBy, FileIds, IsApproved |
| `ApprovalLog` | OrderId, Gate (`Design`/`Sample`), ProofId?, SharedChannel, SharedAt, Decision, ClientContact, Notes, EvidenceFileId |
| `ProductionTicket` | OrderId, Type (`Sample`/`Mass`), Floor (2/6), Status, PauseReason, TargetQty, Assignees, StartedAt, CompletedAt |
| `ProductionOutput` | TicketId, Date, GoodQty, WasteQty, Size?, Notes |
| `Item`, `Location`, `ItemLocation` | Catalog; stores `STORE_2F`, `STORE_6F`; ItemLocation holds ReorderLevel and cached OnHand/Reserved |
| `StockMovement` | ItemId, LocationId, Type, Quantity (signed), UnitCost, OrderId?, Reference, Reason, SupplierId?, ApprovedBy, At |
| `DamageRequest`, `StockCount`, `Supplier` | See SRS §6 |
| `Invoice`, `Payment`, `CreditAuthorization`, `Delivery` | See SRS §6 |
| `Notification`, `Attachment`, `AuditLog` | See SRS §6 |

Money: `decimal(14,2)`. Quantities: `decimal(14,3)`. All IDs: `Guid` (UUID v7 via `Guid.CreateVersion7()`).

### Enums (exact names, used in API JSON as strings)

```csharp
enum OrderCategory { Printing, Garment }
enum OrderStatus { PendingReview, DesignInProgress, ProofUploaded, AwaitingDesignApproval, DesignApproved,
                   SampleInProduction, SampleReady, AwaitingSampleApproval, SampleApproved,
                   MassProductionActive, ProductionCompleted, ReadyForDelivery, DeliveredAndClosed,
                   OnHold, Cancelled }
enum MaterialStatus { NotDefined, External, AwaitingClientMaterial, Shortage, Ready }
enum PaymentTerms { FullUpfront, Deposit, OnDelivery, Credit }
enum DepositGate { BeforeDesign, BeforeProduction }
enum PaymentStatus { Unpaid, Partial, Paid, CreditAuthorized, Overdue, RefundDue }
enum ClientDecision { Approved, ChangesRequested, Rejected }
enum ShareChannel { Telegram, WhatsApp, FlashDrive, InPerson, Email }
enum StockMovementType { StockIn, Reserve, Release, Issue, Return, Damage, TransferOut, TransferIn, Adjustment }
enum PaymentMethod { Cash, BankTransfer, Cheque }
enum ChequeStatus { Received, Deposited, Cleared, Bounced }
enum Role { FirstManager, SecondManager, Designer, Accountant, PrintLead, PrintOperator, GarmentLead, GarmentOperator, SystemAdmin }
```

JSON uses camelCase property names and enum values as camelCase strings (`"pendingReview"`), configured once with `JsonStringEnumConverter(JsonNamingPolicy.CamelCase)`.

## 3. Request pipeline

1. Controller receives a request DTO.
2. FluentValidation validates shape (required fields, ranges) and returns `VALIDATION_FAILED`.
3. Handler loads aggregates, calls domain methods. Domain returns `Result<T>` (success or `DomainError` with a code).
4. Handler saves inside **one transaction** (`IUnitOfWork`), writes `AuditLog` rows, and queues notifications through an outbox table processed by Hangfire.
5. `ProblemDetails` middleware maps errors to HTTP (see §7).

No exceptions for business rules. Exceptions only for programmer errors and infrastructure failures.

## 4. Permissions

- One ASP.NET policy per permission, named after the action: `orders.create`, `orders.authorize-production`, `payments.record`, `stock.approve-damage`, `prices.view`, and so on.
- `PermissionMatrix` (in Application) maps `Role → set of permissions`, copied from SRS §3. It is the single source; tests read it.
- "Own" permissions (floor roles) are enforced in handlers: the ticket's floor must equal the user's floor.
- **Price redaction:** DTO mappers drop money fields when the caller lacks `prices.view`. The JSON must not contain the property at all (not `null`), so it cannot leak.

## 5. Order state machine

`OrderStateMachine` is a static, data-driven table in `Taza.Domain`. Every action endpoint calls `order.Apply(action, context)`, which:

1. Finds the row for (`order.Status`, `action`). None → `ORDER_INVALID_TRANSITION`.
2. Checks the actor's role is in the row's allowed roles. Not allowed → `AUTH_FORBIDDEN`.
3. Runs the guard. Failure → the guard's error code.
4. Sets the new status, appends `OrderStatusHistory`, returns side-effect events (`DomainEvent`s) for the handler to execute (create ticket, issue stock, notify).

The order DTO exposes `allowedActions: string[]` computed by the same table for the current user, so the UI shows only valid buttons.

| From | Action (endpoint suffix) | To | Roles | Guard (error code on failure) | Events |
|---|---|---|---|---|---|
| (new) | create | PendingReview | FM, SM | validation | `OrderCreated` |
| PendingReview | `start-design` (designerId) | DesignInProgress | SM | deposit gate if `BeforeDesign` (`ORDER_DEPOSIT_NOT_RECEIVED`) | `DesignerAssigned` |
| DesignInProgress | `upload-proof` (files) | ProofUploaded | Designer, SM | ≥1 file (`ORDER_PROOF_FILE_REQUIRED`) | `ProofUploaded` |
| ProofUploaded | `mark-proof-shared` (channel) | AwaitingDesignApproval | FM, SM | channel set (`VALIDATION_FAILED`) | — |
| AwaitingDesignApproval | `log-design-decision` = approved | DesignApproved | FM, SM | — | `DesignApproved` → system then applies `auto-start-sample` |
| AwaitingDesignApproval | `log-design-decision` = changesRequested | DesignInProgress | FM, SM | notes required (`ORDER_NOTES_REQUIRED`) | `DesignRevisionRequested`, DesignRevisions+1 |
| AwaitingDesignApproval | `log-design-decision` = rejected (+ outcome hold/cancel) | OnHold or Cancelled | FM, SM | reason required (`ORDER_REASON_REQUIRED`) | as hold/cancel |
| DesignApproved | `auto-start-sample` (system) | SampleInProduction | System | SampleRequired = true | `SampleTicketCreated` (floor by category) |
| DesignApproved | `skip-sample` (reason) | SampleApproved | SM | SampleRequired = false and reason (`ORDER_REASON_REQUIRED`) | `SampleWaived` |
| SampleInProduction | `mark-sample-ready` (photo) | SampleReady | PrintLead/GarmentLead (own floor), assigned operator, SM | photo attached (`ORDER_SAMPLE_PHOTO_REQUIRED`) | `SampleReady`, issue Sample-stage materials |
| SampleReady | `mark-sample-presented` | AwaitingSampleApproval | FM, SM | — | — |
| AwaitingSampleApproval | `log-sample-decision` = approved | SampleApproved | FM, SM | — | `SampleApproved` |
| AwaitingSampleApproval | `log-sample-decision` = changesRequested, scope=sample | SampleInProduction | FM, SM | notes (`ORDER_NOTES_REQUIRED`) | SampleRevisions+1, new sample ticket |
| AwaitingSampleApproval | `log-sample-decision` = changesRequested, scope=design | DesignInProgress | FM, SM | notes (`ORDER_NOTES_REQUIRED`) | design approval reset, DesignRevisions+1 |
| AwaitingSampleApproval | `log-sample-decision` = rejected | OnHold or Cancelled | FM, SM | reason (`ORDER_REASON_REQUIRED`) | as hold/cancel |
| SampleApproved | `authorize-mass-production` | MassProductionActive | SM | MaterialStatus ∈ {Ready, External} (`ORDER_MATERIALS_NOT_READY`); deposit gate if `BeforeProduction` (`ORDER_DEPOSIT_NOT_RECEIVED`) | `MassProductionAuthorized` → issue reserved Production stock, create mass ticket |
| MassProductionActive | `report-production-complete` | ProductionCompleted | PrintLead/GarmentLead (own floor), SM | good qty ≥ order qty, or SM override with reason (`ORDER_TARGET_NOT_REACHED`) | `ProductionCompleted` |
| ProductionCompleted | `auto-ready-for-delivery` (system, after payment/credit change) | ReadyForDelivery | System | PaymentStatus ∈ {Paid, CreditAuthorized} | `ReadyForDelivery` |
| ReadyForDelivery | `record-delivery` | DeliveredAndClosed* | FM, SM | delivered qty > 0 and receiver name (`ORDER_DELIVERY_DETAILS_REQUIRED`) | `Delivered` |
| ReadyForDelivery (partly delivered) | `close-order` (reason) | DeliveredAndClosed | SM | reason (`ORDER_REASON_REQUIRED`) | `Delivered` |
| any active | `hold` (reason) | OnHold | FM, SM | reason (`ORDER_REASON_REQUIRED`) | PreviousStatus stored; tickets paused |
| OnHold | `resume` | PreviousStatus | FM, SM | — | tickets resumed |
| any except DeliveredAndClosed, Cancelled | `cancel` (reason) | Cancelled | SM | reason (`ORDER_REASON_REQUIRED`) | release reservations; payments flagged for refund decision |

\* With partial delivery (P10) the order stays `ReadyForDelivery` until delivered quantity reaches ordered quantity or SM closes it.

"Active" = any status except `DeliveredAndClosed`, `Cancelled`, `OnHold`.

## 6. Stock ledger rules

- `StockLedger.Post(movement)` is the only way to change stock. It updates the cached `ItemLocation.OnHand` / `Reserved` in the same transaction.
- Signs: StockIn +OnHand; Reserve +Reserved; Release −Reserved; Issue −OnHand and −Reserved (if it came from a reservation); Return +OnHand; Damage −OnHand; TransferOut −OnHand at source; TransferIn +OnHand at target; Adjustment ± OnHand.
- `Available = OnHand − Reserved`.
- OnHand may never go below 0 (`STOCK_NEGATIVE_NOT_ALLOWED`). A reservation may never exceed Available (`STOCK_INSUFFICIENT`); partial reservation is done explicitly by the allocation service.
- Concurrency: load `ItemLocation` with `SELECT … FOR UPDATE` inside the transaction before posting.
- Alerts: after each post, compare the stock state (`Ok`, `Low` when Available ≤ ReorderLevel, `Out` when Available ≤ 0) with the previous state; raise an alert only when it changes.

## 7. Error codes

Responses use RFC 7807 `ProblemDetails` with an extra `code` property (and `errors` for validation).

| HTTP | Code | When |
|---|---|---|
| 400 | `VALIDATION_FAILED` | Shape/required/range failures (`errors` lists fields) |
| 400 | `ORDER_REASON_REQUIRED` | Hold, cancel, reject, skip-sample, override without a reason |
| 400 | `ORDER_NOTES_REQUIRED` | Changes requested without notes |
| 400 | `ORDER_PROOF_FILE_REQUIRED` | Upload proof with no file |
| 400 | `ORDER_SAMPLE_PHOTO_REQUIRED` | Sample ready with no photo |
| 400 | `ORDER_DELIVERY_DETAILS_REQUIRED` | Delivery without quantity or receiver |
| 401 | `AUTH_INVALID_CREDENTIALS` | Bad login |
| 401 | `AUTH_UNAUTHENTICATED` | Missing/expired token |
| 403 | `AUTH_FORBIDDEN` | Role/permission/floor not allowed |
| 404 | `NOT_FOUND` | Unknown id |
| 409 | `ORDER_INVALID_TRANSITION` | Action not valid from current status |
| 409 | `ORDER_DEPOSIT_NOT_RECEIVED` | Deposit gate not satisfied |
| 409 | `ORDER_MATERIALS_NOT_READY` | MaterialStatus not Ready/External |
| 409 | `ORDER_TARGET_NOT_REACHED` | Completion below target without override |
| 409 | `ORDER_DELIVERY_NOT_ALLOWED` | Delivery while not paid and no credit |
| 409 | `ORDER_LOCKED` | Edit on a closed or cancelled order |
| 409 | `STOCK_INSUFFICIENT` | Reservation/issue larger than available |
| 409 | `STOCK_NEGATIVE_NOT_ALLOWED` | Movement would make OnHand negative |
| 409 | `STOCK_DAMAGE_NOT_PENDING` | Deciding a damage request twice |
| 409 | `PAYMENT_FINAL_INVOICE_LOCKED` | Final invoice before ProductionCompleted |
| 409 | `PAYMENT_IMMUTABLE` | Attempt to edit/delete a payment |
| 409 | `PAYMENT_CHEQUE_INVALID_STATUS` | Illegal cheque status change |
| 409 | `CONCURRENCY_CONFLICT` | RowVersion mismatch |

Add new codes to this table in the same commit that introduces them.

## 8. API conventions

- Base path `/api`. JSON only. Dates as ISO 8601 UTC (`2026-11-28T10:00:00Z`); date-only fields as `YYYY-MM-DD`.
- Lists: `GET /api/orders?status=&category=&clientId=&q=&page=1&pageSize=20&sort=deadline:asc` returns `{ items, total }`. Refine's data provider maps to this.
- Actions: `POST /api/orders/{id}/actions/{action}` with a JSON body; returns the updated order DTO.
- Concurrency: order updates send `rowVersion`; mismatch returns `CONCURRENCY_CONFLICT`.
- OpenAPI document at `/openapi/v1.json`; the frontend client is generated from it (`npm run gen:api`).

## 9. Test seams

- **Time:** inject `TimeProvider`; tests use `FakeTimeProvider` (Microsoft.Extensions.TimeProvider.Testing).
- **IDs/numbers:** `IOrderNumberGenerator` behind an interface; unit tests use a fake.
- **Files, Telegram, notifications:** behind `IFileStore`, `ITelegramSender`, `INotifier`; fakes record calls.

## 10. Test-support endpoints (Testing environment only)

Registered only when `ASPNETCORE_ENVIRONMENT=Testing`. A unit test (UT-00-03) proves they are absent in Production.

| Endpoint | Purpose |
|---|---|
| `POST /api/test/reset` | Truncate all tables, re-seed roles, users and stores |
| `POST /api/test/seed/{scenario}` | Create named fixtures (see [04-test-strategy.md §4](04-test-strategy.md#4-seed-data)) and return their ids |
| `POST /api/test/clock` | Set the fake current time (for deadline, reminder and overdue tests) |
| `GET /api/test/outbox` | List notifications queued (for asserting Telegram messages without sending) |
| `POST /api/test/jobs/{name}` | Run a Hangfire job synchronously (`reminders`, `overdue-credit`) |
