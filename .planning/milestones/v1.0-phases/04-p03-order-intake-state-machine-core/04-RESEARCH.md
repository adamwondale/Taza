# Phase 4 (`P03`): Order Intake & State Machine Core — Research

**Researched:** 2026-12-18
**Domain:** .NET 10 / EF Core 10 / PostgreSQL Order Aggregate, Data-Driven State Machine, `[PriceField]` Redaction, Refine + Ant Design 5 Responsive Intake/Board UI
**Confidence:** HIGH
**Phase Spec:** [docs/phases/P03-orders-intake.md](../../../docs/phases/P03-orders-intake.md)
**Requirement IDs:** `ORDR-01`, `ORDR-02`

---

## Project Constraints (from GEMINI.md)

- **Tech stack**: `.NET 10 / ASP.NET Core Web API`, `PostgreSQL + EF Core`, `Hangfire`, `SignalR`, `MinIO (S3)`, `ClosedXML`, `QuestPDF`; `React + Vite + Refine + Ant Design + react-i18next (am/en)` — per `docs/00-master-plan.md` `[VERIFIED: GEMINI.md:10]`.
- **TDD mandatory**: Tests listed in `docs/phases/P03-orders-intake.md` (`UT-03-01`..`UT-03-27`, `E2E-03-01`..`E2E-03-14`) must be written first with the exact ID comment (`// UT-03-xx`, `// E2E-03-xx`) on line 1 and observed failing before writing implementation code `[VERIFIED: GEMINI.md:11; docs/01-conventions-and-tdd.md:5-42]`.
- **Mobile-first**: Every E2E test runs across `desktop` (`1366x768`), `tablet` (`768x1024`), `mobile` (`393x851`), and `small` (`360x640`) with zero horizontal page scroll (`document.documentElement.scrollWidth <= window.innerWidth`) `[VERIFIED: GEMINI.md:12; frontend/e2e/support/helpers.ts:4-10]`.
- **API-owned rules**: All business logic, state transitions (`OrderStateMachine`, `allowedActions`, `blockedActions`), permissions, and price redaction live in the C# API; the frontend only displays data and calls endpoints `[VERIFIED: GEMINI.md:13; docs/03-frontend-guide.md:31]`.
- **Append-only ledgers**: `OrderStatusHistory` is append-only; stock movements and payments (later phases) are never edited or deleted `[VERIFIED: GEMINI.md:14]`.
- **Language & Style**: C# nullable enabled, warnings as errors, file-scoped namespaces, `record` for DTOs/commands, `TimeProvider` for current time (never `DateTime.Now`), `decimal` for money/quantities; TypeScript `strict`, no `any`, Ant Design components only, all UI text via `i18n` keys (`eslint-plugin-i18next`) `[VERIFIED: docs/01-conventions-and-tdd.md:44-48]`.

---

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| `ORDR-01` | `FirstManager` and `SecondManager` can create orders (`TZ-YYYY-NNNNN`) with specifications and one or more order lines (`Print`, `Garment` or `Service`; Category derived as `Printing`, `Garment` or `Mixed`; size breakdown per garment line; server-computed half-away-from-zero totals), deadlines, payment terms, and duplicate-order support `[VERIFIED: .planning/REQUIREMENTS.md:33]` | `Order`/`OrderLine` aggregate (`T03-01`, `T03-04`), `IOrderNumberGenerator` + PostgreSQL per-year sequence (`T03-03`), `MidpointRounding.AwayFromZero` quotation calculator, `OrderValidators` (`UT-03-07..10`, `UT-03-26`), `POST /api/orders` & `/duplicate` (`T03-05`), `OrderDto` `[PriceField]` redaction (`T03-06`), and responsive create/edit UI (`T03-09`) |
| `ORDR-02` | Static `OrderStateMachine` in `Taza.Domain` owns all 15 statuses, guard error codes, `OrderStatusHistory`, `RowVersion` optimistic concurrency, and `allowedActions[]` + `blockedActions[{action, code}]` projection (state-guard failures shown to the user as reasons); supports `hold`, `resume` (to `PreviousStatus`), and `cancel` (`SecondManager`) with list and board views `[VERIFIED: .planning/REQUIREMENTS.md:34]` | Evolving `OrderStateMachine` with `Apply` + `Actions` without breaking `OrderStateMachineConsistencyTests` (`T03-02`), `isOverdue` via `TimeProvider.GetAddisAbabaToday()` (`T03-07`), `OrderStatusHistory` & `RowVersion` concurrency (`T03-05`), `order-pending-printing` seed (`T03-08`), `ResponsiveList` + `orders-board` (`T03-10`), and `Show` + `AllowedActions` (`T03-11`) |
</phase_requirements>

---

## Summary

Phase 4 (`P03`) builds the core `Order` aggregate, server-side quotation engine, PostgreSQL sequential order numbering (`TZ-{yyyy}-{00001}`), and the runtime `OrderStateMachine` (`create`, `hold`, `resume`, `cancel`) on top of the P00–P02 foundation. Five critical architectural seams determine whether `P03` executes cleanly and keeps P01/P02 regression green:

1. **Preserve `OrderStateMachine.Transitions` while adding runtime `Apply` and `Actions`:** `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` already declares the 18-transition `Transitions` metadata dictionary (`OrderTransitionMetadata`) used by `OrderStateMachineConsistencyTests` (`[Trait("Phase", "P01")]`) to verify 1:1 role alignment with `PermissionMatrix` `[VERIFIED: backend/tests/Taza.Application.Tests/Common/Auth/OrderStateMachineConsistencyTests.cs:7-83]`. Do **not** alter the keys or `AllowedRoles` of `Transitions`. Add P03 runtime execution (`Order.Apply(action, ctx)` and `OrderStateMachine.Actions(order, role)`) scoping active transitions to `{ "hold", "resume", "cancel" }` for P03 so `allowedActions` never advertises unimplemented P04+ actions like `"start-design"`, and strictly separating **state guards** (evaluated in `Actions()`) from **input guards** like `ORDER_REASON_REQUIRED` (evaluated only on `Apply()`, never appearing in `blockedActions`) `[VERIFIED: docs/02-backend-guide.md:98-103; docs/phases/P03-orders-intake.md:12,53]`.
2. **PostgreSQL per-year sequence behind a testable Application seam (`UT-03-20`):** Split `IOrderNumberGenerator` (`NextAsync`) and `IOrderYearSequence` (`NextAsync(int year)`) in `Taza.Application.Features.Orders` so `OrderNumberGenerator(IOrderYearSequence, TimeProvider)` lives in `Taza.Application` and can be unit-tested directly with `FakeTimeProvider` + fake sequence `7` → `"TZ-2026-00007"` (`UT-03-20`), while `PostgresOrderYearSequence` in `Taza.Infrastructure` executes `CREATE SEQUENCE IF NOT EXISTS order_no_seq_{year}` + `SELECT nextval(...)`. Critically, extend `IdentitySeedService.ResetAsync()` to drop/restart `order_no_seq_*` sequences because `TRUNCATE TABLE ... RESTART IDENTITY` does not reset unowned standalone PostgreSQL sequences.
3. **EF Core 10 `jsonb` (`Specifications` and `SizeBreakdown`) without `EnableDynamicJson()`:** `Taza.Infrastructure/DependencyInjection.cs` calls `options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention()` without `NpgsqlDataSourceBuilder.EnableDynamicJson()` `[VERIFIED: backend/src/Taza.Infrastructure/DependencyInjection.cs:27-30]`. Mapping `OrderLine.SizeBreakdown` (`Dictionary<string, decimal>?`) or `Order.Specifications` directly as `jsonb` without `EnableDynamicJson()` fails at runtime; instead configure explicit `HasConversion` (STJ JSON string) + `.HasColumnType("jsonb")` + `ValueComparer` (or EF Core `OwnsOne(...).ToJson()`).
4. **Zero-leak `[PriceField]` serialization and `ProblemDetails` mapping:** Existing `PriceFieldJsonTypeInfoModifier` and `PriceFieldOpenApiSchemaTransformer` (`Taza.Api/Serialization/`) already omit `[PriceField]` properties when `!currentUser.HasPermission(Permissions.PricesView)` and drop them from OpenAPI `required` `[VERIFIED: backend/src/Taza.Api/Serialization/PriceFieldJsonTypeInfoModifier.cs:11-34; backend/src/Taza.Api/Serialization/PriceFieldOpenApiSchemaTransformer.cs:11-33]`. Applying `[property: PriceField]` to `OrderLineDto.UnitPrice`, `OrderLineDto.LineTotal`, and `Subtotal`/`Discount`/`TotalAmount` on `OrderDto`/`OrderDetailDto` satisfies `T03-06`, `UT-03-21`, `UT-03-22`, and `E2E-03-10`. On the frontend, wrap `data-testid="order-total"` only when `order.totalAmount !== undefined` and render amounts exclusively via `<Money />`.
5. **Mobile-first (`360×640`) board, dual-date picker, and lines editor:** Use `ResponsiveList` for Orders List, an internal horizontally scrollable board container (`>= md`) switching to AntD `<Segmented>` + stacked `<Card data-testid="order-card">` (`< md`) for `orders-board`, stacked line cards with wrapping `order-line-sizes` grid on `< md`, `<MobileActionBar>` sticky `order-save` (`>= 44 px`), and a viewport-safe `DualDatePicker` (Gregorian `<Input type="date">` synced with Ethiopian Year/Month/Day controls via `lib/ethiopianCalendar.ts`) so zero popup overflow occurs on `360×640`.

**Primary recommendation:** Implement `P03` strictly as a Clean Architecture vertical slice (`Taza.Domain/Orders` → `Taza.Application/Features/Orders` → `Taza.Infrastructure/Persistence` → `Taza.Api/Endpoints/OrdersEndpoints.cs` → `frontend/src/pages/orders`), keeping `OrderStateMachine.Transitions` untouched for P01 consistency tests while scoping runtime P03 actions to `hold`/`resume`/`cancel`.

