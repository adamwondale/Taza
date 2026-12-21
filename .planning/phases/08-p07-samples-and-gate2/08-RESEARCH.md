# Phase 8: P07 – Samples and Client Sample Approval (Gate 2) - Research

**Researched:** 2026-12-21
**Domain:** Production tickets, sample stage workflow, Gate 2 client sample approval, sample-stage material issuing, mobile-first floor UI, RBAC price redaction
**Confidence:** HIGH

## Summary

Phase 8 implements `docs/phases/P07-samples-and-gate2.md`: when an order reaches `DesignApproved` with `SampleRequired == true`, the system automatically transitions it to `SampleInProduction` in the same transaction and opens one `ProductionTicket(Type=Sample, TargetQty=1)` per production line (`Print` → Floor 2, `Garment` → Floor 6; `Service` lines are excluded). Floor leads assign operators; assigned operators or floor leads start, pause (with reason), upload sample photos via `IFileStore`, and mark sample tickets ready. Marking a ticket ready issues that line's `Sample`-stage `Taza` materials; when the last sample ticket for an order becomes `Ready`, the order transitions to `SampleReady`, issues any whole-order (`OrderLineId == null`) `Sample`-stage `Taza` materials, and notifies managers (`"Sample ready"`). Managers present the sample (`AwaitingSampleApproval`) and log the client's decision (`Approved` → `SampleApproved`, `ChangesRequested` with `scope=sample|design`, or `Rejected` with `hold|cancel`). Second Managers can `skip-sample` only when `SampleRequired == false`.

The existing codebase already has nearly all structural scaffolding in place: `OrderStateMachine.Transitions` already declares `auto-start-sample`, `skip-sample`, `mark-sample-ready`, `mark-sample-presented`, `log-sample-decision`, and `authorize-mass-production` `[VERIFIED: backend/src/Taza.Domain/Orders/OrderStateMachine.cs:423-468]`. `Permissions` and `PermissionMatrix` already map all ticket and sample permissions `[VERIFIED: backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:12-82]`, `OrderStateMachineConsistencyTests` already pins `mark-sample-ready` to `Permissions.TicketsUpdateOwn` `[VERIFIED: backend/tests/Taza.Application.Tests/Common/Auth/OrderStateMachineConsistencyTests.cs:19]`, `StockLedger.Post` already decrements both `OnHand` and `Reserved` on `StockMovementType.Issue` `[VERIFIED: backend/src/Taza.Domain/Inventory/StockLedger.cs:72-82]`, and `frontend/src/App.tsx` already routes `/floor` to the stub `FloorPage` `[VERIFIED: frontend/src/App.tsx:117-119]`.

**Primary recommendation:** Build `ProductionTicket` (and `SamplePhoto` or `PhotoFileIds` jsonb) as a new domain entity with dedicated repository, EF Core migration, and `TicketsEndpoints`; activate the 5 P07 rules (`auto-start-sample`, `skip-sample`, `mark-sample-ready`, `mark-sample-presented`, `log-sample-decision`) in `OrderStateMachine`; add `IssueSampleMaterialsAsync` to `MaterialAllocator`; extend `OrderHandlers` (`LogDesignDecisionHandler` auto-starts sample in the same transaction); add the 3 seed scenarios to `MasterDataSeedService`; and implement `/floor` (`FloorPage`) plus the Order Show Sample panel using existing Ant Design components without adding any new NuGet or npm packages or modifying `frontend/src/theme.ts`.

## Project Constraints (from GEMINI.md)

- **No new NuGet or npm packages** (all required packages — EF Core, FluentValidation, SkiaSharp, AntD v5, Refine, Vitest, Playwright — are already installed).
- **Do NOT modify `frontend/src/theme.ts`.**
- **TDD mandatory**: `UT-07-01..20` and `E2E-07-01..13` must be written first and fail before implementation code.
- **Mobile-first**: Every E2E test runs across desktop (`1366x768`), tablet (`768x1024`), mobile (`393x851`), and small (`360x640`) with zero horizontal scroll (`@floor` tests mandatory on mobile and small).
- **API-owned rules**: All state transitions, floor isolation, assignment checks, material issues, and zero-money ticket DTO redaction live in the C# API.
- **Append-only ledgers**: Stock movements are never edited or deleted; sample material consumption posts `StockMovementType.Issue` entries.
- **No `DateTime.Now`/`DateTime.UtcNow`/`Guid.NewGuid()`**: Inject `TimeProvider` and use `Guid.CreateVersion7()`.
- **No hard-coded UI strings**: Use `react-i18next` (`am` and `en`) with key parity.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| `ProductionTicket` aggregate & invariants | API / Backend (`Taza.Domain`) | Database (`Taza.Infrastructure`) | Domain enforces `Pause_WithoutReason_Fails`, `MarkSampleReady_WithoutPhoto_ReturnsPhotoRequired`, floor isolation, and assignment rules. |
| `OrderStateMachine` Gate 2 rules | API / Backend (`Taza.Domain`) | — | Single source of truth for `auto-start-sample`, `skip-sample`, `mark-sample-ready`, `mark-sample-presented`, `log-sample-decision`, and blocking `authorize-mass-production`. |
| Sample-stage material issue | API / Backend (`Taza.Application`) | Database (`PostgreSQL`) | Runs inside the same DB transaction with ascending `(ItemId, LocationId)` `FOR UPDATE` row locking via `MaterialAllocator`. |
| Ticket DTO redaction | API / Backend (`Taza.Application`) | — | Structurally omit all money properties from `TicketDto` (never rely only on `[PriceField]` for floor endpoints; verified by JSON key test `UT-07-16`). |
| File uploads for sample photos | API / Backend (`IFileStore` / MinIO) | Browser / Client | Reuses existing `POST /api/files` + `StoredFile` pipeline (thumbnails generated via SkiaSharp). |
| `/floor` mobile card UI & Order Show Sample panel | Browser / Client (`React + AntD`) | — | Renders `allowedActions` / ticket state, camera file input (`capture="environment"`), and decision dialog. |

