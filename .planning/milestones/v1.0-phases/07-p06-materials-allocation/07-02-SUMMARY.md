---
phase: 07-p06-materials-allocation
plan: 02
subsystem: api
tags: [materials, allocation, postgres-locking, ef-core, notifications, tdd]
requires:
  - 07-01-PLAN.md
provides:
  - IMaterialRepository and MaterialRepository with deadlock-free sorted SELECT ... FOR UPDATE locking
  - MaterialAllocator service (Allocate, AutoCompleteShortageOrdersAsync, ReleaseAllForOrderAsync)
  - MaterialHandlers (GetOrderMaterialsHandler, ReplaceOrderMaterialsHandler, RecordClientReceiptHandler)
  - MaterialsEndpoints (GET/PUT /api/orders/{id}/materials, POST /api/orders/{id}/materials/{lineId}/receipts)
  - EF Core migration 20261220115205_P06_MaterialsAllocation
  - StockInHandler auto-allocation hook (oldest deadline first) and CancelOrderHandler release hook
  - MasterDataSeedService order-pending-garment seed and FK-safe IdentitySeedService reset
affects: [07-03-PLAN.md]
tech-stack:
  added: []
  patterns:
    - Sorted (ItemId, LocationId) row-lock acquisition to prevent deadlocks under concurrent reservations
    - Release-before-Reserve delta posting to the append-only StockLedger inside one transaction
    - Default values on optional JSON request record parameters for RespectRequiredConstructorParameters=true
key-files:
  created:
    - backend/src/Taza.Application/Features/Materials/IMaterialRepository.cs
    - backend/src/Taza.Application/Features/Materials/MaterialCommands.cs
    - backend/src/Taza.Application/Features/Materials/MaterialDtos.cs
    - backend/src/Taza.Application/Features/Materials/MaterialValidators.cs
    - backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs
    - backend/src/Taza.Application/Features/Materials/MaterialHandlers.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/MaterialRepository.cs
    - backend/src/Taza.Api/Endpoints/MaterialsEndpoints.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261220115205_P06_MaterialsAllocation.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261220115205_P06_MaterialsAllocation.Designer.cs
    - backend/tests/Taza.Application.Tests/Features/Materials/MaterialAllocatorTests.cs
    - backend/tests/Taza.Application.Tests/Features/Materials/MaterialEditTests.cs
  modified:
    - backend/src/Taza.Application/DependencyInjection.cs
    - backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs
    - backend/src/Taza.Application/Features/Orders/OrderHandlers.cs
    - backend/src/Taza.Application/Features/Stock/StockHandlers.cs
    - backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs
    - backend/src/Taza.Infrastructure/DependencyInjection.cs
    - backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/TazaDbContextModelSnapshot.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs
    - backend/src/Taza.Api/Program.cs
    - backend/tests/Taza.Application.Tests/Features/Stock/StockPermissionTests.cs
    - backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs
status: complete
actuals:
  tasks: 2
  commits: 0
metrics:
  completed: "2026-12-21"
---

# Phase 7 Plan 02: MaterialAllocator, Auto-Allocate, Cancel Release & API Summary

**Application, Infrastructure, and API layers for P06 material requirements, row-locked atomic reservations, SM/FM shortage alerts, StockIn oldest-deadline-first auto-allocation, and cancel release.**

## Tasks Completed

| Task | Description | Status |
|---|---|---|
| `07-02-01` | `MaterialAllocator`, `MaterialHandlers`, `StockIn` auto-allocation & `CancelOrder` release hooks, `UT-06-06..15` | Complete |
| `07-02-02` | `MaterialRepository` (sorted `FOR UPDATE` locking), `P06_MaterialsAllocation` migration, `MaterialsEndpoints`, `order-pending-garment` seed, FK-safe reset | Complete |

## Verification Results

- **Build:** `dotnet build backend/Taza.sln` — **0 Warning(s), 0 Error(s)**.
- **Format:** `dotnet format backend/Taza.sln --verify-no-changes` — **exit 0**.
- **P06 Application tests:** `dotnet test backend/Taza.sln --no-build --filter "Phase=P06"` — **10/10 passed** (`UT-06-06..15`).
- **Full backend regression:** `Taza.Domain.Tests` **76/76 passed**, `Taza.Application.Tests` **84/84 passed** (**160/160 total**).

## Deviations & Fixes

1. Added default values (`= null`, `= 0m`, etc.) on optional request record parameters (`MaterialLineRequest`, `ReplaceOrderMaterialsRequest`, `RecordClientReceiptRequest`) in `MaterialsEndpoints.cs` so ASP.NET Core JSON deserialization (`RespectRequiredConstructorParameters = true`) accepts payloads omitting optional `id`/`orderLineId`/`itemId`.
2. Reused pre-seeded `STORE_2F` / `STORE_6F` locations from `FakeStockRepository` in `MaterialAllocatorTests` and asserted signed `Release` ledger quantities (`-400m`, `-800m`, `-700m`).

## Self-Check: PASSED
- Zero new NuGet packages added.
- Zero `DateTime.Now`/`DateTime.UtcNow`/`Guid.NewGuid()` calls added.
- All 10 `Phase=P06` application tests and all 160 backend tests pass.