---

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|---|---|---|---|
| Order aggregate, `OrderCategory` derivation, `MidpointRounding.AwayFromZero` totals, `isOverdue`, `OrderStateMachine` rules | `Taza.Domain` (`Orders/`) | — | Pure business invariants and state transitions must run in milliseconds with zero I/O in `Taza.Domain.Tests` `[VERIFIED: docs/02-backend-guide.md:9,18]` |
| RBAC enforcement, FluentValidation (`VALIDATION_FAILED`), `OrderNumberGenerator` formatting, `[PriceField]` DTO mapping, `IUnitOfWork` transactions | `Taza.Application` (`Features/Orders/`) | `Taza.Api` (endpoint policies + STJ `[PriceField]` modifier) | Belt-and-suspenders authorization (`PermissionMatrix` policy on route + `ICurrentUser` in handler) and serializer-enforced price omission `[VERIFIED: docs/02-backend-guide.md:72-87]` |
| PostgreSQL persistence (`orders`, `order_lines`, `order_status_histories`), `jsonb` mapping, `RowVersion` concurrency, `order_no_seq_{yyyy}` SQL sequences, `order-pending-printing` seed | `Taza.Infrastructure` (`Persistence/`) | `Taza.Api` (`OrdersEndpoints`, `TestSupportEndpoints`) | Infrastructure owns EF Core Npgsql mappings, `nextval` sequence calls, and `Testing` reset/seed hooks `[VERIFIED: docs/02-backend-guide.md:11-12]` |
| Intake form, `DualDatePicker`, `orders-board`, `StatusBadge`, `AllowedActions`, `<Money>`, `order-timeline`, i18n (`am`/`en`) | `Browser / Client` (`frontend/`) | `Taza.Api` (OpenAPI `/openapi/v1.json`) | UI never evaluates business rules; it renders `allowedActions`, `blockedActions`, `Money` (when present), and `DualDate` `[VERIFIED: docs/03-frontend-guide.md:31-36]` |

---

## Standard Stack

P03 requires **zero new external NuGet or npm packages**; every required dependency is already installed in `P00`–`P02`.

### Core (Already Installed & Verified in Repo)

| Library | Version in Repo | Purpose in P03 | Source |
|---|---|---|---|
| `.NET` / `ASP.NET Core` | `net10.0` (SDK `10.0.403`) | Minimal APIs (`OrdersEndpoints`), `TimeProvider`, `Guid.CreateVersion7()`, `System.Text.Json`, OpenAPI | `[VERIFIED: backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj:24]` |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | `10.0.4` | PostgreSQL mapping, `jsonb`, `RowVersion` (`xmin` or concurrency token), raw SQL sequences | `[VERIFIED: backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj:16]` |
| `EFCore.NamingConventions` | `10.0.1` | `UseSnakeCaseNamingConvention()` for `orders`, `order_lines`, `order_status_histories` | `[VERIFIED: backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj:8]` |
| `FluentValidation` | `12.x` (in `Taza.Application`) | Request validation (`CreateOrderValidator`, `UpdateOrderValidator`) mapped via `ValidationErrors.From` | `[VERIFIED: backend/src/Taza.Application/DependencyInjection.cs:1,16]` |
| `xUnit` / `Shouldly` / `Microsoft.Extensions.TimeProvider.Testing` | `2.9.3` / `4.3.0` / `10.11.1` | `UT-03-01`..`UT-03-27` with `FakeTimeProvider` | `[VERIFIED: backend/tests/Taza.Application.Tests/Taza.Application.Tests.csproj:12-15]` |
| `React` + `TypeScript` | `^18.3.1` + `^5.8.0` | Strict TS frontend components | `[VERIFIED: frontend/package.json:25,46]` |
| `@refinedev/core` + `@refinedev/antd` + `antd` | `^5.0.12` + `^6.0.3` + `~5.29.3` | `useList`, `useOne`, `useCustomMutation`, AntD `Form.List`, `Table`, `Card`, `Segmented`, `Timeline`, `Modal`/`Drawer` | `[VERIFIED: frontend/package.json:18-22]` |
| `openapi-typescript` + `openapi-fetch` | `^7.13.0` + `^0.17.0` | Regenerates `frontend/src/api/schema.d.ts` via `npm run gen:api` | `[VERIFIED: frontend/package.json:24,45]` |
| `i18next` + `react-i18next` + `eslint-plugin-i18next` | `^27.2.11` + `^18.0.3` + `^6.1.5` | Bilingual `en.json` / `am.json` + no-literal-string lint check | `[VERIFIED: frontend/package.json:23,27,43]` |
| `@playwright/test` + `vitest` | `^1.65.2` + `^5.1.2` | 4-viewport `p03-orders.spec.ts` + pure utility/i18n parity tests | `[VERIFIED: frontend/package.json:37,49]` |

### Alternatives Considered (Resolved by Existing Stack)

| Instead of | Recommended | Rationale |
|---|---|---|
| `NpgsqlDataSourceBuilder.EnableDynamicJson()` | EF Core `HasConversion` + `HasColumnType("jsonb")` + `ValueComparer` | Avoids modifying `Taza.Infrastructure/DependencyInjection.cs` `UseNpgsql(connectionString)` setup while remaining deterministic across migrations and `TazaDbContextModelSnapshot` |
| AntD `<DatePicker>` alone | Custom `DualDatePicker` wrapping `<Input type="date">` + Ethiopian Year/Month/Day inputs | Eliminates AntD calendar popup overflow on `360×640` mobile viewports and supports both Ethiopian and Gregorian selection directly via `lib/ethiopianCalendar.ts` |

---

## Package Legitimacy Audit

> **Not applicable for new external installs:** `P03` adds **zero** new NuGet or npm packages. All required packages were audited and pinned in `P00`–`P02` (`backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj`, `backend/tests/Taza.Application.Tests/Taza.Application.Tests.csproj`, `frontend/package.json`).

---

## Architecture Patterns

### System Data Flow (`P03` Order Intake & State Machine)

```text
Browser (Refine + AntD)
  │  POST /api/orders  |  PATCH /api/orders/{id}  |  POST /api/orders/{id}/actions/{hold|resume|cancel}
  ▼
Taza.Api (OrdersEndpoints)
  ├─ .RequireAuthorization(Permissions.OrdersView / OrdersCreate / OrdersHold / OrdersCancel)
  ├─ System.Text.Json (PriceFieldJsonTypeInfoModifier checks ICurrentUser.HasPermission("prices.view"))
  ▼
Taza.Application (OrderHandlers + OrderValidators)
  ├─ 1. ICurrentUser.HasPermission(...) ───────────────────────► 403 AUTH_FORBIDDEN
  ├─ 2. FluentValidation (Create/UpdateOrderValidator) ────────► 400 VALIDATION_FAILED (errors map)
  ├─ 3. IOrderNumberGenerator.NextAsync() -> TZ-{yyyy}-{00001}
  ├─ 4. Order.Create(...) / Order.Update(...) / Order.Apply(...)
  │     ├─ QuotationCalculator (MidpointRounding.AwayFromZero, 2 dp)
  │     ├─ OrderCategory derivation (Printing / Garment / Mixed)
  │     └─ OrderStateMachine (role + state/input guards + OrderStatusHistory)
  ▼
Taza.Infrastructure (TazaDbContext + IUnitOfWork)
  ├─ PostgreSQL transaction: orders + order_lines + order_status_histories + order_no_seq_{yyyy}
  └─ DbUpdateConcurrencyException / RowVersion mismatch ───────► 409 CONCURRENCY_CONFLICT
```

### Exact File Layout & Layer Ownership (`P03`)

```text
backend/
├── src/
│   ├── Taza.Domain/Orders/
│   │   ├── OrderStatus.cs                # Existing 15-value enum (unchanged)
│   │   ├── OrderEnums.cs                 # OrderCategory, OrderLineKind, MaterialStatus, PaymentTerms, DepositGate, PaymentStatus, OrderPriority
│   │   ├── OrderSpecifications.cs        # Value object for jsonb specifications (Description, etc.)
│   │   ├── OrderLine.cs                  # Child entity: LineNo, Kind, Description, Quantity, Unit, SizeBreakdown, UnitPrice, LineTotal
│   │   ├── OrderStatusHistory.cs         # Append-only entity: OrderId, FromStatus, ToStatus, Action, UserId, Note, At
│   │   ├── Order.cs                      # Aggregate root: Create, Update, Apply, DeriveCategory, IsOverdue, Quotation calculation
│   │   └── OrderStateMachine.cs          # Keep Transitions intact; add Apply(...) and Actions(...)
│   ├── Taza.Application/Features/Orders/
│   │   ├── IOrderRepository.cs           # FindByIdAsync, ListAsync, AddAsync, ExistsClientAsync
│   │   ├── IOrderNumberGenerator.cs      # IOrderNumberGenerator, IOrderYearSequence, OrderNumberGenerator
│   │   ├── OrderCommands.cs              # CreateOrderCommand, UpdateOrderCommand, ListOrdersQuery, GetOrderQuery, Hold/Resume/Cancel/Duplicate
│   │   ├── OrderDtos.cs                  # OrderDto, OrderDetailDto, OrderLineDto ([PriceField]), OrderHistoryDto, BlockedActionDto
│   │   ├── OrderValidators.cs            # CreateOrderValidator, UpdateOrderValidator (using TimeProvider.GetAddisAbabaToday())
│   │   └── OrderHandlers.cs              # Create/Update/List/Get/Hold/Resume/Cancel/Duplicate handlers
│   ├── Taza.Infrastructure/Persistence/
│   │   ├── TazaDbContext.cs              # Orders, OrderLines, OrderStatusHistories configurations (jsonb, decimal precision, concurrency)
│   │   ├── OrderNumberGenerator.cs       # PostgresOrderYearSequence (CREATE SEQUENCE IF NOT EXISTS order_no_seq_{yyyy} + nextval)
│   │   ├── Repositories/OrderRepository.cs
│   │   ├── Migrations/*_P03_OrdersIntake.cs
│   │   └── MasterDataSeedService.cs      # Add "order-pending-printing" scenario
│   ├── Taza.Infrastructure/Auth/
│   │   └── IdentitySeedService.cs        # Extend ResetAsync to truncate orders/order_lines/order_status_histories + drop order_no_seq_*
│   └── Taza.Api/
│       ├── Endpoints/OrdersEndpoints.cs  # /api/orders CRUD + /duplicate + /actions/hold|resume|cancel
│       └── Program.cs                    # app.MapOrdersEndpoints()
└── tests/
    ├── Taza.Domain.Tests/Orders/
    │   ├── OrderTests.cs                 # UT-03-01, UT-03-02, UT-03-25
    │   ├── QuotationTests.cs             # UT-03-03..06
    │   ├── OrderStateMachineTests.cs     # UT-03-11..19, UT-03-27
    │   └── OverdueTests.cs               # UT-03-23, UT-03-24
    └── Taza.Application.Tests/Features/Orders/
        ├── CreateOrderValidatorTests.cs  # UT-03-07..10, UT-03-26
        ├── OrderNumberGeneratorTests.cs  # UT-03-20
        └── OrderDtoMapperTests.cs        # UT-03-21, UT-03-22

frontend/
├── src/
│   ├── api/
│   │   ├── contracts.ts                  # Order types (price fields optional ?:)
│   │   ├── orders.ts                     # listOrders, getOrder, createOrder, updateOrder, runOrderAction, duplicateOrder
│   │   └── schema.d.ts                   # Regenerated via npm run gen:api
│   ├── providers/
│   │   ├── dataProvider.ts               # 'orders' branches in getList, getOne, create, update
│   │   └── locales/{en,am}.json          # orders.* and P03 errors.* keys
│   ├── components/
│   │   ├── DualDatePicker.tsx            # Bidirectional Gregorian + Ethiopian date picker
│   │   ├── StatusBadge.tsx               # 15 OrderStatus values mapped to 05-ui-screens.md §1 palette
│   │   └── AllowedActions.tsx            # action-<action>, reason dialog (reason-input/reason-confirm), blockedActions + action-blocked-reason
│   ├── pages/orders/
│   │   ├── OrderForm.tsx                 # Shared single/two-column form + order lines editor + attachment stub + MobileActionBar
│   │   ├── create.tsx                    # /orders/create
│   │   ├── edit.tsx                      # /orders/:id/edit (PendingReview only)
│   │   ├── index.tsx                     # List + Board (orders-board) with filters
│   │   └── show.tsx                      # Overview, stepper, lines, totals, timeline, AllowedActions, duplicate
│   └── App.tsx                           # Update orders resource & routes
└── e2e/tests/
    └── p03-orders.spec.ts                # E2E-03-01..14
```

