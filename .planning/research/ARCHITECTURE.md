# Architecture Research

**Domain:** Internal Printing & Garment Order, Production, and Inventory Operations ERP (B2B/B2C job shop)
**Researched:** 2026-12-10
**Confidence:** HIGH (architecture, domain rules, RBAC, state machine, and phase sequence are explicitly specified in repo planning docs; exact NuGet/npm patch versions are LOW / Verify in P00)

## Standard Architecture

### System Overview

Taza uses a modular Clean Architecture monolith (`Taza.sln` on .NET 10) paired with a React + Refine + Ant Design SPA (`frontend/`), backed by PostgreSQL (primary data store + Hangfire job/outbox storage) and MinIO (S3-compatible object storage), served behind an Nginx reverse proxy in Docker Compose.

```
┌────────────────────────────────────────────────────────────────────────────┐
│                   Nginx Reverse Proxy (:8080 in test/prod)                 │
├─────────────────────────────┬──────────────────────────────────────────────┤
│  SPA (React + Refine + AntD)│  /api/* & /hubs/* -> Taza.Api (.NET 10)      │
│  i18n (am/en), DualDate,    │  ┌────────────────────────────────────────┐  │
│  Mobile-First Floor Screens │  │ Taza.Api (Endpoints/, Auth/, SignalR,  │  │
│  OpenAPI-generated client   │  │ Serialization/[PriceField], ProblemDet)│  │
└─────────────────────────────┴──┴───────────────────┬────────────────────┴──┘
                                                     │ calls handlers (Mediator/direct)
                              ┌──────────────────────▼───────────────────────┐
                              │ Taza.Application (Features/, Common/Auth/,   │
                              │ PermissionMatrix, ICurrentUser, Validators)  │
                              └──────────┬───────────────────────┬───────────┘
                                         │ domain rules          │ interfaces
                              ┌──────────▼──────────┐ ┌──────────▼───────────┐
                              │ Taza.Domain         │ │ Taza.Infrastructure    │
                              │ (Aggregates, Enums, │ │ (EF Core Npgsql,       │
                              │  OrderStateMachine, │ │  Identity/JWT/Snapshot,│
                              │  StockLedger,       │ │  MinIO, Hangfire,      │
                              │  PaymentRules)      │ │  Telegram, ClosedXML)  │
                              └─────────────────────┘ └───────┬───────┬──────┘
                                                              │       │
                                            ┌─────────────────▼─┐   ┌─▼────────┐
                                            │ PostgreSQL +      │   │ MinIO S3 │
                                            │ Hangfire Storage  │   │ & Tg Bot │
                                            └───────────────────┘   └──────────┘
```

### Component Responsibilities

| Component | Responsibility | Implementation Pattern | Confidence |
|---|---|---|---|
| `Taza.Domain` | Pure business rules, entities, value objects, `OrderStateMachine`, `StockLedger`, `PaymentRules`, `EthiopianCalendar`, `DomainError`, `Result<T>` | Zero external dependencies; returns `Result<T>` instead of throwing business exceptions; UUID v7 IDs (`Guid.CreateVersion7()`) | HIGH |
| `Taza.Application` | Vertical `Features/` use cases, FluentValidation, `PermissionMatrix` (9 roles), `ICurrentUser`, `[PriceField]`, port interfaces (`IUnitOfWork`, `IFileStore`, `INotifier`, `ITelegramSender`, `IOrderNumberGenerator`, `TimeProvider`) | Depends only on `Taza.Domain`; enforces handler-level RBAC, floor scoping, and ownership rules | HIGH |
| `Taza.Infrastructure` | EF Core `DbContext` (`snake_case`), migrations, row-level locks (`SELECT ... FOR UPDATE`), ASP.NET Core Identity, JWT + `UserAuthSnapshot` cache, Hangfire outbox/recurring jobs, MinIO, Telegram Bot, ClosedXML/QuestPDF | Implements `Taza.Application` interfaces; maps `Order`/`Stock`/`Payment` aggregates to PostgreSQL | HIGH |
| `Taza.Api` | Minimal API / Controller `Endpoints/` groups, policy registration from `PermissionMatrix`, `JwtBearerEvents.OnTokenValidated`, `CurrentUserHttpAdapter`, `System.Text.Json` `[PriceField]` modifier, RFC 7807 `ProblemDetails`, SignalR `/hubs/notifications`, `Testing`-only `/api/test/*` | Thin HTTP/WebSocket edge; exposes `/openapi/v1.json` for `npm run gen:api` | HIGH |
| `Taza.Domain.Tests` & `Taza.Application.Tests` | Pure domain & handler unit tests (`UT-NN-xx`) | xUnit + Shouldly + `FakeTimeProvider` + in-memory fakes; zero DB or HTTP I/O | HIGH |
| `frontend/` | SPA routes, Refine `dataProvider` / `authProvider` / `accessControlProvider`, `<ResponsiveList>`, `<MobileActionBar>`, `<DualDate>`, `<Money>`, `<AllowedActions>`, floor screens | React + TypeScript strict + Ant Design + `react-i18next`; zero business rules in UI | HIGH |

