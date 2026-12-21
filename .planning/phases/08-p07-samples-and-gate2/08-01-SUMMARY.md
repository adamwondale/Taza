---
phase: 08-p07-samples-and-gate2
plan: 01
subsystem: domain
tags: [domain, state-machine, production-ticket, gate2, tdd]
status: complete
requires: []
provides:
  - ProductionTicket entity with sample factory and floor/assignment/photo/pause invariants
  - ProductionTicketType, ProductionTicketStatus, and SampleChangeScope enums
  - MaterialRequirement.ApplyIssuedQty mutator
  - Order sample revision, proof-clear, approval log, and UpdateSampleRequired helpers
  - Active Gate 2 OrderStateMachine rules (auto-start-sample, skip-sample, mark-sample-ready, mark-sample-presented, log-sample-decision)
  - UT-07-01..13, UT-07-15, UT-07-18..20 domain unit tests
affects:
  - backend/src/Taza.Domain/Orders/
  - backend/tests/Taza.Domain.Tests/Orders/
  - backend/tests/Taza.Domain.Tests/Tickets/
tech-stack:
  added: []
  patterns:
    - System-only state-machine rule bypass for AllowedRoles while preserving empty AllowedRoles metadata
    - Domain event emission list alongside OrderStatusChangedEvent
    - Caller-supplied DateTimeOffset timestamps and Guid.CreateVersion7() keys
key-files:
  created:
    - backend/src/Taza.Domain/Orders/ProductionTicket.cs
    - backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs
    - backend/tests/Taza.Domain.Tests/Tickets/TicketStatusTests.cs
  modified:
    - backend/src/Taza.Domain/Orders/OrderEnums.cs
    - backend/src/Taza.Domain/Orders/MaterialRequirement.cs
    - backend/src/Taza.Domain/Orders/Order.cs
    - backend/src/Taza.Domain/Orders/OrderStateMachine.cs
    - .planning/phases/08-p07-samples-and-gate2/08-VALIDATION.md
decisions:
  - Added optional IsSystemAction and EmitEvents hooks on ActiveRule so auto-start-sample stays empty-role metadata while emitting SampleTicketCreatedEvent per Print/Garment line.
  - Preserved authorize-mass-production as inactive so AT-03 gate returns ORDER_INVALID_TRANSITION until Phase 9 (P08).
metrics:
  completed: "2026-12-21"
---

# Phase 8 Plan 01: Domain & State Machine Summary

Pure domain layer and Gate 2 state-machine rules for `P07 - Samples and Client Sample Approval` implemented under strict TDD (RED → GREEN) with zero new NuGet packages.

## Changes Made

### Task 1 (`08-01-01`): `ProductionTicket`, Sample Enums, `auto-start-sample`, `skip-sample`
- **`OrderEnums.cs`**: Appended `ProductionTicketType` (`Sample`, `Mass`), `ProductionTicketStatus` (`Queued`, `InProgress`, `Paused`, `Ready`), and `SampleChangeScope` (`Sample`, `Design`).
- **`ProductionTicket.cs`** (new): Created EF-friendly entity with UUID v7 keys, `RowVersion`, `CreateSample`, `Assign`, `ChangeStatus` (pause reason required, Ready lock, clears reason on resume), `AddPhotos`, `MarkReady` (requires ≥1 photo, sets `ReadyAt`, clears reason), and `EnsureCanWork` (floor & assignment guards).
- **`Order.cs`**: Added `UpdateSampleRequired` (locked after `DesignApproved` with `ORDER_LOCKED`), `IncrementSampleRevisions`, `ClearApprovedProofs`, `RecordSamplePresentedLog`, and `RecordSampleDecisionLog`.
- **`OrderStateMachine.cs`**: Added `SampleTicketCreatedEvent`, `SampleWaivedEvent`, `SampleReadyEvent`; extended `OrderActionContext`; added `IsSystemAction` role-check bypass and `EmitEvents` hook; activated `auto-start-sample` (Print → Floor 2, Garment → Floor 6, Service excluded) and `skip-sample` (`SecondManager`, `!SampleRequired`, non-empty reason, `"Sample waived: {reason}"`).

### Task 2 (`08-01-02`): Gate 2 Transitions, AT-03 Blocks & `ApplyIssuedQty`
- **`MaterialRequirement.cs`**: Added `ApplyIssuedQty(decimal issuedQty, decimal? newReservedQty = null)` rejecting negative quantities with `STOCK_NEGATIVE_NOT_ALLOWED` and clamping `ReservedQty >= 0`.
- **`OrderStateMachine.cs`**: Activated:
  - `mark-sample-ready` (floor mismatch → `AUTH_FORBIDDEN`, unassigned operator → `AUTH_FORBIDDEN`, missing photo → `ORDER_SAMPLE_PHOTO_REQUIRED`, stays `SampleInProduction` until `AllSampleTicketsReady=true` then transitions to `SampleReady` and emits `SampleReadyEvent`).
  - `mark-sample-presented` (`SampleReady` → `AwaitingSampleApproval`, logs `ApprovalGate.Sample` share entry).
  - `log-sample-decision` (`Approved` → `SampleApproved`, `ChangesRequested(Sample)` → `SampleInProduction` with `SampleRevisions+1` and `SampleTicketCreatedEvent` per validated target line, `ChangesRequested(Design)` → `DesignInProgress` with `DesignRevisions+1` and cleared approved proofs, `Rejected(Hold|Cancel)` reusing `ValidateRejectedDecision`).
  - `authorize-mass-production` intentionally left inactive (`ORDER_INVALID_TRANSITION`, AT-03).

### Tests Added (`[Trait("Phase", "P07")]`)
- **`OrderStateMachineSampleTests.cs`** (new): `UT-07-01..13`, `UT-07-18..20` (16 tests).
- **`TicketStatusTests.cs`** (new): `UT-07-15` (3 theory cases: `null`, `""`, `"   "`) plus `PauseAndResume_ClearsPauseReason_AndReadyLocksTicket` (4 test cases total).

## Verification

| Check | Result |
|---|---|
| `dotnet build backend/Taza.sln --disable-build-servers -m:1` | Passed — 0 Warning(s), 0 Error(s) |
| `dotnet test backend/tests/Taza.Domain.Tests --no-build --disable-build-servers -m:1 --filter "Phase=P07"` | Passed — 20/20 (0 failed, 0 skipped) |
| `dotnet test backend/tests/Taza.Domain.Tests --no-build --disable-build-servers -m:1` | Passed — 96/96 (0 failed, 0 skipped) |
| `dotnet format backend/Taza.sln --verify-no-changes --no-restore` | Passed — exit 0 |

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Test fixture] Added `SizeBreakdown` for `Garment` order lines in `OrderStateMachineSampleTests`**
- **Found during:** Task 1 GREEN verification
- **Issue:** `OrderLine.Create` enforces a non-empty `SizeBreakdown` summing to `Quantity` on `Garment` lines (`UT-07-02`, `UT-07-18`).
- **Fix:** Supplied valid `SizeBreakdown` dictionaries in the test fixtures.
- **Files modified:** `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineSampleTests.cs`

No git commits were created (deferred to orchestrator per instructions).

## Self-Check: PASSED