---

### Pattern 1: Evolving `OrderStateMachine` Without Breaking `OrderStateMachineConsistencyTests` (`T03-02`)

1. **Keep the P01 metadata contract untouched:**
   `OrderStateMachine.Transitions` (`IReadOnlyDictionary<string, OrderTransitionMetadata>`) currently holds all 18 entries (`create`, `start-design`, ..., `hold`, `resume`, `cancel`), and `OrderStateMachineConsistencyTests` (`[Trait("Phase", "P01")]`) verifies every entry against `PermissionMatrix.RolesWith(...)` `[VERIFIED: backend/src/Taza.Domain/Orders/OrderStateMachine.cs:19-162; backend/tests/Taza.Application.Tests/Common/Auth/OrderStateMachineConsistencyTests.cs:10-82]`. **Do not remove or change any key or `AllowedRoles` in `Transitions`.**
2. **Scope active runtime execution in P03 to `{ "hold", "resume", "cancel" }`:**
   `docs/phases/P03-orders-intake.md` states: *"Out of scope: start-design and later transitions (P04+)"* and `T03-02`: *"Rows in this phase: hold, resume, cancel. Unknown pair → `ORDER_INVALID_TRANSITION`"* `[VERIFIED: docs/phases/P03-orders-intake.md:5,12]`.
   Define an internal runtime rule registry in `OrderStateMachine` for active phases (only `hold`, `resume`, `cancel` in P03):
   - **`hold`:**
     - Valid `FromStatus`: any active status (`status is not OrderStatus.DeliveredAndClosed and not OrderStatus.Cancelled and not OrderStatus.OnHold`) `[VERIFIED: docs/02-backend-guide.md:127,133]`.
     - Roles: `Transitions["hold"].AllowedRoles` (`FirstManager`, `SecondManager`) `[VERIFIED: backend/src/Taza.Domain/Orders/OrderStateMachine.cs:142-147]`.
     - State guard: none.
     - Input guard: `!string.IsNullOrWhiteSpace(ctx.Reason)` → else `ORDER_REASON_REQUIRED` (400) `[VERIFIED: docs/02-backend-guide.md:127,151]`.
     - Mutation: `PreviousStatus = Status; Status = OrderStatus.OnHold;` + append `OrderStatusHistory` (`FromStatus = previous`, `ToStatus = OnHold`, `Action = "hold"`, `Note = ctx.Reason.Trim()`).
   - **`resume`:**
     - Valid `FromStatus`: `OrderStatus.OnHold` (and `PreviousStatus is not null`).
     - Roles: `Transitions["resume"].AllowedRoles` (`FirstManager`, `SecondManager`) `[VERIFIED: backend/src/Taza.Domain/Orders/OrderStateMachine.cs:149-154]`.
     - State guard: none. Input guard: none.
     - Mutation: `Status = PreviousStatus.Value; PreviousStatus = null;` + append `OrderStatusHistory` (`Action = "resume"`, `Note = NormalizeOptional(ctx.Reason)`).
   - **`cancel`:**
     - Valid `FromStatus`: any status except `DeliveredAndClosed` and `Cancelled` (`OnHold` **can** be cancelled) `[VERIFIED: docs/02-backend-guide.md:129]`.
     - Roles: `Transitions["cancel"].AllowedRoles` (`SecondManager`) `[VERIFIED: backend/src/Taza.Domain/Orders/OrderStateMachine.cs:156-161]`.
     - State guard: none.
     - Input guard: `!string.IsNullOrWhiteSpace(ctx.Reason)` → else `ORDER_REASON_REQUIRED` (400) `[VERIFIED: docs/02-backend-guide.md:129,151]`.
     - Mutation: `Status = OrderStatus.Cancelled;` (clear or preserve `PreviousStatus` — clearing `PreviousStatus = null` avoids stale resume state) + append `OrderStatusHistory` (`Action = "cancel"`, `Note = ctx.Reason.Trim()`).
3. **Evaluation order in `order.Apply(action, ctx)` (per `docs/02-backend-guide.md` §5 lines 91–96):**
   1. Look up active runtime rule for `(order.Status, action)`. If missing (e.g., `resume` when `PendingReview` `UT-03-14`, any action on `Cancelled` `UT-03-17`, or `start-design` in P03) → `ORDER_INVALID_TRANSITION` (409).
   2. Check `rule.AllowedRoles.Contains(ctx.Role)` → if false (e.g., `FirstManager` calling `cancel` `UT-03-16`), return `AUTH_FORBIDDEN` (403).
   3. Run state guards → if fail, return guard error code.
   4. Run input guards (`ORDER_REASON_REQUIRED`) → if fail, return `ORDER_REASON_REQUIRED` (400).
   5. Mutate `Status`/`PreviousStatus`, increment `RowVersion` (if explicit) or mark modified, append `OrderStatusHistory(from, to, action, ctx.UserId, note, ctx.At)`, and return `Result.Success<IReadOnlyList<DomainEvent>>(events)`.
4. **Projection `OrderStateMachine.Actions(Order order, Role role)` (`T03-02`, `UT-03-18`, `UT-03-19`, `UT-03-27`):**
   - Filter active rules to those valid for `order.Status` AND where `rule.AllowedRoles.Contains(role)`.
   - Evaluate **state guards only** — never input guards (`reason`, `notes`, `files`, `photo`, `receiver`) `[VERIFIED: docs/02-backend-guide.md:103]`.
   - If state guards pass → add `action` to `allowedActions`; if a state guard fails → add `BlockedAction(action, guardError.Code)` to `blockedActions`.
   - Result on `PendingReview` in P03:
     - `FirstManager`: `allowedActions = ["hold"]`, `blockedActions = []` (`UT-03-18`, `UT-03-27`).
     - `SecondManager`: `allowedActions = ["hold", "cancel"]`, `blockedActions = []`.
     - `PrintOperator` / `Designer` / `Accountant`: `allowedActions = []`, `blockedActions = []` (`UT-03-19`).

---

### Pattern 2: Per-Year PostgreSQL Sequence (`TZ-{yyyy}-{00001}`) & Test Seam (`T03-03`, `UT-03-20`)

1. **Interfaces & Application Generator (`Taza.Application/Features/Orders/IOrderNumberGenerator.cs`):**
   ```csharp
   public interface IOrderNumberGenerator
   {
       Task<string> NextAsync(CancellationToken cancellationToken = default);
   }

   public interface IOrderYearSequence
   {
       Task<long> NextAsync(int year, CancellationToken cancellationToken = default);
   }

   public sealed class OrderNumberGenerator(IOrderYearSequence sequence, TimeProvider timeProvider)
       : IOrderNumberGenerator
   {
       public async Task<string> NextAsync(CancellationToken cancellationToken = default)
       {
           var year = timeProvider.GetAddisAbabaToday().Year;
           var next = await sequence.NextAsync(year, cancellationToken);
           return $"TZ-{year:D4}-{next:D5}";
       }
   }
   ```
   - `OrderNumberGeneratorTests` (`UT-03-20`) passes a fake `IOrderYearSequence` returning `7` and `FakeTimeProvider` in 2026 → asserts `"TZ-2026-00007"`.
   - Handler tests (`CreateOrderHandler`, `DuplicateOrderHandler`) use a `FakeOrderNumberGenerator` returning deterministic `"TZ-2026-00001"` values.
2. **PostgreSQL Implementation (`Taza.Infrastructure/Persistence/OrderNumberGenerator.cs`):**
   - `PostgresOrderYearSequence(TazaDbContext db) : IOrderYearSequence`:
     - Validate `ArgumentOutOfRangeException.ThrowIfLessThan(year, 2000); ArgumentOutOfRangeException.ThrowIfGreaterThan(year, 9999);`.
     - Execute inside the active transaction:
       ```csharp
       var seqName = $"order_no_seq_{year:D4}";
       await db.Database.ExecuteSqlRawAsync(
           $"CREATE SEQUENCE IF NOT EXISTS {seqName} START WITH 1 INCREMENT BY 1",
           cancellationToken);
       return await db.Database
           .SqlQueryRaw<long>($"SELECT nextval('{seqName}') AS \"Value\"")
           .SingleAsync(cancellationToken);
       ```
     - Note: EF Core `SqlQueryRaw<long>` maps scalar columns aliased `"Value"`.
   - **CRITICAL (`IdentitySeedService.ResetAsync`):** `TRUNCATE TABLE ... RESTART IDENTITY` does **not** reset standalone `order_no_seq_*` sequences. Update `ResetAsync()` in `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` to truncate `order_status_histories, order_lines, orders` AND drop all `order_no_seq_%` sequences so every E2E test starts cleanly at `TZ-{yyyy}-00001`.