## Recommended Project Structure

### Backend (`backend/`)

Combines Clean Architecture layer separation across projects with **vertical feature slices** inside `Taza.Application/Features/` and `Taza.Api/Endpoints/`.

```
backend/
├── Taza.sln
├── src/
│   ├── Taza.Domain/
│   │   ├── Common/                 # Entity base (Guid v7), DomainError, Result<T>, DomainEvent, EthiopianCalendar
│   │   ├── Users/                  # Role enum (9 roles), Floor, User domain invariants
│   │   ├── Clients/                # Client aggregate, duplicate-phone check helpers
│   │   ├── Orders/                 # Order, OrderLine, OrderStatusHistory, OrderStateMachine, QuotationCalculator
│   │   ├── Materials/              # MaterialRequirement, ClientMaterialReceipt, MaterialStatus rules
│   │   ├── Production/             # ProductionTicket (Sample/Mass), ProductionOutput
│   │   ├── Inventory/              # Item, Location (STORE_2F/STORE_6F), ItemLocation, StockMovement, StockLedger, StockAlert
│   │   └── Billing/                # Invoice, Payment, ChequeStatus rules, CreditAuthorization, PaymentRules
│   ├── Taza.Application/
│   │   ├── Common/
│   │   │   ├── Auth/               # ICurrentUser, Permissions constants, PermissionMatrix, [PriceField]
│   │   │   ├── Behaviors/          # IUnitOfWork, Validation behavior, Result helpers
│   │   │   └── Interfaces/         # IFileStore, INotifier, ITelegramSender, IOrderNumberGenerator, IDepositPolicy
│   │   └── Features/               # Vertical slices (Commands/Queries + Handlers + Validators + DTOs)
│   │       ├── Auth/               # Login, Refresh, Logout
│   │       ├── Users/              # List, Create, Update, Deactivate, ResetPassword + snapshot invalidation
│   │       ├── Profile/            # UpdateMe (language, calendarPref), TelegramLink, MuteSettings
│   │       ├── Clients/            # CRUD + duplicate phone detection + client balances
│   │       ├── Catalog/            # Items, Store locations
│   │       ├── Orders/             # Create, Update, List/Board, Duplicate, ApplyAction, Proofs, Approvals
│   │       ├── Materials/          # Requirements, Reserve, Release, ClientReceipts
│   │       ├── Production/         # Sample/Mass tickets, Floor queue, Output logging, Completion
│   │       ├── Inventory/          # StockIn, DamageRequests, Transfers, StockCounts, Movements
│   │       ├── Billing/            # Invoices, Payments, Reversals, ChequeStatus, Credit, RefundDecision
│   │       ├── Notifications/      # NotificationRecipientResolver, Templates, Outbox dispatch, Reminders
│   │       └── Reports/            # Role dashboards, XLSX/PDF exports, AuditLog queries
│   ├── Taza.Infrastructure/
│   │   ├── Auth/                   # ASP.NET Identity, JWT issuing, RefreshToken store, UserAuthSnapshot cache
│   │   ├── Persistence/            # EF Core DbContext, snake_case conventions, migrations, Pessimistic lock helpers
│   │   ├── Jobs/                   # Hangfire setup, NotificationOutboxProcessor, Daily/Weekly ReminderJobs
│   │   ├── Storage/                # MinIO / S3 IFileStore implementation
│   │   ├── Notifications/          # Telegram.Bot sender, SignalR notifier adapter
│   │   └── Reports/                # ClosedXML XLSX & QuestPDF document builders
│   └── Taza.Api/
│       ├── Auth/                   # Dynamic policy registration from PermissionMatrix, JwtBearerEvents, CurrentUserHttpAdapter
│       ├── Serialization/          # DefaultJsonTypeInfoResolver modifier for [PriceField], CamelCase enums
│       ├── Middleware/             # RFC 7807 ProblemDetails + code mapper, Login rate limiter (5 / 15m)
│       ├── Hubs/                   # NotificationsHub (/hubs/notifications)
│       └── Endpoints/              # Vertical endpoint groups matching Features/ + Testing-only TestSupportEndpoints
└── tests/
    ├── Taza.Domain.Tests/          # Pure domain tests + OrderStateMachine/PermissionMatrix consistency test
    └── Taza.Application.Tests/     # Handler RBAC, floor-scope, and side-effect tests using in-memory fakes
```

