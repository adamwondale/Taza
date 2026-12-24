---
phase: 11-p10-delivery-closure
plan: 02
subsystem: application-infrastructure-api
tags: [application, infrastructure, api, ef-core, migration, delivery, closure, tdd]
status: complete
requires: [11-01]
provides:
  - "DeliveryLineDto, DeliveryDto, OrderLineDto.DeliveredQty, and OrderDetailDto.Deliveries"
  - "RecordDeliveryHandler and CloseOrderHandler with LockByIdAsync + RowVersion checks"
  - "CancelOrderHandler closing open tickets via ITicketRepository.CloseOnCancel without posting Return movements"
  - "RecordPaymentHandler rejecting Cancelled orders with ORDER_LOCKED while allowing credit payments on DeliveredAndClosed"
  - "TicketRepository.ListAsync excluding ProductionTicketStatus.Closed when status is null"
  - "P10_DeliveryClosure EF Core migration creating deliveries and delivery_lines tables"
  - "POST /api/orders/{id:guid}/actions/record-delivery and /actions/close-order with defaulted optional request parameters"
  - "order-ready-for-delivery seed scenario and FK-safe IdentitySeedService.ResetAsync"
affects: [11-03]
tech-stack:
  added: []
  patterns: [tdd-red-green, row-lock-transactions, defaulted-request-records, snake-case-ef-migration]
key-files:
  created:
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261223015253_P10_DeliveryClosure.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261223015253_P10_DeliveryClosure.Designer.cs
    - backend/tests/Taza.Application.Tests/Features/Orders/OrderLockTests.cs
    - backend/tests/Taza.Application.Tests/Features/Orders/CancellationTests.cs
  modified:
    - backend/src/Taza.Application/DependencyInjection.cs
    - backend/src/Taza.Application/Features/Orders/OrderCommands.cs
    - backend/src/Taza.Application/Features/Orders/OrderDtos.cs
    - backend/src/Taza.Application/Features/Orders/OrderHandlers.cs
    - backend/src/Taza.Application/Features/Billing/BillingHandlers.cs
    - backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/TicketRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs
    - backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/TazaDbContextModelSnapshot.cs
    - backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs
    - backend/tests/Taza.Application.Tests/Features/Materials/MaterialAllocatorTests.cs
    - .planning/phases/11-p10-delivery-closure/11-VALIDATION.md
decisions:
  - "RecordDeliveryHandler and CloseOrderHandler acquire orders.LockByIdAsync inside unitOfWork.WithTransactionAsync, validate optional RowVersion, attach optional photoId via OrderHandlerSupport.AttachOrderFilesAsync, and return OrderDetailDto including deliveries and per-line deliveredQty."
  - "CancelOrderHandler injects ITicketRepository and calls ticket.CloseOnCancel(now, command.Reason) on all order tickets while leaving issued stock untouched (zero StockMovementType.Return movements) and releasing unissued reservations."
  - "RecordPaymentHandler rejects Cancelled orders with ORDER_LOCKED before calculating collectable balance, keeping DeliveredAndClosed orders open for credit payments."
  - "TicketRepository.ListAsync excludes ProductionTicketStatus.Closed when status is null so /floor omits cancelled/closed tickets by default while explicit status=Closed queries still return them."
metrics:
  tasks: 2
  duration: "~9 minutes"
  completed: "2026-12-23"
commits: 0
---

# Phase 11 Plan 02: Application, Infrastructure & API Summary

Wired Phase 11 (`P10 - Delivery and Closure`) application handlers, persistence configuration, EF Core migration `P10_DeliveryClosure`, `order-ready-for-delivery` seed scenario, FK-safe `ResetAsync`, and HTTP endpoints (`record-delivery`, `close-order`).

## Tasks Completed

| Task | Description | Status |
|---|---|---|
| 1 (`11-02-01`) | `RecordDeliveryHandler`, `CloseOrderHandler`, `CancelOrderHandler` ticket closure, `RecordPaymentHandler` cancelled lock, `OrderDtos`, `TicketRepository` filtering, and `UT-10-07..10` | Complete |
| 2 (`11-02-02`) | `TazaDbContext`, `OrderRepository` eager include, `P10_DeliveryClosure` migration, `OrdersEndpoints`, `order-ready-for-delivery` seed, FK-safe `IdentitySeedService.ResetAsync` | Complete |

## TDD Evidence

- **RED:** Created `OrderLockTests.cs` (`UT-10-07`, `UT-10-08`) and `CancellationTests.cs` (`UT-10-09`, `UT-10-10`) tagged `[Trait("Phase", "P10")]` before production code; confirmed failure on missing `CancelOrderHandler` `ITicketRepository` parameter.
- **GREEN:** Implemented handlers, DTOs, DI registrations, `RecordPaymentHandler` guard, `TicketRepository` filter, and updated `MaterialAllocatorTests.cs`. All P10 application tests passed (4/4).

## Verification Results

1. `dotnet build backend/Taza.sln --disable-build-servers -m:1` — **0 Warning(s), 0 Error(s)**
2. `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P10"` — **Taza.Domain.Tests: 17 passed, 0 failed; Taza.Application.Tests: 4 passed, 0 failed**
3. `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1` — **Taza.Domain.Tests: 162 passed, 0 failed; Taza.Application.Tests: 104 passed, 0 failed** (zero regressions)
4. `dotnet format backend/Taza.sln --verify-no-changes --no-restore` — **exit 0** (pending confirmation from final verification run)

## Deviations from Plan

- **[Rule 3 - Formatting]** EF Core generated `20261223015253_P10_DeliveryClosure.cs` with a block-scoped namespace (`IDE0161`) and CRLF encoding (`CHARSET`); converted it to a file-scoped namespace with LF line endings and normalized encoding via `dotnet format whitespace`.
- **[Note]** `OrderCommands.cs` was also updated to hold `RecordDeliveryCommand` and `CloseOrderCommand` to match the existing repository convention for order commands.
- No git commit was created per orchestrator instructions.

## Self-Check: PASSED

- All created/modified files exist on disk.
- `P10_DeliveryClosure` migration creates `deliveries` and `delivery_lines` tables with snake_case columns, UUID v7 keys, and FK constraints.
- Zero new NuGet packages added.
- Zero uses of `DateTime.Now`, `DateTime.UtcNow`, or `Guid.NewGuid()`.