---

### Pattern 3: Domain Model, Quotation Rounding, `SizeBreakdown`, `OrderCategory`, `RowVersion`, and `isOverdue`

1. **Exact Enums (`Taza.Domain/Orders/OrderEnums.cs`):**
   - Match `docs/02-backend-guide.md` §2 verbatim `[VERIFIED: docs/02-backend-guide.md:51-68]`:
     - `OrderCategory { Printing, Garment, Mixed }`
     - `OrderLineKind { Print, Garment, Service }`
     - `MaterialStatus { NotDefined, External, AwaitingClientMaterial, Shortage, Ready }`
     - `PaymentTerms { FullUpfront, Deposit, OnDelivery, Credit }`
     - `DepositGate { BeforeDesign, BeforeProduction }`
     - `PaymentStatus { Unpaid, Partial, Paid, CreditAuthorized, Overdue, RefundDue }`
   - `OrderPriority` `[ASSUMED]` (not enumerated in `docs/02-backend-guide.md` §2): recommend `enum OrderPriority { Low, Normal, High, Urgent }` defaulting to `OrderPriority.Normal`.
2. **Quotation Calculation (`T03-04`, `UT-03-03..06`):**
   - `LineTotal = Math.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero)` (3 × 0.005 = 0.015 → `0.02`, `UT-03-04`).
   - `Subtotal = lines.Sum(l => l.LineTotal)` (all 2 dp).
   - `Discount` must satisfy `0m <= Discount <= Subtotal` (`Discount > Subtotal` or `< 0` → `VALIDATION_FAILED`, `UT-03-06`).
   - `TotalAmount = Subtotal - Discount` (`UT-03-05`).
3. **Order Lines & Category Derivation (`T03-01`, `T03-04`, `UT-03-08`, `UT-03-10`, `UT-03-25`, `UT-03-26`):**
   - `Quantity > 0` (`UT-03-08`), `UnitPrice >= 0`, `Description` & `Unit` non-empty.
   - At least one `Print` or `Garment` line is required; `Service`-only orders fail with `VALIDATION_FAILED` (`UT-03-26`).
   - `DeriveCategory(lines)`:
     - `hasPrint && hasGarment` → `OrderCategory.Mixed`
     - `hasPrint` → `OrderCategory.Printing`
     - `hasGarment` → `OrderCategory.Garment`
   - `SizeBreakdown` (`IReadOnlyDictionary<string, decimal>?` / `Dictionary<string, decimal>?`):
     - On `OrderLineKind.Garment`: required, non-empty, each key non-whitespace, each value `> 0` (or `>= 0` with `Sum() > 0` — prefer rejecting negative values and `<= 0` entries, or filtering 0 entries in UI before submit), and `SizeBreakdown.Values.Sum() == Quantity` (`UT-03-10`).
     - On `Print` / `Service`: must be `null` (or rejected if non-empty).
4. **Specifications (`jsonb`) & EF Core 10 Mapping (`TazaDbContext`):**
   - `OrderSpecifications(string? Description = null)` `[ASSUMED]` (serialized to `jsonb` column `specifications` via `HasConversion` + `ValueComparer`, avoiding `EnableDynamicJson()` dependency).
   - `OrderLine.SizeBreakdown` (`Dictionary<string, decimal>?`) similarly mapped with `HasConversion` + `.HasColumnType("jsonb")` + `ValueComparer` so EF Core change tracking detects line updates on `PATCH /api/orders/{id}`.
   - Money columns (`UnitPrice`, `LineTotal`, `Subtotal`, `Discount`, `TotalAmount`): `.HasPrecision(14, 2)`. Quantity columns (`Quantity`): `.HasPrecision(14, 3)` `[VERIFIED: docs/02-backend-guide.md:47]`.
   - Unique index on `OrderNo` (`ix_orders_order_no`).
   - `Order -> Client`: `DeleteBehavior.Restrict`; `Order -> OrderLine` and `Order -> OrderStatusHistory`: `DeleteBehavior.Cascade`.
5. **Optimistic Concurrency (`RowVersion`, `T03-05`, `docs/02-backend-guide.md` §8):**
   - Use PostgreSQL `xmin` (`public uint RowVersion { get; private set; }` with `builder.Property(x => x.RowVersion).IsRowVersion()`) **OR** an explicit `uint`/`int` concurrency token (`IsConcurrencyToken()` incremented on every `Order` mutation).
   - **Recommendation:** Explicit `public int RowVersion { get; private set; } = 1;` with `.IsConcurrencyToken()` (incremented inside `Order.Update` and `Order.Apply`), combined with:
     1. Handler check: `if (command.RowVersion is { } expected && expected != order.RowVersion) return Result.Failure<...>(OrderErrors.ConcurrencyConflict);`
     2. `DbUpdateConcurrencyException` catch in `OrderHandlers` / `IUnitOfWork` returning `CONCURRENCY_CONFLICT` (409).
     This works identically in pure `Taza.Domain.Tests` (in-memory) AND PostgreSQL without `xmin` `uint` quirks, and exposes clean `rowVersion: number` in OpenAPI/TypeScript. Note: allow `rowVersion` on `PATCH /api/orders/{id}` (required or checked when supplied) and optional `rowVersion` on action endpoints (`hold`/`resume`/`cancel`) so `E2E-03-09` API calls without `rowVersion` still test state transitions directly while UI sends `order.rowVersion`.
6. **`isOverdue` & Deadline Validation (`T03-07`, `UT-03-07`, `UT-03-23`, `UT-03-24`, `E2E-03-04`):**
   - Reuse existing `TimeProviderExtensions.GetAddisAbabaToday()` `[VERIFIED: backend/src/Taza.Domain/Common/TimeProviderExtensions.cs:8-16]`.
   - Create/Update validator: `command.Deadline >= timeProvider.GetAddisAbabaToday()` (`UT-03-07`). Inject `TimeProvider` into `CreateOrderValidator` / `UpdateOrderValidator` (or pass `today` to validator).
   - Domain/DTO computation: `order.IsOverdue(today)` = `order.Deadline < today && order.Status is not (OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled)` (`UT-03-23`, `UT-03-24`).
   - Repository `overdue` filter in `OrderRepository.ListAsync`: computes `today = timeProvider.GetAddisAbabaToday()` and filters in SQL (`x.Deadline < today && x.Status != OrderStatus.DeliveredAndClosed && x.Status != OrderStatus.Cancelled`), ensuring `POST /api/test/clock` immediately affects `GET /api/orders?overdue=true` (`E2E-03-04`).

---

### Pattern 4: Zero-Leak `[PriceField]` Redaction (`T03-06`, `UT-03-21`, `UT-03-22`, `E2E-03-10`)

- `PriceFieldJsonTypeInfoModifier` (`Taza.Api/Serialization/PriceFieldJsonTypeInfoModifier.cs`) checks `prop.AttributeProvider?.IsDefined(typeof(PriceFieldAttribute), inherit: true)` and attaches `ShouldSerialize` evaluating `currentUserAccessor()?.HasPermission(Permissions.PricesView)` dynamically per request `[VERIFIED: backend/src/Taza.Api/Serialization/PriceFieldJsonTypeInfoModifier.cs:11-34]`.
- `PriceFieldOpenApiSchemaTransformer` (`Taza.Api/Serialization/PriceFieldOpenApiSchemaTransformer.cs`) removes `[PriceField]` camelCase property names from `schema.Required` in `/openapi/v1.json` `[VERIFIED: backend/src/Taza.Api/Serialization/PriceFieldOpenApiSchemaTransformer.cs:11-33]`.
- Apply `[property: PriceField]` on all five money properties listed in `T03-06` and `UT-03-21`:
  - `OrderLineDto`: `[property: PriceField] decimal UnitPrice`, `[property: PriceField] decimal LineTotal`
  - `OrderDto` (list item): `[property: PriceField] decimal Subtotal`, `[property: PriceField] decimal Discount`, `[property: PriceField] decimal TotalAmount`
  - `OrderDetailDto`: `[property: PriceField] decimal Subtotal`, `[property: PriceField] decimal Discount`, `[property: PriceField] decimal TotalAmount`
- **Permission Alignment for `Designer` and `Accountant`:**
  - `PermissionMatrix` grants `OrdersView` (`"orders.view"`) to `FirstManager`, `SecondManager`, `Designer`, and `Accountant` `[VERIFIED: backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:16,31,38]`.
  - `PermissionMatrix` grants `PricesView` (`"prices.view"`) to `FirstManager`, `SecondManager`, and `Accountant` — NOT `Designer` `[VERIFIED: backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:23,30-32,42]`.
  - Therefore `Designer` can call `GET /api/orders` and `GET /api/orders/{id}` and receive all order details with **zero** money keys in JSON, while `Accountant` receives all 5 money keys (`UT-03-21`, `UT-03-22`, `E2E-03-10`).
- **Frontend UI Rule:**
  - Use `<Money value={...} />` (`frontend/src/components/Money.tsx:4-18`), which returns `null` when `value === undefined || value === null`.
  - On `OrderShowPage` and `OrdersPage`, render `data-testid="order-total"` conditionally (`{order.totalAmount !== undefined && <span data-testid="order-total"><Money value={order.totalAmount} /></span>}`) and hide the Unit Price / Line Total table columns (or card rows) when `order.totalAmount === undefined` so `E2E-03-10` passes cleanly.

---

### Pattern 5: Orders API Endpoints & Error Codes (`T03-05`, `docs/02-backend-guide.md` §7)

