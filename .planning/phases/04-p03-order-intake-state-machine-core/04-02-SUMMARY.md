---
phase: 04-p03-order-intake-state-machine-core
plan: 02
subsystem: api
tags: [csharp, dotnet10, efcore, npgsql, jsonb, fluentvalidation, openapi, orders, rbac]

requires:
  - phase: 04-p03-order-intake-state-machine-core
    provides: Order aggregate, OrderLine, OrderStatusHistory, OrderSpecifications, OrderStateMachine.Apply/Actions
  - phase: 02-p01-auth-roles-i18n
    provides: PriceFieldAttribute, PriceFieldJsonTypeInfoModifier, PriceFieldOpenApiSchemaTransformer, PermissionMatrix
  - phase: 03-p02-master-data
    provides: Client entity, TazaDbContext, MasterDataSeedService, IdentitySeedService
provides:
  - ConcurrencyConflictException, IOrderRepository, IOrderNumberGenerator, IOrderYearSequence, OrderNumberGenerator
  - OrderCommands, OrderDtos ([property: PriceField] on all 5 money properties + ActorName), OrderValidators, OrderHandlers
  - TazaDbContext mappings with jsonb HasConversion + ValueComparer and DbUpdateConcurrencyException translation
  - PostgresOrderYearSequence (order_no_seq_{year:D4}), OrderRepository, and EF Core migration P03_OrdersIntake
  - MasterDataSeedService 'order-pending-printing' scenario and IdentitySeedService.ResetAsync sequence cleanup
  - OrdersEndpoints (/api/orders CRUD, duplicate, and hold/resume/cancel actions) registered in Program.cs
affects: [04-03, orders-openapi, orders-frontend, orders-e2e]

actuals:
  tokens: 28134
  tasks: 3
  commits: 0

tech-stack:
  added: []
  patterns:
    - "Explicit STJ HasConversion + ValueComparer for EF Core jsonb columns without EnableDynamicJson()"
    - "TazaDbContext.SaveChangesAsync translates DbUpdateConcurrencyException into Application ConcurrencyConflictException (409 CONCURRENCY_CONFLICT)"
    - "Per-Gregorian-year PostgreSQL sequences (order_no_seq_{year:D4}) cleaned up on test reset"
    - "Shared OrderWriteValidator<TCommand> base validator and OrderHandlerSupport helpers"

key-files:
  created:
    - backend/src/Taza.Application/Common/Behaviors/ConcurrencyConflictException.cs
    - backend/src/Taza.Application/Features/Orders/IOrderRepository.cs
    - backend/src/Taza.Application/Features/Orders/IOrderNumberGenerator.cs
    - backend/src/Taza.Application/Features/Orders/OrderCommands.cs
    - backend/src/Taza.Application/Features/Orders/OrderDtos.cs
    - backend/src/Taza.Application/Features/Orders/OrderValidators.cs
    - backend/src/Taza.Application/Features/Orders/OrderHandlers.cs
    - backend/src/Taza.Infrastructure/Persistence/OrderNumberGenerator.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261218060646_P03_OrdersIntake.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261218060646_P03_OrdersIntake.Designer.cs
    - backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs
    - backend/tests/Taza.Application.Tests/Features/Orders/CreateOrderValidatorTests.cs
    - backend/tests/Taza.Application.Tests/Features/Orders/OrderNumberGeneratorTests.cs
    - backend/tests/Taza.Application.Tests/Features/Orders/OrderDtoMapperTests.cs
  modified:
    - backend/src/Taza.Application/DependencyInjection.cs
    - backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/TazaDbContextModelSnapshot.cs
    - backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs
    - backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs
    - backend/src/Taza.Infrastructure/DependencyInjection.cs
    - backend/src/Taza.Api/Program.cs
    - backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs

key-decisions:
  - "Introduced IOrderWriteCommand interface and OrderWriteValidator<TCommand> base class so CreateOrderValidator and UpdateOrderValidator share all order header/line rules without duplication."
  - "Used #pragma warning disable EF1002 solely for the integer-bounded (2000..9999) CREATE SEQUENCE IF NOT EXISTS DDL while parameterizing nextval({sequenceName}::regclass) via SqlQuery<long>."
  - "Kept OrderActionRequest optional (= null) on hold/resume/cancel endpoints so API callers sending either JSON or empty body on invalid-transition probes (E2E-03-09) reach OrderHandlers cleanly."

patterns-established:
  - "TazaDbContext translates DbUpdateConcurrencyException to Application ConcurrencyConflictException so Application handlers stay free of EF Core references."
  - "OrderStatusHistoryDto.ActorName is hydrated via IOrderRepository.GetUserNamesAsync without storing denormalized user names in order_status_histories."

