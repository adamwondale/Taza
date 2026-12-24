# Phase 8: P07 - Samples and Client Sample Approval (Gate 2) - Pattern Map

**Mapped:** 2026-12-21
**Phase spec:** `docs/phases/P07-samples-and-gate2.md`
**Files analyzed:** 28 (new & modified across Domain, Application, Infrastructure, Api, Tests, Frontend, E2E)
**Analogs found:** 26 / 28 (2 new greenfield UI/domain concepts adapted from closest analogs)

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|-------------------|------|-----------|----------------|---------------|
| `backend/src/Taza.Domain/Orders/ProductionTicket.cs` (new) | model | CRUD / state | `backend/src/Taza.Domain/Orders/MaterialRequirement.cs` | role-match |
| `backend/src/Taza.Domain/Orders/Order.cs` (mod) | model | state-machine | `backend/src/Taza.Domain/Orders/Order.cs` | exact |
| `backend/src/Taza.Domain/Orders/OrderEnums.cs` (mod) | model | enum definitions | `backend/src/Taza.Domain/Orders/OrderEnums.cs` | exact |
| `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` (mod) | service (domain) | state-machine | `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` | exact |
| `backend/src/Taza.Domain/Orders/ApprovalLog.cs` (mod/reuse) | model | append-only log | `backend/src/Taza.Domain/Orders/ApprovalLog.cs` | exact |
| `backend/src/Taza.Application/Features/Tickets/ITicketRepository.cs` (new) | interface | CRUD | `backend/src/Taza.Application/Features/Materials/IMaterialRepository.cs` | exact |
| `backend/src/Taza.Application/Features/Tickets/TicketDtos.cs` (new) | DTO / mapper | transform (redacted) | `backend/src/Taza.Application/Features/Orders/OrderDtos.cs` | exact |
| `backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs` (new) | service (handler) | CRUD / request-response | `backend/src/Taza.Application/Features/Materials/MaterialHandlers.cs` | exact |
| `backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs` (mod) | service | transactional ledger | `backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs` | exact |
| `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` (mod) | service (handler) | request-response + tx | `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` | exact |
| `backend/src/Taza.Application/Features/Files/FileHandlers.cs` (mod) | service (auth) | file I/O | `backend/src/Taza.Application/Features/Files/FileHandlers.cs` | exact |
| `backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs` (reuse/mod) | interface | event/notification | `backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` (mod) | config (EF Core) | CRUD | `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Migrations/*_P07_SamplesAndGate2.cs` (new) | migration | schema | `backend/src/Taza.Infrastructure/Persistence/Migrations/20261220115205_P06_MaterialsAllocation.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/TicketRepository.cs` (new) | repository | CRUD | `backend/src/Taza.Infrastructure/Persistence/Repositories/MaterialRepository.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` (mod) | seed | batch | `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | exact |
| `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` (ref) | seed | auth | `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | exact |
| `backend/src/Taza.Api/Endpoints/TicketsEndpoints.cs` (new) | controller (minimal API) | request-response | `backend/src/Taza.Api/Endpoints/MaterialsEndpoints.cs` & `DesignQueueEndpoints.cs` | exact |
| `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` (mod) | controller (minimal API) | request-response | `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | exact |
| `backend/src/Taza.Api/Endpoints/FilesEndpoints.cs` (ref) | controller (minimal API) | file I/O | `backend/src/Taza.Api/Endpoints/FilesEndpoints.cs` | exact |
| `backend/src/Taza.Api/Program.cs` (mod) | config | bootstrap | `backend/src/Taza.Api/Program.cs` | exact |
| `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs` (new) | test | unit | `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineDesignTests.cs` | exact |
| `backend/tests/Taza.Application.Tests/Features/Tickets/*Tests.cs` (new) | test | unit | `backend/tests/Taza.Application.Tests/Features/Materials/MaterialAllocatorTests.cs` & `MaterialEditTests.cs` | exact |
| `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` (mod) | test helper | in-memory repo | `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` | exact |
| `frontend/src/api/tickets.ts` (new) | client API | request-response | `frontend/src/api/materials.ts` | exact |
| `frontend/src/pages/floor/index.tsx` (mod from stub) | page (component) | CRUD / cards | `frontend/src/pages/design-queue/index.tsx` | exact |
| `frontend/src/components/OrderSamplesPanel.tsx` (new) | component | CRUD / modal | `frontend/src/components/OrderMaterialsTab.tsx` | exact |
| `frontend/src/components/AllowedActions.tsx` (mod) | component | modal actions | `frontend/src/components/AllowedActions.tsx` | exact |
| `frontend/src/pages/orders/show.tsx` (mod) | page | detail view | `frontend/src/pages/orders/show.tsx` | exact |
| `frontend/src/App.tsx` (ref/verified) | router | SPA config | `frontend/src/App.tsx` | exact (`/floor` already routed) |
| `frontend/e2e/tests/p07-samples.spec.ts` (new) | test (E2E) | 4-viewport E2E | `frontend/e2e/tests/p06-materials.spec.ts` | exact |

---

## Pattern Assignments

### 1. Domain Entities, Enums & State Machine

**Analogs:**
- `backend/src/Taza.Domain/Orders/MaterialRequirement.cs` (lines 1-90)
- `backend/src/Taza.Domain/Orders/Order.cs` (lines 191-383)
- `backend/src/Taza.Domain/Orders/OrderEnums.cs` (lines 58-96)
- `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` (lines 6-145, 257-383, 423-462)
- `backend/src/Taza.Domain/Orders/Proof.cs` (lines 1-50)
- `backend/src/Taza.Domain/Orders/ApprovalLog.cs` (lines 1-75)

**Key conventions to copy:**
- Use private parameterless constructor for EF Core, `private set` properties, `Guid.CreateVersion7()` for IDs, and `Result<T>` / `Result` factory methods returning `DomainError`.
- `OrderStateMachine.Transitions` (lines 423-462) **already declares** the exact metadata for:
  - `auto-start-sample`: `DesignApproved -> SampleInProduction`, `IsSystemAction: true`
  - `skip-sample`: `DesignApproved -> SampleApproved`, `Roles(Role.SecondManager)`
  - `mark-sample-ready`: `SampleInProduction -> SampleReady`, `Roles(SecondManager, PrintLead, PrintOperator, GarmentLead, GarmentOperator)`
  - `mark-sample-presented`: `SampleReady -> AwaitingSampleApproval`, `Roles(FirstManager, SecondManager)`
  - `log-sample-decision`: `AwaitingSampleApproval -> SampleApproved`, `Roles(FirstManager, SecondManager)`
- Extend `OrderActionContext` (lines 6-19) with optional defaulted fields for sample scope/lineIds/photoIds/ticket/rejectOutcome as needed so existing call sites continue compiling cleanly.
- Add domain events inheriting `OrderDomainEvent` (`SampleTicketCreatedEvent`, `SampleWaivedEvent`, `SampleReadyEvent`) — follow `OrderStatusChangedEvent` (`OrderStateMachine.cs` lines 29-35). Note: `OrderStateMachine.Apply` currently returns only `[new OrderStatusChangedEvent(...)]` (lines 133-144); return additional domain events emitted by the active rule or have handlers persist tickets/notifications cleanly in the same transaction.
- `ApprovalLog` already has `ApprovalGate.Sample` (`OrderEnums.cs` line 77) and `ApprovalLog.CreateDecision(...)` (`ApprovalLog.cs` lines 52-74).
- `Order.Update(...)` (`Order.cs` line 156): P07 T07-02 asks that the `sampleRequired` toggle be editable until `DesignApproved` (currently full order edit is locked outside `PendingReview`).

**Error codes already established (`ProblemDetailsMapper.cs` lines 59-79):**
- `VALIDATION_FAILED` or any code ending in `_REQUIRED` → **HTTP 400**
  - Reuse: `ORDER_REASON_REQUIRED`, `ORDER_NOTES_REQUIRED`
  - Add: `ORDER_SAMPLE_PHOTO_REQUIRED` (automatically maps to **400**)
- `AUTH_FORBIDDEN`, `ORDER_NOT_ASSIGNED` → **HTTP 403**
- `NOT_FOUND`, `USER_NOT_FOUND` → **HTTP 404**
- `CONCURRENCY_CONFLICT`, or any code starting with `ORDER_` / `STOCK_` / `PAYMENT_` (not ending in `_REQUIRED`) → **HTTP 409**
  - Reuse: `ORDER_INVALID_TRANSITION`, `ORDER_LOCKED`

---

### 2. Application Handlers, Locking & Material Issuance

**Analogs:**
- `backend/src/Taza.Application/Features/Materials/MaterialHandlers.cs` (lines 11-245)
- `backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs` (lines 157-244, 336-398)
- `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` (lines 80-193, 877-973)
- `backend/src/Taza.Application/Features/Files/FileHandlers.cs` (lines 19-45, 47-173)
- `backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs` (lines 5-22)

**Key conventions to copy:**
- Primary constructor DI on handler classes; explicit `currentUser.HasPermission(...)` + `currentUser.UserId is not { } actorId` check at top of `HandleAsync`.
- Wrap mutations in `unitOfWork.WithTransactionAsync(async ct => { ... await unitOfWork.SaveChangesAsync(ct); ... }, cancellationToken)`.
- Catch `ConcurrencyConflictException` and return `OrderErrors.ConcurrencyConflict`.
- **Material issuance pattern (`MaterialAllocator.cs` lines 157-198):**
  - Collect distinct `(ItemId, LocationId)` keys and call `stock.LockOrCreateItemLocationAsync` **strictly in ascending `(ItemId, LocationId)` order** to prevent deadlocks.
  - Post ledger entries via `StockLedger.Post(itemLoc, new StockPostRequest(...))`, call `stock.AddMovementAsync(...)`, and persist low-stock alerts via `StockAlertNotifier.PersistAlertAsync(...)`.
  - For P07 `mark-sample-ready`: issue only `Source == MaterialSource.Taza && Stage == MaterialStage.Sample` lines matching that ticket's `OrderLineId` (and whole-order `OrderLineId == null` Sample-stage lines when the order reaches `SampleReady`).
- **Notifications (`INotificationRepository.cs`):**
  - Use `notifications.GetManagerRecipientIdsAsync(ct)` for manager notifications (e.g., `"Sample ready"`).
  - Use `notifications.AddRangeAsync(records, ct)` with `Notification.Create(userId, type, title, body, entityType: "order", entityId: order.Id, createdAt: now)` (copy `MaterialAllocator.cs` lines 400-431).
- **File upload & authorization (`FileHandlers.cs` lines 19-45):**
  - **Important:** `FileAuthorization.CanUpload` currently allows only `OrdersCreate`, `OrdersUploadProof`, `OrdersLogDecision`, `StockRequestDamage`. Extend it for floor roles (`TicketsUpdateOwn` / `TicketsComplete`) so `printop`, `garmentop`, `printlead`, `garmentlead` can upload sample photos via `POST /api/files`.
  - `FileAuthorization.CanAccess` allows `Permissions.OrdersView` for order-attached files (`file.OrderId != null`). Attach sample photo `fileId`s to `order.Id` via `OrderHandlerSupport.AttachOrderFilesAsync(...)` (`OrderHandlers.cs` lines 43-78).
  - Thumbnails are served at `GET /api/files/{id}/thumbnail` (`FilesEndpoints.cs` lines 31-35, 75-88).

---

### 3. Infrastructure: EF Core, Migrations & Seeds

**Analogs:**
- `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` (lines 17-490)
- `backend/src/Taza.Infrastructure/Persistence/Migrations/20261220115205_P06_MaterialsAllocation.cs` (lines 1-107)
- `backend/src/Taza.Infrastructure/Persistence/Repositories/MaterialRepository.cs` (lines 1-72)
- `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` (lines 46-60, 200-288)

**Key conventions to copy:**
- All tables/columns use **snake_case** (`UseSnakeCaseNamingConvention()`), `Id.ValueGeneratedNever()` (UUIDv7 from domain), enums stored as `.HasConversion<string>().HasMaxLength(32)`, `List<Guid>` serialized to `jsonb` with `ValueComparer<List<Guid>>` (`guidListComparer` in `TazaDbContext.cs` lines 186-189, 309-317).
- `Decimal` quantities use `.HasPrecision(14, 3)`.
- Register new `DbSet<ProductionTicket> ProductionTickets` (and `TicketAssignment` / join or jsonb list as designed) and register `ITicketRepository` → `TicketRepository` in `DependencyInjection`.
- Follow `MasterDataSeedService.SeedScenarioAsync` (`lines 46-60`) for new P07 seed scenarios:
  - `order-design-approved-printing`
  - `order-design-approved-garment`
  - `order-design-approved-mixed` (Print "Banner" 2 pcs + Garment "T-shirt" 100 pcs)
  - Reuse `CreateSampleProofJpeg()` + `fileStore.PutAsync` + `thumbnailGenerator.GenerateThumbnailAsync` (`lines 215-258`) so seeded tickets have real approved proof thumbnails.
  - Note: run `order.Apply("log-design-decision", ...)` with `ClientDecision.Approved` so the seed exercises the exact same auto-ticket creation path (or creates matching tickets consistently).

---

### 4. API Endpoints & JSON Serialization

**Analogs:**
- `backend/src/Taza.Api/Endpoints/MaterialsEndpoints.cs` (lines 8-103)
- `backend/src/Taza.Api/Endpoints/DesignQueueEndpoints.cs` (lines 7-51)
- `backend/src/Taza.Api/Endpoints/FilesEndpoints.cs` (lines 8-89)
- `backend/src/Taza.Api/Program.cs` (lines 71-81)

**CRITICAL serialization rules (`Program.cs` lines 71-81):**
```csharp
options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
options.SerializerOptions.RespectRequiredConstructorParameters = true;
options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
```
- **Every request record property MUST have a default value** (e.g., `string? Reason = null`, `IReadOnlyList<Guid>? UserIds = null`, `MaterialSource Source = MaterialSource.Taza`) because `RespectRequiredConstructorParameters = true` causes omitted optional JSON properties to fail with HTTP 400!
- Enums serialize/deserialize as **camelCase strings** (`sample`, `inProgress`, `paused`, `queued`, `approved`, `changesRequested`, `rejected`).
- Map results with: `result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);`
- Ticket DTOs must **never** include any money/price fields (`unitPrice`, `lineTotal`, `subtotal`, `discount`, `totalAmount`, `standardCost`). Add a dedicated unit test (`UT-07-16`) asserting serialized JSON has no money keys.
- Existing `Permissions` constants already defined (`Permissions.cs` lines 17, 23-27):
  - `Permissions.OrdersSkipSample` (`"orders.skip-sample"`)
  - `Permissions.TicketsViewOwn` (`"tickets.view-own"`)
  - `Permissions.TicketsAssign` (`"tickets.assign"`)
  - `Permissions.TicketsUpdateOwn` (`"tickets.update-own"`)
  - `Permissions.TicketsReportOutput` (`"tickets.report-output"`)
  - `Permissions.TicketsComplete` (`"tickets.complete"`)

---

### 5. Backend Unit Tests

**Analogs:**
- `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineDesignTests.cs` (`[Trait("Phase", "P04")]`)
- `backend/tests/Taza.Application.Tests/Features/Materials/MaterialAllocatorTests.cs` (`[Trait("Phase", "P06")]`, lines 1-90)
- `backend/tests/Taza.Application.Tests/Features/Materials/MaterialEditTests.cs`
- `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs`

**Key conventions to copy:**
- Tag every P07 test class with `[Trait("Phase", "P07")]`.
- Comment the test ID (`// UT-07-01`) inside each `[Fact]`.
- Use `Shouldly` assertions (`ShouldBe`, `ShouldBeTrue`, `ShouldContain`).
- Use fixed `DateTimeOffset Now` and `FakeTimeProvider`.
- Add `FakeTicketRepository` in `Fakes.cs` mirroring `FakeMaterialRepository`.

---

### 6. Frontend API, Floor Queue, Manager UI & E2E

**Analogs:**
- `frontend/src/api/materials.ts` (lines 1-116) — `authenticatedFetch` + `readProblem` wrapper
- `frontend/src/pages/design-queue/index.tsx` (lines 13-234) — queue page using `<ResponsiveList>` + `Tabs` + `DualDate`
- `frontend/src/components/OrderMaterialsTab.tsx` (lines 139-160+) — order tab with `useMediaQuery('(min-width: 992px)')` and `<Modal>` dialogs
- `frontend/src/components/AllowedActions.tsx` (lines 43-120+) — action button + modal/drawer pattern for order transitions
- `frontend/src/pages/orders/show.tsx` (lines 66-120+) — `useOne<OrderDetail>` + `Steps` + `Tabs` + `Timeline`
- `frontend/src/App.tsx` (lines 41, 117-119) — `/floor` route and `floor` resource are **already wired**!
- `frontend/e2e/tests/p06-materials.spec.ts` (lines 1-100) — `apiAs`, `loginAs`, `resetDb`, `seed`, `expectNoHorizontalScroll`, `selectDropdownOption`

**Responsive & UX conventions:**
- Use `useMediaQuery('(min-width: 992px)')` (`OrderMaterialsTab.tsx` line 143) for desktop table vs mobile card layouts.
- Prefer Ant Design `<Modal>` (over bottom `<Drawer>`) for phone forms such as pause-reason, assign-workers, and sample-decision dialogs so small viewports (`360x640`) avoid keyboard clipping and horizontal scroll.
- Keep floor touch buttons `size="large"` / `>= 44px` height, one card per row on mobile/small.
- Photo input for sample-ready must use `<input type="file" accept="image/*" capture="environment" data-testid="sample-photo-input" />`.
- Never hard-code UI strings; add parity keys to both `en` and `am` i18n bundles.

**Required `data-testid` attributes (from `P07-samples-and-gate2.md` line 64):**
`floor-queue`, `ticket-card`, `ticket-assign`, `ticket-start`, `ticket-pause`, `pause-reason`, `ticket-mark-ready`, `sample-photo-input`, `sample-photos`, `sample-revisions`, `decision-scope` (plus action buttons `action-mark-sample-presented`, `action-skip-sample`, `action-log-sample-decision` following `AllowedActions.tsx` convention).

---

## Shared Patterns

### Error Handling & ProblemDetails
**Source:** `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs`
**Apply to:** All handlers and minimal API endpoints.
- Return `Result.Failure(new DomainError("CODE", "Message"))` from domain/application.
- Map to HTTP `application/problem+json` via `ProblemDetailsMapper.ToResult(result.Error!)`.

### Price Redaction & Floor Role Isolation
**Source:** `backend/src/Taza.Api/Program.cs` (`PriceFieldJsonTypeInfoModifier`) + dedicated redacted `TicketDto`
**Apply to:** `GET /api/tickets`, `GET /api/tickets/{id}`, and `/floor` UI.
- Ticket DTOs physically omit all money fields (defense in depth alongside `[PriceField]`).
- Floor roles (`PrintLead`, `PrintOperator`, `GarmentLead`, `GarmentOperator`) can only query/view tickets matching their own floor (`2` or `6`).

### Optimistic Concurrency & Deadlock-Free Locking
**Source:** `OrderHandlers.cs` (lines 160-181), `MaterialAllocator.cs` (lines 157-162)
**Apply to:** All order transition handlers and sample material issuance.
- Check `rowVersion` if provided; catch `ConcurrencyConflictException` → `CONCURRENCY_CONFLICT`.
- Lock `ItemLocation` rows in ascending `(ItemId, LocationId)` order before posting `StockMovement`s.

---

## No Analog Found

| File / Feature | Role | Data Flow | Reason |
|----------------|------|-----------|--------|
| `ProductionTicket` aggregate | model | state-machine | First production ticket entity in repo; model after `MaterialRequirement.cs` + `Order.cs` patterns |
| Camera capture upload (`capture="environment"`) | component | file I/O | First mobile camera capture input in frontend; pair with existing `POST /api/files` |

## Metadata

**Analog search scope:** `backend/src/Taza.{Domain,Application,Infrastructure,Api}`, `backend/tests/Taza.{Domain,Application}.Tests`, `frontend/src`, `frontend/e2e/tests`
**Graphify queries run:** 3 (`OrderStateMachine DesignProof Sample MaterialRequirement IFileStore`, `DesignHandlers MaterialHandlers DesignEndpoints MaterialsEndpoints FilesEndpoints`, `OrderMaterialsTab design-queue p04-design p06-materials`)
**Pattern extraction date:** 2026-12-21
