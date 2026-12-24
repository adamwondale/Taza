---
phase: 08-p07-samples-and-gate2
plan: 02
subsystem: application-infrastructure-api
tags: [tickets, samples, gate2, materials, ef-core, migration, minimal-api, tdd]
status: complete
requires:
  - 08-01
provides:
  - ITicketRepository and EF Core TicketRepository
  - Zero-money TicketDto, TicketSummaryDto, and TicketDtoMapper
  - ListTickets, GetTicket, AssignTicket, ChangeTicketStatus, AddTicketPhotos, and MarkSampleReady handlers
  - MaterialAllocator.IssueSampleMaterialsAsync for idempotent, row-locked Sample-stage Taza material issuing
  - FileAuthorization.CanUpload extension for floor roles (Permissions.TicketsUpdateOwn)
  - OrderHandlers hooks for auto-start-sample, skip-sample, mark-sample-presented, log-sample-decision, update sample-required, and stub authorize-mass-production (409)
  - EF Core migration P07_SamplesAndGate2 (production_tickets table)
  - Seed scenarios order-design-approved-printing, order-design-approved-garment, and order-design-approved-mixed
  - FK-safe production_tickets truncation in IdentitySeedService.ResetAsync
  - Minimal API routes under /api/tickets and /api/orders/{id}/actions/*
  - UT-07-14, UT-07-16, and UT-07-17 application unit tests
affects:
  - backend/src/Taza.Application/
  - backend/src/Taza.Infrastructure/
  - backend/src/Taza.Api/
  - backend/tests/Taza.Application.Tests/
tech-stack:
  added: []
  patterns:
    - Strictly zero-money TicketDto omitting all price/cost/amount/total/subtotal/discount/credit keys
    - Floor isolation enforced in TicketHandlerSupport regardless of query floor parameter
    - Ascending (ItemId, LocationId) lock order and idempotent Quantity - IssuedQty > 0 guard in IssueSampleMaterialsAsync
    - Defaulted optional parameters on all new minimal API request records for RespectRequiredConstructorParameters = true
key-files:
  created:
    - backend/src/Taza.Application/Features/Tickets/ITicketRepository.cs
    - backend/src/Taza.Application/Features/Tickets/TicketCommands.cs
    - backend/src/Taza.Application/Features/Tickets/TicketDtos.cs
    - backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/TicketRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261221193959_P07_SamplesAndGate2.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261221193959_P07_SamplesAndGate2.Designer.cs
    - backend/src/Taza.Api/Endpoints/TicketsEndpoints.cs
    - backend/tests/Taza.Application.Tests/Features/Tickets/TicketQueryTests.cs
    - backend/tests/Taza.Application.Tests/Features/Tickets/TicketDtoMapperTests.cs
    - backend/tests/Taza.Application.Tests/Features/Tickets/SampleMaterialIssueTests.cs
  modified:
    - backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs
    - backend/src/Taza.Application/Features/Files/FileHandlers.cs
    - backend/src/Taza.Application/Features/Orders/OrderCommands.cs
    - backend/src/Taza.Application/Features/Orders/OrderDtos.cs
    - backend/src/Taza.Application/Features/Orders/OrderValidators.cs
    - backend/src/Taza.Application/Features/Orders/OrderHandlers.cs
    - backend/src/Taza.Application/DependencyInjection.cs
    - backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/TazaDbContextModelSnapshot.cs
    - backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs
    - backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs
    - backend/src/Taza.Infrastructure/DependencyInjection.cs
    - backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs
    - backend/src/Taza.Api/Program.cs
    - backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs
    - .planning/phases/08-p07-samples-and-gate2/08-VALIDATION.md
decisions:
  - Kept TicketDto physically free of all money fields alongside existing [PriceField] redaction for defense in depth.
  - Wired authorize-mass-production as an explicit stub handler invoking OrderStateMachine.Apply returning 409 ORDER_INVALID_TRANSITION for AT-03 (E2E-07-09).
  - Converted generated P07_SamplesAndGate2 migration to file-scoped namespace and LF line endings to satisfy repo Roslyn/editorconfig checks.
metrics:
  completed: "2026-12-21"
---

# Phase 8 Plan 02: Application, Infrastructure & API Summary

Implemented the full backend vertical slice for `P07 - Samples and Client Sample Approval (Gate 2)` under strict TDD (`RED -> GREEN`) with zero new NuGet packages.

## Changes Made

### Task 1 (`08-02-01`): Ticket Handlers, Zero-Money `TicketDto`, `IssueSampleMaterialsAsync`, `FileAuthorization` & Tests
- **RED first**: Added `FakeTicketRepository` in `Fakes.cs` and created `TicketQueryTests.cs` (`UT-07-14`), `TicketDtoMapperTests.cs` (`UT-07-16`), and `SampleMaterialIssueTests.cs` (`UT-07-17`) tagged `[Trait("Phase", "P07")]`; confirmed compilation failure (`CS0234`/`CS0246`) before writing production code.
- **`ITicketRepository.cs`, `TicketCommands.cs`, `TicketDtos.cs`, `TicketHandlers.cs`** (new): Implemented strict floor isolation (`2` for print roles, `6` for garment roles, all/filtered for `SecondManager`), zero-money `TicketDto`/`TicketSummaryDto`, assignment validation (active users matching ticket floor), pause-reason & photo guards, line-level and whole-order sample material issue, and manager `"Sample ready"` notifications when all latest-revision sample tickets for the order are `Ready`.
- **`MaterialAllocator.cs`**: Added `IssueSampleMaterialsAsync` filtering `Source == Taza && Stage == Sample && OrderLineId == orderLineId && Quantity - IssuedQty > 0`, locking distinct `(ItemId, LocationId)` keys ascending, posting `StockMovementType.Issue`, updating `ApplyIssuedQty`, and persisting low-stock alerts idempotently.
- **`FileHandlers.cs`**: Extended `FileAuthorization.CanUpload` with `Permissions.TicketsUpdateOwn` so floor roles can upload sample photos via `POST /api/files`.
- **`OrderDtos.cs`, `OrderCommands.cs`, `OrderValidators.cs`, `OrderHandlers.cs`, `DependencyInjection.cs`**: Added `SampleTickets` to `OrderDetailDto`, wired `auto-start-sample` inside `LogDesignDecisionHandler`'s transaction, and added `SkipSampleHandler`, `MarkSamplePresentedHandler`, `LogSampleDecisionHandler`, `UpdateSampleRequiredHandler`, and `AuthorizeMassProductionStubHandler` (`409 ORDER_INVALID_TRANSITION`).

### Task 2 (`08-02-02`): Migration, `TicketRepository`, Seeds, FK-Safe `ResetAsync` & Minimal APIs
- **`TazaDbContext.cs`, `TicketRepository.cs`, `Taza.Infrastructure/DependencyInjection.cs`**: Mapped `production_tickets` (`uuid` PK, `numeric(14,3)` `target_qty`, string enums, `jsonb` `assigned_user_ids` and `photo_file_ids` with `ValueComparer<List<Guid>>`, concurrency token `row_version`, FKs `Cascade` to `orders` / `Restrict` to `order_lines`, indexes on `(floor, status)` and `order_id`).
- **`20261221193959_P07_SamplesAndGate2.cs`**: Generated via `dotnet ef migrations add P07_SamplesAndGate2`; verified clean diff containing only `production_tickets`.
- **`MasterDataSeedService.cs`**: Added idempotent `order-design-approved-printing`, `order-design-approved-garment`, and `order-design-approved-mixed` (Print `"Banner"` 2 pcs + Garment `"T-shirt"` 100 pcs) running through `log-design-decision(Approved)` and `auto-start-sample`.
- **`IdentitySeedService.cs`**: Prepended `production_tickets,` before `order_lines, orders` in `ResetAsync` `TRUNCATE TABLE`.
- **`TicketsEndpoints.cs`, `OrdersEndpoints.cs`, `Program.cs`**: Mapped `/api/tickets` endpoints and `/api/orders/{id}/actions/{skip-sample,mark-sample-presented,log-sample-decision,authorize-mass-production}` + `PATCH /api/orders/{id}/sample-required`, with defaulted optional properties on all request records.

## Verification

| Check | Result |
|---|---|
| `dotnet build backend/Taza.sln --disable-build-servers -m:1` | Passed — 0 Warning(s), 0 Error(s) |
| `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P07"` | Passed — 20/20 `Taza.Domain.Tests`, 3/3 `Taza.Application.Tests` (23/23 total) |
| `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1` | Passed — 96/96 `Taza.Domain.Tests`, 87/87 `Taza.Application.Tests` (183/183 total) |
| `dotnet format backend/Taza.sln --verify-no-changes --no-restore` | Verified after formatting generated migration `20261221193959_P07_SamplesAndGate2.cs` |

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Formatting] Converted EF-generated migration to file-scoped namespace & LF endings**
- **Found during:** Verification (`dotnet build` / `dotnet format --verify-no-changes`)
- **Issue:** `dotnet ef migrations add` emitted block-scoped namespace (`IDE0161`) and CRLF/encoding (`ENDOFLINE`/`CHARSET`) violating repo analyzer settings.
- **Fix:** Updated `20261221193959_P07_SamplesAndGate2.cs` to file-scoped namespace and ran `dotnet format --include` on the migration file.
- **Files modified:** `backend/src/Taza.Infrastructure/Persistence/Migrations/20261221193959_P07_SamplesAndGate2.cs`

**2. [Rule 1 - Test fixture] Aligned new test fixture calls with domain signatures**
- **Found during:** Task 1 GREEN verification
- **Issue:** `Order.Create` named argument order, `Location.Create`/`Item.Create` factory signatures, and `PermissionMatrix` namespace required minor adjustments in the new test files.
- **Fix:** Updated `TicketQueryTests.cs`, `TicketDtoMapperTests.cs`, and `SampleMaterialIssueTests.cs`.

No git commits were created (deferred to orchestrator per instructions).

## Self-Check: PASSED