requirements-completed: [ORDR-01, ORDR-02]

coverage:
  - id: D1
    description: "CreateOrderValidator, OrderNumberGenerator (TZ-YYYY-NNNNN), and [property: PriceField] OrderDtos zero-leak JSON serialization"
    requirement: "ORDR-01"
    verification:
      - kind: unit
        ref: "backend/tests/Taza.Application.Tests/Features/Orders/CreateOrderValidatorTests.cs#UT-03-07..10,UT-03-26"
        status: pass
      - kind: unit
        ref: "backend/tests/Taza.Application.Tests/Features/Orders/OrderNumberGeneratorTests.cs#UT-03-20"
        status: pass
      - kind: unit
        ref: "backend/tests/Taza.Application.Tests/Features/Orders/OrderDtoMapperTests.cs#UT-03-21,UT-03-22"
        status: pass
    human_judgment: false
  - id: D2
    description: "EF Core P03_OrdersIntake migration with jsonb ValueComparers, PostgresOrderYearSequence, OrderRepository, 'order-pending-printing' seed, and ResetAsync sequence cleanup"
    requirement: "ORDR-01"
    verification:
      - kind: unit
        ref: "dotnet build backend/Taza.sln --no-restore --disable-build-servers -m:1 && dotnet test backend/Taza.sln --no-build --filter Phase=P03"
        status: pass
    human_judgment: false
  - id: D3
    description: "OrderHandlers (belt-and-suspenders RBAC, RowVersion concurrency -> CONCURRENCY_CONFLICT, ActorName hydration) and all 8 OrdersEndpoints registered in Program.cs"
    requirement: "ORDR-02"
    verification:
      - kind: unit
        ref: "dotnet test backend/Taza.sln --no-build && dotnet format backend/Taza.sln --verify-no-changes --no-restore"
        status: pass
    human_judgment: false

duration: 19min
completed: 2026-12-18
status: complete
---

# Phase 4 Plan 02: Wave 2 — Application, Infrastructure & API Summary

**End-to-end P03 backend vertical slice: `OrderValidators`, `TZ-YYYY-NNNNN` `OrderNumberGenerator` + PostgreSQL sequence, `[property: PriceField]` `OrderDtos`, EF Core `P03_OrdersIntake` migration with `jsonb` `ValueComparer`s, `ConcurrencyConflictException` translation, `OrderHandlers`, `OrdersEndpoints`, and `"order-pending-printing"` seed**

## Performance

- **Duration:** 19 min
- **Started:** 2026-12-18T05:59:24Z
- **Completed:** 2026-12-18T06:18:00Z
- **Tasks:** 3
- **Files modified:** 23 (15 created, 8 modified) + `04-VALIDATION.md` + `graphify-out/`

## Accomplishments
- **Task 1 (TDD):** Added `FakeOrderYearSequence`, `FakeOrderNumberGenerator`, `FakeOrderRepository`, `OrderBuilder`, and the 8 new P03 unit tests (`UT-03-07..10`, `UT-03-20..22`, `UT-03-26`), confirmed RED compilation failure before implementation, then implemented `ConcurrencyConflictException`, `IOrderRepository`, `IOrderNumberGenerator`/`OrderNumberGenerator`, `OrderCommands`, `OrderDtos` (`[property: PriceField]` on all 5 money properties + `ActorName`), and `OrderValidators` — all 9 test executions passed.
- **Task 2 (Infrastructure):** Configured `Orders`, `OrderLines`, and `OrderStatusHistories` in `TazaDbContext` with explicit STJ `HasConversion` + `ValueComparer` for `jsonb` (`Specifications` and `SizeBreakdown`) and `SaveChangesAsync` `DbUpdateConcurrencyException` -> `ConcurrencyConflictException` translation; implemented `PostgresOrderYearSequence` (`order_no_seq_{year:D4}`) and `OrderRepository` (including `GetUserNamesAsync` and wildcard-escaped `ILike` search); generated `20261218060646_P03_OrdersIntake.cs`; added `"order-pending-printing"` to `MasterDataSeedService`; updated `IdentitySeedService.ResetAsync` to truncate order tables and drop `order_no_seq_*` sequences.
- **Task 3 (Handlers & API):** Implemented all 8 handlers in `OrderHandlers.cs` (zero EF Core references; `CONCURRENCY_CONFLICT` mapping; `ActorName` hydration), registered them in `Taza.Application/DependencyInjection.cs`, implemented all 8 Minimal API routes in `OrdersEndpoints.cs` with `PermissionMatrix` policies and OpenAPI metadata, and wired `app.MapOrdersEndpoints()` in `Program.cs`.