### Frontend (`frontend/`)

```
frontend/
├── src/
│   ├── App.tsx                     # <Refine> wiring + responsive layout (Sider >= lg, Drawer < lg)
│   ├── providers/
│   │   ├── dataProvider.ts         # /api CRUD + { items, total } mapping + useCustomMutation actions
│   │   ├── authProvider.ts         # JWT in memory/session + httpOnly refresh cookie
│   │   ├── accessControl.ts        # Evaluates can({ resource, action }) from login permissions[]
│   │   └── i18n.ts                 # react-i18next (locales/en.json, locales/am.json)
│   ├── api/                        # Auto-generated OpenAPI client (npm run gen:api — never hand-edited)
│   ├── components/                 # ResponsiveList, MobileActionBar, DualDate, Money, StatusBadge, AllowedActions
│   ├── pages/
│   │   ├── <resource>/             # list.tsx, create.tsx, edit.tsx, show.tsx per business resource
│   │   └── floor/                  # Mobile-first (360x640) ticket queues, photo evidence, numeric output entry
│   └── lib/                        # ethiopianCalendar.ts, format.ts (Vitest-tested)
└── e2e/                            # Playwright 4-viewport harness (desktop, tablet, mobile, small)
```

### Structure Rationale

- **Strict dependency arrow (`Domain ← Application ← Infrastructure / Api`):** Keeps `Taza.Domain` and `Taza.Application` testable in milliseconds without PostgreSQL, Docker, or HTTP (`Taza.Domain.Tests`, `Taza.Application.Tests`). [HIGH]
- **Vertical `Features/` and `Endpoints/` slices:** Avoids bloated horizontal `Services/` or `Controllers/` folders; adding a capability (e.g., `P07` Samples or `P09` Billing) touches one cohesive feature folder in Application and one endpoint group in Api. [HIGH]
- **Testing-only endpoints isolated by `ASPNETCORE_ENVIRONMENT=Testing`:** Guarantees `/api/test/reset`, `/api/test/seed/{scenario}`, `/api/test/clock`, `/api/test/outbox`, and `/api/test/jobs/{name}` are never mapped in `Production` (verified by `UT-00-03`). [HIGH]

## Architectural Patterns

### Pattern 1: Belt-and-Suspenders RBAC & Zero-Leak `[PriceField]` Redaction

**What:** Authorization is enforced at three distinct boundaries—edge HTTP policies, handler-level `ICurrentUser` checks, and JSON serialization—backed by a fast per-request `UserAuthSnapshot` cache.
**When to use:** Every authenticated endpoint, every application command/query handler, and every DTO returning monetary values.
**Trade-offs:** Slight boilerplate (`ICurrentUser` checks inside handlers mirror API policies), but eliminates horizontal privilege escalation on floor tickets and prevents price leaks even if a developer forgets to map a role-specific DTO.

