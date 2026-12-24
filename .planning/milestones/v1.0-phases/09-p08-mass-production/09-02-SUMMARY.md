---
phase: 09-p08-mass-production
plan: 02
subsystem: application-infrastructure-api
tags: [application, infrastructure, ef-core, migration, api, mass-production, tdd, csharp]
requires:
  - phase: 09-p08-mass-production
    provides: Plan 01 domain entities, ProductionOutput, OrderStateMachine mass production rules
provides:
  - IOrderRepository.LockByIdAsync using SELECT * FROM orders WHERE id = {id} FOR UPDATE
  - AuthorizeMassProductionHandler replacing P07 AuthorizeMassProductionStubHandler (atomic transaction + rollback on issue failure)
  - GetAuthorizationPreviewHandler and GET /api/orders/{id}/authorization-preview
  - MaterialAllocator.IssueProductionMaterialsAsync and PostCompletionAdjustmentsAsync with ascending lock order
  - GetOrderMaterialUsageHandler and GET /api/orders/{id}/materials/usage
  - LogProductionOutputHandler (POST /api/tickets/{id}/outputs) and ReportProductionCompleteHandler (POST /api/tickets/{id}/complete and POST /api/orders/{id}/actions/report-production-complete)
  - Zero-money TicketDto extended with GoodQty, WasteQty, SizeProgress, Outputs
  - INotificationRepository.GetProductionCompletedRecipientIdsAsync notifying active SecondManager, FirstManager, Accountant
  - P08_MassProduction EF Core migration (production_outputs table)
  - Seed scenarios order-sample-approved-ready and order-sample-approved-mixed
  - FK-safe IdentitySeedService.ResetAsync truncating production_outputs before production_tickets
affects:
  - 09-03 (Frontend UI, i18n, and E2E tests)
tech-stack:
  added: []
  patterns:
    - Order row-level FOR UPDATE lock before reading sibling mass tickets to guarantee single ProductionCompleted event under concurrency
    - Defaulted optional JSON request record properties for RespectRequiredConstructorParameters = true
    - Deadlock-safe ascending (ItemId, LocationId) lock order for Issue/Return stock movements
key-files:
  created:
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261222134140_P08_MassProduction.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261222134140_P08_MassProduction.Designer.cs
    - backend/tests/Taza.Application.Tests/Features/Orders/MassProductionIssueTests.cs
    - backend/tests/Taza.Application.Tests/Features/Orders/CompletionMaterialTests.cs
    - backend/tests/Taza.Application.Tests/Features/Orders/CompletionNotificationTests.cs
  modified:
    - backend/src/Taza.Application/Features/Orders/IOrderRepository.cs
    - backend/src/Taza.Application/Features/Orders/OrderCommands.cs
    - backend/src/Taza.Application/Features/Orders/OrderDtos.cs
    - backend/src/Taza.Application/Features/Orders/OrderHandlers.cs
    - backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs
    - backend/src/Taza.Application/Features/Materials/MaterialCommands.cs
    - backend/src/Taza.Application/Features/Materials/MaterialDtos.cs
    - backend/src/Taza.Application/Features/Materials/MaterialHandlers.cs
    - backend/src/Taza.Application/Features/Tickets/ITicketRepository.cs
    - backend/src/Taza.Application/Features/Tickets/TicketCommands.cs
    - backend/src/Taza.Application/Features/Tickets/TicketDtos.cs
    - backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs
    - backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs
    - backend/src/Taza.Application/DependencyInjection.cs
    - backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/TazaDbContextModelSnapshot.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/TicketRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs
    - backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs
    - backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs
    - backend/src/Taza.Api/Endpoints/TicketsEndpoints.cs
    - backend/src/Taza.Api/Endpoints/MaterialsEndpoints.cs
    - backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs
key-decisions:
  - Kept TicketDto strictly zero-money and defaulted its new cumulative progress fields (GoodQty, WasteQty, SizeProgress, Outputs) to preserve compatibility while populating them on every handler read.
  - Shared MaterialAdjustmentRequest in MaterialsEndpoints.cs so both OrdersEndpoints and TicketsEndpoints use identical defaulted JSON request contracts.
  - Used OrderRepository.LockByIdAsync with FromSqlInterpolated SELECT ... FOR UPDATE before reading sibling mass tickets in ReportProductionCompleteHandler and inside AuthorizeMassProductionHandler.
patterns-established:
  - RollbackFakeUnitOfWork in Fakes.cs verifies atomic rollback when WithTransactionAsync receives a failed Result.
requirements-completed: [PROD-01, PROD-02]
status: complete
actuals:
  tasks: 2
  commits: 0
  note: Commits deferred to orchestrator after all waves pass.
completed: "2026-12-22"
---

# Phase 9 Plan 02: Mass Production Application, Infrastructure & API Summary

**Implemented the full backend vertical slice for P08 mass production using strict TDD: atomic `AuthorizeMassProductionHandler` (replacing P07 stub with rollback on issue failure), `IOrderRepository.LockByIdAsync` (`SELECT ... FOR UPDATE`), output logging & concurrent-safe completion handlers, `extraIssued[]`/`returned[]` adjustments, usage reporting, SM/FM/Accountant notifications, `P08_MassProduction` migration, seed scenarios, FK-safe truncation, and 6 Minimal API endpoints (27/27 P08 tests passing, 210/210 total backend tests passing, 0 warnings/errors, clean format).**