| Endpoint | Policy | Notes |
|---|---|---|
| `GET /api/orders` | `Permissions.OrdersView` | Filters: `status` (`OrderStatus?`), `category` (`OrderCategory?`), `clientId` (`Guid?`), `overdue` (`bool?`), `q` (`string?`), `page` (`1`), `pageSize` (`20`); returns `PagedResult<OrderDto>` (`{ items, total }`) |
| `GET /api/orders/{id:guid}` | `Permissions.OrdersView` | Returns `OrderDetailDto` (includes `lines`, `allowedActions`, `blockedActions`, `history`, `specifications`, `isOverdue`, `rowVersion`) |
| `POST /api/orders` | `Permissions.OrdersCreate` | Returns `201 Created` (`/api/orders/{id}`) with `OrderDetailDto` |
| `PATCH /api/orders/{id:guid}` | `Permissions.OrdersCreate` | Editable **only** when `Status == OrderStatus.PendingReview` (otherwise `409 ORDER_LOCKED`); checks `rowVersion` (`409 CONCURRENCY_CONFLICT`) |
| `POST /api/orders/{id:guid}/actions/hold` | `Permissions.OrdersHold` | Body `{ reason, rowVersion? }`; empty reason → `400 ORDER_REASON_REQUIRED` |
| `POST /api/orders/{id:guid}/actions/resume` | `Permissions.OrdersHold` | Body `{ rowVersion? }` (or empty body `{}`); non-held → `409 ORDER_INVALID_TRANSITION` |
| `POST /api/orders/{id:guid}/actions/cancel` | `Permissions.OrdersCancel` | Body `{ reason, rowVersion? }`; FM → `403 AUTH_FORBIDDEN` (policy + domain check); empty reason → `400 ORDER_REASON_REQUIRED` |
| `POST /api/orders/{id:guid}/duplicate` | `Permissions.OrdersCreate` | Clones title, client, specifications, lines (same descriptions/kinds/qty/unit/unitPrice/sizeBreakdown), discount, paymentTerms, depositPercent, depositGate, sampleRequired, priority; assigns new `Id`, new `OrderNo` (`TZ-yyyy-nnnnn`), `Status = PendingReview`, initial `create` history row; deadline defaults to `max(source.Deadline, today)` if source deadline is in the past |

**Error code verification against `docs/02-backend-guide.md` §7 and `ProblemDetailsMapper.cs`:**

| Error Code | HTTP Status | `docs/02-backend-guide.md` §7 | `ProblemDetailsMapper.cs` Behavior |
|---|---|---|---|
| `VALIDATION_FAILED` | `400` | Line 150 (`400`) `[VERIFIED: docs/02-backend-guide.md:150]` | `code == "VALIDATION_FAILED"` → `400` `[VERIFIED: backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs:61-63]` |
| `ORDER_REASON_REQUIRED` | `400` | Line 151 (`400`) `[VERIFIED: docs/02-backend-guide.md:151]` | `code.EndsWith("_REQUIRED", StringComparison.Ordinal)` → `400` `[VERIFIED: backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs:61-63]` |
| `AUTH_FORBIDDEN` | `403` | Line 158 (`403`) `[VERIFIED: docs/02-backend-guide.md:158]` | `"AUTH_FORBIDDEN"` → `403` `[VERIFIED: backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs:69]` |
| `NOT_FOUND` | `404` | Line 160 (`404`) `[VERIFIED: docs/02-backend-guide.md:160]` | `"NOT_FOUND"` → `404` `[VERIFIED: backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs:70]` |
| `ORDER_INVALID_TRANSITION` | `409` | Line 161 (`409`) `[VERIFIED: docs/02-backend-guide.md:161]` | `code.StartsWith("ORDER_", StringComparison.Ordinal)` → `409` `[VERIFIED: backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs:74-76]` |
| `ORDER_LOCKED` | `409` | Line 166 (`409`) `[VERIFIED: docs/02-backend-guide.md:166]` | `code.StartsWith("ORDER_", StringComparison.Ordinal)` → `409` `[VERIFIED: backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs:74-76]` |
| `CONCURRENCY_CONFLICT` | `409` | Line 179 (`409`) `[VERIFIED: docs/02-backend-guide.md:179]` | `"CONCURRENCY_CONFLICT"` → `409` `[VERIFIED: backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs:73]` |

All 7 error codes already exist in `docs/02-backend-guide.md` §7 and map accurately in `ProblemDetailsMapper.cs`.

---

### Pattern 6: Frontend Components & Responsive Design (`T03-09`..`T03-11`, `docs/05-ui-screens.md` D1–D4, D10, E4)

1. **`StatusBadge.tsx` (`docs/05-ui-screens.md` §1 lines 38–49 & `theme.ts`):**
   Use exact palette tokens from `frontend/src/theme.ts`:
   - `pendingReview`: `bg = palette.surface` (`#989DAA`), `color = palette.primary` (`#191D23`)
   - `designInProgress`, `proofUploaded`, `sampleInProduction`, `massProductionActive`: `bg = palette.accent` (`#57707A`), `color = '#FFFFFF'`
   - `awaitingDesignApproval`, `awaitingSampleApproval`: `bg = palette.warning` (`#A8803A`), `color = '#FFFFFF'`
   - `designApproved`, `sampleReady`, `sampleApproved`, `productionCompleted`, `readyForDelivery`: `bg = palette.success` (`#4F7A5F`), `color = '#FFFFFF'`
   - `deliveredAndClosed`: `bg = palette.primary` (`#191D23`), `color = '#FFFFFF'`
   - `onHold`: `bg = palette.muted` (`#C5BAC4`), `color = palette.primary` (`#191D23`)
   - `cancelled`: `bg = palette.danger` (`#A6474A`), `color = '#FFFFFF'`
   Label via `t('orders.statuses.' + status)` rendered in a pill `<Tag style={{ borderRadius: 999, border: 'none', backgroundColor, color }}>`.
2. **`DualDatePicker.tsx`:**
   - Form value: Gregorian `"YYYY-MM-DD"` string (matches API `DateOnly`).
   - Primary control: native `<Input type="date" size="large" />` (Gregorian) + synchronized Ethiopian Year/Month/Day `<Select>`/`<InputNumber>` controls (or toggleable primary input per `user.calendarPref` showing the counterpart via `<DualDate value={value} />` live beneath).
   - **Why avoid bare AntD `<DatePicker>` popup:** On `360×640` phones, AntD's fixed-width calendar popover can cause horizontal overflow or awkward tap targets, whereas `<Input type="date">` + wrapping Ethiopian selects stay 100% inside the single-column form and work cleanly with Playwright `.fill('2026-12-05')`.
3. **`orders-board` (`T03-10`, `E2E-03-05`):**
   - Rendered inside `OrdersPage` (`frontend/src/pages/orders/index.tsx`) when Board view is active (`Segmented` toggle between List and Board).
   - **Desktop/Tablet (`>= md`, `useMediaQuery('(min-width: 768px)')`):** Horizontal flex row inside `.orders-board-scroll { min-width: 0; overflow-x: auto; display: flex; gap: 16px; }` with status columns (e.g., `pendingReview`, active workflow columns, `onHold`, `cancelled`), each holding `<Card data-testid="order-card">` items. Because scrolling happens inside `.orders-board-scroll` (`min-width: 0` on `.shell-main` and `.page-stack`), `documentElement.scrollWidth <= window.innerWidth` holds.
   - **Mobile/Small (`< md`):** AntD `<Segmented>` status filter inside a `min-width: 0; overflow-x: auto;` wrapper (or responsive wrapping tab pills) showing the selected status (defaulting to `pendingReview` or first status with orders, ensuring `"Pending review"` is selectable/active) + stacked `<Card data-testid="order-card">` items (`E2E-03-05`).
4. **Create / Edit Form (`T03-09`, `E2E-03-01`, `E2E-03-02`, `E2E-03-12`, `E2E-03-13`, `E2E-03-14`):**
   - Single column on `< md`, two columns on `>= lg` (`.user-form-grid` pattern in `index.css:266-271`), with bottom padding on `< md` (`padding-bottom: 84px`) so sticky `<MobileActionBar>` (`order-save`, `size="large"`, `block={!desktop}`) never obscures inputs (`E2E-03-12`).
   - Client `<Select showSearch optionFilterProp="label">` fetching clients (`listClients` with `pageSize=100` + remote search on `onSearch` so any client is findable).
   - `Form.List` for `lines`:
     - `data-testid="order-line-add"` button (`size="large"`).
     - Each line rendered inside an AntD `<Card size="small">` (stacks cleanly on `360px` phones, `E2E-03-14`).
     - `data-testid="order-line-kind"` (`Select`: `Print`, `Garment`, `Service`), description, quantity (`InputNumber min={0.001}`), unit, unitPrice (`InputNumber min={0}`).
     - When `kind === 'garment'`: render `data-testid="order-line-sizes"` container with wrapping CSS grid (`grid-template-columns: repeat(auto-fill, minmax(72px, 1fr)); gap: 8px;`) for common garment sizes (`XS`, `S`, `M`, `L`, `XL`, `XXL` or custom size entries). On submit, omit `0`/blank size entries and convert numeric values before sending `sizeBreakdown`, while validating `sum === quantity` both in AntD custom validator (so `E2E-03-02` sees an immediate error on sizes) and in backend FluentValidation (`UT-03-10`).
   - Read-only derived category `<Tag data-testid="order-category">`: watches `Form.useWatch('lines', form)` and renders `Printing` / `Garment` / `Mixed` (or empty/neutral if only `Service`).
   - Attachments section: informational stub card (`t('orders.attachmentsStub')` noting MinIO file upload arrives in `P04`, `T03-09`).
5. **`OrderShowPage` & `AllowedActions` (`T03-11`, `E2E-03-06..08`, `E2E-03-10`, `E2E-03-11`):**
   - Header: Order number (`TZ-...`), client name link, `<StatusBadge status={order.status} testId="order-status-badge" />`, `<Tag data-testid="order-category">`, `<DualDate value={order.deadline} />`, conditional `<Tag data-testid="order-overdue-tag" color="error">`, edit button (only when `canCreate && order.status === 'pendingReview'`), and `data-testid="order-duplicate"` button (only when `canCreate`).
   - Progress stepper: AntD `<Steps size="small" ... />` (`Intake`, `Design`, `Sample`, `Production`, `Payment`, `Delivery` per `docs/05-ui-screens.md` D4), `direction={desktop ? 'horizontal' : 'vertical'}` or responsive compact layout so it never overflows `360px`.
   - Lines table/cards + quotation summary using `<Money />` (with `data-testid="order-total"` omitted completely when `order.totalAmount === undefined` for `Designer`).
   - `<AllowedActions>`:
     - Enabled buttons: `data-testid={'action-' + action}` (`size="large"`, `danger={action === 'cancel'}`).
     - Clicking `hold` or `cancel` opens reason dialog (`Modal` on `>= md`, bottom `Drawer` on `< md`) with `<Form>` containing `<Input.TextArea data-testid="reason-input" />` (required rule so empty submit shows `.ant-form-item-explain-error` without changing order status, `E2E-03-07`) and `<Button data-testid="reason-confirm" danger={pendingAction === 'cancel'} />`.
     - Disabled buttons for `order.blockedActions`: `<Button disabled size="large" data-testid={'action-' + b.action}>` + `<Typography.Text type="secondary" data-testid="action-blocked-reason">{t('errors.' + b.code)}</Typography.Text>` underneath (`T03-11`).
   - `<Timeline data-testid="order-timeline">`: displays `order.history` entries chronologically with status badge/label, actor name, note/reason, and `<DualDate value={...} />`.