**Data & Validation Flow:**
1. **`Taza.Api` Policies:** At startup, one ASP.NET Core authorization policy is registered per permission string in `PermissionMatrix` (`orders.create`, `orders.authorize-production`, `prices.view`, `users.manage`, etc.). Endpoints declare `.RequireAuthorization(Permissions.X)`. [HIGH]
2. **Lightweight JWT + `UserAuthSnapshot` (`JwtBearerEvents.OnTokenValidated`):** Access tokens live 15 minutes (refresh tokens 12h / 30d in `httpOnly` cookies). On every request, `OnTokenValidated` loads `UserAuthSnapshot` (`IsActive`, `Role`, `Floor`, `SecurityStamp`) from an in-memory/distributed cache (falling back to PostgreSQL on cache miss). If `!IsActive` or `SecurityStamp` mismatches, the token is rejected immediately (`401 AUTH_UNAUTHENTICATED`). Any mutation in `Features/Users/` (deactivate, role/floor change, password reset) immediately invalidates/updates the cached snapshot. [HIGH]
3. **`ICurrentUser` in `Taza.Application` Handlers:** `CurrentUserHttpAdapter` populates `ICurrentUser` (`UserId`, `Role`, `Floor`, `Permissions`) from the validated snapshot/claims. Handlers re-verify permissions plus contextual rules (`ticket.Floor == currentUser.Floor`, store lead matching `STORE_2F` vs `STORE_6F`, or assigned operator checks), returning `DomainError("AUTH_FORBIDDEN")`. [HIGH]
4. **`[PriceField]` `JsonTypeInfo` Modifier:** Money properties (`UnitPrice`, `LineTotal`, `Subtotal`, `Discount`, `TotalAmount`, `UnitCost`, invoice/payment fields) are decorated with `[PriceField]`. A `System.Text.Json` `DefaultJsonTypeInfoResolver` modifier sets `prop.ShouldSerialize = (_, _) => false` when `!currentUser.HasPermission("prices.view")`. Properties are **omitted completely** from JSON (never `null`), preserving a single OpenAPI schema for `npm run gen:api`. [HIGH]
   - *Implementation note (MEDIUM):* Because `System.Text.Json` caches `JsonTypeInfo` per `JsonSerializerOptions`, `ShouldSerialize` must resolve `ICurrentUser` dynamically per serialization call (e.g., via `IHttpContextAccessor` inside the `ShouldSerialize` delegate) rather than baking a single user's permission into the cached type metadata at startup.

### Pattern 2: Data-Driven `OrderStateMachine`

**What:** A static, declarative transition table in `Taza.Domain.Orders` governing all 15 `OrderStatus` values, allowed roles, domain guards, status history, `allowedActions` projection, and emitted `DomainEvent`s.
**When to use:** All order lifecycle actions (`POST /api/orders/{id}/actions/{action}`) and system-triggered transitions (`auto-start-sample`, `auto-ready-for-delivery`).
**Trade-offs:** Centralizing transitions in one table makes state invariants trivial to unit-test and project to the UI (`order.allowedActions`), though complex side effects must be returned as `DomainEvent`s for the Application handler to orchestrate within `IUnitOfWork`.

```csharp
// Conceptual Domain contract (per docs/02-backend-guide.md §5)
Result<IReadOnlyList<DomainEvent>> result = order.Apply(action, context);
// 1. Lookup (order.Status, action) -> missing => ORDER_INVALID_TRANSITION (409)
// 2. Check context.Role in row.AllowedRoles -> missing => AUTH_FORBIDDEN (403)
// 3. Execute row.Guard(order, context) -> failure => guard error code (400/409)
// 4. Mutate order.Status (storing PreviousStatus on Hold), append OrderStatusHistory, return DomainEvents
```
- **Consistency Guardrail:** A dedicated `Taza.Domain.Tests` / `Taza.Application.Tests` unit test verifies that every role allowance in `OrderStateMachine` matches `PermissionMatrix` so route policies and domain rules never diverge. [HIGH]

### Pattern 3: Append-Only `StockLedger` & `PaymentRules`

**What:** Inventory balances and financial payments are immutable append-only ledgers; current state is derived or maintained transactionally under strict concurrency controls.
**When to use:** All stock changes (`P05`–`P08`, `P10`) and all customer payments/refunds (`P09`).
**Trade-offs:** Slightly more complex reversal workflows (no `PUT`/`PATCH`/`DELETE` routes on `/api/stock/movements` or `/api/payments`), but guarantees full auditability and eliminates silent balance drift.

- **Stock Concurrency & Alerts:** Inside a database transaction (`IUnitOfWork`), Infrastructure acquires a row-level lock (`SELECT ... FOR UPDATE`) on `ItemLocation` before calling `StockLedger.Post(movement)`. Signs update cached `OnHand` and `Reserved` (`Available = OnHand - Reserved`). `OnHand < 0` fails with `STOCK_NEGATIVE_NOT_ALLOWED`; `Reserve`/`TransferOut` exceeding `Available` fails with `STOCK_INSUFFICIENT`. `StockAlert` is raised **only on state transitions** (`Ok ↔ Low ↔ Out`, where `Low` is `Available <= ReorderLevel` and `Out` is `Available <= 0`). [HIGH]
- **Payment Rules:** `Paid = Σ(Cash + BankTransfer + Cleared Cheques − Reversals)`. Received/Deposited/Bounced cheques are excluded from `Paid`. `CreditAuthorized` + `ProductionCompleted` (or `Paid` + `ProductionCompleted`) triggers system `auto-ready-for-delivery`. [HIGH]