## Accomplishments

### Task 1 (`09-02-01`): Atomic Issue/Return MaterialAllocator, Handlers, Notifications & `UT-08-07..08`, `UT-08-15..18`
- Wrote failing tests first (`MassProductionIssueTests.cs`, `CompletionMaterialTests.cs`, `CompletionNotificationTests.cs`) tagged `[Trait("Phase", "P08")]` and confirmed RED.
- Extended `IOrderRepository` (`LockByIdAsync`), `INotificationRepository` (`GetProductionCompletedRecipientIdsAsync`), and `ITicketRepository` (`AddOutputAsync`, `GetOutputsByTicketIdsAsync`).
- Extended `MaterialAllocator` with deadlock-safe ascending `(ItemId, LocationId)` lock order:
  - `IssueProductionMaterialsAsync`: converts Production-stage `Taza` reservations to `StockMovementType.Issue`, skips `Client` lines, returns `Result.Failure` immediately on error to trigger rollback.
  - `PostCompletionAdjustmentsAsync`: validates positive quantities and `Taza` lines, posts `extraIssued[]` as `Issue` and `returned[]` as `Return`, and updates `MaterialRequirement` balances.
- Added `GetOrderMaterialUsageHandler` returning `PlannedQty`, `IssuedQty`, `ReturnedQty`, and `NetUsedQty = IssuedQty - ReturnedQty`.
- Replaced `AuthorizeMassProductionStubHandler` with atomic `AuthorizeMassProductionHandler` and added `GetAuthorizationPreviewHandler`.
- Added `LogProductionOutputHandler` and `ReportProductionCompleteHandler` (acquiring parent order `FOR UPDATE` lock before evaluating sibling mass tickets; emitting `"production_completed"` notifications to active SM, FM, and Accountant only when `ProductionCompletedEvent` is emitted).
- Extended strictly zero-money `TicketDto` with `GoodQty`, `WasteQty`, `SizeProgress`, and `Outputs`.
- Verified GREEN: **6 / 6** P08 application tests pass (`UT-08-07`, `UT-08-08`, `UT-08-15`, `UT-08-16`, `UT-08-17`, `UT-08-18`).

### Task 2 (`09-02-02`): `P08_MassProduction` Migration, `LockByIdAsync`, Seeds, FK-Safe `ResetAsync` & Minimal API Endpoints
- Configured `DbSet<ProductionOutput> ProductionOutputs` in `TazaDbContext` (`production_outputs`, `decimal(18,3)`, `size` max 32, `notes` max 512, index `(ticket_id, size)`, cascade FK to `production_tickets`).
- Implemented `OrderRepository.LockByIdAsync` (`FromSqlInterpolated($"SELECT * FROM orders WHERE id = {id} FOR UPDATE")`), `TicketRepository` output methods, and `NotificationRepository.GetProductionCompletedRecipientIdsAsync`.
- Generated and formatted EF Core migration `20261222134140_P08_MassProduction`.
- Added idempotent `order-sample-approved-ready` and `order-sample-approved-mixed` seed scenarios in `MasterDataSeedService`.
- Updated `IdentitySeedService.ResetAsync` to truncate `production_outputs` before `production_tickets`.
- Mapped all 6 P08 endpoints with defaulted optional request records:
  - `POST /api/orders/{id}/actions/authorize-mass-production` (now wired to `AuthorizeMassProductionHandler`)
  - `GET /api/orders/{id}/authorization-preview`
  - `POST /api/orders/{id}/actions/report-production-complete`
  - `POST /api/tickets/{id}/outputs`
  - `POST /api/tickets/{id}/complete`
  - `GET /api/orders/{id}/materials/usage`

## Verification Results

- `dotnet build backend/Taza.sln --disable-build-servers -m:1`: **Build succeeded — 0 Warning(s), 0 Error(s)**.
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P08"`:
  - `Taza.Domain.Tests`: **Passed 21 / 21**
  - `Taza.Application.Tests`: **Passed 6 / 6**
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1`:
  - `Taza.Domain.Tests`: **Passed 117 / 117** (0 failed, 0 skipped)
  - `Taza.Application.Tests`: **Passed 93 / 93** (0 failed, 0 skipped)
- `dotnet format backend/Taza.sln --verify-no-changes --no-restore`: **Exit 0**.

## Deviations from Plan

- Test setup helpers in the 3 new P08 application test files initially passed `sampleRequired: true` and omitted `ShareChannel`/`ClientContact`/`DesignerId`/`Floor = 2`; aligned them with the domain state-machine rules and `OrderStateMachineMassProductionTests.cs` (`sampleRequired: false` + `skip-sample`, `Floor = 2` for `printLead`).
- `TicketHandlers.cs` briefly had duplicate handler blocks from a multi-match `edit_file` target; immediately removed the duplicates before compiling.
- No new NuGet packages added; no `DateTime.Now`, `DateTime.UtcNow`, or `Guid.NewGuid()` used. Git commit intentionally deferred to the orchestrator as instructed.

## Self-Check: PASSED

- All created/modified files exist and compile cleanly with 0 warnings/errors.
- Migration `20261222134140_P08_MassProduction.cs` creates `production_outputs` with expected FK, precision, and index.
- `09-VALIDATION.md` rows `09-02-01` and `09-02-02` updated to `✅ green`.