6. **i18n Keys (`en.json` & `am.json`):**
   - Add `orders.*` namespace (`statuses.*`, `categories.*`, `lineKinds.*`, `priorities.*`, `paymentTerms.*`, `depositGates.*`, `materialStatuses.*`, `paymentStatuses.*`, `fields.*`, `actions.*`, `board.*`, `filters.*`, `stepper.*`, `validation.*`, `attachmentsStub`) and `errors.*` keys (`ORDER_INVALID_TRANSITION`, `ORDER_REASON_REQUIRED`, `ORDER_LOCKED`, `CONCURRENCY_CONFLICT`) in **both** `en.json` and `am.json` (verified by `VT-01-03` key-parity test and `eslint-plugin-i18next`).

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---|---|---|---|
| Price redaction per role | Manual `if (canViewPrices)` branching in mappers or separate DTO classes | `[property: PriceField]` + existing `PriceFieldJsonTypeInfoModifier` + `PriceFieldOpenApiSchemaTransformer` | Single OpenAPI schema, fail-closed omission (no `null` leak), zero risk of forgetting nested `OrderLineDto` `[VERIFIED: backend/src/Taza.Api/Serialization/PriceFieldJsonTypeInfoModifier.cs:11-34]` |
| Ethiopian calendar date math | Custom leap/month arithmetic in order components | Existing `EthiopianCalendar.cs` & `frontend/src/lib/ethiopianCalendar.ts` (`fromGregorian`, `toGregorian`, `formatEthDate`) | Already verified across 2020–2030 including `Pagume 5/6` leap years `[VERIFIED: frontend/src/lib/ethiopianCalendar.ts:19-65]` |
| Responsive list/card switching | Custom window resize listeners | Existing `<ResponsiveList>` & `<MobileActionBar>` & `useMediaQuery` | Already handles `>= 768px` table vs `< 768px` card list and sticky bottom bar `[VERIFIED: frontend/src/components/ResponsiveList.tsx:16-43]` |
| Validation error mapping | Manual ProblemDetails JSON building | `ValidationErrors.From(validation)` + `ProblemDetailsMapper.ToResult(...)` | Already maps camelCase field dictionaries and `ORDER_*` / `*_REQUIRED` / `CONCURRENCY_CONFLICT` HTTP statuses `[VERIFIED: backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs:36-79]` |
| Sequential order numbers | `COUNT(*) + 1` or `MAX(order_no) + 1` queries | PostgreSQL per-year `SEQUENCE` (`CREATE SEQUENCE IF NOT EXISTS order_no_seq_{yyyy}` + `nextval`) | `COUNT`/`MAX` races under concurrent `POST /api/orders` calls; PostgreSQL sequences are lock-free/atomic |

---

## Common Pitfalls

### Pitfall 1: Breaking `OrderStateMachineConsistencyTests` or Leaking Future Transitions into `allowedActions`
- **What goes wrong:** Modifying `OrderStateMachine.Transitions` keys/roles breaks `P01` test `OrderStateMachineConsistencyTests`. Conversely, exposing P04+ transitions (like `"start-design"` for `SecondManager`) in `allowedActions` during `P03` exposes unimplemented action buttons in `OrderShowPage` and breaks expectations on `PendingReview` orders.
- **How to avoid:** Keep `OrderStateMachine.Transitions` (all 18 rows) untouched for `OrderStateMachineConsistencyTests`, while having `OrderStateMachine.Apply` and `OrderStateMachine.Actions` consult an explicit active-actions registry containing only `{ "hold", "resume", "cancel" }` in `P03`.
- **Warning signs:** `dotnet test --filter "Phase=P01"` fails, or `sm` sees an `action-start-design` button in `E2E-03-08`.

### Pitfall 2: `order_no_seq_{yyyy}` Not Reset by `POST /api/test/reset`
- **What goes wrong:** `IdentitySeedService.ResetAsync()` runs `TRUNCATE TABLE ... RESTART IDENTITY;` `[VERIFIED: backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs:54-59]`. In PostgreSQL, `RESTART IDENTITY` resets only sequences owned by the truncated tables (`SERIAL`/`IDENTITY`), NOT standalone sequences created via `CREATE SEQUENCE order_no_seq_2026`. Order numbers increment indefinitely across test runs.
- **How to avoid:** In `IdentitySeedService.ResetAsync()`, include `order_status_histories, order_lines, orders` in `TRUNCATE` AND execute a `DO $$ ... DROP SEQUENCE IF EXISTS ... $$` block for `sequence_name LIKE 'order_no_seq_%'`.
- **Warning signs:** After `resetDb`, the first order is `TZ-2026-00008` instead of `TZ-2026-00001`.

### Pitfall 3: Npgsql 10 `jsonb` Mapping Without `EnableDynamicJson()`
- **What goes wrong:** Mapping `Dictionary<string, decimal>` (`SizeBreakdown`) or `OrderSpecifications` directly with `.HasColumnType("jsonb")` throws `NotSupportedException` at runtime because `Taza.Infrastructure/DependencyInjection.cs` does not configure `NpgsqlDataSourceBuilder.EnableDynamicJson()`.
- **How to avoid:** Configure explicit EF Core `HasConversion` (STJ `JsonSerializer.Serialize`/`Deserialize`) + `.HasColumnType("jsonb")` + `ValueComparer` in `TazaDbContext.OnModelCreating`.
- **Warning signs:** `POST /api/orders` fails with 500 `NotSupportedException` or `PATCH /api/orders/{id}` silently drops `SizeBreakdown` edits because no `ValueComparer` is registered.

### Pitfall 4: `DbUpdateConcurrencyException` Hitting `ExceptionHandlingMiddleware` as 500 Instead of 409 `CONCURRENCY_CONFLICT`
- **What goes wrong:** `ExceptionHandlingMiddleware.cs` maps unhandled exceptions to `500 INTERNAL_ERROR` `[VERIFIED: backend/src/Taza.Api/Middleware/ExceptionHandlingMiddleware.cs:17-34]`. If `SaveChangesAsync()` throws `DbUpdateConcurrencyException`, clients receive 500 instead of `409 CONCURRENCY_CONFLICT`.
- **How to avoid:** Check `command.RowVersion != order.RowVersion` in handlers AND catch `DbUpdateConcurrencyException` in `OrderHandlers` / `TazaDbContext.WithTransactionAsync` (or map it in `OrderRepository`/`UnitOfWork`) to return `Result.Failure(new DomainError("CONCURRENCY_CONFLICT", ...))`.

### Pitfall 5: `360×640` Horizontal Overflow in `orders-board`, `DualDatePicker`, or `order-line-sizes`
- **What goes wrong:** AntD `<Segmented>`, wide `<Steps>`, fixed-width AntD `<DatePicker>` popups, or multi-column size grids push `document.documentElement.scrollWidth > 360`, failing `expectNoHorizontalScroll(page)`.
- **How to avoid:**
  1. On `< md`, render `orders-board` status `<Segmented>` inside a `max-width: 100%; overflow-x: auto;` container (or `Select`/wrapping chips) + stacked `<Card>` list.
  2. On `< md`, stack each order line as a `<Card>`, wrap `order-line-sizes` with `grid-template-columns: repeat(auto-fill, minmax(72px, 1fr))`, and keep `MobileActionBar` sticky with bottom form padding.
  3. On `DualDatePicker`, avoid fixed-width calendar popups on mobile; use `<Input type="date">` + wrapping Ethiopian `<Select>`s.

### Pitfall 6: `DateOnly` / `TimeProvider` Timezone Drift on `isOverdue` and Deadline Validation
- **What goes wrong:** Using `DateTime.UtcNow.Date` instead of `timeProvider.GetAddisAbabaToday()` causes UTC/EAT (`+03:00`) day-boundary mismatches and breaks `POST /api/test/clock` in `E2E-03-04`.
- **How to avoid:** Always use `timeProvider.GetAddisAbabaToday()` (`Taza.Domain/Common/TimeProviderExtensions.cs:8-16`) in `CreateOrderValidator`, `UpdateOrderValidator`, `Order.IsOverdue(today)`, `OrderDto`/`OrderDetailDto` mappers, and `OrderRepository.ListAsync` `overdue` filtering.

### Pitfall 7: `E2E-03-07` Empty Reason Submits Without Visible Field Error
- **What goes wrong:** If the hold/cancel dialog calls the API without a client-side required check on `reason-input`, `notification.error` toast fires instead of an inline form field error (`.ant-form-item-explain-error`).
- **How to avoid:** Wrap `reason-input` in `<Form.Item name="reason" rules={[{ required: true, whitespace: true, message: t('errors.ORDER_REASON_REQUIRED') }]}>` inside `AllowedActions` (and still enforce `ORDER_REASON_REQUIRED` on the server for direct API callers).

---

## Code Examples

### 1. OrderStateMachine Active P03 Rules & `Actions` Projection (`Taza.Domain/Orders/OrderStateMachine.cs`)

```csharp
// Preserves existing Transitions dictionary (lines 26-162) for OrderStateMachineConsistencyTests
public sealed record OrderActionContext(Role Role, Guid UserId, DateTimeOffset At, string? Reason = null);

public sealed record BlockedAction(string Action, string Code);

public sealed record OrderActionsResult(
    IReadOnlyList<string> AllowedActions,
    IReadOnlyList<BlockedAction> BlockedActions);

// Active P03 rules: "hold", "resume", "cancel"
// Apply order: (1) valid (FromStatus, action) -> else ORDER_INVALID_TRANSITION
//              (2) role in Transitions[action].AllowedRoles -> else AUTH_FORBIDDEN
//              (3) state guards -> else guard code
//              (4) input guards (Reason required for hold/cancel) -> else ORDER_REASON_REQUIRED
// Actions(order, role): checks (1) + (2) + (3) ONLY (never input guards like Reason)
```

