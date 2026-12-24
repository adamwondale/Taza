---
phase: 13-p12-dashboards-reports-audit
plan: 01
subsystem: domain
tags: [tdd, domain, audit, order-links, reports]
requires: []
provides:
  - Immutable append-only AuditLog domain entity
  - Canonical bidirectional OrderLink domain entity with self-link guard
  - Pure ReceivablesAgeing bucket calculator (0-30, 31-60, 61-90, 90+)
  - Pure TurnaroundCalculator from OrderStatusHistory / TurnaroundEntry
  - Pure SalesReportCalculator excluding cancelled orders
  - Pure MaterialUsageReportCalculator computing planned vs net actual variance
affects: [13-02, 13-03]
tech-stack:
  added: []
  patterns:
    - Sealed domain entities with private parameterless constructors, private setters, UUID v7 keys, explicit timestamps
    - Pure static report calculators returning immutable records
key-files:
  created:
    - backend/src/Taza.Domain/Audit/AuditLog.cs
    - backend/src/Taza.Domain/Orders/OrderLink.cs
    - backend/src/Taza.Domain/Reports/ReceivablesAgeing.cs
    - backend/src/Taza.Domain/Reports/TurnaroundCalculator.cs
    - backend/src/Taza.Domain/Reports/SalesReportCalculator.cs
    - backend/src/Taza.Domain/Reports/MaterialUsageReportCalculator.cs
    - backend/tests/Taza.Domain.Tests/Reports/AgeingTests.cs
    - backend/tests/Taza.Domain.Tests/Reports/TurnaroundTests.cs
    - backend/tests/Taza.Domain.Tests/Reports/SalesReportTests.cs
    - backend/tests/Taza.Domain.Tests/Reports/MaterialUsageReportTests.cs
    - backend/tests/Taza.Domain.Tests/Orders/OrderLinkTests.cs
    - backend/tests/Taza.Domain.Tests/Audit/AuditLogTests.cs
  modified:
    - .planning/phases/13-p12-dashboards-reports-audit/13-VALIDATION.md
decisions:
  - Added OrderStatusHistory overload on TurnaroundCalculator alongside TurnaroundEntry overload for direct Wave 2 consumption
  - Normalized empty/whitespace AuditLog JSON snapshots to null while preserving non-empty JSON verbatim
status: complete
actuals:
  tasks: 2
  commits: 0
  note: Orchestrator commits after all waves pass
metrics:
  completed: "2026-12-23"
---

# Phase 13 Plan 01: Domain Layer (AuditLog, OrderLink, Report Calculators) Summary

Implemented the pure Wave 1 Domain layer for P12 (`AuditLog`, `OrderLink`, `ReceivablesAgeing`, `TurnaroundCalculator`, `SalesReportCalculator`, `MaterialUsageReportCalculator`) using strict TDD with zero new NuGet packages.

## TDD Verification

- **RED phase:** All 6 test files (`AgeingTests`, `TurnaroundTests`, `SalesReportTests`, `MaterialUsageReportTests`, `OrderLinkTests`, `AuditLogTests`) were written first and confirmed failing compilation (`CS0234`/`CS0103`).
- **GREEN phase:** Implemented the 6 domain classes, resolved one overload ambiguity in `TurnaroundTests.EmptyHistory_ReturnsEmptyList`, and verified all checks pass:
  - `dotnet build backend/Taza.sln --disable-build-servers -m:1`: **0 warnings, 0 errors**
  - `dotnet test backend/tests/Taza.Domain.Tests --no-build --disable-build-servers -m:1 --filter "Phase=P12"`: **28 passed, 0 failed, 0 skipped**
  - `dotnet test backend/tests/Taza.Domain.Tests --no-build --disable-build-servers -m:1`: **207 passed, 0 failed, 0 skipped**
  - `dotnet format backend/Taza.sln --verify-no-changes --no-restore`: **exit 0**

## Created Files

### Domain
- `backend/src/Taza.Domain/Audit/AuditLog.cs` — immutable append-only entity (`Id` UUID v7, `UserId`, `EntityName`, `EntityId`, `Action`, `OldValuesJson`, `NewValuesJson`, `At`), zero mutators/public setters, required-field guards returning `VALIDATION_FAILED`.
- `backend/src/Taza.Domain/Orders/OrderLink.cs` — canonicalized pair ordering (`OrderId < LinkedOrderId`), rejects self-links and `Guid.Empty` with `VALIDATION_FAILED`, bidirectional `GetOtherOrderId(Guid)`.
- `backend/src/Taza.Domain/Reports/ReceivablesAgeing.cs` — bucket constants (`0-30`, `31-60`, `61-90`, `90+`), `BucketForDays(int)` clamping negative days to `0-30`, and `Summarize(...)` skipping non-positive balances.
- `backend/src/Taza.Domain/Reports/TurnaroundCalculator.cs` — per-phase average days rounded `AwayFromZero` to 2 decimals, supporting both `TurnaroundEntry` and `OrderStatusHistory`.
- `backend/src/Taza.Domain/Reports/SalesReportCalculator.cs` — `ByClient` and `ByCategory` excluding `OrderStatus.Cancelled`.
- `backend/src/Taza.Domain/Reports/MaterialUsageReportCalculator.cs` — `NetActualQty = IssuedQty - ReturnedQty`, `VarianceQty = NetActualQty - PlannedQty`.

### Tests (`[Trait("Phase", "P12")]`)
- `backend/tests/Taza.Domain.Tests/Reports/AgeingTests.cs` (`UT-12-01`)
- `backend/tests/Taza.Domain.Tests/Reports/TurnaroundTests.cs` (`UT-12-02`)
- `backend/tests/Taza.Domain.Tests/Reports/SalesReportTests.cs` (`UT-12-03`)
- `backend/tests/Taza.Domain.Tests/Reports/MaterialUsageReportTests.cs` (`UT-12-04`)
- `backend/tests/Taza.Domain.Tests/Orders/OrderLinkTests.cs`
- `backend/tests/Taza.Domain.Tests/Audit/AuditLogTests.cs`

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Disambiguated `[]` call in `TurnaroundTests.EmptyHistory_ReturnsEmptyList`**
- **Found during:** Build verification after adding `OrderStatusHistory` overload
- **Issue:** `CS0121` ambiguous call between `IEnumerable<OrderStatusHistory>` and `IEnumerable<TurnaroundEntry>` for empty collection expression `[]`.
- **Fix:** Replaced `[]` with `Array.Empty<TurnaroundEntry>()`.
- **Files modified:** `backend/tests/Taza.Domain.Tests/Reports/TurnaroundTests.cs`

## Constraints Verified

- Zero new NuGet packages added.
- No `DateTime.Now`, `DateTime.UtcNow`, or `Guid.NewGuid()` used; all IDs use `Guid.CreateVersion7()` and timestamps are caller-supplied.
- No git commit created (delegated to orchestrator).

## Self-Check: PASSED