### Pattern 4: Transactional `NotificationOutbox`, Hangfire & SignalR

**What:** Domain mutations write `NotificationOutbox` rows inside the **same database transaction** (`IUnitOfWork`) as the business change; Hangfire processes the outbox asynchronously with retry and triggers SignalR + Telegram deliveries.
**When to use:** Every notification event in the `P11` event matrix (order created, proof uploaded, gates, tickets, stock alerts, payments, reminders).
**Trade-offs:** Introduces sub-second eventual consistency for external delivery (Telegram/SignalR) in exchange for zero lost notifications if SignalR or Telegram API is temporarily unreachable, and guarantees failed business transactions never emit phantom notifications.

- **Delivery & Price-Safety:** `NotificationRecipientResolver` resolves recipients by role, assigned designer, or floor/store (`STORE_2F` → `PrintLead`, `STORE_6F` → `GarmentLead`). Message templates render in each recipient's `User.Language` (`am`/`en`) and explicitly omit ETB monetary amounts for floor roles and designers (`UT-11-06`, `E2E-11-03`). Critical types (`assignment`, `gate decision`, `production completed`, `out of stock`) ignore user mute preferences. [HIGH]
- **SignalR (`/hubs/notifications`):** Clients open one authenticated SignalR connection after login, joining user-scoped groups (`user:{userId}`). When the Hangfire outbox worker delivers an in-app notification, it pushes to `/hubs/notifications`; the frontend shows an AntD notification toast and calls Refine `invalidate` on affected resources. [HIGH]
- **Hangfire Recurring Jobs:** Scheduled daily at `08:00 EAT` for 2-day/passed deadlines and 3-day pending client decisions, daily for overdue credit (Accountant), and weekly Monday summary (Second Manager). Exposed synchronously in `Testing` via `POST /api/test/jobs/{name}` for deterministic `FakeTimeProvider` E2E tests. [HIGH]

## Data Flow

### Request & RBAC Data Flow

```
Client (JWT Bearer)
  │
  ▼
[Taza.Api: UseAuthentication -> JwtBearerEvents.OnTokenValidated]
  │ Lookup cached UserAuthSnapshot(userId) -> verify IsActive & SecurityStamp
  │ (Rejected immediately with 401 AUTH_UNAUTHENTICATED if deactivated/stale)
  ▼
[Taza.Api: Endpoint Policy Check (.RequireAuthorization(permission))]
  │ Fails -> 403 AUTH_FORBIDDEN (ProblemDetails)
  ▼
[Taza.Api: FluentValidation Filter]
  │ Fails -> 400 VALIDATION_FAILED (ProblemDetails + errors dictionary)
  ▼
[Taza.Application: Feature Handler (injects ICurrentUser, IUnitOfWork)]
  │ 1. Re-verify ICurrentUser permissions + floor/store/assignment scope
  │ 2. Load aggregate (with RowVersion or SELECT ... FOR UPDATE for Stock)
  │ 3. Call Domain method (Order.Apply / StockLedger.Post / PaymentRules)
  │    └─ DomainError -> mapped by ProblemDetails middleware to 400/403/404/409 + code
  │ 4. Persist changes + AuditLog + NotificationOutbox in ONE IUnitOfWork transaction
  ▼
[Taza.Api: System.Text.Json Serialization]
  │ [PriceField] TypeInfo modifier checks ICurrentUser.HasPermission("prices.view")
  │ -> omits money properties completely if false
  ▼
JSON Response (camelCase + string enums)
```

### Outbox -> SignalR & Telegram Data Flow

```
[PostgreSQL Transaction Committed]
  ├── Business Tables + AuditLog + NotificationOutbox (status: Pending)
  │
  ▼ (Hangfire Background Worker / Testing: POST /api/test/jobs/*)
[NotificationOutboxProcessor]
  ├── 1. Resolve recipients via NotificationRecipientResolver (skip muted non-critical)
  ├── 2. Persist in-app Notification row (user-scoped, localized, price-safe)
  ├── 3. Push via SignalR Hub (/hubs/notifications -> user:{id} group)
  │      └─ SPA receives event -> Refine invalidate() + toast + bell count++
  └── 4. Send Telegram message via ITelegramSender (for users with TelegramChatId)
         └─ On transient failure: Hangfire retries Telegram delivery without duplicating in-app row
```