## Standard Stack

No new packages are added in Phase 8. All stack items are already installed and verified in the repo `[VERIFIED: frontend/package.json:15-50]`:
- Backend: `.NET 10`, `EF Core 10` + `Npgsql`, `FluentValidation`, `xUnit`, `Shouldly`, `IFileStore` (MinIO/S3), `SkiaSharp` (thumbnail generation).
- Frontend: `React 18.3.1`, `Refine`, `antd ~5.29.3`, `react-i18next`, `Vitest 5.1.2`, `@playwright/test 1.65.2`.

## 1. Domain & State Machine Design

### 1.1 Existing In-Repo Discrete Values (Verified Verbatim)

From `backend/src/Taza.Domain/Orders/OrderStatus.cs:3-20`:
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
`[VERIFIED: backend/src/Taza.Domain/Orders/OrderStatus.cs:3-20]`

From `backend/src/Taza.Domain/Orders/OrderEnums.cs:10-15,58-63,74-96`:
```csharp
public enum OrderLineKind { Print, Garment, Service }
public enum ClientDecision { Approved, ChangesRequested, Rejected }
public enum ApprovalGate { Design, Sample }
public enum DesignRejectOutcome { Hold, Cancel }
public enum MaterialSource { Taza, Client }
public enum MaterialStage { Sample, Production }
```
`[VERIFIED: backend/src/Taza.Domain/Orders/OrderEnums.cs:10-15,58-63,74-96]`

From `backend/src/Taza.Domain/Orders/OrderStateMachine.cs:423-468` (pre-declared transition metadata):
```csharp
["auto-start-sample"] = new(
    "auto-start-sample",
    OrderStatus.DesignApproved,
    OrderStatus.SampleInProduction,
    Roles(),
    IsSystemAction: true),

["skip-sample"] = new(
    "skip-sample",
    OrderStatus.DesignApproved,
    OrderStatus.SampleApproved,
    Roles(Role.SecondManager),
    IsSystemAction: false),

["mark-sample-ready"] = new(
    "mark-sample-ready",
    OrderStatus.SampleInProduction,
    OrderStatus.SampleReady,
    Roles(
        Role.SecondManager,
        Role.PrintLead,
        Role.PrintOperator,
        Role.GarmentLead,
        Role.GarmentOperator),
    IsSystemAction: false),

["mark-sample-presented"] = new(
    "mark-sample-presented",
    OrderStatus.SampleReady,
    OrderStatus.AwaitingSampleApproval,
    Roles(Role.FirstManager, Role.SecondManager),
    IsSystemAction: false),

["log-sample-decision"] = new(
    "log-sample-decision",
    OrderStatus.AwaitingSampleApproval,
    OrderStatus.SampleApproved,
    Roles(Role.FirstManager, Role.SecondManager),
    IsSystemAction: false),

["authorize-mass-production"] = new(
    "authorize-mass-production",
    OrderStatus.SampleApproved,
    OrderStatus.MassProductionActive,
    Roles(Role.SecondManager),
    IsSystemAction: false),
```
`[VERIFIED: backend/src/Taza.Domain/Orders/OrderStateMachine.cs:423-468]`

From `backend/src/Taza.Application/Common/Auth/Permissions.cs:16-18,23-27`:
```csharp
public const string OrdersLogDecision = "orders.log-decision";
public const string OrdersSkipSample = "orders.skip-sample";
public const string OrdersAuthorizeProduction = "orders.authorize-production";
public const string TicketsViewOwn = "tickets.view-own";
public const string TicketsAssign = "tickets.assign";
public const string TicketsUpdateOwn = "tickets.update-own";
public const string TicketsReportOutput = "tickets.report-output";
public const string TicketsComplete = "tickets.complete";
```
`[VERIFIED: backend/src/Taza.Application/Common/Auth/Permissions.cs:16-18,23-27]`

From `backend/tests/Taza.Application.Tests/Common/Auth/OrderStateMachineConsistencyTests.cs:18-22`:
```csharp
["skip-sample"] = Permissions.OrdersSkipSample,
["mark-sample-ready"] = Permissions.TicketsUpdateOwn,
["mark-sample-presented"] = Permissions.OrdersLogDecision,
["log-sample-decision"] = Permissions.OrdersLogDecision,
["authorize-mass-production"] = Permissions.OrdersAuthorizeProduction,
```
`[VERIFIED: backend/tests/Taza.Application.Tests/Common/Auth/OrderStateMachineConsistencyTests.cs:18-22]`

### 1.2 New Domain Types (`backend/src/Taza.Domain/Tickets/` or `Orders/`)

Create:
- `ProductionTicketType` enum: `Sample`, `Mass` (P08 will reuse `Mass`).
- `ProductionTicketStatus` enum: `Queued`, `InProgress`, `Paused`, `Ready`.
- `SampleChangeScope` enum: `Sample`, `Design`.
- `ProductionTicket` entity (table `production_tickets`):
  - `Id` (`Guid`, `Guid.CreateVersion7()`)
  - `OrderId` (`Guid`, FK → `orders.id`, `OnDelete(DeleteBehavior.Cascade)`)
  - `OrderLineId` (`Guid?`, FK → `order_lines.id`, `OnDelete(DeleteBehavior.Restrict)` or `Guid` non-null if every sample ticket targets a production line)
  - `Type` (`ProductionTicketType`, string conversion, `Sample`)
  - `Floor` (`int`, `2` for `OrderLineKind.Print`, `6` for `OrderLineKind.Garment`)
  - `TargetQty` (`decimal(14,3)`, `1m` for `Sample`)
  - `Status` (`ProductionTicketStatus`, string conversion, starts `Queued`)
  - `PauseReason` (`string?`, max 500)
  - `AssignedUserIds` (`List<Guid>`, `jsonb` with `ValueComparer<List<Guid>>` — exact same pattern as `Proof.FileIds` `[VERIFIED: backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs:309-317]`)
  - `PhotoFileIds` (`List<Guid>`, `jsonb` with `ValueComparer<List<Guid>>`) **OR** join table `sample_photos` (`Id`, `TicketId`, `OrderId`, `FileId`, `UploadedBy`, `CreatedAt`). Using `PhotoFileIds` (`jsonb`) matches `Proof.FileIds` cleanly, while attaching each `StoredFile` to `order.Id` via `OrderHandlerSupport.AttachOrderFilesAsync`.
  - `Notes` (`string?`, max 2000 — carries revision notes when reopened via `log-sample-decision` with `scope=sample`)
  - `Revision` (`int`, `0` initially, `order.SampleRevisions` when reopened)
  - `ReadyAt` (`DateTimeOffset?`)
  - `CreatedAt` (`DateTimeOffset`)
  - `UpdatedAt` (`DateTimeOffset`)
  - `RowVersion` (`int`, `IsConcurrencyToken()`)

