---
phase: 06-p05-inventory
plan: 01
subsystem: domain-inventory
tags: [tdd, domain, inventory, stock-ledger, alerts, notifications]
status: complete
requires: [P02]
provides:
  - StockEnums (StockMovementType, StockState, DamageRequestStatus, StockTransferStatus)
  - Immutable append-only StockMovement entity
  - ItemLocation.ApplyBalances internal mutator
  - StockAlert domain event record and StockStateCalculator helper
  - StockLedger.Post pure domain service with non-negative and available invariants
  - Notification entity for in-app alert persistence (reused by P11)
  - DamageRequest, StockTransfer, StockCount, and StockCountLine workflow entities
affects: [06-02, 06-03, P06, P08, P11]
tech-stack:
  added: []
  patterns:
    - Append-only ledger with internal ApplyBalances mutator
    - State-transition-only StockAlert domain events
    - Result<T> domain error handling with UPPER_SNAKE codes
key-files:
  created:
    - backend/src/Taza.Domain/Inventory/StockEnums.cs
    - backend/src/Taza.Domain/Inventory/StockMovement.cs
    - backend/src/Taza.Domain/Inventory/StockAlert.cs
    - backend/src/Taza.Domain/Inventory/StockLedger.cs
    - backend/src/Taza.Domain/Inventory/DamageRequest.cs
    - backend/src/Taza.Domain/Inventory/StockTransfer.cs
    - backend/src/Taza.Domain/Inventory/StockCount.cs
    - backend/src/Taza.Domain/Inventory/StockCountLine.cs
    - backend/src/Taza.Domain/Notifications/Notification.cs
    - backend/tests/Taza.Domain.Tests/Inventory/StockLedgerTests.cs
    - backend/tests/Taza.Domain.Tests/Inventory/StockStateTests.cs
    - backend/tests/Taza.Domain.Tests/Inventory/StockAlertTests.cs
    - backend/tests/Taza.Domain.Tests/Inventory/DamageRequestTests.cs
    - backend/tests/Taza.Domain.Tests/Inventory/StockCountTests.cs
  modified:
    - backend/src/Taza.Domain/Inventory/ItemLocation.cs
    - .planning/phases/06-p05-inventory/06-VALIDATION.md
decisions:
  - Kept ItemLocation.OnHand/Reserved private set and exposed internal ApplyBalances so only StockLedger can mutate cached balances.
  - Accepted DateTimeOffset at via StockPostRequest and used Guid.CreateVersion7() across all new entities (no wall-clock or Guid.NewGuid calls).
  - Checked StockStateCalculator.Compute(available <= 0) before (available <= reorderLevel) so zero/negative stock always classifies as Out.
metrics:
  tasks: 2
  completed: "2026-12-19"
---

# Phase 6 Plan 1: P05 Domain Inventory & TDD Summary

Implemented pure `Taza.Domain` append-only stock ledger rules, state transition alerts, damage/transfer/count workflow entities, and in-app `Notification` entity using strict TDD (`UT-05-01..19`).

## Tasks Completed

### Task 1 (`06-01-01`, TDD, `T05-01`, `T05-08`)
- **RED:** Added `StockLedgerTests` (`UT-05-01..07`), `StockStateTests` (`UT-05-08..10`), and `StockAlertTests` (`UT-05-11..14`) with `[Trait("Phase", "P05")]`; confirmed compile failure for missing domain types.
- **GREEN:** Added `StockEnums`, immutable `StockMovement`, `StockAlert` / `StockStateCalculator`, `StockLedger.Post` (with `StockPostRequest`/`StockPostResult`), `Notification`, and `ItemLocation.ApplyBalances`.
- **Result:** 14/14 passing.

### Task 2 (`06-01-02`, TDD, `T05-04`, `T05-05`, `T05-06`)
- **RED:** Added `DamageRequestTests` (`UT-05-15..18`) and `StockCountTests` (`UT-05-19`) with `[Trait("Phase", "P05")]`; confirmed compile failure for missing workflow types.
- **GREEN:** Added `DamageRequest` (photo required, single decision guard, `Approve` posts `Damage`, `Reject` posts nothing), `StockTransfer` (`InTransit` -> `Received`, duplicate guard), and `StockCount` / `StockCountLine` (variance-only `Adjustment` postings).
- **Result:** 5/5 passing; 19/19 total P05 Domain tests passing.

## Verification

- `dotnet build backend/Taza.sln --disable-build-servers -m:1 --no-restore` — **0 Warning(s), 0 Error(s)**.
- `dotnet test backend/Taza.sln --no-build --filter "Phase=P05"` — **19/19 passed** (`Taza.Domain.Tests`).
- `dotnet test backend/Taza.sln --no-build --filter "Phase=P04|Phase=P03|Phase=P02|Phase=P01|Phase=P00"` — **51/51** (`Taza.Domain.Tests`) + **72/72** (`Taza.Application.Tests`) = **123/123 passed**.
- `dotnet format backend/Taza.sln --verify-no-changes --no-restore` — **exit 0**.

## Deviations from Plan

None - plan executed exactly as written. No git commits created (left to orchestrator).

## Known Stubs

None.

## Self-Check: PASSED

- All 15 created/modified source and test files exist on disk.
- All 19 `UT-05-01..19` tests pass with zero warnings and zero formatting issues.
- `06-VALIDATION.md` rows `06-01-01` and `06-01-02` updated to `✅ green`.