### Frontend State & UI Data Flow

- **Server state:** Managed by Refine (`useTable`, `useForm`, `useOne`, `useCustomMutation`) wired to `/api` via `dataProvider.ts`.
- **Action buttons:** Driven exclusively by `order.allowedActions` returned from the API (`<AllowedActions />`), never duplicated logic in TypeScript.
- **Price & Date rendering:** `<Money />` renders nothing when a `[PriceField]` property is `undefined` in JSON; `<DualDate />` formats UTC ISO dates into the user's primary calendar (`Ethiopian` or `Gregorian`) + secondary calendar using pure `lib/ethiopianCalendar.ts`.

## Suggested Build Order

Aligned strictly with the `P00`–`P13` vertical-slice roadmap in `docs/00-master-plan.md`, respecting domain dependencies and TDD gates:

| Order | Phase | Architectural Foundations Built | Depends On |
|---|---|---|---|
| 1 | **P00: Walking Skeleton** | `Taza.sln` (4 src + 2 test projects), EF Core `DbContext` + `TimeProvider`, `Result<T>`/`DomainError`/`ProblemDetails`, Testing-only `/api/test/reset`, Refine + AntD responsive shell + `i18n`, Docker Compose + Playwright 4-viewport harness + CI | — |
| 2 | **P01: Auth, RBAC, i18n & Calendar** | Identity + JWT + `UserAuthSnapshot` cache, `PermissionMatrix` + API policies, `ICurrentUser` handler checks, `[PriceField]` JSON modifier, `Users` & `Profile` vertical slices, `EthiopianCalendar` (C# & TS), login rate limiting | P00 |
| 3 | **P02: Master Data** | `Clients` (duplicate phone warning), `Item` catalog, fixed store locations (`STORE_2F`, `STORE_6F`) | P01 |
| 4 | **P03: Orders Intake & State Machine Core** | `Order` aggregate + `RowVersion`, `OrderStateMachine` table (`create`/`hold`/`resume`/`cancel`) + `allowedActions`, `IOrderNumberGenerator` (`TZ-YYYY-NNNNN` per-year PostgreSQL sequence), quotation calculator, List & Board UI | P02 |
| 5 | **P04: Design & Gate 1** | MinIO `IFileStore` real uploads, `Proof` versioning, `ApprovalLog` (Design gate), `start-design` (`BeforeDesign` deposit stub), `upload-proof`, `mark-proof-shared`, `log-design-decision` | P03 |
| 6 | **P05: Inventory** | Append-only `StockLedger` + `SELECT ... FOR UPDATE` row locks, stock in, damage approval workflow, store transfers + receive, physical stock counts, state-change-only `StockAlert` records | P02 |
| 7 | **P06: Materials & Allocation** | `MaterialRequirement`, Taza stock reservation (`Reserve`/`Release`), shortage detection & `MaterialStatus` computation, `ClientMaterialReceipt` | P03, P05 |
| 8 | **P07: Samples & Gate 2** | `ProductionTicket` (Sample), auto-routing Printing→2F / Garment→6F, mobile floor ticket UI (`360x640`), camera photo evidence, sample-stage material issue, Sample approval/skip Gate 2 | P04, P06 |
| 9 | **P08: Mass Production** | `authorize-mass-production` guard (`MaterialStatus` + deposit gate), reserved production stock issue, `ProductionOutput` logging, `report-production-complete` + SM override, actual vs planned usage | P06, P07 |
| 10 | **P09: Billing & Payments** | `Invoice` (Deposit/Final lock), immutable `Payment` + reversal entries, `ChequeStatus` lifecycle, `CreditAuthorization`, real `IDepositPolicy`, `PaymentRules` driving `auto-ready-for-delivery`, client balances | P08 |
| 11 | **P10: Delivery & Closure** | `Delivery` records (full & partial), `close-order` override, cancellation side effects (release reservations, flag `RefundDue`) | P09 |
| 12 | **P11: Notifications** | Transactional `NotificationOutbox`, Hangfire outbox processor + daily/weekly reminders, SignalR `/hubs/notifications` + Refine invalidation, Telegram deep-link & localized price-safe templates, mute settings | P10 |
| 13 | **P12: Dashboards, Reports & Audit** | Role-specific dashboards, ClosedXML XLSX & QuestPDF exports (role-filtered for `prices.view`), quotation/delivery PDFs, full `AuditLog` viewer | P11 |
| 14 | **P13: Hardening & Go-Live** | Full AT-01..AT-14 acceptance suite, legacy data import, backup/restore verification, `vite-plugin-pwa` (app shell only, never cache price APIs), security & performance hardening | P12 |

*Note:* `P05` (Inventory) depends only on `P02`, so backend/domain work on `P05` has no coupling to `P03`/`P04` and is cleanly isolated before converging in `P06` (Materials & Allocation).

## Scaling Considerations

| Scale | Architecture Adjustments |
|---|---|
| **Current Target (15–30 internal users)** | Single Docker Compose stack (`nginx`, `api`, `postgres`, `minio`) is ideal. In-memory `IMemoryCache` for `UserAuthSnapshot` and single-node SignalR + Hangfire PostgreSQL storage require zero extra infrastructure (no Redis needed). |
| **100–1,000 users (multi-branch)** | Move `UserAuthSnapshot` cache and SignalR backplane to Redis if scaling `Taza.Api` beyond 1 container instance; add read indexes on `Orders(status, deadline)` and `StockMovements(item_id, location_id, at)`. |
| **10,000+ orders/month** | Partition `AuditLog` and `NotificationOutbox` tables by year/month; move QuestPDF/ClosedXML heavy report generation onto dedicated Hangfire background worker queues. |

### Scaling Priorities

1. **First bottleneck — `ItemLocation` row lock contention:** High-concurrency stock reservations/issues lock `ItemLocation` with `SELECT ... FOR UPDATE`. Keep transactions short inside `StockLedger` (post movement and update cached balance without awaiting external HTTP/MinIO/Telegram calls inside the DB transaction). [MEDIUM]
2. **Second bottleneck — Large `Order` list & `AuditLog` queries:** Server-side paging (`page`, `pageSize`) is mandatory from `P03` onward (`GET /api/orders` returns `{ items, total }`); avoid loading full `OrderStatusHistory` or `Proof` graphs in list projections. [HIGH]

## Anti-Patterns

### Anti-Pattern 1: Duplicating State or RBAC Rules in the Frontend

**What people do:** Checking `user.role === 'SecondManager' && order.status === 'SampleApproved'` in React to enable buttons, or hiding prices only via CSS/React state while still returning `totalAmount` in the API JSON.
**Why it's wrong:** Floor operators or designers inspecting network responses see leaked pricing (violating AT-12), and frontend/backend transition guards inevitably drift.
**Do this instead:** Compute `allowedActions` exclusively in `OrderStateMachine` on the server, render `<AllowedActions />` from that array, and omit `[PriceField]` properties at `System.Text.Json` serialization time. [HIGH]

### Anti-Pattern 2: Mutating Cached Stock or Payment Balances Directly

**What people do:** Adding `PATCH /api/stock/{id}` or `DELETE /api/payments/{id}`, or updating `ItemLocation.OnHand` outside `StockLedger.Post()`.
**Why it's wrong:** Breaks ledger auditability, bypasses `SELECT ... FOR UPDATE` concurrency locks, and causes `StockAlert` state transitions or `PaymentStatus` calculations to go out of sync.
**Do this instead:** Every stock change must go through `StockLedger.Post(movement)`; every payment correction must use `POST /api/payments/{id}/reverse` creating a negative ledger entry. [HIGH]

### Anti-Pattern 3: Long-Lived JWT Claims Without `UserAuthSnapshot` Validation

**What people do:** Trusting `role`, `floor`, and active status solely from the JWT payload until the token expires.
**Why it's wrong:** A deactivated employee or reassigned floor operator keeps access for up to 15 minutes (or until refresh).
**Do this instead:** Validate `UserAuthSnapshot` (`IsActive`, `Role`, `Floor`, `SecurityStamp`) inside `JwtBearerEvents.OnTokenValidated` and invalidate the cache immediately on any user mutation. [HIGH]

### Anti-Pattern 4: Caching Authenticated API Responses in PWA Service Worker

**What people do:** Configuring Workbox/`vite-plugin-pwa` `NetworkFirst` or `StaleWhileRevalidate` caching on `/api/orders/*`.
**Why it's wrong:** Risks leaking cached price fields across shared floor/office devices or serving stale `allowedActions` and `RowVersion` values causing `CONCURRENCY_CONFLICT`.
**Do this instead:** Cache only the static app shell (`vite-plugin-pwa` in `P13`); keep all `/api/*` requests network-only. [HIGH]

### Anti-Pattern 5: Throwing Exceptions for Business Rule Violations or Calling External I/O Inside DB Transactions

**What people do:** Throwing `InvalidOperationException` for guard failures, or calling `Telegram.Bot` synchronously inside the `IUnitOfWork` transaction.
**Why it's wrong:** Exceptions blur programmer bugs vs domain errors, and slow/failing external HTTP calls hold PostgreSQL `SELECT ... FOR UPDATE` locks open and roll back valid business state.
**Do this instead:** Return `Result<T>` / `DomainError` mapped to RFC 7807 `ProblemDetails` with `code`, and write `NotificationOutbox` rows in the DB transaction for Hangfire to deliver asynchronously. [HIGH]

## Integration Points

### External Services

| Service | Integration Pattern | Notes | Confidence |
|---|---|---|---|
| **PostgreSQL** | EF Core (Npgsql, `snake_case`) + `Hangfire.PostgreSql` | Single ACID boundary for business entities, `AuditLog`, `NotificationOutbox`, Hangfire jobs, and per-year order number sequences (`TZ-YYYY-NNNNN`). | HIGH |
| **MinIO (S3)** | `IFileStore` adapter (`Minio` or `AWSSDK.S3`) in `Taza.Infrastructure` | Stores order attachments, design proofs, sample photos, damage request photos, and payment receipts. Metadata (`Attachment`) lives in PostgreSQL. | HIGH |
| **Telegram Bot API** | `ITelegramSender` (`Telegram.Bot`) + webhook `POST /api/telegram/webhook` | One-time 15-min deep-link token (`/start <token>`) binds `User.TelegramChatId`. Outbox retries transient Telegram failures without losing in-app notifications. | HIGH |
| **ClosedXML & QuestPDF** | Report/PDF services in `Taza.Infrastructure` | Generates XLSX reports and quotation/delivery/report PDFs with `EthiopianCalendar` dual dates and role-checked money columns. Verify QuestPDF license tier in `P00`. | HIGH |

### Internal Boundaries

| Boundary | Communication | Notes | Confidence |
|---|---|---|---|
| `Taza.Api` ↔ `Taza.Application` | Vertical feature commands/queries returning `Result<T>` | `Api` handles HTTP policies, `UserAuthSnapshot`, `FluentValidation` errors, `[PriceField]` serialization, and `ProblemDetails` mapping. | HIGH |
| `Taza.Application` ↔ `Taza.Domain` | Direct method calls on aggregates & domain services (`Order.Apply`, `StockLedger.Post`, `PaymentRules`) | `Domain` emits `DomainEvent`s; `Application` orchestrates cross-aggregate side effects (tickets, stock issues, outbox rows) inside `IUnitOfWork`. | HIGH |
| `Taza.Api` ↔ `frontend/` | REST JSON (`/api/*`), OpenAPI (`/openapi/v1.json` → `npm run gen:api`), SignalR (`/hubs/notifications`) | Strictly UTC ISO 8601 dates, `camelCase` properties & enum strings, `{ items, total }` list envelopes, `rowVersion` optimistic concurrency. | HIGH |

## Sources

- `.planning/PROJECT.md` — Project requirements, constraints, and key architectural decisions
- `.planning/notes/backend-rbac-architecture.md` — Belt-and-suspenders RBAC, `UserAuthSnapshot`, `[PriceField]`, and vertical slice layout
- `docs/00-master-plan.md` — Overall stack, 9 roles, MVP scope, and `P00`–`P13` roadmap
- `docs/01-conventions-and-tdd.md` — Mandatory TDD rules, naming, error codes, and phase gates
- `docs/02-backend-guide.md` — Solution layout, domain model, `OrderStateMachine` transition table, `StockLedger` rules, error codes, and test seams
- `docs/03-frontend-guide.md` — Refine + Ant Design layout, mobile-first rules, `<Money>`/`<DualDate>`/`<AllowedActions>`, and PWA boundary
- `docs/phases/P00-walking-skeleton.md`, `P01-auth-roles-i18n.md`, `P03-orders-intake.md`, `P05-inventory.md`, `P09-billing-payments.md`, `P11-notifications.md` — Phase-level specifications and test contracts

---
*Architecture research for: Taza Printing & Advertising*
*Researched: 2026-12-10*