Domain methods on `ProductionTicket`:
- `CreateSample(Guid orderId, Guid orderLineId, int floor, DateTimeOffset at, string? notes = null, int revision = 0)`
- `Assign(IReadOnlyList<Guid> userIds, DateTimeOffset at)`
- `ChangeStatus(ProductionTicketStatus newStatus, string? pauseReason, DateTimeOffset at)`:
  - If `newStatus == ProductionTicketStatus.Paused` and `string.IsNullOrWhiteSpace(pauseReason)` → return `ORDER_REASON_REQUIRED` (`UT-07-15`).
  - Clear `PauseReason` when transitioning back to `InProgress` or `Queued`.
  - Disallow transitions out of `Ready` (return `ORDER_INVALID_TRANSITION`).
- `AddPhotos(IReadOnlyList<Guid> fileIds, DateTimeOffset at)`
- `MarkReady(DateTimeOffset at)`:
  - If `PhotoFileIds.Count == 0` → return `ORDER_SAMPLE_PHOTO_REQUIRED` (`UT-07-05`).
  - Sets `Status = Ready`, `ReadyAt = at`, `PauseReason = null`, `RowVersion++`.
- Authorization helper `EnsureCanWork(Role role, Guid userId, int? userFloor)`:
  - `SecondManager` → allowed on any floor.
  - `PrintLead` → allowed only if `Floor == 2`; else `AUTH_FORBIDDEN` (`UT-07-06`).
  - `GarmentLead` → allowed only if `Floor == 6`; else `AUTH_FORBIDDEN`.
  - `PrintOperator` → allowed only if `Floor == 2 && AssignedUserIds.Contains(userId)`; else `AUTH_FORBIDDEN` (`UT-07-07`, `UT-07-08`).
  - `GarmentOperator` → allowed only if `Floor == 6 && AssignedUserIds.Contains(userId)`; else `AUTH_FORBIDDEN`.
  - Any other role → `AUTH_FORBIDDEN`.

### 1.3 New Domain Events (`OrderStateMachine.cs`)

Add to `OrderDomainEvent` hierarchy:
- `SampleTicketCreatedEvent(Guid OrderId, Guid OrderLineId, int Floor, string? Notes = null) : OrderDomainEvent`
- `SampleWaivedEvent(Guid OrderId, string Reason, Guid UserId, DateTimeOffset At) : OrderDomainEvent`
- `SampleReadyEvent(Guid OrderId, Guid UserId, DateTimeOffset At) : OrderDomainEvent`

### 1.4 `Order` Entity Additions (`Order.cs`)

- `internal void IncrementSampleRevisions() => SampleRevisions++;`
- `internal void ClearApprovedProofs()`: calls `proof.ClearApproval()` on every proof in `Proofs` (used by `log-sample-decision` when `decision == ChangesRequested && scope == Design`, satisfying `UT-07-11`: `"no approved proof"`).
- `internal ApprovalLog RecordSampleDecisionLog(...)` and `internal ApprovalLog RecordSamplePresentedLog(...)` — mirrors `RecordDesignDecisionLog` / `MarkProofShared` using `ApprovalGate.Sample`.
- **Important (`T07-02`):** `Order.Update` currently only allows edits when `Status == OrderStatus.PendingReview` `[VERIFIED: backend/src/Taza.Domain/Orders/Order.cs:156-161]`. Task `T07-02` states: *"order form toggle editable until DesignApproved"*. Add a lightweight method or allow `SampleRequired` to be toggled while `Status` is before `DesignApproved` (i.e. `PendingReview`, `DesignInProgress`, `ProofUploaded`, `AwaitingDesignApproval`) — e.g. `UpdateSampleRequired(bool sampleRequired)` or expose `sampleRequired` via `PATCH /api/orders/{id}/sample-required` (or relax `Order.Update` only for `SampleRequired` before `DesignApproved`). Note `E2E-07-10` creates an order via API with `sampleRequired=false` and takes it to `DesignApproved` via API.

### 1.5 `OrderStateMachine` Rules to Activate in `BuildActiveRules()`

Extend `OrderActionContext` with optional fields (all defaulted so existing callers keep compiling):
- `SampleChangeScope? SampleScope = null`
- `IReadOnlyList<Guid>? TargetLineIds = null`
- `int? TicketFloor = null`
- `bool TicketHasPhoto = false`
- `bool IsTicketAssignedToActor = false`
- `bool AllSampleTicketsReady = true`

