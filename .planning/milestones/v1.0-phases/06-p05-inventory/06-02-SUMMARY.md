---
phase: 06-p05-inventory
plan: 02
subsystem: api-infrastructure-inventory
tags: [tdd, application, infrastructure, api, inventory, notifications, ef-core, row-locking]
status: complete
requires: [06-01]
provides:
  - Store-scoped floor authorization (StockAccess) and UT-05-20..21
  - FileAuthorization.CanUpload/CanAccess support for StockRequestDamage damage photos
  - Stock and Notifications Application slices with [property: PriceField] on StockMovementDto.UnitCost
  - Row-locked StockRepository using INSERT ... ON CONFLICT DO NOTHING + SELECT ... FOR UPDATE
  - NotificationRepository targeting active SecondManager, FirstManager, and store-floor leads
  - P05_Inventory EF Core migration, idempotent stock-paper-1200 seed, FK-safe ResetAsync truncation
  - Minimal API /api/stock (zero PUT/PATCH/DELETE under /api/stock/movements) and /api/notifications endpoints
affects: [06-03, P06, P08, P11]
tech-stack:
  added: []
  patterns:
    - Store-scoped authorization helper (StockAccess.CanActOnStore / EnsureCanActOnStore)
    - PostgreSQL row locking via FromSqlInterpolated SELECT ... FOR UPDATE + ON CONFLICT DO NOTHING
    - Ascending ItemId lock ordering in SubmitStockCountHandler to prevent deadlocks
key-files:
  created:
    - backend/src/Taza.Application/Features/Stock/StockAccess.cs
    - backend/src/Taza.Application/Features/Stock/StockCommands.cs
    - backend/src/Taza.Application/Features/Stock/StockDtos.cs
    - backend/src/Taza.Application/Features/Stock/StockValidators.cs
    - backend/src/Taza.Application/Features/Stock/IStockRepository.cs
    - backend/src/Taza.Application/Features/Stock/StockHandlers.cs
    - backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs
    - backend/src/Taza.Application/Features/Notifications/NotificationHandlers.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261219150223_P05_Inventory.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261219150223_P05_Inventory.Designer.cs
    - backend/src/Taza.Api/Endpoints/StockEndpoints.cs
    - backend/src/Taza.Api/Endpoints/NotificationsEndpoints.cs
    - backend/tests/Taza.Application.Tests/Features/Stock/StockPermissionTests.cs
  modified:
    - backend/src/Taza.Application/Features/Files/FileHandlers.cs
    - backend/src/Taza.Application/DependencyInjection.cs
    - backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/TazaDbContextModelSnapshot.cs
    - backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs
    - backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs
    - backend/src/Taza.Infrastructure/DependencyInjection.cs
    - backend/src/Taza.Api/Program.cs
    - backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs
    - .planning/phases/06-p05-inventory/06-VALIDATION.md
decisions:
  - Kept StockCountLineValidator free of non-negative CountedQty checks so negative counts reach StockLedger.Post and return 409 STOCK_NEGATIVE_NOT_ALLOWED (E2E-05-05).
  - Decorated StockMovementDto.UnitCost with [property: PriceField] so floor roles receive zero cost fields.
  - Formatted generated migration 20261219150223_P05_Inventory.cs to file-scoped namespace to satisfy IDE0161 warnings-as-errors.
metrics:
  tasks: 2
  completed: "2026-12-19"
---

# Phase 6 Plan 2: P05 Application, Persistence & Endpoints Summary

Implemented Wave 2 across `Taza.Application`, `Taza.Infrastructure`, and `Taza.Api` with strict TDD (`UT-05-20..21`), PostgreSQL row-locked inventory persistence, `P05_Inventory` migration, idempotent `"stock-paper-1200"` seed, FK-safe truncation, and `/api/stock` + `/api/notifications` endpoints.

## Tasks Completed

