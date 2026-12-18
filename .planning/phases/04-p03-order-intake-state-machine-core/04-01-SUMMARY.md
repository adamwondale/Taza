---
phase: 04-p03-order-intake-state-machine-core
plan: 01
subsystem: domain
tags: [csharp, dotnet10, xunit, shouldly, state-machine, orders]

requires:
  - phase: 02-p01-auth-roles-i18n
    provides: OrderStatus enum, Role enum, OrderStateMachine.Transitions metadata
  - phase: 03-p02-master-data
    provides: Domain aggregate patterns (Result<T>, DomainError, TimeProviderExtensions)
provides:
  - Order aggregate root with Create, Update, Apply, DeriveCategory, and IsOverdue
  - OrderLine entity with MidpointRounding.AwayFromZero LineTotal and Garment SizeBreakdown validation
  - OrderStatusHistory append-only audit trail entity
  - OrderEnums and OrderSpecifications value object
  - OrderStateMachine.Apply and OrderStateMachine.Actions runtime engine scoped to hold/resume/cancel
affects: [04-02, 04-03, orders-application, orders-efcore, orders-api]

actuals:
  tokens: 11276
  tasks: 3
  commits: 0

tech-stack:
  added: []
  patterns:
    - "Result<T> domain factories and mutations without business-rule exceptions"
    - "MidpointRounding.AwayFromZero 2dp line totals and server-side Subtotal/TotalAmount derivation"
    - "Static OrderStateMachine.Transitions preserved for P01 consistency alongside P03-scoped ActiveRules"

key-files:
  created:
    - backend/src/Taza.Domain/Orders/OrderEnums.cs
    - backend/src/Taza.Domain/Orders/OrderSpecifications.cs
    - backend/src/Taza.Domain/Orders/OrderLine.cs
    - backend/src/Taza.Domain/Orders/OrderStatusHistory.cs
    - backend/src/Taza.Domain/Orders/Order.cs
    - backend/tests/Taza.Domain.Tests/Orders/OrderTests.cs
    - backend/tests/Taza.Domain.Tests/Orders/QuotationTests.cs
    - backend/tests/Taza.Domain.Tests/Orders/OverdueTests.cs
    - backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineTests.cs
  modified:
    - backend/src/Taza.Domain/Orders/OrderStateMachine.cs

key-decisions:
  - "Exposed Order.IsOverdue(DateOnly deadline, OrderStatus status, DateOnly today) alongside instance Order.IsOverdue(DateOnly today) so status-only overdue rules can be evaluated cleanly without bypassing private setters."
  - "Sourced ActiveRules AllowedRoles directly from OrderStateMachine.Transitions[action].AllowedRoles to guarantee a single role source of truth while keeping P01 Transitions metadata untouched."
  - "Kept OrderLine.SizeBreakdown as IReadOnlyDictionary<string, decimal>? backed by a private Dictionary<string, decimal>? field for EF Core jsonb conversion compatibility in Wave 2."

patterns-established:
  - "Active runtime rule registry in OrderStateMachine separates state guards (projected to BlockedActions) from input guards such as ORDER_REASON_REQUIRED (checked only in Apply)."

requirements-completed: [ORDR-01, ORDR-02]

coverage:
  - id: D1
    description: "Order.Create initializes PendingReview defaults, writes initial 'create' OrderStatusHistory row, and derives OrderCategory from OrderLines"
    requirement: "ORDR-01"
    verification:
      - kind: unit
        ref: "backend/tests/Taza.Domain.Tests/Orders/OrderTests.cs#UT-03-01,UT-03-02,UT-03-25"
        status: pass
    human_judgment: false
  - id: D2
    description: "Server-side quotation rounding (MidpointRounding.AwayFromZero), discount guard, Order.Update ORDER_LOCKED enforcement, and IsOverdue evaluation"
    requirement: "ORDR-01"
    verification:
      - kind: unit
        ref: "backend/tests/Taza.Domain.Tests/Orders/QuotationTests.cs#UT-03-03..06"
        status: pass
      - kind: unit
        ref: "backend/tests/Taza.Domain.Tests/Orders/OverdueTests.cs#UT-03-23,UT-03-24"
        status: pass
    human_judgment: false
  - id: D3
    description: "OrderStateMachine runtime Apply & Actions scoped to {hold, resume, cancel} with P01 Transitions preserved"
    requirement: "ORDR-02"
    verification:
      - kind: unit
        ref: "backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineTests.cs#UT-03-11..19,UT-03-27"
        status: pass
      - kind: unit
        ref: "backend/tests/Taza.Application.Tests/Common/Auth/OrderStateMachineConsistencyTests.cs"
        status: pass
    human_judgment: false

duration: 12min
completed: 2026-12-18
status: complete
---

# Phase 4 Plan 01: Wave 1 — Domain & State Machine Core Summary

**Pure `Taza.Domain.Orders` aggregate (`Order`, `OrderLine`, `OrderStatusHistory`, `OrderSpecifications`, `OrderEnums`), `MidpointRounding.AwayFromZero` quotation math, `IsOverdue`, and P03-scoped `OrderStateMachine` runtime `Apply` / `Actions` engine verified by 19 TDD unit tests**