Active rules to add:
1. **`auto-start-sample`** (system action — **not** invoked via HTTP endpoint; applied internally when `log-design-decision` moves order to `DesignApproved` with `SampleRequired == true` OR directly in unit tests via `OrderStateMachine.Apply(order, "auto-start-sample", ...)`):
   - Note: `OrderStateMachine.Apply` currently checks `if (!rule.AllowedRoles.Contains(context.Role)) return AUTH_FORBIDDEN;` `[VERIFIED: backend/src/Taza.Domain/Orders/OrderStateMachine.cs:94-99]`. For system actions (`IsSystemAction == true`), **bypass the `AllowedRoles` check** (or add an `ApplySystem` method / allow `rule.IsSystemAction` when called internally) while keeping `Transitions["auto-start-sample"].AllowedRoles` empty so `OrderStateMachineConsistencyTests.SystemActions_HaveNoAllowedRoles` stays green!
   - `CanApplyFrom`: `order.Status == OrderStatus.DesignApproved && order.SampleRequired`.
   - Emits one `SampleTicketCreatedEvent(order.Id, line.Id, line.Kind == OrderLineKind.Garment ? 6 : 2)` per production line (`line.Kind is OrderLineKind.Print or OrderLineKind.Garment`).
   - Transitions `DesignApproved` → `SampleInProduction`.
2. **`skip-sample`**:
   - `CanApplyFrom`: `order.Status == OrderStatus.DesignApproved && !order.SampleRequired` (returns `ORDER_INVALID_TRANSITION` when `SampleRequired == true`, satisfying `UT-07-04`).
   - `AllowedRoles`: `SecondManager` (`Permissions.OrdersSkipSample`).
   - `InputGuard`: `Reason` required (`ORDER_REASON_REQUIRED`).
   - Target: `SampleApproved`, history note = `$"Sample waived: {ctx.Reason!.Trim()}"` (matches `E2E-07-10` assertion: `timeline "Sample waived: Repeat order"`!).
   - Emits `SampleWaivedEvent`.
3. **`mark-sample-ready`**:
   - `CanApplyFrom`: `order.Status == OrderStatus.SampleInProduction` (returns `ORDER_INVALID_TRANSITION` from `AwaitingDesignApproval`, satisfying `UT-07-13`).
   - `AllowedRoles`: `SecondManager`, `PrintLead`, `PrintOperator`, `GarmentLead`, `GarmentOperator`.
   - `StateGuard`:
     - Floor mismatch check (`PrintLead`/`PrintOperator` with `TicketFloor == 6` or `GarmentLead`/`GarmentOperator` with `TicketFloor == 2`) → `AUTH_FORBIDDEN` (`UT-07-06`).
     - Operator assignment check (`PrintOperator`/`GarmentOperator` with `!IsTicketAssignedToActor`) → `AUTH_FORBIDDEN` (`UT-07-08`).
   - `InputGuard`: `!ctx.TicketHasPhoto` → `ORDER_SAMPLE_PHOTO_REQUIRED` (`UT-07-05`).
   - Target: if `ctx.AllSampleTicketsReady`, transitions `SampleInProduction` → `SampleReady` and emits `SampleReadyEvent` (`UT-07-20`); otherwise stays `SampleInProduction` (`UT-07-19`)!
4. **`mark-sample-presented`**:
   - `CanApplyFrom`: `order.Status == OrderStatus.SampleReady`.
   - `AllowedRoles`: `FirstManager`, `SecondManager`.
   - Records `ApprovalLog` with `Gate = ApprovalGate.Sample`, `SharedAt = ctx.At`.
   - Target: `AwaitingSampleApproval`.
5. **`log-sample-decision`**:
   - `CanApplyFrom`: `order.Status == OrderStatus.AwaitingSampleApproval`.
   - `AllowedRoles`: `FirstManager`, `SecondManager`.
   - `InputGuard`:
     - `Decision` required (`VALIDATION_FAILED`).
     - `ChangesRequested`: requires `Notes` (`ORDER_NOTES_REQUIRED`) and `SampleScope` (`Sample` or `Design`, default `Sample`). For `Sample` scope, validate any non-empty `TargetLineIds` exist in `order.Lines` and are production lines (`Print`/`Garment`); default to all production lines when omitted/empty.
     - `Rejected`: reuse `ValidateRejectedDecision(ctx)` (`Hold` for FM/SM, `Cancel` for SM only, `Reason` required).
   - `SideEffects`:
     - Records `ApprovalLog` with `Gate = ApprovalGate.Sample`.
     - `ChangesRequested` + `Sample`: `order.IncrementSampleRevisions()`. Emits one `SampleTicketCreatedEvent(order.Id, line.Id, floor, ctx.Notes)` per selected line (`UT-07-10`).
     - `ChangesRequested` + `Design`: `order.IncrementDesignRevisions()`, `order.ClearApprovedProofs()` (`UT-07-11`).
   - Target:
     - `Approved` → `SampleApproved` (`UT-07-09`).
     - `ChangesRequested` + `Sample` → `SampleInProduction` (`UT-07-10`).
     - `ChangesRequested` + `Design` → `DesignInProgress` (`UT-07-11`).
     - `Rejected` + `Hold` → `OnHold` (`previousStatus = AwaitingSampleApproval`).
     - `Rejected` + `Cancel` → `Cancelled`.
6. **`authorize-mass-production`**:
   - Not activated in P07 (belongs to P08). Because it is not in `ActiveRules`, calling `OrderStateMachine.Apply(order, "authorize-mass-production", ...)` from `AwaitingSampleApproval` returns `ORDER_INVALID_TRANSITION` (`409 Conflict`) (`UT-07-12`, `E2E-07-09`). Also expose a stub `POST /api/orders/{id}/actions/authorize-mass-production` endpoint in `OrdersEndpoints.cs` (requiring `Permissions.OrdersAuthorizeProduction`) so `E2E-07-09` gets `409 ORDER_INVALID_TRANSITION` rather than `404 NOT_FOUND`!

**CRITICAL (`E2E-07-09`):** Without registering `POST /api/orders/{id}/actions/authorize-mass-production`, calling `apiAs(sm)` on that URL would return `404` instead of `409 ORDER_INVALID_TRANSITION`!

## 2. Sample-Stage Material Issue Rules (`FR-MAT-09`, `UT-07-17`)