## Task Commits

Skipped git commits per protected `main` branch guard — all Wave 2 files are verified on disk and ready for orchestrator commit:

1. **Task 1 (04-02-01): Application contracts, `OrderNumberGenerator`, `OrderValidators` & `[PriceField]` `OrderDtos`** - pending orchestrator commit
2. **Task 2 (04-02-02): EF Core `jsonb` mappings, `PostgresOrderYearSequence`, `P03_OrdersIntake` migration, `OrderRepository` & seed/reset** - pending orchestrator commit
3. **Task 3 (04-02-03): `OrderHandlers`, `OrdersEndpoints` & `Program.cs` registration** - pending orchestrator commit

## Files Created/Modified
- `backend/src/Taza.Application/Common/Behaviors/ConcurrencyConflictException.cs` - Persistence-agnostic concurrency exception thrown by `TazaDbContext` on `DbUpdateConcurrencyException`.
- `backend/src/Taza.Application/Features/Orders/IOrderRepository.cs` - Order repository interface including `ExistsClientAsync`, `GetClientNameAsync`, `GetClientNamesAsync`, and `GetUserNamesAsync`.
- `backend/src/Taza.Application/Features/Orders/IOrderNumberGenerator.cs` - `IOrderNumberGenerator`, `IOrderYearSequence`, and `OrderNumberGenerator` formatting `TZ-{yyyy}-{00001}` via `TimeProvider.GetAddisAbabaToday()`.
- `backend/src/Taza.Application/Features/Orders/OrderCommands.cs` - `IOrderWriteCommand`, `OrderLineInputDto`, `OrderSpecificationsDto`, `CreateOrderCommand`, `UpdateOrderCommand`, `ListOrdersQuery`, `GetOrderQuery`, `HoldOrderCommand`, `ResumeOrderCommand`, `CancelOrderCommand`, `DuplicateOrderCommand`.
- `backend/src/Taza.Application/Features/Orders/OrderDtos.cs` - `OrderLineDto`, `OrderStatusHistoryDto` (with `ActorName`), `BlockedActionDto`, `OrderDto`, `OrderDetailDto` (`[property: PriceField]` on all 5 money properties), and `OrderDtoMapper`.
- `backend/src/Taza.Application/Features/Orders/OrderValidators.cs` - `OrderLineInputValidator`, shared `OrderWriteValidator<TCommand>`, `CreateOrderValidator`, and `UpdateOrderValidator`.
- `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` - `OrderErrors`, `OrderHandlerSupport`, and all 8 scoped order handlers.
- `backend/src/Taza.Application/DependencyInjection.cs` - Registered all 8 order handlers.
- `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` - Added `Orders`, `OrderLines`, `OrderStatusHistories`, `jsonb` `HasConversion` + `ValueComparer`, `RowVersion` concurrency token, and `SaveChangesAsync` concurrency translation.
- `backend/src/Taza.Infrastructure/Persistence/OrderNumberGenerator.cs` - `PostgresOrderYearSequence` with `2000..9999` year guard and `order_no_seq_{year:D4}` sequence.
- `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs` - `FindByIdAsync`, `ListAsync`, `AddAsync`, client lookup helpers, and `GetUserNamesAsync`.
- `backend/src/Taza.Infrastructure/Persistence/Migrations/20261218060646_P03_OrdersIntake.cs` - EF Core migration for `orders`, `order_lines`, and `order_status_histories` (file-scoped namespace, UTF-8 formatted).
- `backend/src/Taza.Infrastructure/Persistence/Migrations/20261218060646_P03_OrdersIntake.Designer.cs` & `TazaDbContextModelSnapshot.cs` - EF Core model metadata snapshot.
- `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` - Added `"order-pending-printing"` scenario seeding `"A4 Flyers"` (`1000` sheet × `12.50` ETB, `PaymentTerms.OnDelivery`).
- `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` - Updated `ResetAsync` to truncate `order_status_histories, order_lines, orders` and drop `order_no_seq_*` sequences.
- `backend/src/Taza.Infrastructure/DependencyInjection.cs` - Registered `IOrderRepository`, `IOrderYearSequence`, and `IOrderNumberGenerator`.
- `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` - Mapped all 8 `/api/orders` endpoints with `PermissionMatrix` policies and OpenAPI metadata.
- `backend/src/Taza.Api/Program.cs` - Added `app.MapOrdersEndpoints();`.
- `backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs` - Added `FakeOrderYearSequence`, `FakeOrderNumberGenerator`, `FakeOrderRepository`, and `OrderBuilder`.
- `backend/tests/Taza.Application.Tests/Features/Orders/CreateOrderValidatorTests.cs` - `UT-03-07..10`, `UT-03-26`.
- `backend/tests/Taza.Application.Tests/Features/Orders/OrderNumberGeneratorTests.cs` - `UT-03-20`.
- `backend/tests/Taza.Application.Tests/Features/Orders/OrderDtoMapperTests.cs` - `UT-03-21`, `UT-03-22`.