### 2. Garment `SizeBreakdown` & `MidpointRounding.AwayFromZero` (`Taza.Domain/Orders/`)

```csharp
public static decimal CalculateLineTotal(decimal quantity, decimal unitPrice) =>
    Math.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);

public static OrderCategory DeriveCategory(IReadOnlyList<OrderLine> lines)
{
    var hasPrint = lines.Any(l => l.Kind == OrderLineKind.Print);
    var hasGarment = lines.Any(l => l.Kind == OrderLineKind.Garment);
    return (hasPrint, hasGarment) switch
    {
        (true, true) => OrderCategory.Mixed,
        (true, false) => OrderCategory.Printing,
        (false, true) => OrderCategory.Garment,
        _ => throw new InvalidOperationException("At least one Print or Garment line is required."),
    };
}
```

### 3. `[PriceField]` Order DTOs (`Taza.Application/Features/Orders/OrderDtos.cs`)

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

public sealed record OrderDetailDto(
    Guid Id,
    string OrderNo,
    Guid ClientId,
    string ClientName,
    OrderCategory Category,
    string Title,
    OrderSpecificationsDto Specifications,
    DateOnly Deadline,
    OrderPriority Priority,
    OrderStatus Status,
    OrderStatus? PreviousStatus,
    MaterialStatus MaterialStatus,
    PaymentTerms PaymentTerms,
    int DepositPercent,
    DepositGate DepositGate,
    PaymentStatus PaymentStatus,
    bool SampleRequired,
    int DesignRevisions,
    int SampleRevisions,
    Guid? AssignedDesignerId,
    [property: PriceField] decimal Subtotal,
    [property: PriceField] decimal Discount,
    [property: PriceField] decimal TotalAmount,
    bool IsOverdue,
    int RowVersion,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderLineDto> Lines,
    IReadOnlyList<OrderStatusHistoryDto> History,
    IReadOnlyList<string> AllowedActions,
    IReadOnlyList<BlockedActionDto> BlockedActions);