How `StockLedger.Post` works today `[VERIFIED: backend/src/Taza.Domain/Inventory/StockLedger.cs:72-82]`:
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
It decrements `OnHand` by `request.Quantity`, decrements `Reserved` by `Math.Min(request.Quantity, reserved)`, and stores `Quantity = -request.Quantity` on the append-only `StockMovement`.

Add to `MaterialRequirement.cs`:
```csharp
public Result ApplyIssuedQty(decimal issuedQty, decimal? newReservedQty = null)
{
    if (issuedQty < 0m)
        return Result.Failure(new DomainError("STOCK_NEGATIVE_NOT_ALLOWED", "Issued quantity cannot be negative."));
    IssuedQty = issuedQty;
    if (newReservedQty is { } r)
        ReservedQty = Math.Max(0m, r);
    return Result.Success();
}
```

Add `IssueSampleMaterialsAsync(Order order, Guid? orderLineId, Guid actorId, DateTimeOffset now, CancellationToken ct)` to `MaterialAllocator.cs`:
- Filters `materials.GetByOrderIdAsync(order.Id)` to:
  - `Source == MaterialSource.Taza`
  - `Stage == MaterialStage.Sample`
  - `ItemId is not null && LocationId is not null`
  - `OrderLineId == orderLineId` (when issuing for a line ticket, pass `ticket.OrderLineId`; when the last ticket brings the order to `SampleReady`, call a second time with `orderLineId: null` to issue whole-order `Sample`-stage `Taza` lines!).
  - Remaining to issue: `toIssue = line.Quantity - line.IssuedQty`. Skip if `<= 0m` (idempotent guard so re-running never double-issues).
- Locks all distinct `(ItemId, LocationId)` keys in strictly ascending order via `stock.LockOrCreateItemLocationAsync` (prevents deadlocks, matching `ReconcileOrderAsync` `[VERIFIED: backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs:157-162]`).
- Posts `StockMovementType.Issue` via `StockLedger.Post` with `OrderId = order.Id`, `Reference = order.OrderNo`, `Reason = "Sample material issued"`, `ApprovedBy = actorId`.
- Updates `line.ApplyIssuedQty(line.IssuedQty + toIssue, Math.Max(0m, line.ReservedQty - toIssue))`.
- Adds movement via `stock.AddMovementAsync` and alert via `StockAlertNotifier.PersistAlertAsync`.
- Returns `Result.Failure` on `STOCK_NEGATIVE_NOT_ALLOWED` so the transaction rolls back cleanly.

**`UT-07-17` check:** Given a `Sample`-stage `Taza` line of 10 sheets and a `Production`-stage `Taza` line of 1000 sheets on the same order/line, calling `IssueSampleMaterialsAsync` creates exactly one `Issue` movement with `Quantity = -10m`.

## 3. Tickets API & RBAC Redaction (`T07-03`, `T07-04`, `T07-06`)

### 3.1 Endpoints (`backend/src/Taza.Api/Endpoints/TicketsEndpoints.cs`)

Register `app.MapTicketsEndpoints();` in `Program.cs`.

| Method & Route | Auth Policy | Request Body (all optional params defaulted!) | Behavior |
|---|---|---|---|
| `GET /api/tickets?floor=mine&status=` | `Permissions.TicketsViewOwn` | query params | `PrintLead`/`PrintOp` → always `Floor == 2`; `GarmentLead`/`GarmentOp` → always `Floor == 6`; `SecondManager` → all floors (unless `floor=2|6`). Optional `status` filter (`Queued|InProgress|Paused|Ready`). Returns `IReadOnlyList<TicketDto>`. |
| `GET /api/tickets/{id:guid}` | `Permissions.TicketsViewOwn` | — | Floor isolation check (`AUTH_FORBIDDEN` on mismatch). Returns `TicketDto`. |
| `POST /api/tickets/{id:guid}/assign` | `Permissions.TicketsAssign` | `AssignTicketRequest(IReadOnlyList<Guid>? UserIds = null, int? RowVersion = null)` | Lead/SM only. Floor isolation check. Validates assigned users are active and belong to that ticket's floor role (`PrintOperator`/`PrintLead` for Floor 2, `GarmentOperator`/`GarmentLead` for Floor 6). |
| `POST /api/tickets/{id:guid}/status` | `Permissions.TicketsUpdateOwn` | `ChangeTicketStatusRequest(ProductionTicketStatus? Status = null, string? PauseReason = null, int? RowVersion = null)` | Floor isolation + operator assignment check. `Paused` without reason → 400 `ORDER_REASON_REQUIRED`. |
| `POST /api/tickets/{id:guid}/photos` | `Permissions.TicketsUpdateOwn` | `AddTicketPhotosRequest(IReadOnlyList<Guid>? FileIds = null, int? RowVersion = null)` | Floor isolation + operator assignment check. Attaches existing `StoredFile` IDs (uploaded via `POST /api/files`) to `order.Id` and appends to `ticket.PhotoFileIds`. |
| `POST /api/tickets/{id:guid}/mark-sample-ready` | `Permissions.TicketsUpdateOwn` | `MarkSampleReadyRequest(IReadOnlyList<Guid>? PhotoFileIds = null, int? RowVersion = null)` | Optionally attaches `PhotoFileIds` first, verifies `PhotoFileIds.Count >= 1` (`ORDER_SAMPLE_PHOTO_REQUIRED`), checks floor + assignment, marks ticket `Ready`, issues line's `Sample`-stage `Taza` materials, checks if all active `Sample` tickets for the order are `Ready` → if yes, transitions order to `SampleReady`, issues whole-order `Sample`-stage `Taza` materials, and creates `"Sample ready"` notifications for managers (`GetManagerRecipientIdsAsync`). |

### 3.2 Order Endpoints Additions (`OrdersEndpoints.cs`)