## Performance

- **Duration:** 12 min
- **Started:** 2026-12-18T05:47:12Z
- **Completed:** 2026-12-18T05:59:00Z
- **Tasks:** 3
- **Files modified:** 10 (9 created, 1 modified) + `04-VALIDATION.md` + `graphify-out/`

## Accomplishments
- Implemented `OrderEnums`, `OrderSpecifications`, `OrderLine` (with `SizeBreakdown` sum validation and `MidpointRounding.AwayFromZero` 2dp totals), `OrderStatusHistory`, and `Order` (`Create`, `Update`, `DeriveCategory`, `IsOverdue`, `Apply`).
- Extended `OrderStateMachine` with `Apply` and `Actions` scoped strictly to `{hold, resume, cancel}` while preserving all 18 entries in `OrderStateMachine.Transitions` intact for `OrderStateMachineConsistencyTests`.
- Proved all 19 Wave 1 tests (`UT-03-01..06`, `UT-03-11..19`, `UT-03-23..25`, `UT-03-27`) fail first (RED) and pass (GREEN) alongside all 68 prior P00–P02 tests (11 Domain + 57 Application) and `dotnet format --verify-no-changes`.

## Task Commits

Skipped git commits per orchestrator instruction / protected `main` branch guard — all Wave 1 files are verified on disk and ready for orchestrator commit:

1. **Task 1 (04-01-01): Order aggregate, enums, specs & initial history** - pending orchestrator commit
2. **Task 2 (04-01-02): Quotation rounding, discount guard, `Order.Update` & `IsOverdue`** - pending orchestrator commit
3. **Task 3 (04-01-03): `OrderStateMachine` runtime `Apply` & `Actions`** - pending orchestrator commit

## Files Created/Modified
- `backend/src/Taza.Domain/Orders/OrderEnums.cs` - `OrderCategory`, `OrderLineKind`, `MaterialStatus`, `PaymentTerms`, `DepositGate`, `PaymentStatus`, `OrderPriority` enums matching `docs/02-backend-guide.md` §2.
- `backend/src/Taza.Domain/Orders/OrderSpecifications.cs` - `OrderSpecifications` record with whitespace normalization.
- `backend/src/Taza.Domain/Orders/OrderStatusHistory.cs` - Append-only history entry entity (`Guid.CreateVersion7()`).
- `backend/src/Taza.Domain/Orders/OrderLine.cs` - `OrderLineInput`, `OrderLine`, `CalculateLineTotal` (`MidpointRounding.AwayFromZero`), and Garment `SizeBreakdown` validation.
- `backend/src/Taza.Domain/Orders/Order.cs` - `Order` aggregate root (`Create`, `Update`, `Apply`, `TransitionTo`, `IsOverdue`, `DeriveCategory`).
- `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` - `OrderActionContext`, `BlockedAction`, `OrderActionsResult`, `OrderDomainEvent`, `OrderStatusChangedEvent`, `Apply`, and `Actions` while leaving `Transitions` intact.
- `backend/tests/Taza.Domain.Tests/Orders/OrderTests.cs` - `UT-03-01`, `UT-03-02`, `UT-03-25`.
- `backend/tests/Taza.Domain.Tests/Orders/QuotationTests.cs` - `UT-03-03`..`UT-03-06`.
- `backend/tests/Taza.Domain.Tests/Orders/OverdueTests.cs` - `UT-03-23`, `UT-03-24`.
- `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineTests.cs` - `UT-03-11`..`UT-03-19`, `UT-03-27`.

## Decisions Made
- Exposed static `Order.IsOverdue(DateOnly deadline, OrderStatus status, DateOnly today)` alongside instance `Order.IsOverdue(DateOnly today)`.
- Sourced `ActiveRules` `AllowedRoles` directly from `OrderStateMachine.Transitions[action].AllowedRoles` so role authority stays single-source.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

None. `dotnet test` / `dotnet format` ran cleanly with `--no-restore --disable-build-servers -m:1` inside the Windows sandbox.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- Wave 1 domain model and state machine are verified green and ready for Wave 2 (`04-02-PLAN.md`: Application handlers/validators/DTOs, EF Core `jsonb` + migration, PostgreSQL sequence, and Minimal API endpoints).

## Self-Check: PASSED

- All 10 created/modified Wave 1 source and test files verified present on disk.
- `dotnet test backend/Taza.sln --no-restore --disable-build-servers -m:1 --filter "Phase=P03|Phase=P02|Phase=P01|Phase=P00"`: 30/30 `Taza.Domain.Tests` passed (19 P03 + 11 P00–P02), 57/57 `Taza.Application.Tests` passed (including `OrderStateMachineConsistencyTests`).
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P03"`: 19/19 passed.
- `dotnet format backend/Taza.sln --verify-no-changes --no-restore`: exited 0.

---
*Phase: 04-p03-order-intake-state-machine-core*
*Completed: 2026-12-18*