## Decisions Made
- Extracted `IOrderWriteCommand` and `OrderWriteValidator<TCommand>` so `CreateOrderValidator` and `UpdateOrderValidator` share every header/line validation rule without duplication.
- Suppressed `EF1002` strictly on the validated `year` (`2000..9999`) `CREATE SEQUENCE IF NOT EXISTS` DDL while using parameterized `SqlQuery<long>` (`SELECT nextval({sequenceName}::regclass) AS "Value"`) for sequence increments.
- Made `OrderActionRequest? request = null` optional on `HoldAsync`, `ResumeAsync`, and `CancelAsync` so empty-body POST probes (e.g. `E2E-03-09`) reach `OrderHandlers` and return `ORDER_INVALID_TRANSITION` (409) instead of 400 body-missing errors.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Fixed EF Core expression tree & EF1002 analyzer errors during Task 2 build**
- **Found during:** Task 2 (`dotnet build backend/Taza.sln`)
- **Issue:** `ValueComparer<OrderSpecifications>` snapshot lambda used `v with { }` (CS8849 in expression tree) and `PostgresOrderYearSequence` raw SQL string interpolation triggered `EF1002` warnings-as-errors.
- **Fix:** Replaced `v with { }` with `new OrderSpecifications(v.Description)` in `TazaDbContext.cs`; parameterized `nextval({sequenceName}::regclass)` via `SqlQuery<long>` and added targeted `#pragma warning disable EF1002` on the `2000..9999`-bounded `CREATE SEQUENCE` statement.
- **Files modified:** `TazaDbContext.cs`, `OrderNumberGenerator.cs`
- **Verification:** `dotnet build backend/Taza.sln --no-restore --disable-build-servers -m:1` succeeded with 0 warnings, 0 errors.

**2. [Rule 3 - Blocking] Normalized `20261218060646_P03_OrdersIntake.cs` namespace and encoding for `dotnet format`**
- **Found during:** Task 3 (`dotnet format backend/Taza.sln --verify-no-changes --no-restore`)
- **Issue:** EF Core generated migration used block-scoped namespace and BOM encoding flagged by `CHARSET` analyzer.
- **Fix:** Converted migration to file-scoped namespace and ran `dotnet format backend/Taza.sln --no-restore`.
- **Files modified:** `20261218060646_P03_OrdersIntake.cs`
- **Verification:** `dotnet format backend/Taza.sln --verify-no-changes --no-restore` exited `0`; full `dotnet build` + `dotnet test` re-run after formatting passed 100%.

---

**Total deviations:** 2 auto-fixed (1 Rule 1, 1 Rule 3)
**Impact on plan:** Necessary for zero-warning compilation and `dotnet format` CI compliance; zero scope creep.

## Issues Encountered

None — `--no-restore --disable-build-servers -m:1` worked reliably in the Windows sandbox.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- All 27 `UT-03-01`..`UT-03-27` backend unit tests (28 executions including `[InlineData]` cases) and all 68 prior P00–P02 tests pass (`30` `Taza.Domain.Tests` + `66` `Taza.Application.Tests` = `96` total), and `dotnet format` exits `0`.
- Ready for Wave 3 (`04-03-PLAN.md`): OpenAPI `schema.d.ts` codegen, `orders.ts` / `dataProvider.ts`, AntD order pages/components, `en.json`/`am.json` i18n, and 4-viewport Playwright `p03-orders.spec.ts`.

## Self-Check: PASSED

- All 22 Wave 2 source, migration, and test files verified present on disk (`Checked=22 Missing=0`).
- `dotnet build backend/Taza.sln --no-restore --disable-build-servers -m:1`: 0 warnings, 0 errors.
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P03"`: 19/19 `Taza.Domain.Tests` passed + 9/9 `Taza.Application.Tests` passed (all 27 `UT-03-01`..`UT-03-27` green).
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1`: 30/30 `Taza.Domain.Tests` passed + 66/66 `Taza.Application.Tests` passed (96/96 total, full P00–P03 green).
- `dotnet format backend/Taza.sln --verify-no-changes --no-restore`: exited 0.
- `graphify update .`: rebuilt knowledge graph (2755 nodes, 7341 edges, 128 communities).

---
*Phase: 04-p03-order-intake-state-machine-core*
*Completed: 2026-12-18*