| Method & Route | Auth Policy | Request Body |
|---|---|---|
| `POST /api/orders/{id:guid}/actions/skip-sample` | `Permissions.OrdersSkipSample` | `OrderActionRequest(string? Reason = null, int? RowVersion = null)` |
| `POST /api/orders/{id:guid}/actions/mark-sample-presented` | `Permissions.OrdersLogDecision` | `OrderActionRequest(string? Reason = null, int? RowVersion = null)` |
| `POST /api/orders/{id:guid}/actions/log-sample-decision` | `Permissions.OrdersLogDecision` | `LogSampleDecisionRequest(ClientDecision? Decision = null, SampleChangeScope? Scope = null, IReadOnlyList<Guid>? LineIds = null, string? ClientContact = null, string? Notes = null, string? Reason = null, Guid? EvidenceFileId = null, DesignRejectOutcome? Outcome = null, int? RowVersion = null)` |
| `POST /api/orders/{id:guid}/actions/authorize-mass-production` | `Permissions.OrdersAuthorizeProduction` | `OrderActionRequest(string? Reason = null, int? RowVersion = null)` (returns `409 ORDER_INVALID_TRANSITION` from `AwaitingSampleApproval` for `E2E-07-09`) |
| `PATCH /api/orders/{id:guid}/sample-required` | `Permissions.OrdersCreate` | `UpdateSampleRequiredRequest(bool SampleRequired = true, int? RowVersion = null)` (editable before `DesignApproved` per `T07-02`) |

### 3.3 Zero-Money `TicketDto` (`T07-06`, `UT-07-16`, `E2E-07-11`)

`TicketDto` MUST structurally contain **no** money properties whatsoever:
- `Id`, `OrderId`, `OrderLineId`, `OrderNo`, `OrderTitle`, `ClientName`, `Type`, `Floor`, `TargetQty`, `LineDescription`, `LineQuantity`, `LineUnit`, `SizeBreakdown`, `Specifications` (description + attachment IDs), `Deadline`, `Priority`, `Status`, `PauseReason`, `Notes`, `Revision`, `AssignedUserIds`, `AssignedUsers` (`{ id, name }[]`), `ApprovedProofThumbnailFileId`, `ApprovedProofFiles`, `SamplePhotos` (`StoredFileSummaryDto[]`), `Materials` (`{ description, quantity, unit, source, stage, itemCode }[]`), `ReadyAt`, `CreatedAt`, `RowVersion`.
- **Never** include `unitPrice`, `lineTotal`, `subtotal`, `discount`, `totalAmount`, `standardCost`, `unitCost`, `creditLimit`, or any `price`/`cost`/`amount`/`total` key.
- `UT-07-16` serializes `TicketDto` with `JsonSerializer` (camelCase) and asserts no JSON property name matches forbidden money keywords.

### 3.4 Order Detail DTO Extension

Add `SampleTickets` (`IReadOnlyList<TicketSummaryDto>?`, no prices) to `OrderDetailDto` so the manager Order Show Sample panel can render per-line ticket status, assigned workers, revision notes, and sample photos directly from `GET /api/orders/{id}`.

## 4. Seed Scenarios (`T07-07`)

Add to `MasterDataSeedService.SeedScenarioAsync`:
1. **`order-design-approved-printing`**: Creates client (via `EnsureClientBasicAsync`), Printing order, approved proof file (reusing `CreateSampleProofJpeg` + `IFileStore`), transitions through `start-design` → `upload-proof` → `mark-proof-shared` → `log-design-decision(Approved)`, which applies `auto-start-sample` and persists the Floor 2 `ProductionTicket`. Returns `{ clientId, orderId, orderNo, ticketId }`.
2. **`order-design-approved-garment`**: Same path with a Garment line (`Polo Shirts`, 50 pcs, size breakdown) → persists Floor 6 `ProductionTicket`. Returns `{ clientId, orderId, orderNo, ticketId }`.
3. **`order-design-approved-mixed`**: Mixed order with Print `"Banner"` 2 pcs + Garment `"T-shirt"` 100 pcs → transitions to `SampleInProduction` with two `ProductionTicket` rows (one on Floor 2, one on Floor 6). Returns `{ clientId, orderId, orderNo, printTicketId, garmentTicketId, tickets }`.

Also note `E2E-07-01` and `E2E-07-02` mention seeding `order-awaiting-design-approval` for Garment/Printing — `MasterDataSeedService.SeedOrderAwaitingDesignApprovalAsync` currently creates a Printing order (`"Brochure Design Proof"`). Either allow an optional query parameter or helper in E2E (creating the Garment order via API) for `E2E-07-01`.

**FK-safe `IdentitySeedService.ResetAsync` TRUNCATE order** `[VERIFIED: backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs:54-61]`:
Add `production_tickets` **before** `order_lines` and `orders`:
```sql
TRUNCATE TABLE notifications, client_material_receipts, material_requirements,
    production_tickets,
    stock_count_lines, stock_counts, stock_transfers, damage_requests, stock_movements,
    approval_logs, proofs, stored_files, order_status_histories, order_lines, orders, ...
```

## 5. Frontend Architecture (`T07-08`, `T07-09`)

### 5.1 Floor Page (`frontend/src/pages/floor/index.tsx`)

