# Phase 4: P03 - Order Intake & State Machine Core - Pattern Map

**Mapped:** 2026-12-18
**Files analyzed:** 34 new/modified files (Backend Domain, Application, Infrastructure, API, Unit Tests, Frontend, E2E)
**Analogs found:** 31 / 34 (3 new pattern types noted under No Analog Found)

---

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|---|---|---|---|---|
| `backend/src/Taza.Domain/Orders/Order.cs` | model (aggregate root) | CRUD + state-machine | `backend/src/Taza.Domain/Clients/Client.cs` | exact |
| `backend/src/Taza.Domain/Orders/OrderLine.cs` | model (child entity) | CRUD | `backend/src/Taza.Domain/Inventory/ItemLocation.cs` | exact |
| `backend/src/Taza.Domain/Orders/OrderStatusHistory.cs` | model (child entity) | append-only | `backend/src/Taza.Domain/Inventory/ItemLocation.cs` | role-match |
| `backend/src/Taza.Domain/Orders/OrderEnums.cs` | model (enums) | — | `backend/src/Taza.Domain/Orders/OrderStatus.cs` | exact |
| `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` | utility/engine (modify) | transform | `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` | exact |
| `backend/src/Taza.Application/Features/Orders/IOrderRepository.cs` | repository interface | CRUD | `backend/src/Taza.Application/Features/Items/IItemRepository.cs` | exact |
| `backend/src/Taza.Application/Features/Orders/IOrderNumberGenerator.cs` | service interface | request-response | _None_ | no-analog |
| `backend/src/Taza.Application/Features/Orders/OrderCommands.cs` | command/query DTOs | request-response | `backend/src/Taza.Application/Features/Clients/ClientCommands.cs` | exact |
| `backend/src/Taza.Application/Features/Orders/OrderDtos.cs` | output DTOs | request-response | `backend/src/Taza.Application/Features/Clients/ClientDtos.cs`, `ItemDtos.cs` | exact |
| `backend/src/Taza.Application/Features/Orders/OrderValidators.cs` | validator | transform | `backend/src/Taza.Application/Features/Clients/ClientValidators.cs` | exact |
| `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` | service/handler | CRUD + state-machine | `backend/src/Taza.Application/Features/Clients/ClientHandlers.cs`, `ItemHandlers.cs` | exact |
| `backend/src/Taza.Application/DependencyInjection.cs` | config (modify) | — | `backend/src/Taza.Application/DependencyInjection.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | config/ORM (modify) | CRUD | `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs` | repository | CRUD | `backend/src/Taza.Infrastructure/Persistence/Repositories/ItemRepository.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/OrderNumberGenerator.cs` | service (SQL seq) | request-response | _None_ | no-analog |
| `backend/src/Taza.Infrastructure/Persistence/Migrations/*_P03_OrdersIntake.cs` | migration | — | `backend/src/Taza.Infrastructure/Persistence/Migrations/20261217185014_P02_MasterData.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | seed service (modify) | CRUD | `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | exact |
| `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | seed/reset (modify) | batch | `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | exact |
| `backend/src/Taza.Infrastructure/DependencyInjection.cs` | config (modify) | — | `backend/src/Taza.Infrastructure/DependencyInjection.cs` | exact |
| `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | controller/endpoint | request-response | `backend/src/Taza.Api/Endpoints/ClientsEndpoints.cs`, `ItemsEndpoints.cs` | exact |
| `backend/src/Taza.Api/Program.cs` | config (modify) | — | `backend/src/Taza.Api/Program.cs` | exact |
| `backend/tests/Taza.Domain.Tests/Orders/*.cs` | test | — | `backend/tests/Taza.Domain.Tests/Common/ResultTests.cs` | exact |
| `backend/tests/Taza.Application.Tests/Features/Orders/*.cs` | test | — | `CreateClientValidatorTests.cs`, `PriceFieldSerializationTests.cs`, `ClientsHandlersTests.cs` | exact |
| `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` | test support (modify) | — | `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` | exact |
| `frontend/src/api/contracts.ts` | types (modify) | — | `frontend/src/api/contracts.ts` | exact |
| `frontend/src/api/orders.ts` | API client | request-response | `frontend/src/api/clients.ts`, `frontend/src/api/items.ts` | exact |
| `frontend/src/providers/dataProvider.ts` | provider (modify) | CRUD | `frontend/src/providers/dataProvider.ts` | exact |
| `frontend/src/components/StatusBadge.tsx` | component | transform | `frontend/src/components/Money.tsx` | role-match |
| `frontend/src/components/AllowedActions.tsx` | component | event-driven | _None_ (uses `ClientDrawer.tsx` error handling) | no-analog |
| `frontend/src/pages/orders/index.tsx` | component (page) | CRUD | `frontend/src/pages/clients/index.tsx` | exact |
| `frontend/src/pages/orders/create.tsx` / `edit.tsx` | component (page) | CRUD | `frontend/src/pages/clients/ClientDrawer.tsx` | role-match |
| `frontend/src/pages/orders/show.tsx` | component (page) | request-response | `frontend/src/pages/clients/show.tsx`, `items/show.tsx` | exact |
| `frontend/src/App.tsx` | route/config (modify) | — | `frontend/src/App.tsx` | exact |
| `frontend/src/index.css` | style (modify) | — | `frontend/src/index.css` | exact |
| `frontend/src/providers/locales/en.json` & `am.json` | i18n (modify) | — | `frontend/src/providers/locales/en.json`, `am.json` | exact |
| `frontend/e2e/tests/p03-orders.spec.ts` | E2E test | — | `frontend/e2e/tests/p02-master-data.spec.ts` | exact |

---

## Pattern Assignments

### 1. Backend Domain (`backend/src/Taza.Domain/Orders/`)

#### `Order.cs`, `OrderLine.cs`, `OrderStatusHistory.cs`
**Analogs:** `backend/src/Taza.Domain/Clients/Client.cs`, `backend/src/Taza.Domain/Inventory/Item.cs`

- **Private parameterless constructor** for EF Core (`private Order() {}`) with `private set` properties and `public Guid Id { get; private set; }` initialized with `Guid.CreateVersion7()` (`Client.cs` lines 7–59).
- **`Result` / `Result<T>` factory and mutation pattern** (`Client.cs` lines 41–140, `Item.cs` lines 29–108): never throw exceptions for business rules; return `Result.Failure<Order>(new DomainError(...))` or `Result.Success(order)`.
- **Child collections** (`Item.cs` line 27): `public List<OrderLine> Lines { get; private set; } = [];` and `public List<OrderStatusHistory> History { get; private set; } = [];`.
- **String normalization helper** (`Client.cs` lines 142–143): `NormalizeOptional(string? value)`.
- **Time-zone aware "today"**: use `timeProvider.GetAddisAbabaToday()` from `backend/src/Taza.Domain/Common/TimeProviderExtensions.cs` lines 8–16 for `isOverdue` and deadline validation.
- **Money & quantity rounding**: use `Math.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero)` per P03 T03-04 (`decimal(14,2)` for money, `decimal(14,3)` for quantities).

#### `OrderEnums.cs` & `OrderStateMachine.cs`
**Analogs:** `backend/src/Taza.Domain/Orders/OrderStatus.cs`, `backend/src/Taza.Domain/Orders/OrderStateMachine.cs`

- Keep `OrderStatus` enum values exact (lines 3–20 of `OrderStatus.cs`).
- Add `OrderCategory`, `OrderLineKind`, `MaterialStatus`, `PaymentTerms`, `DepositGate`, `PaymentStatus`, `OrderPriority` in `Taza.Domain.Orders` matching `docs/02-backend-guide.md` §2.
- **Preserve `OrderStateMachine.Transitions`** (`OrderStateMachine.cs` lines 26–164): `OrderStateMachineConsistencyTests` (`backend/tests/Taza.Application.Tests/Common/Auth/OrderStateMachineConsistencyTests.cs`) asserts that every non-system entry in `OrderStateMachine.Transitions` matches `PermissionMatrix.RolesWith(permission)`. Do **not** break `OrderTransitionMetadata` or `Transitions` keys; add `Apply(...)` and `Actions(...)` methods alongside `Transitions`.
- **Error codes returned by `Order.Apply`**:
  - Unknown `(Status, Action)` pair (or action on `Cancelled`/`DeliveredAndClosed`, or `resume` when not `OnHold`) → `ORDER_INVALID_TRANSITION` (409)
  - Role not in `AllowedRoles` → `AUTH_FORBIDDEN` (403)
  - `hold` / `cancel` without non-whitespace `reason` → `ORDER_REASON_REQUIRED` (400)
  - Edit attempted when `Status != OrderStatus.PendingReview` → `ORDER_LOCKED` (409)

---

### 2. Backend Application (`backend/src/Taza.Application/Features/Orders/`)

#### `OrderCommands.cs`
**Analog:** `backend/src/Taza.Application/Features/Clients/ClientCommands.cs` (lines 5–43)

- `public sealed record` types for every command and query:
  - `CreateOrderCommand(...)`, `UpdateOrderCommand(Guid Id, ..., uint RowVersion)` (or `byte[]` / `int` matching chosen concurrency token), `ListOrdersQuery(OrderStatus? Status, OrderCategory? Category, Guid? ClientId, bool? Overdue, string? Query, int Page = 1, int PageSize = 20)`, `GetOrderQuery(Guid Id)`, `HoldOrderCommand(Guid Id, string? Reason)`, `ResumeOrderCommand(Guid Id)`, `CancelOrderCommand(Guid Id, string? Reason)`, `DuplicateOrderCommand(Guid Id)`.

#### `OrderDtos.cs`
**Analogs:** `backend/src/Taza.Application/Features/Clients/ClientDtos.cs` (lines 6–75), `backend/src/Taza.Application/Features/Items/ItemDtos.cs` (lines 42–67)

- Use `sealed record` with `static From(...)` factory methods.
- **Price redaction via `[property: PriceField]`** (`ClientDtos.cs` line 17, `ItemDtos.cs` line 49):
  ```csharp
  public sealed record OrderLineDto(
      Guid Id,
      int LineNo,
      OrderLineKind Kind,
      string Description,
      decimal Quantity,
      string Unit,
      IReadOnlyDictionary<string, decimal>? SizeBreakdown,
      [property: PriceField] decimal UnitPrice,
      [property: PriceField] decimal LineTotal);
  ```
  Apply `[property: PriceField]` to `UnitPrice`, `LineTotal`, `Subtotal`, `Discount`, and `TotalAmount`. Do **not** manually branch on `prices.view` in the mapper — `PriceFieldJsonTypeInfoModifier` (`backend/src/Taza.Api/Serialization/PriceFieldJsonTypeInfoModifier.cs` lines 11–34) omits those JSON properties at serialization time when `!currentUser.HasPermission(Permissions.PricesView)`, and `PriceFieldOpenApiSchemaTransformer` marks them optional in `/openapi/v1.json`.
- Expose `AllowedActions` (`IReadOnlyList<string>`) and `BlockedActions` (`IReadOnlyList<BlockedActionDto>` where `BlockedActionDto(string Action, string Code)`) on `OrderDetailDto` (computed from `OrderStateMachine.Actions(order, currentUser.Role, currentUser.UserId)`).

#### `OrderValidators.cs`
**Analog:** `backend/src/Taza.Application/Features/Clients/ClientValidators.cs` (lines 6–52)

- Inherit `AbstractValidator<TCommand>`.
- Notice `ClientValidators.cs` uses parameterless validators instantiated as `private static readonly ...Validator Validator = new();` in handlers, OR inject `TimeProvider` via constructor (and `AddValidatorsFromAssembly` in `DependencyInjection.cs` already registers validators in DI). For `CreateOrderValidator` / `UpdateOrderValidator`, injecting `TimeProvider` allows deterministic `UT-03-07` (`Deadline_InPast_Fails` with `FakeTimeProvider`) via `timeProvider.GetAddisAbabaToday()`.
- Convert validation failures using `ValidationErrors.From(validation)` (`backend/src/Taza.Application/Common/Behaviors/ValidationErrors.cs` lines 9–17), which camel-cases property names and returns `DomainError("VALIDATION_FAILED", ...)`.

#### `OrderHandlers.cs` & `DependencyInjection.cs`
**Analogs:** `backend/src/Taza.Application/Features/Clients/ClientHandlers.cs` (lines 9–183), `backend/src/Taza.Application/Features/Items/ItemHandlers.cs` (lines 9–253), `backend/src/Taza.Application/DependencyInjection.cs` (lines 14–43)

- Primary-constructor classes with `internal static class OrderErrors` (`Forbidden`, `NotFound`, `ConcurrencyConflict`).
- Every handler follows the exact 4-step pipeline (`ClientHandlers.cs` lines 26–68):
  1. Permission check: `if (!currentUser.HasPermission(Permissions.OrdersCreate)) return Result.Failure<...>(OrderErrors.Forbidden);` (For `hold`/`resume`: `Permissions.OrdersHold`; for `cancel`: `Permissions.OrdersCancel`; for `list`/`get`: `Permissions.OrdersView`).
  2. FluentValidation check: `ValidationErrors.From(validation)`.
  3. Domain logic returning `Result` / `Result<T>`.
  4. Persistence inside `await unitOfWork.WithTransactionAsync(async ct => { ... await unitOfWork.SaveChangesAsync(ct); return Result.Success(...); }, cancellationToken)`.
- Register every new handler in `backend/src/Taza.Application/DependencyInjection.cs` via `services.AddScoped<...Handler>();`.

---

### 3. Backend Infrastructure (`backend/src/Taza.Infrastructure/`)

#### `Persistence/TazaDbContext.cs`
**Analog:** `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` (lines 69–145)

- Add `DbSet<Order> Orders => Set<Order>();`, `DbSet<OrderLine> OrderLines => Set<OrderLine>();`, `DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();`.
- Follow exact entity configuration conventions:
  - Explicit snake_case table name: `.ToTable("orders")`, `.ToTable("order_lines")`, `.ToTable("order_status_histories")`.
  - Primary keys: `x.HasKey(e => e.Id); x.Property(e => e.Id).ValueGeneratedNever();` (because IDs use `Guid.CreateVersion7()`).
  - Enums stored as strings: `.HasConversion<string>().HasMaxLength(32).IsRequired()`.
  - Money: `.HasPrecision(14, 2)`; Quantities: `.HasPrecision(14, 3)`.
  - JSONB columns (for `Order.Specifications` and `OrderLine.SizeBreakdown`): `.HasColumnType("jsonb")` (note: configure `ValueComparer` / serialization or `Npgsql` JSONB mapping carefully so EF Core change tracking detects updates!).
  - Concurrency token (`Order.RowVersion`): use PostgreSQL `xmin` (`builder.Property(x => x.RowVersion).IsRowVersion()`) or explicit `uint`/`int` concurrency token with `DbUpdateConcurrencyException` mapped in `OrderRepository`/`IUnitOfWork` or `ProblemDetailsMapper` to `CONCURRENCY_CONFLICT`.
  - Foreign keys: `Order -> Client` with `DeleteBehavior.Restrict`; `Order -> OrderLine` and `Order -> OrderStatusHistory` with `DeleteBehavior.Cascade`.

#### `Persistence/Repositories/OrderRepository.cs`
**Analogs:** `backend/src/Taza.Infrastructure/Persistence/Repositories/ItemRepository.cs` (lines 7–84), `ClientRepository.cs` (lines 7–93)

- `internal sealed class OrderRepository(TazaDbContext db) : IOrderRepository`
- `FindByIdAsync`: `.Include(x => x.Lines).Include(x => x.History).SingleOrDefaultAsync(...)` (plus `.AsSplitQuery()` if needed to avoid Cartesian explosion).
- `ListAsync`: `.AsNoTracking()`, escape `LIKE`/`ILike` wildcards (`\`, `%`, `_`) exactly like `ClientRepository.cs` lines 24–35, filter by `status`, `category`, `clientId`, `overdue` (`deadline < today && status != DeliveredAndClosed && status != Cancelled`), order deterministically (e.g. `OrderBy(x => x.Deadline).ThenBy(x => x.OrderNo)`), `.Skip((page - 1) * pageSize).Take(pageSize)`.

#### `Persistence/Migrations/*_P03_OrdersIntake.cs`
**Analog:** `backend/src/Taza.Infrastructure/Persistence/Migrations/20261217185014_P02_MasterData.cs`

- Generated via `dotnet ef migrations add P03_OrdersIntake` with `UseSnakeCaseNamingConvention()` active (see `DesignTimeDbContextFactory.cs`).

#### `Persistence/MasterDataSeedService.cs` & `Auth/IdentitySeedService.cs`
**Analogs:** `MasterDataSeedService.cs` (lines 34–102), `IdentitySeedService.cs` (lines 51–66)

- In `MasterDataSeedService.SeedScenarioAsync`: add `"order-pending-printing"` case returning `{ clientId, orderId, orderNo }`, creating `client-basic` (idempotently via `SeedClientBasicAsync`) + order with Print line `"A4 flyer"` `1000` `sheet` × `12.50m`, `PaymentTerms.OnDelivery`, generated `OrderNo` via `IOrderNumberGenerator` (or inject `IOrderNumberGenerator` into `MasterDataSeedService`).
- **CRITICAL (`IdentitySeedService.ResetAsync`, lines 54–59):** update the `TRUNCATE TABLE ... RESTART IDENTITY;` SQL statement to include `order_status_histories, order_lines, orders` (and drop/restart any `order_no_seq_*` sequences or let `RESTART IDENTITY` / `ResetAsync` reset them so tests get deterministic `TZ-2026-00001`).

#### `DependencyInjection.cs`
**Analog:** `backend/src/Taza.Infrastructure/DependencyInjection.cs` (lines 57–66)

- Register `services.AddScoped<IOrderRepository, OrderRepository>();` and `services.AddScoped<IOrderNumberGenerator, OrderNumberGenerator>();`.

---

### 4. Backend API (`backend/src/Taza.Api/`)

#### `Endpoints/OrdersEndpoints.cs` & `Program.cs`
**Analogs:** `backend/src/Taza.Api/Endpoints/ClientsEndpoints.cs` (lines 9–124), `ItemsEndpoints.cs` (lines 8–134), `Program.cs` (lines 146–155)

- Static extension class `OrdersEndpoints` with `MapOrdersEndpoints(this IEndpointRouteBuilder endpoints)`.
- Route group `var group = endpoints.MapGroup("/api/orders");`.
- Every endpoint specifies `.RequireAuthorization(Permissions.Orders...)`, `.WithName(...)`, `.Produces<...>()` / `.ProducesProblem(...)` so `Microsoft.AspNetCore.OpenApi` emits complete schemas to `/openapi/v1.json`.
- Endpoints for P03:
  - `GET /api/orders` (`Permissions.OrdersView`, query params: `status`, `category`, `clientId`, `overdue`, `q`, `page`, `pageSize`)
  - `GET /api/orders/{id:guid}` (`Permissions.OrdersView`)
  - `POST /api/orders` (`Permissions.OrdersCreate`, returns `Results.Created($"/api/orders/{result.Value.Id}", result.Value)`)
  - `PATCH /api/orders/{id:guid}` (`Permissions.OrdersCreate`, uses separate `UpdateOrderRequest` record mapped to `UpdateOrderCommand(id, ...)` — see `ClientsEndpoints.cs` lines 79–123)
  - `POST /api/orders/{id:guid}/actions/hold` (`Permissions.OrdersHold`)
  - `POST /api/orders/{id:guid}/actions/resume` (`Permissions.OrdersHold`)
  - `POST /api/orders/{id:guid}/actions/cancel` (`Permissions.OrdersCancel`)
  - `POST /api/orders/{id:guid}/duplicate` (`Permissions.OrdersCreate`)
- Handler returns `Result<T>`; endpoint maps `result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!)`.
- Register `app.MapOrdersEndpoints();` in `Program.cs` alongside `MapClientsEndpoints()` and `MapItemsEndpoints()`.

---

### 5. Backend Tests (`backend/tests/`)

#### Unit Tests & Fakes
**Analogs:**
- `backend/tests/Taza.Domain.Tests/Common/ResultTests.cs` (lines 6–29) — `[Trait("Phase", "P03")]`, `Shouldly` assertions, `// UT-03-XX` comment per test.
- `backend/tests/Taza.Application.Tests/Features/Clients/CreateClientValidatorTests.cs` (lines 8–71) — `ValidationErrors.From(result)`, checking `error.Code.ShouldBe("VALIDATION_FAILED")` and `error.Errors.ShouldContainKey(...)`.
- `backend/tests/Taza.Application.Tests/Common/Auth/PriceFieldSerializationTests.cs` (lines 13–136) — testing `[PriceField]` JSON omission by serializing with `PriceFieldJsonTypeInfoModifier` and `TestCurrentUser.For(Role.Designer)` vs `Role.Accountant`.
- `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` (lines 13–44, 250–264, 283–405) — add `FakeOrderRepository` and `FakeOrderNumberGenerator` (with configurable sequence counter for `UT-03-20`) matching `FakeClientRepository` / `FakeUnitOfWork`. Use `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`) for `UT-03-07`, `UT-03-23`, `UT-03-24`.

---

### 6. Frontend (`frontend/src/` & `frontend/e2e/`)

#### `api/contracts.ts`, `api/orders.ts`, `providers/dataProvider.ts`
**Analogs:** `frontend/src/api/contracts.ts` (lines 28–145), `frontend/src/api/clients.ts` (lines 13–51), `frontend/src/providers/dataProvider.ts` (lines 40–97)

- `api/orders.ts`: uses the exact local `request(path, method, body)` helper wrapping `authenticatedFetch` + `readProblem(response)` (`clients.ts` lines 13–22). Export `listOrders`, `getOrder`, `createOrder`, `updateOrder`, `runOrderAction(id, action, body)`, `duplicateOrder(id)`.
- `api/contracts.ts`: define `OrderStatus`, `OrderCategory`, `OrderLineKind`, `PaymentTerms`, `DepositGate`, `OrderPriority`, `Order`, `OrderDetail`, `OrderLine`, `OrderStatusHistory`, `BlockedAction`, `CreateOrder`, `UpdateOrder`, `OrdersPage`. Make money fields optional (`unitPrice?: number; lineTotal?: number; subtotal?: number; discount?: number; totalAmount?: number;`) to match `PriceFieldOpenApiSchemaTransformer`.
- `providers/dataProvider.ts`: extend `buildListParams` allowed fields for `'orders'` (`['status', 'category', 'clientId', 'overdue', 'q']`), and add `'orders'` branches to `getList`, `getOne`, `create`, `update`.

#### `pages/orders/index.tsx` (List + Board)
**Analog:** `frontend/src/pages/clients/index.tsx` (lines 20–186)

- Top header `.page-title.users-page-heading` with `<Typography.Title level={1}>` and desktop `orders-create` button (`Link` to `/orders/create`, `type="primary"`, `size="large"`).
- Mobile primary action rendered in `<MobileActionBar>{createButton}</MobileActionBar>` when `!desktop` (`clients/index.tsx` lines 110–121, 169).
- List view uses `<ResponsiveList items={...} columns={...} rowKey={...} renderCard={...} cardTestId="order-card" />` (`ResponsiveList.tsx` lines 16–43).
- Use `<DualDate value={order.deadline} showBoth={false} />` or `<DualDate value={order.deadline} />`, `<StatusBadge status={order.status} />`, `<Money value={order.totalAmount} />` (automatically hides when redacted), and `data-testid="order-overdue-tag"` `<Tag color="error">`.
- Board view (`data-testid="orders-board"`): toggle between List and Board; on `>= md` (`useMediaQuery('(min-width: 768px)')`) render horizontally scrollable columns inside `.responsive-table` / board container; on `< md` render AntD `<Segmented>` status selector + stacked `<Card data-testid="order-card">` items so `documentElement.scrollWidth <= window.innerWidth` holds on `360x640`.

#### `pages/orders/create.tsx` & `edit.tsx` (Form)
**Analog:** `frontend/src/pages/clients/ClientDrawer.tsx` (lines 86–247)

- Note: unlike Clients (which uses a `Drawer`), P03 specifies full create/edit route (`/orders/create`, `/orders/:id/edit`) with single-column `< md` and two-column `>= lg` (`.user-form-grid` in `index.css` lines 266–271) and `<MobileActionBar>` sticky bottom bar containing `data-testid="order-save"` (`size="large"`, `block={!desktop}`). Add bottom padding to the form container on `< md` so `MobileActionBar` does not overlap the last input.
- Map `ApiError.errors` back into AntD `form.setFields(...)` (`ClientDrawer.tsx` lines 97–102) so server `VALIDATION_FAILED` field errors render inside `.ant-form-item-explain-error`.
- Dynamic order lines via AntD `Form.List` (`order-line-add`, `order-line-kind`, `order-line-sizes` per-size grid when `kind === 'garment'`); render each line as a stacked card on `< md` (`E2E-03-14`) with wrapping size inputs.
- Derived read-only category chip (`data-testid="order-category"`): computed for display from current line kinds (`Printing` / `Garment` / `Mixed`).

#### `pages/orders/show.tsx` & `components/AllowedActions.tsx` & `components/StatusBadge.tsx`
**Analogs:** `frontend/src/pages/clients/show.tsx` (lines 12–92), `frontend/src/pages/items/show.tsx` (lines 12–113)

- `useOne<OrderDetail>({ resource: 'orders', id: id ?? '', queryOptions: { enabled: !!id, retry: false, gcTime: 0 } })`.
- Header: back link to `/orders`, `order.orderNo`, `order.title`, `<StatusBadge status={order.status} />` (`data-testid="order-status-badge"`), `<DualDate value={order.deadline} />`, conditional `order-overdue-tag`, and `order-duplicate` button (for roles with `orders.create`) calling `duplicateOrder(order.id)` and navigating to the new order.
- Totals & lines: render `<Money value={...} />` everywhere; wrap `order-total` testid only when `order.totalAmount !== undefined` so `E2E-03-10` asserts `order-total` is absent for Designer (`ItemShowPage` lines 65–69).
- Timeline (`data-testid="order-timeline"`): AntD `<Timeline>` rendering `order.history` entries with status labels, actor name, note/reason, and `<DualDate>` timestamp.
- `AllowedActions`: render buttons for `order.allowedActions` (`data-testid={'action-' + action}`, `size="large"`). For `hold` and `cancel`, open a `Modal` (`>= md`) or bottom `Drawer` (`< md`) with `reason-input` and `reason-confirm` (danger styling for `cancel`). Render `order.blockedActions` as disabled buttons with `<Typography.Text type="secondary" data-testid="action-blocked-reason">{t('errors.' + blocked.code)}</Typography.Text>` underneath. On action success, refetch / invalidate `orders` list and detail.

#### `App.tsx`, `index.css`, `locales/en.json` & `am.json`
**Analogs:** `frontend/src/App.tsx` (lines 27–36, 108–110), `frontend/src/index.css` (lines 257–286), `frontend/src/providers/locales/en.json` & `am.json`

- `App.tsx`: update `resources` entry `{ name: 'orders', list: '/orders', create: '/orders/create', show: '/orders/:id', edit: '/orders/:id/edit' }` and replace placeholder `OrdersPage` with `OrdersPage`, `OrderCreatePage`, `OrderShowPage`, `OrderEditPage` inside `<RequireResource resource="orders">`.
- `index.css`: reuse palette hexes only from `theme.ts` (`#191D23`, `#57707A`, `#7B919C`, `#989DAA`, `#C5BAC4`, `#DEDCDC`, `#FFFFFF`, `#4F7A5F`, `#A8803A`, `#A6474A`). Do not hard-code new colours in `.tsx` files (`docs/03-frontend-guide.md` §6).
- `locales/en.json` & `am.json`: ESLint `i18next/no-literal-string` (`frontend/eslint.config.js` line 15) forbids raw JSX text; Vitest `i18n.test.ts` enforces 100% key parity between `en.json` and `am.json`. Add `orders.*` keys and `errors.ORDER_INVALID_TRANSITION`, `errors.ORDER_REASON_REQUIRED`, `errors.ORDER_LOCKED`, `errors.CONCURRENCY_CONFLICT`.

#### `e2e/tests/p03-orders.spec.ts`
**Analog:** `frontend/e2e/tests/p02-master-data.spec.ts` (lines 1–206)

- `test.beforeEach(async ({ request }) => { await resetDb(request); });`
- Use `seed(request, 'client-basic')`, `seed(request, 'order-pending-printing')`, `apiAs(request, role)`, `loginAs(page, role)`, `setClock(request, isoDate)`, `openNav(page)`, `expectProblem(response, status, code)`, `expectTouchTarget(locator)`, and end every UI test with `await expectNoHorizontalScroll(page);`.
- Tag tests with `@P03`, plus `@api` (`E2E-03-09`) and `@floor` (`E2E-03-12`, `E2E-03-14`).

---

## Shared Patterns

### Permission + Transaction + Error Handling (Backend)
**Source:** `backend/src/Taza.Application/Features/Clients/ClientHandlers.cs` (lines 18–69) & `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` (lines 59–79)
**Apply to:** All `OrderHandlers` and `OrdersEndpoints`
- Handler checks `currentUser.HasPermission(...)` -> validates command via FluentValidation (`ValidationErrors.From`) -> invokes domain `Result` method -> commits inside `unitOfWork.WithTransactionAsync`.
- Endpoint maps `result.Error` via `ProblemDetailsMapper.ToResult(result.Error!)`, which already maps `*_REQUIRED` -> 400, `AUTH_FORBIDDEN` -> 403, `NOT_FOUND` -> 404, `ORDER_*` & `CONCURRENCY_CONFLICT` -> 409.

### Zero-Leak Price Redaction
**Source:** `backend/src/Taza.Application/Common/Auth/PriceFieldAttribute.cs`, `backend/src/Taza.Api/Serialization/PriceFieldJsonTypeInfoModifier.cs`, `frontend/src/components/Money.tsx`
**Apply to:** `OrderDtos.cs` (`UnitPrice`, `LineTotal`, `Subtotal`, `Discount`, `TotalAmount`), `OrderDetail` UI
- Backend marks monetary DTO properties with `[property: PriceField]`; serializer omits keys completely when caller lacks `prices.view`.
- Frontend renders all amounts exclusively via `<Money value={...} />`, which returns `null` when absent.

### Responsive Mobile-First UI & Touch Targets
**Source:** `frontend/src/components/ResponsiveList.tsx`, `frontend/src/components/MobileActionBar.tsx`, `frontend/src/theme.ts` (`controlHeightLG: 44`), `frontend/src/index.css`
**Apply to:** `pages/orders/index.tsx`, `create.tsx`, `edit.tsx`, `show.tsx`, `AllowedActions.tsx`
- AntD `size="large"` on interactive buttons/inputs for >= 44 px touch targets.
- `<ResponsiveList>` switches `Table` (`>= 768px`) to stacked `Card` (`< 768px`).
- `<MobileActionBar>` pins primary CTA at bottom on `< 768px`.
- Modals use `Modal` on `>= 768px` and bottom `Drawer` on `< 768px` (or responsive `Drawer` like `ClientDrawer.tsx` lines 140–143).

---

## No Analog Found

Files with no direct existing match in P01/P02 (follow `docs/02-backend-guide.md`, `docs/03-frontend-guide.md`, and `docs/05-ui-screens.md`):

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `backend/src/Taza.Application/Features/Orders/IOrderNumberGenerator.cs` | service interface | request-response | First sequential document number generator in the codebase (`TZ-{yyyy}-{00001}`). |
| `backend/src/Taza.Infrastructure/Persistence/OrderNumberGenerator.cs` | service (PostgreSQL sequence) | request-response | First raw PostgreSQL per-year sequence generator (`CREATE SEQUENCE IF NOT EXISTS` + `nextval`). |
| `frontend/src/components/AllowedActions.tsx` | component | event-driven | First state-machine action bar rendering `allowedActions` + disabled `blockedActions` with `errors.<code>` reasons and hold/cancel reason dialog. |
| `frontend/src/components/DualDatePicker.tsx` | component | transform | First bidirectional Ethiopian/Gregorian date picker input (existing `DualDate.tsx` is display-only; reuse `lib/ethiopianCalendar.ts`). |

---

## Metadata

**Analog search scope:** `backend/src/Taza.Domain/`, `backend/src/Taza.Application/`, `backend/src/Taza.Infrastructure/`, `backend/src/Taza.Api/`, `backend/tests/`, `frontend/src/`, `frontend/e2e/`
**Files scanned:** ~40 files across backend, frontend, E2E, and docs
**Pattern extraction date:** 2026-12-18
