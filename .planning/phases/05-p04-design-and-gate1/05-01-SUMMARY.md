---
phase: 05-p04-design-and-gate1
plan: 01
subsystem: domain
tags: [csharp, dotnet10, xunit, shouldly, state-machine, gate1, proofs, orders]

requires:
  - phase: 04-p03-order-intake-state-machine-core
    provides: Order aggregate root, OrderStateMachine.Apply/Actions engine, OrderEnums, OrderSpecifications
provides:
  - StoredFile domain entity with Create factory and AttachToOrder
  - Proof entity with sequential versioning, latest-shared approval flagging, and ORDER_LOCKED delete guard
  - ApprovalLog append-only share and client decision log entity
  - IDepositPolicy interface and DefaultDepositPolicy implementation
  - OrderSpecifications optional AttachmentIds normalization
  - Order proof/self-assign methods (AddProof, MarkProofShared, ApproveLatestSharedProof, DeleteProof, SelfAssign)
  - OrderStateMachine Gate 1 runtime transitions (start-design, upload-proof, mark-proof-shared, log-design-decision)
affects: [05-02, 05-03, files-application, orders-application, orders-efcore, orders-api]

tech-stack:
  added: []
  patterns:
    - "Partial class OrderStateMachineTests split (OrderStateMachineTests.cs [Trait(\"Phase\", \"P03\")] + OrderStateMachineDesignTests.cs [Trait(\"Phase\", \"P04\")]) keeping trait isolation clean"
    - "OrderGuardContext separates userId/depositSatisfied state guards (projected to BlockedActions) from input guards (checked only in Apply)"
    - "OrderStateMachine.Transitions metadata preserved untouched for OrderStateMachineConsistencyTests"

key-files:
  created:
    - backend/src/Taza.Domain/Files/StoredFile.cs
    - backend/src/Taza.Domain/Orders/Proof.cs
    - backend/src/Taza.Domain/Orders/ApprovalLog.cs
    - backend/src/Taza.Domain/Orders/IDepositPolicy.cs
    - backend/tests/Taza.Domain.Tests/Orders/ProofTests.cs
    - backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineDesignTests.cs
  modified:
    - backend/src/Taza.Domain/Orders/OrderEnums.cs
    - backend/src/Taza.Domain/Orders/OrderSpecifications.cs
    - backend/src/Taza.Domain/Orders/Order.cs
    - backend/src/Taza.Domain/Orders/OrderStateMachine.cs
    - backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineTests.cs
    - .planning/phases/05-p04-design-and-gate1/05-VALIDATION.md

key-decisions:
  - "Converted OrderStateMachineTests to a partial class with per-method [Trait(\"Phase\", \"P03\")] / [Trait(\"Phase\", \"P04\")] attributes across OrderStateMachineTests.cs and OrderStateMachineDesignTests.cs so Phase=P03 and Phase=P04 filters stay cleanly isolated under the exact OrderStateMachineTests class name."
  - "Preserved OrderStateMachine.Actions(Order, Role) and added Actions(Order, Role, Guid? userId, IDepositPolicy? depositPolicy = null) plus Actions(Order, Role, Guid? userId, bool depositSatisfied) so P03 tests stay unmodified while P04 callers and unit tests can supply user and deposit policy context."
  - "Checked DesignRejectOutcome.Cancel SecondManager-only authorization before ORDER_REASON_REQUIRED so FirstManager cancel attempts always fail with AUTH_FORBIDDEN (UT-04-13)."

patterns-established:
  - "Proof approval resolves the latest shared ProofId from ApprovalLogs (fallback to latest proof only when looking up log target) and clears prior approvals before flagging the approved proof."

requirements-completed: []

duration: 10min
completed: 2026-12-18
status: complete
---

# Phase 5 Plan 01: Wave 1 — Domain & Gate 1 State Machine Summary

**Pure `Taza.Domain` Gate 1 entities (`StoredFile`, `Proof`, `ApprovalLog`, `IDepositPolicy`/`DefaultDepositPolicy`), `Order` proof/self-assign methods, and `OrderStateMachine` design lifecycle transitions (`start-design`, `upload-proof`, `mark-proof-shared`, `log-design-decision`) verified by 21 TDD domain unit tests**

## Performance

- **Duration:** ~10 min
- **Started:** 2026-12-18T10:23:00Z
- **Completed:** 2026-12-18T10:33:00Z
- **Tasks:** 2
- **Files modified:** 11 source/test files + `05-VALIDATION.md`

## Accomplishments