Already routed at `/floor` under `<RequireResource resource="floor">` `[VERIFIED: frontend/src/App.tsx:117-119]`.
- Uses `GET /api/tickets?floor=mine&status=`.
- Renders `data-testid="floor-queue"` as a single-column vertical card stack (`one card per row`) on all viewports, with zero horizontal scroll on `360x640` and `393x851`.
- Each card has `data-testid="ticket-card"`: displays order number, title, client name, line description/qty, specs, deadline (`<DualDate />`), floor tag, status badge, revision `notes` (if reopened), approved proof thumbnail (fetched via authenticated `downloadFile` / object URL), sample photos, materials list, and assigned workers. **Never** renders any price/money text.
- Actions per card (all buttons `size="large"` / `minHeight: 44` for mobile touch targets):
  - Lead/SM (`user.permissions.includes('tickets.assign')`): `data-testid="ticket-assign"` button → opens Modal/Drawer with active floor operators (`GET /api/users?role=PrintOperator|GarmentOperator&isActive=true`).
  - Assigned operator / Lead / SM:
    - `data-testid="ticket-start"` (when `Queued` or `Paused`)
    - `data-testid="ticket-pause"` (when `InProgress` or `Queued`) → opens Modal/Drawer with `data-testid="pause-reason"` (quick presets including `"Machine breakdown"`, `"Material shortage"`, `"Other"` + custom input).
    - `data-testid="sample-photo-input"`: `<input type="file" accept="image/*" capture="environment" />` that uploads via `POST /api/files` and immediately attaches via `POST /api/tickets/{id}/photos`.
    - `data-testid="ticket-mark-ready"`: calls `POST /api/tickets/{id}/mark-sample-ready` (always clickable so `E2E-07-04` can tap it without photos and see `t('errors.ORDER_SAMPLE_PHOTO_REQUIRED')`!).

### 5.2 Order Show Sample Panel (`frontend/src/pages/orders/show.tsx`)

