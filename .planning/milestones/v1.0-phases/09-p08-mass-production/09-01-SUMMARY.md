---
phase: 09-p08-mass-production
plan: 01
subsystem: domain
tags: [domain, state-machine, mass-production, tdd, csharp]
requires:
  - phase: 08-p07-sample-gate
    provides: ProductionTicket, OrderStateMachine active rules pattern, SampleApproved state
provides:
  - ProductionTicketStatus.Completed enum value
  - ProductionTicket.CreateMass, MarkComplete, EnsureCanComplete, and Completed terminal guards
  - ProductionOutput entity and ComputeProgress (cumulative & per-size garment progress)
  - MaterialRequirement.ApplyReturnedQty with negative guard
  - OrderStateMachine authorize-mass-production and report-production-complete active rules, blocked action metadata, and mass production domain events
affects:
  - 09-02 (Application & Infrastructure wiring)
  - 09-03 (Frontend UI & E2E)
tech-stack:
  added: []
  patterns:
    - Strict TDD (Red -> Green) per domain task
    - Caller-supplied DateTimeOffset timestamps and Guid.CreateVersion7() keys
key-files:
  created:
    - backend/src/Taza.Domain/Orders/ProductionOutput.cs
    - backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineMassProductionTests.cs
    - backend/tests/Taza.Domain.Tests/Orders/ProductionOutputTests.cs
  modified:
    - backend/src/Taza.Domain/Orders/OrderEnums.cs
    - backend/src/Taza.Domain/Orders/ProductionTicket.cs
    - backend/src/Taza.Domain/Orders/MaterialRequirement.cs
    - backend/src/Taza.Domain/Orders/OrderStateMachine.cs
key-decisions:
  - Extended OrderActionContext with optional defaulted parameters (TicketGoodQty, TicketTargetQty, AllMassTicketsCompleted) to keep all P03-P07 callers source-compatible.
  - Emitted MassTicketCreatedEvent for Print (floor 2) and Garment (floor 6) lines only, excluding Service lines.
  - Treated ProductionTicketStatus.Completed as terminal across Assign, ChangeStatus, AddPhotos, MarkReady, and MarkComplete.
patterns-established:
  - ProductionOutput.ComputeProgress performs case-insensitive per-size aggregation against optional garment size breakdowns.
requirements-completed: [PROD-01, PROD-02]
status: complete
actuals:
  tasks: 2
  commits: 0
  note: Commits deferred to orchestrator after all waves pass.
completed: "2026-12-22"
---

# Phase 9 Plan 01: Mass Production Domain & State Machine Summary

**Implemented pure domain entities, terminal ticket guards, and `OrderStateMachine` rules for `authorize-mass-production` and `report-production-complete` using strict TDD (21/21 P08 domain tests passing, 117/117 total domain tests passing, 0 warnings/errors, clean format).**

## Accomplishments

### Task 1 (`09-01-01`): OrderStateMachine Mass Production Rules
- Wrote failing tests (`UT-08-01..06`, `UT-08-12..14`, `UT-08-19..22`) in [OrderStateMachineMassProductionTests.cs](file:///d:/project/Taza%20Printing/backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineMassProductionTests.cs) tagged `[Trait("Phase", "P08")]` and confirmed RED (missing `MassProductionAuthorizedEvent`, `MassTicketCreatedEvent`, `ProductionCompletedEvent`, and `OrderActionContext.TicketGoodQty`).
- Updated [OrderStateMachine.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Domain/Orders/OrderStateMachine.cs):
  - Extended `OrderActionContext` with `TicketGoodQty = 0m`, `TicketTargetQty = 0m`, `AllMassTicketsCompleted = true`.
  - Added domain events `MassProductionAuthorizedEvent`, `MassTicketCreatedEvent`, and `ProductionCompletedEvent`.
  - Activated `authorize-mass-production` (`SecondManager` only from `SampleApproved`): checks `MaterialStatus` ∈ `{Ready, External}` (else `ORDER_MATERIALS_NOT_READY`, also surfaced in `Actions().BlockedActions`), checks `DepositSatisfied` for `PaymentTerms.Deposit` + `DepositGate.BeforeProduction` (else `ORDER_DEPOSIT_NOT_RECEIVED`), transitions to `MassProductionActive`, emits `MassProductionAuthorizedEvent` and one `MassTicketCreatedEvent` per `Print` (floor 2) / `Garment` (floor 6) line (excluding `Service`).
  - Activated `report-production-complete` (`SecondManager`, `PrintLead`, `GarmentLead` from `MassProductionActive`): rejects cross-floor leads with `AUTH_FORBIDDEN`, enforces `TicketGoodQty >= TicketTargetQty` for floor leads (`ORDER_TARGET_NOT_REACHED`), requires non-empty `Reason` for `SecondManager` below-target override (`ORDER_REASON_REQUIRED`), records trimmed `Reason` (or `Notes`) in order history, transitions to `ProductionCompleted` and emits `ProductionCompletedEvent` only when `AllMassTicketsCompleted` is true.
- Verified GREEN: 13/13 tests passed.

### Task 2 (`09-01-02`): ProductionTicket Mass Lifecycle, ProductionOutput & MaterialRequirement
- Wrote failing tests (`UT-08-09..11` plus `ProductionTicket.CreateMass`/`MarkComplete`/`EnsureCanComplete` and `MaterialRequirement.ApplyReturnedQty`) in [ProductionOutputTests.cs](file:///d:/project/Taza%20Printing/backend/tests/Taza.Domain.Tests/Orders/ProductionOutputTests.cs) and confirmed RED.
- Updated [OrderEnums.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Domain/Orders/OrderEnums.cs): added `ProductionTicketStatus.Completed`.
- Updated [ProductionTicket.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Domain/Orders/ProductionTicket.cs): added `CreateMass`, `MarkComplete`, `EnsureCanComplete`, and guarded `Completed` as terminal in `Assign`, `ChangeStatus`, `AddPhotos`, and `MarkReady`.
- Created [ProductionOutput.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Domain/Orders/ProductionOutput.cs): append-only entity with UUID v7 key, EF Core parameterless constructor, non-negative validation (`VALIDATION_FAILED`), and `ComputeProgress` returning total good/waste and per-size garment progress.
- Updated [MaterialRequirement.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Domain/Orders/MaterialRequirement.cs): added `ApplyReturnedQty(decimal returnedQty)` rejecting negative values with `STOCK_NEGATIVE_NOT_ALLOWED`.

## Verification Results

- `dotnet build backend/Taza.sln --disable-build-servers -m:1`: **Build succeeded — 0 Warning(s), 0 Error(s)**.
- `dotnet test backend/tests/Taza.Domain.Tests --no-build --disable-build-servers -m:1 --filter "Phase=P08"`: **Passed 21 / 21** (13 `OrderStateMachineMassProductionTests` + 8 `ProductionOutputTests`, 0 failed, 0 skipped).
- `dotnet test backend/tests/Taza.Domain.Tests --no-build --disable-build-servers -m:1`: **Passed 117 / 117** (0 failed, 0 skipped, zero regressions).
- `dotnet format backend/Taza.sln --verify-no-changes --no-restore`: **Exit 0**.

## Deviations from Plan

None - plan executed exactly as written. No new NuGet packages added; no `DateTime.Now`, `DateTime.UtcNow`, or `Guid.NewGuid()` used. Git commit intentionally deferred to the orchestrator as instructed.

## Self-Check: PASSED

- All created/modified files exist and compile cleanly with 0 warnings/errors.
- `09-VALIDATION.md` rows `09-01-01` and `09-01-02` updated to `✅ green`.
