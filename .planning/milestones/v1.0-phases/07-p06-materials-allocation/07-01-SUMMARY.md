---
phase: 07-p06-materials-allocation
plan: 01
subsystem: domain
tags: [materials, allocation, tdd, domain-model, srs-4.3]
requires: []
provides:
  - MaterialSource and MaterialStage enums in Taza.Domain.Orders
  - MaterialRequirement entity with validation and Reserve/Update/AddReceipt mutators
  - ClientMaterialReceipt immutable entity with UUID v7 keys and TimeProvider-sourced timestamps
  - MaterialStatusCalculator implementing exact SRS §4.3 precedence
  - Order.CanEditMaterials() edit-lock guard and Order.SetMaterialStatus(MaterialStatus)
affects: [07-02-PLAN.md, 07-03-PLAN.md]
tech-stack:
  added: []
  patterns:
    - UUID v7 keys via Guid.CreateVersion7()
    - Caller-supplied DateTimeOffset (TimeProvider-ready, no DateTime.Now/UtcNow)
    - Result<T> / DomainError factory validation
key-files:
  created:
    - backend/src/Taza.Domain/Orders/ClientMaterialReceipt.cs
    - backend/src/Taza.Domain/Orders/MaterialRequirement.cs
    - backend/src/Taza.Domain/Orders/MaterialStatusCalculator.cs
    - backend/tests/Taza.Domain.Tests/Orders/MaterialStatusTests.cs
    - backend/tests/Taza.Domain.Tests/Orders/ClientReceiptTests.cs
  modified:
    - backend/src/Taza.Domain/Orders/OrderEnums.cs
    - backend/src/Taza.Domain/Orders/Order.cs
decisions:
  - Kept ClientReceiptTests consolidated into UT-06-16 (Receipts_SumToNeeded_LineReceived) so the Phase=P06 domain test count matches the 6-test spec (UT-06-01..05, UT-06-16) while asserting all partial-receipt, source-guard, non-positive-qty, Order.CanEditMaterials(), and Order.SetMaterialStatus() invariants.
  - Used OrderLineKind.Print in ClientReceiptTests.CreateOrderAtStatus helper because OrderLineKind.Garment requires a size breakdown and CanEditMaterials() is category-independent.
status: complete
actuals:
  tasks: 2
  commits: 0
metrics:
  duration: ~5m
  completed: "2026-12-19"
---

# Phase 7 Plan 01: Domain Materials & Allocation Summary

**Pure domain layer for P06 materials and stock allocation with MaterialRequirement, ClientMaterialReceipt, exact SRS §4.3 MaterialStatusCalculator, and Order material edit-lock guard.**

## Tasks Completed

| Task | Description | Status |
|---|---|---|
| `07-01-01` | `MaterialSource`/`MaterialStage` enums, `MaterialRequirement`, `ClientMaterialReceipt`, `MaterialStatusCalculator`, and `UT-06-01..05` (`MaterialStatusTests`) | Complete (TDD RED -> GREEN) |
| `07-01-02` | `Order.CanEditMaterials()` / `Order.SetMaterialStatus(...)` and `UT-06-16` (`ClientReceiptTests`) | Complete (TDD RED -> GREEN) |

## Verification Results

- **TDD RED confirmed:**
  - Task 1 (`MaterialStatusTests`): failed to compile (`CS0246: MaterialRequirement could not be found`) before production code existed.
  - Task 2 (`ClientReceiptTests`): failed to compile (`CS1061: Order does not contain CanEditMaterials / SetMaterialStatus`) before `Order.cs` edits.
- **Build:** `dotnet build backend/Taza.sln --disable-build-servers -m:1` — **0 Warning(s), 0 Error(s)**.
- **P06 tests:** `dotnet test backend/Taza.sln --no-build --filter "Phase=P06"` — **6/6 passed** (`UT-06-01..05`, `UT-06-16`).
- **Domain regression:** `dotnet test backend/tests/Taza.Domain.Tests --no-build --disable-build-servers -m:1` — **76/76 passed** (0 failures across P00–P06).
- **Formatting:** `dotnet format backend/Taza.sln --verify-no-changes --no-restore` — **exit 0**.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Fixed test helper order line kind in `ClientReceiptTests.CreateOrderAtStatus`**
- **Found during:** Task 2 verification
- **Issue:** Initial `CreateOrderAtStatus` passed `OrderLineKind.Garment` without a size breakdown, causing `Order.Create` to return a failed `Result<Order>` (`InvalidOperationException` on `.Value`).
- **Fix:** Switched the helper's line kind to `OrderLineKind.Print` (matching `OrderStateMachineTests.CreatePendingOrder()`), since `CanEditMaterials()` is independent of order category.
- **Files modified:** `backend/tests/Taza.Domain.Tests/Orders/ClientReceiptTests.cs`

## Notes

- No git commits were created (per orchestrator instruction).
- No `DateTime.Now`, `DateTime.UtcNow`, or `Guid.NewGuid()` calls were introduced.
- No new NuGet packages were added.

## Self-Check: PASSED

- All 7 target code/test files exist and compile with zero warnings/errors.
- All 6 `Phase=P06` domain tests pass (`UT-06-01..05`, `UT-06-16`).
- All 76 `Taza.Domain.Tests` tests pass with zero regressions.
- `dotnet format --verify-no-changes --no-restore` exited 0.
- `07-VALIDATION.md` Wave 1 rows (`07-01-01`, `07-01-02`) updated to `✅ green`.