- Implemented `StoredFile`, `ClientDecision`/`ShareChannel`/`ApprovalGate`/`DesignRejectOutcome` enums, `OrderSpecifications.AttachmentIds`, `Proof` (`EnsureDeletable()` returning `ORDER_LOCKED` when approved), `ApprovalLog`, `IDepositPolicy` (`DefaultDepositPolicy`), and `Order` methods (`AddProof`, `MarkProofShared`, `ApproveLatestSharedProof`, `DeleteProof`, `SelfAssign`).
- Extended `OrderStateMachine` with `start-design`, `upload-proof`, `mark-proof-shared`, and `log-design-decision` runtime rules, `OrderGuardContext` state guards (`ORDER_DEPOSIT_NOT_RECEIVED`, `ORDER_NOT_ASSIGNED` in `BlockedActions`), and `Apply`-only input guards (`ORDER_PROOF_FILE_REQUIRED`, `ORDER_NOTES_REQUIRED`, `ORDER_REASON_REQUIRED`, `VALIDATION_FAILED`, `AUTH_FORBIDDEN`), while leaving `OrderStateMachine.Transitions` untouched for `OrderStateMachineConsistencyTests`.
- Executed strict Red -> Green TDD for both tasks: confirmed compile RED on `ProofTests` (`UT-04-15..17`) before domain entities and RED on `OrderStateMachineDesignTests` (`UT-04-01..14`, `UT-04-22..25`) before state machine rules, then verified 21/21 `Phase=P04` tests, 51/51 `Taza.Domain.Tests`, 66/66 `Taza.Application.Tests`, and `dotnet format --verify-no-changes` exit `0`.

## Task Commits

Skipped git commits per orchestrator instruction — all Wave 1 files are verified on disk and ready for orchestrator commit:

1. **Task 1 (05-01-01): `StoredFile`, `Proof`, `ApprovalLog`, `IDepositPolicy` & `ProofTests`** - pending orchestrator commit
2. **Task 2 (05-01-02): `OrderStateMachine` Gate 1 transitions & `OrderStateMachineTests`** - pending orchestrator commit

## Files Created/Modified

- `backend/src/Taza.Domain/Files/StoredFile.cs` - File metadata entity with `Create(...)` validation and `AttachToOrder(Guid)`.
- `backend/src/Taza.Domain/Orders/OrderEnums.cs` - Added `ClientDecision`, `ShareChannel`, `ApprovalGate`, and `DesignRejectOutcome`.
- `backend/src/Taza.Domain/Orders/OrderSpecifications.cs` - Added optional `AttachmentIds` with normalization preserving backward-compatible `OrderSpecifications(string? Description = null)` callers.
- `backend/src/Taza.Domain/Orders/Proof.cs` - Versioned proof entity with `EnsureDeletable()` returning `ORDER_LOCKED` if `IsApproved`.
- `backend/src/Taza.Domain/Orders/ApprovalLog.cs` - Append-only share/decision log entity (`CreateShare`, `CreateDecision`).
- `backend/src/Taza.Domain/Orders/IDepositPolicy.cs` - `IDepositPolicy` and `DefaultDepositPolicy`.
- `backend/src/Taza.Domain/Orders/Order.cs` - Added `Proofs`, `ApprovalLogs`, `AddProof`, `MarkProofShared`, `ApproveLatestSharedProof`, `DeleteProof`, `SelfAssign`, and internal helpers.
- `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` - Extended `OrderActionContext`, added `Actions` overloads with `userId`/`IDepositPolicy`, and activated Gate 1 rules (`start-design`, `upload-proof`, `mark-proof-shared`, `log-design-decision`).
- `backend/tests/Taza.Domain.Tests/Orders/ProofTests.cs` - `UT-04-15..17` (`[Trait("Phase", "P04")]`).
- `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineTests.cs` - Converted to `partial` with per-method `[Trait("Phase", "P03")]`.
- `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineDesignTests.cs` - `UT-04-01..14`, `UT-04-22..25` on `partial class OrderStateMachineTests` (`[Trait("Phase", "P04")]`).
- `.planning/phases/05-p04-design-and-gate1/05-VALIDATION.md` - Marked `05-01-01` and `05-01-02` `✅ green`.

## Decisions Made

- Kept `OrderStateMachineTests` split across `OrderStateMachineTests.cs` (`[Trait("Phase", "P03")]`) and `OrderStateMachineDesignTests.cs` (`[Trait("Phase", "P04")]`) so `dotnet test --filter "Phase=P04"` and `--filter "Phase=P03"` run cleanly isolated sets while keeping exact class name `OrderStateMachineTests`.
- Kept `requirements-completed` empty in `05-01-SUMMARY.md` because `DESN-01` and `DESN-02` also require Waves 2–3 (`05-02` and `05-03`) before completion.

## Deviations from Plan

None - plan executed cleanly following strict Red -> Green TDD.

## Issues Encountered

None.

## Self-Check: PASSED

- All 6 created files and 6 modified files exist on disk.
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P04"`: 21 passed, 0 failed.
- `dotnet test backend/Taza.sln --no-restore --disable-build-servers -m:1 --filter "Phase=P04|Phase=P03|Phase=P02|Phase=P01|Phase=P00"`: 51/51 `Taza.Domain.Tests` passed, 66/66 `Taza.Application.Tests` passed.
- `dotnet format backend/Taza.sln --verify-no-changes --no-restore`: exited 0.

## Next Phase Readiness

- Ready for Wave 2 (`05-02-PLAN.md`): `IFileStore`, `IThumbnailGenerator`, `FileValidators`, `DesignQueue` handlers/endpoints, EF Core `P04_DesignAndGate1` migration, `ProblemDetailsMapper` `403 ORDER_NOT_ASSIGNED`, and `MasterDataSeedService` `order-awaiting-design-approval`.