Add a dedicated Sample Panel card (visible when `order.status` is in sample/later stages, `order.sampleRevisions > 0`, or `(order.sampleTickets?.length ?? 0) > 0`):
- Displays `Sample revisions` count with `data-testid="sample-revisions"`.
- Lists each sample ticket with line description, floor, status badge, assigned users, and revision notes.
- Renders uploaded sample photos inside `data-testid="sample-photos"` (reusing authenticated image blob download pattern from `ProofGallery`).
- Add `sample-required` toggle editable before `DesignApproved` (`T07-02`, for users with `orders.create`).
- Extend `AllowedActions.tsx`:
  - `modalActions`: add `'skip-sample'` (reason modal, button `data-testid="action-skip-sample"`), `'log-sample-decision'` (decision modal with `data-testid="decision-scope"` radio/select for `sample` | `design`, multi-select `lineIds` defaulting to all production lines when `scope === 'sample'`, `notes`, `outcome`, `reason`).
  - `'mark-sample-presented'` executes directly as button `data-testid="action-mark-sample-presented"`.
  - Never show `action-authorize-mass-production` when `order.status === 'awaitingSampleApproval'` (API doesn't include it in `allowedActions`, satisfying `E2E-07-09`).

## 6. Common Pitfalls

1. **`RespectRequiredConstructorParameters = true` JSON binding failure `[VERIFIED: backend/src/Taza.Api/Program.cs:75]`:**
   Any minimal API request `record` with non-defaulted parameters rejects requests that omit optional fields with `400 VALIDATION_FAILED`. Always give every optional/nullable/collection property a default (`= null`, `= default`).
2. **System action blocked by `AllowedRoles` in `OrderStateMachine.Apply` `[VERIFIED: backend/src/Taza.Domain/Orders/OrderStateMachine.cs:94-99]`:**
   `Transitions["auto-start-sample"].AllowedRoles` is intentionally empty (`OrderStateMachineConsistencyTests`). Ensure `Apply` (or `ApplySystem`) skips the `AllowedRoles` check when `rule.IsSystemAction == true`, and never expose `auto-start-sample` as an HTTP endpoint.
3. **`mark-sample-ready` permission mismatch:**
   Operators (`PrintOperator`, `GarmentOperator`) have `tickets.update-own`, NOT `tickets.complete` `[VERIFIED: backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:58-61,76-79]`. All ticket status/photo/mark-sample-ready endpoints must authorize on `Permissions.TicketsUpdateOwn`.
4. **Stub route missing for `authorize-mass-production` (`E2E-07-09`):**
   Register `POST /api/orders/{id:guid}/actions/authorize-mass-production` so it returns `409 ORDER_INVALID_TRANSITION` from `AwaitingSampleApproval` instead of `404`.
5. **Double-issuing sample materials:**
   Filter `IssueSampleMaterialsAsync` on `line.Quantity - line.IssuedQty > 0m` and pass `orderLineId: ticket.OrderLineId` for individual tickets, then `orderLineId: null` once when transitioning the order to `SampleReady`.
6. **Re-opening sample tickets on `scope=sample`:**
   Keep old `Ready` tickets as history; only create new `Queued` `ProductionTicket` rows for the selected `lineIds` (defaulting to all production lines) with `Notes = ctx.Notes` and `Revision = order.SampleRevisions`. When checking `AllSampleTicketsReady`, evaluate only the **latest revision** (or active non-superseded) ticket per `OrderLineId`!
7. **Horizontal overflow on `360x640` mobile (`E2E-07-12`):**
   Use AntD `Card` stacked vertically (`flex-direction: column`), `min-width: 0`, `word-break: break-word` on titles/notes, and `size="large"` (`>=44px` height) on all floor action buttons.

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Backend unit tests | `xUnit` + `Shouldly` (`dotnet test backend/Taza.slnx --filter "Phase=P07"`) |
| Frontend unit tests | `Vitest 5.1.2` (`npm --prefix frontend run test:unit`) |
| E2E tests | `Playwright 1.65.2` (`npm --prefix frontend run test:e2e -- p07-samples.spec.ts`) |
| Viewports | `desktop` (`1366x768`), `tablet` (`768x1024`), `mobile` (`393x851`), `small` (`360x640`) `[VERIFIED: frontend/playwright.config.ts:15-35]` |

### Phase Requirements → Test Map (Backend Unit Tests `[Trait("Phase","P07")]`)

| ID | Class | Method | File |
|----|-------|--------|------|
| UT-07-01 | `OrderStateMachineTests` | `DesignApproved_SampleRequired_AutoStartsSampleOnFloor2ForPrinting` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-02 | `OrderStateMachineTests` | `DesignApproved_Garment_TicketOnFloor6` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-03 | `OrderStateMachineTests` | `SkipSample_SampleNotRequired_BySecondManager_MovesToSampleApproved` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-04 | `OrderStateMachineTests` | `SkipSample_WhenSampleRequired_ReturnsInvalidTransition` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-05 | `OrderStateMachineTests` | `MarkSampleReady_WithoutPhoto_ReturnsPhotoRequired` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-06 | `OrderStateMachineTests` | `MarkSampleReady_ByPrintLeadOnGarmentOrder_ReturnsForbidden` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-07 | `OrderStateMachineTests` | `MarkSampleReady_ByAssignedOperator_Allowed` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-08 | `OrderStateMachineTests` | `MarkSampleReady_ByUnassignedOperator_ReturnsForbidden` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-09 | `OrderStateMachineTests` | `SampleDecisionApproved_MovesToSampleApproved` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-10 | `OrderStateMachineTests` | `SampleChangesSampleScope_ReturnsToSampleInProductionWithNewTickets` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-11 | `OrderStateMachineTests` | `SampleChangesDesignScope_ReturnsToDesignAndResetsApproval` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-12 | `OrderStateMachineTests` | `AuthorizeMassProduction_FromAwaitingSampleApproval_ReturnsInvalidTransition` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-13 | `OrderStateMachineTests` | `StartSampleActions_FromAwaitingDesignApproval_ReturnInvalidTransition` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-14 | `TicketQueryTests` | `FloorRole_SeesOnlyOwnFloorTickets` | `Taza.Application.Tests/Features/Tickets/TicketQueryTests.cs` |
| UT-07-15 | `TicketStatusTests` | `Pause_WithoutReason_Fails` | `Taza.Domain.Tests/Tickets/TicketStatusTests.cs` |
| UT-07-16 | `TicketDtoMapperTests` | `Map_ContainsNoMoneyFields` | `Taza.Application.Tests/Features/Tickets/TicketDtoMapperTests.cs` |
| UT-07-17 | `SampleMaterialIssueTests` | `MarkSampleReady_IssuesSampleStageTazaLinesOnly` | `Taza.Application.Tests/Features/Tickets/SampleMaterialIssueTests.cs` |
| UT-07-18 | `OrderStateMachineTests` | `DesignApproved_MixedOrder_CreatesTicketPerLineOnEachFloor` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-19 | `OrderStateMachineTests` | `MarkSampleReady_FirstOfTwoTickets_OrderStaysSampleInProduction` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |
| UT-07-20 | `OrderStateMachineTests` | `MarkSampleReady_LastTicket_MovesOrderToSampleReady` | `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` |

### E2E Tests (`frontend/e2e/tests/p07-samples.spec.ts`)

| ID | Title | Tags |
|----|-------|------|
| E2E-07-01 | `AT-05 garment design approval opens a 6th-floor ticket only` | `@P07 @floor` |
| E2E-07-02 | `printing sample routed to 2nd floor` | `@P07 @floor` |
| E2E-07-03 | `lead assigns operator who completes sample with photo` | `@P07 @floor` |
| E2E-07-04 | `sample ready without photo is blocked` | `@P07 @floor` |
| E2E-07-05 | `pause requires reason` | `@P07 @floor` |
| E2E-07-06 | `manager presents sample and client approves` | `@P07` |
| E2E-07-07 | `sample changes reopen a sample ticket` | `@P07` |
| E2E-07-08 | `design-scope changes return to design` | `@P07` |
| E2E-07-09 | `AT-03 gate blocks mass production` | `@P07 @api` |
| E2E-07-10 | `second manager skips sample for repeat order` | `@P07` |
| E2E-07-11 | `floor ticket shows no prices` | `@P07 @floor` |
| E2E-07-12 | `floor screens fit small phones` | `@P07 @floor` |
| E2E-07-13 | `mixed order opens a sample ticket on each floor` | `@P07 @floor` |

### Required `data-testid`s (11)

`floor-queue`, `ticket-card`, `ticket-assign`, `ticket-start`, `ticket-pause`, `pause-reason`, `ticket-mark-ready`, `sample-photo-input`, `sample-photos`, `sample-revisions`, `decision-scope` (plus action buttons `action-mark-sample-presented`, `action-skip-sample` following `AllowedActions` convention).

### Wave 0 Gaps
- Create `Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` (`UT-07-01..13, 18..20`).
- Create `Taza.Domain.Tests/Tickets/TicketStatusTests.cs` (`UT-07-15`).
- Create `Taza.Application.Tests/Features/Tickets/TicketQueryTests.cs` (`UT-07-14`), `TicketDtoMapperTests.cs` (`UT-07-16`), `SampleMaterialIssueTests.cs` (`UT-07-17`).
- Create `frontend/e2e/tests/p07-samples.spec.ts` (`E2E-07-01..13`).

## Open Questions

1. **OI-02 (SRS, from P07 spec):** Confirm with client whether sample skipping for repeat orders should stay SM-only with reason (current plan implements it as SM-only with reason per spec).
2. **`Order.SampleRequired` editing before `DesignApproved`:** Using a dedicated `PATCH /api/orders/{id}/sample-required` endpoint avoids relaxing the broader `Order.Update` lock on prices/lines/specs after `PendingReview`.

## Metadata

**Confidence breakdown:**
- Domain & State Machine: HIGH — verified directly against `Order.cs`, `OrderEnums.cs`, `OrderStatus.cs`, `OrderStateMachine.cs`, and `OrderStateMachineConsistencyTests.cs`.
- Material issuing: HIGH — verified directly against `StockLedger.cs`, `MaterialRequirement.cs`, and `MaterialAllocator.cs`.
- API / RBAC / Seed / Frontend: HIGH — verified directly against `Program.cs`, `PermissionMatrix.cs`, `TazaDbContext.cs`, `IdentitySeedService.cs`, `MasterDataSeedService.cs`, `App.tsx`, and `orders/show.tsx`.

**Research date:** 2026-12-21
**Valid until:** 2027-01-21