```

---

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|---|---|---|---|---|
| .NET SDK | `Taza.sln` build & `dotnet test` | ✓ | `10.0.403` `[VERIFIED: dotnet --version]` | — |
| Node.js / npm | `frontend` build, Vitest, ESLint, Playwright | ✓ | `v24.16.0` `[VERIFIED: node --version]` | — |
| Docker Compose (`postgres`, `minio`, `nginx`, `api`) | E2E gate (`docker-compose.test.yml`) | ✓ (from `P00`–`P02`) `[VERIFIED: scripts/verify-phase.ps1:27]` | Compose v2 | — |

---

## Validation Architecture

### Test Framework

| Property | Value |
|---|---|
| Backend Unit Framework | xUnit `2.9.3` + Shouldly `4.3.0` + `FakeTimeProvider` (`10.11.1`) `[VERIFIED: backend/tests/Taza.Application.Tests/Taza.Application.Tests.csproj:12-15]` |
| Frontend Utility Framework | Vitest `5.1.2` `[VERIFIED: frontend/package.json:49]` |
| E2E Framework | Playwright `1.65.2` across 4 viewports (`desktop`, `tablet`, `mobile`, `small`) `[VERIFIED: frontend/package.json:37; docs/04-test-strategy.md:15-21]` |
| Quick Run Commands | `dotnet test backend/Taza.sln --filter "Phase=P03"` and `npm --prefix frontend run test:unit` `[VERIFIED: scripts/verify-phase.ps1:23,26]` |
| Full Phase Gate Command | `./scripts/verify-phase.ps1 -Phase P03` `[VERIFIED: scripts/verify-phase.ps1:1-33]` |

### Phase Requirements → Complete Task & Test Map

#### Backend Unit Tests (`[Trait("Phase", "P03")]`) — 27 Tests

| ID | Task | Class | Method | Given / When / Then |
|---|---|---|---|---|
| `UT-03-01` | `T03-01` | `OrderTests` | `Create_ValidInput_StartsPendingReviewWithDefaults` | `Status=PendingReview`, `MaterialStatus=NotDefined`, `PaymentStatus=Unpaid`, `SampleRequired=true`, `DepositGate=BeforeProduction`, `DepositPercent=50` |
| `UT-03-02` | `T03-01` | `OrderTests` | `Create_WritesInitialHistoryRow` | One history row (`FromStatus=null`, `ToStatus=PendingReview`, `Action="create"`) |
| `UT-03-03` | `T03-04` | `QuotationTests` | `LineTotal_IsQuantityTimesUnitPrice` | `1000 × 12.50` → `12500.00m` |
| `UT-03-04` | `T03-04` | `QuotationTests` | `LineTotal_RoundsHalfAwayFromZero` | `3 × 0.005` → `0.02m` |
| `UT-03-05` | `T03-04` | `QuotationTests` | `Total_IsSubtotalMinusDiscount` | `12500 + 2500`, discount `1000` → `14000m` |
| `UT-03-06` | `T03-04` | `QuotationTests` | `Discount_GreaterThanSubtotal_Fails` | → `VALIDATION_FAILED` |
| `UT-03-07` | `T03-05` | `CreateOrderValidatorTests` | `Deadline_InPast_Fails` | `FakeTime 2026-11-28`, deadline `2026-11-27` → fails (`VALIDATION_FAILED`) |
| `UT-03-08` | `T03-04` | `CreateOrderValidatorTests` | `LineQuantity_Zero_Fails` | Quantity `0` → fails |
| `UT-03-09` | `T03-01` | `CreateOrderValidatorTests` | `DepositPercent_Outside1To100_FailsWhenTermsDeposit` | Terms `Deposit`: `0` → fails; `101` → fails |
| `UT-03-10` | `T03-04` | `CreateOrderValidatorTests` | `GarmentLineSizeBreakdown_MustSumToLineQuantity` | Garment qty `100`, sizes `S:40, M:40, L:10` → fails |
| `UT-03-11` | `T03-02` | `OrderStateMachineTests` | `Hold_FromPendingReview_StoresPreviousStatus` | `Status=OnHold`, `PreviousStatus=PendingReview` |
| `UT-03-12` | `T03-02` | `OrderStateMachineTests` | `Hold_WithoutReason_ReturnsReasonRequired` | → `ORDER_REASON_REQUIRED` |
| `UT-03-13` | `T03-02` | `OrderStateMachineTests` | `Resume_FromOnHold_ReturnsToPreviousStatus` | `Status=PendingReview`, `PreviousStatus=null` |
| `UT-03-14` | `T03-02` | `OrderStateMachineTests` | `Resume_WhenNotOnHold_ReturnsInvalidTransition` | → `ORDER_INVALID_TRANSITION` |
| `UT-03-15` | `T03-02` | `OrderStateMachineTests` | `Cancel_BySecondManager_MovesToCancelled` | With reason → `Cancelled` |
| `UT-03-16` | `T03-02` | `OrderStateMachineTests` | `Cancel_ByFirstManager_ReturnsForbidden` | → `AUTH_FORBIDDEN` |
| `UT-03-17` | `T03-02` | `OrderStateMachineTests` | `AnyAction_OnCancelledOrder_ReturnsInvalidTransition` | `hold`/`resume`/`cancel` on `Cancelled` → `ORDER_INVALID_TRANSITION` |
| `UT-03-18` | `T03-02` | `OrderStateMachineTests` | `AllowedActions_ForFirstManagerOnPendingReview_IsHoldOnly` | Exactly `["hold"]` |
| `UT-03-19` | `T03-02` | `OrderStateMachineTests` | `AllowedActions_ForPrintOperator_IsEmpty` | `[]` |
| `UT-03-20` | `T03-03` | `OrderNumberGeneratorTests` | `Next_FormatsYearAndFiveDigitSequence` | Fake sequence `7`, year `2026` → `"TZ-2026-00007"` |
| `UT-03-21` | `T03-06` | `OrderDtoMapperTests` | `Map_ForDesigner_OmitsAllMoneyFields` | Serialized JSON contains none of `unitPrice`, `lineTotal`, `subtotal`, `discount`, `totalAmount` |
| `UT-03-22` | `T03-06` | `OrderDtoMapperTests` | `Map_ForAccountant_IncludesMoneyFields` | All 5 money keys present |
| `UT-03-23` | `T03-07` | `OverdueTests` | `IsOverdue_DeadlinePassedAndOpen_True` | Deadline `2026-11-27`, today `2026-11-28`, `PendingReview` → `true` |
| `UT-03-24` | `T03-07` | `OverdueTests` | `IsOverdue_Cancelled_False` | → `false` |
| `UT-03-25` | `T03-01` | `OrderTests` | `Category_DerivedFromLines` | Print only → `Printing`; Garment only → `Garment`; Print + Garment (+ Service) → `Mixed` |
| `UT-03-26` | `T03-04` | `CreateOrderValidatorTests` | `ServiceLinesOnly_Fails` | One `Service` line → `VALIDATION_FAILED` |
| `UT-03-27` | `T03-02` | `OrderStateMachineTests` | `Actions_ReturnsAllowedAndBlockedLists` | `fm` on `PendingReview` → allowed `["hold"]`, blocked `[]` |

#### Playwright E2E Tests (`frontend/e2e/tests/p03-orders.spec.ts`) — 14 Tests

| ID | Task | Title & Tags | Key Assertions |
|---|---|---|---|
| `E2E-03-01` | `T03-05`, `T03-09`, `T03-11` | `manager creates a printing order with quotation @P03` | `orders-create` → `order-save` → number `TZ-\d{4}-\d{5}`, `order-category` = Printing, `order-status-badge` = Pending review, `order-total` = 12,500.00 ETB |
| `E2E-03-02` | `T03-04`, `T03-09` | `garment line requires size breakdown summing to its quantity @P03` | Garment qty 100 (`S40 M40 L10`) shows size error; fix `L20` → saves |
| `E2E-03-03` | `T03-05`, `T03-10` | `order list filters by category and status @P03` | Seed 2 orders (`Printing`, `Garment`), filter `Garment` → 1 result |
| `E2E-03-04` | `T03-07`, `T03-10` | `overdue orders are highlighted @P03` | `setClock` now; create deadline +1 day; `setClock` +3 days → `order-overdue-tag` visible |
| `E2E-03-05` | `T03-10` | `board view groups orders by status @P03` | Open `orders-board`: card in `"Pending review"`; on `small`: segmented filter shown, zero horizontal scroll |
| `E2E-03-06` | `T03-02`, `T03-08`, `T03-11` | `manager puts order on hold and resumes @P03` | Seed `order-pending-printing`; `action-hold` → `"Client travelling"` → `reason-confirm` → `action-resume`; `order-timeline` has both entries |
| `E2E-03-07` | `T03-02`, `T03-11` | `hold without reason is blocked @P03` | Submit empty reason dialog → field error; status unchanged |
| `E2E-03-08` | `T03-02`, `T03-11` | `first manager has no cancel button; second manager cancels @P03` | `fm`: `action-cancel` absent; `sm`: `action-cancel` with reason → `Cancelled`, no action buttons remain |
| `E2E-03-09` | `T03-02`, `T03-05` | `api rejects resume on non-held order @P03 @api` | `apiAs(fm)` POST resume on `PendingReview` → `409 ORDER_INVALID_TRANSITION` |
| `E2E-03-10` | `T03-06`, `T03-11` | `designer sees order without prices @P03` | `apiAs(designer1)` GET order omits `totalAmount`/`unitPrice`; UI as designer has `order-total` absent |
| `E2E-03-11` | `T03-05`, `T03-11` | `re-order duplicates specifications @P03` | `fm` clicks `order-duplicate` → new order number, same title/lines, status `Pending review` |
| `E2E-03-12` | `T03-09` | `order form is single column and save bar sticky on small screens @P03 @floor` | `small` viewport: `mobile-action-bar` visible with `order-save` >= 44 px, zero horizontal scroll |
| `E2E-03-13` | `T03-01`, `T03-09` | `mixed order with print, garment and service lines @P03` | Print + Garment + Service → `order-category` = Mixed, 3 lines, `order-total` = 40,000.00 ETB, filter `Mixed` lists it |
| `E2E-03-14` | `T03-09` | `order lines editor works on small phones @P03 @floor` | `small` viewport: add Garment line with sizes → lines stack as cards, `order-line-sizes` wraps, zero horizontal scroll |

**Required `data-testid` inventory (18 total, verbatim from `docs/phases/P03-orders-intake.md:74`):**
`orders-create`, `order-save`, `order-status-badge`, `order-total`, `order-overdue-tag`, `orders-board`, `order-card`, `action-<action>`, `reason-input`, `reason-confirm`, `order-timeline`, `order-duplicate`, `mobile-action-bar`, `order-category`, `order-line-add`, `order-line-kind`, `order-line-sizes`, `action-blocked-reason`.

### Sampling Rate
- **Per task commit:** `dotnet test backend/Taza.sln --filter "Phase=P03"` + `npm --prefix frontend run test:unit` + `npm --prefix frontend run lint` + `npm --prefix frontend run typecheck`.
- **Phase gate:** `./scripts/verify-phase.ps1 -Phase P03` (builds, checks `dotnet format`, runs P03 unit + Vitest + P03 E2E on all 4 viewports, then full P00–P03 regression).

### Wave 0 Gaps
- [ ] `backend/tests/Taza.Domain.Tests/Orders/` (`OrderTests.cs`, `QuotationTests.cs`, `OrderStateMachineTests.cs`, `OverdueTests.cs`)
- [ ] `backend/tests/Taza.Application.Tests/Features/Orders/` (`CreateOrderValidatorTests.cs`, `OrderNumberGeneratorTests.cs`, `OrderDtoMapperTests.cs`)
- [ ] `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` (`FakeOrderRepository`, `FakeOrderNumberGenerator`, `FakeOrderYearSequence`, `OrderBuilder`)
- [ ] `frontend/e2e/tests/p03-orders.spec.ts`
- [ ] Seed scenario `"order-pending-printing"` in `MasterDataSeedService.cs` + sequence/table cleanup in `IdentitySeedService.ResetAsync`

---

## Security Domain

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---|---|---|
| V2 Authentication | No (handled in `P01`) | Existing `JwtBearerEvents.OnTokenValidated` + `UserAuthSnapshot` `[VERIFIED: backend/src/Taza.Api/Program.cs:143]` |
| V3 Session Management | No (handled in `P01`) | Existing `httpOnly` refresh cookie + in-memory JWT |
| V4 Access Control | **Yes** | Route policies (`Permissions.OrdersView`, `OrdersCreate`, `OrdersHold`, `OrdersCancel`) + `ICurrentUser` handler checks + `OrderStateMachine` role check + `[PriceField]` omission for `!prices.view` `[VERIFIED: backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:9-82]` |
| V5 Input Validation | **Yes** | FluentValidation (`CreateOrderValidator`, `UpdateOrderValidator`, reason/discount/quantity/size-sum bounds) + EF Core parameterized queries + escaped `ILike` wildcards |
| V6 Cryptography | No | UUID v7 keys (`Guid.CreateVersion7()`), no crypto added in P03 |

### Known Threat Patterns for P03

| Pattern | STRIDE | Standard Mitigation |
|---|---|---|
| Price leakage via JSON `null`, nested `OrderLineDto`, or OpenAPI client | Information Disclosure | `[property: PriceField]` on all 5 money properties + `PriceFieldJsonTypeInfoModifier` (omits keys) + `UT-03-21` / `E2E-03-10` |
| Unauthorized `cancel` by `FirstManager` or state-machine bypass | Elevation of Privilege | `Permissions.OrdersCancel` policy on `/actions/cancel` + `OrderStateMachine` `AllowedRoles` check (`AUTH_FORBIDDEN`) |
| Client-forged `subtotal`, `discount`, `totalAmount`, or `category` | Tampering | Server ignores any client-computed totals/category; `Order.Create`/`Update` derives `Category` and computes `LineTotal`/`Subtotal`/`TotalAmount` from validated inputs |
| SQL injection in dynamic year sequence name | Tampering | Strict integer validation (`2000 <= year <= 9999`) formatting `order_no_seq_{year:D4}` — zero user input reaches sequence DDL |
| Lost-update race on concurrent `PATCH /api/orders/{id}` or transitions | Tampering / Repudiation | Optimistic concurrency token (`RowVersion`) returning `409 CONCURRENCY_CONFLICT` |

---

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|---|---|---|
| A1 | `OrderPriority` enum values are `Low`, `Normal`, `High`, `Urgent` (default `Normal`) since `docs/02-backend-guide.md` §2 lists `Priority` on `Order` without enumerating values. | Standard Stack / Pattern 3 | Low — UI dropdown + DB string enum easily maps any agreed priority labels; no UT/E2E test asserts a specific priority value other than default. |
| A2 | `Order.Specifications` (`jsonb`) stores `Description` (`string?`) plus optional extensible key-value notes/specs as needed by `T03-09` ("description") and `E2E-03-11` ("re-order duplicates specifications"). | Pattern 3 / Code Examples | Low — `OrderSpecifications` `jsonb` object can carry `Description` cleanly and expand in P04–P12 without schema migrations. |

---

## Open Questions

1. **None blocking planning.** All P03 tasks (`T03-01`..`T03-11`), 27 unit tests (`UT-03-01`..`UT-03-27`), 14 E2E tests (`E2E-03-01`..`E2E-03-14`), 18 `data-testid`s, and error codes (`ORDER_REASON_REQUIRED`, `ORDER_INVALID_TRANSITION`, `ORDER_LOCKED`, `CONCURRENCY_CONFLICT`, `VALIDATION_FAILED`, `AUTH_FORBIDDEN`, `NOT_FOUND`) are unambiguously specified in `docs/phases/P03-orders-intake.md` and `docs/02-backend-guide.md`.

---

## Sources

### Primary (HIGH confidence — Verified from Repo Specs & Codebase)
- [docs/phases/P03-orders-intake.md](../../../docs/phases/P03-orders-intake.md) — Tasks `T03-01`..`T03-11`, `UT-03-01`..`UT-03-27`, `E2E-03-01`..`E2E-03-14`, `data-testid`s
- [docs/01-conventions-and-tdd.md](../../../docs/01-conventions-and-tdd.md) — Mandatory TDD rules, naming conventions, phase gate
- [docs/02-backend-guide.md](../../../docs/02-backend-guide.md) — §2 domain model & enums, §4 permissions, §5 `OrderStateMachine`, §7 error codes, §8–§10 conventions & test seams
- [docs/03-frontend-guide.md](../../../docs/03-frontend-guide.md) — Layout, rules, responsive breakpoints, theme rules
- [docs/04-test-strategy.md](../../../docs/04-test-strategy.md) — 4 viewports, `order-pending-printing` seed scenario
- [docs/05-ui-screens.md](../../../docs/05-ui-screens.md) — Palette & badge colour mapping (§1), screens D1–D4, D10, E4
- [docs/decisions/2026-12-17-plan-review-against-tazaServer.md](../../../docs/decisions/2026-12-17-plan-review-against-tazaServer.md) — Mixed orders, `blockedActions` with reason codes
- `backend/src/Taza.Domain/Orders/OrderStateMachine.cs`, `OrderStatus.cs`, `backend/tests/Taza.Application.Tests/Common/Auth/OrderStateMachineConsistencyTests.cs`
- `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs`, `Serialization/PriceFieldJsonTypeInfoModifier.cs`, `Serialization/PriceFieldOpenApiSchemaTransformer.cs`, `Endpoints/TestSupportEndpoints.cs`
- `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs`, `MasterDataSeedService.cs`, `Auth/IdentitySeedService.cs`, `DependencyInjection.cs`
- `frontend/src/components/DualDate.tsx`, `Money.tsx`, `ResponsiveList.tsx`, `MobileActionBar.tsx`, `frontend/src/theme.ts`, `frontend/src/App.tsx`, `frontend/src/providers/dataProvider.ts`
- `scripts/verify-phase.ps1`

---

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — all NuGet and npm dependencies already installed and verified in repo (`P00`–`P02`).
- Architecture & state machine: HIGH — `OrderStateMachine.Transitions`, `PermissionMatrix`, `ProblemDetailsMapper`, and `[PriceField]` infrastructure verified directly in source files.
- Pitfalls & frontend responsiveness: HIGH — verified against `TazaDbContext`, `IdentitySeedService.ResetAsync`, `index.css`, and `DualDate`/`ethiopianCalendar.ts`.

**Research date:** 2026-12-18
**Valid until:** 2027-01-17 (30 days; stable internal domain and pinned stack)