### Task 1 (`06-02-01`, TDD, `T05-02..T05-08`)
- **RED:** Added `StockPermissionTests` (`UT-05-20`, `UT-05-21`) with `[Trait("Phase", "P05")]`; confirmed compile failure (`CS0234`) for missing `Taza.Application.Features.Stock`.
- **GREEN:**
  - Extended `FileAuthorization.CanUpload` with `Permissions.StockRequestDamage` and `CanAccess` (`OrderId is null`) with `Permissions.StockApproveDamage` / `Permissions.StockView`.
  - Added `StockAccess`, `StockCommands`, `StockDtos` (`[property: PriceField]` on `StockMovementDto.UnitCost`), `StockValidators` (negative `CountedQty` intentionally allowed through to `StockLedger.Post`), `IStockRepository`, `StockHandlers` (ascending `ItemId` lock order in `SubmitStockCountHandler`; exact alert titles `"Low stock {itemCode}"`, `"Out of stock {itemCode}"`, `"Stock recovered {itemCode}"`), `INotificationRepository`, `NotificationHandlers`, DI registrations, and `FakeStockRepository`/`FakeNotificationRepository`.
- **Result:** 2/2 new Application tests passing; 21/21 `Phase=P05` passing.

### Task 2 (`06-02-02`, `T05-01..T05-09`)
- Added `DbSet`s and EF Core mappings in `TazaDbContext` (`stock_movements`, `damage_requests`, `stock_transfers`, `stock_counts`, `stock_count_lines`, `notifications`) with UUID v7 PKs (`ValueGeneratedNever()`), decimal precisions `(14,3)` / `(14,2)`, string enum conversions, `Restrict` FKs, and indexes.
- Implemented `StockRepository.LockOrCreateItemLocationAsync` (`SELECT ... FOR UPDATE`, `INSERT ... ON CONFLICT (item_id, location_id) DO NOTHING`, re-`SELECT ... FOR UPDATE`) and `NotificationRepository`.
- Generated EF Core migration `20261219150223_P05_Inventory` and ran `dotnet format` to satisfy `IDE0161`.
- Added idempotent `"stock-paper-1200"` seed scenario in `MasterDataSeedService`.
- Updated `IdentitySeedService.ResetAsync` `TRUNCATE TABLE` order to include all 6 new tables before existing tables.
- Added `StockEndpoints` (`/api/stock/*`, zero `PUT`/`PATCH`/`DELETE` under `/api/stock/movements`) and `NotificationsEndpoints` (`/api/notifications`, `/api/notifications/{id}/read`), registered in `Program.cs`.

## Verification

- `dotnet build backend/Taza.sln --disable-build-servers -m:1 --no-restore` — **0 Warning(s), 0 Error(s)**.
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P05"` — **21/21 passed** (`Taza.Domain.Tests`: 19, `Taza.Application.Tests`: 2).
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1` — **144/144 passed** (`Taza.Domain.Tests`: 70, `Taza.Application.Tests`: 74).
- `dotnet format backend/Taza.sln --verify-no-changes --no-restore` — **exit 0**.
- Verified zero `MapPut`/`MapPatch`/`MapDelete` routes in `StockEndpoints.cs`.
- Verified zero `DateTime.Now`/`DateTime.UtcNow`/`Guid.NewGuid` in newly added backend files.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Generated EF migration triggered IDE0161 under warnings-as-errors**
- **Found during:** Task 2 (`06-02-02`)
- **Issue:** `20261219150223_P05_Inventory.cs` used a block-scoped namespace, failing build with `IDE0161`.
- **Fix:** Ran `dotnet format backend/Taza.sln --no-restore --include backend/src/Taza.Infrastructure/Persistence/Migrations/20261219150223_P05_Inventory.cs`.
- **Files modified:** `backend/src/Taza.Infrastructure/Persistence/Migrations/20261219150223_P05_Inventory.cs`

**2. [Rule 1 - Bug] Test assertion used `IsFailure` instead of `Result<T>.IsSuccess`**
- **Found during:** Task 1 (`06-02-01`)
- **Issue:** `Taza.Domain.Common.Result<T>` exposes `IsSuccess` (not `IsFailure`).
- **Fix:** Updated assertion in `StockPermissionTests.cs` to `result.IsSuccess.ShouldBeFalse()`.

No git commits created (left to orchestrator).

## Known Stubs

None.

## Self-Check: PASSED

- All created/modified files exist on disk.
- All 21 `Phase=P05` and 144/144 backend tests pass with 0 warnings, 0 errors, and clean formatting.
- `06-VALIDATION.md` rows `06-02-01` and `06-02-02` updated to `✅ green`.
