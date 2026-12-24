---
phase: 10-p09-billing-payments
plan: 01
subsystem: domain-billing
tags: [tdd, domain, billing, payments, cheques, invoices, state-machine]
status: complete
requires:
  - 09-p08-production-mass
provides:
  - Taza.Domain.Billing module (Invoice, Payment, ChequeEvent, CreditAuthorization, RefundDecision, PaymentRules)
  - Real DepositPolicy.IsSatisfied(Order, decimal)
  - Order.SetPaymentStatus(PaymentStatus)
  - OrderStateMachine FullUpfront BeforeProduction deposit gate fix and active auto-ready-for-delivery rule
affects:
  - 10-02-PLAN (Application handlers, EF persistence, migrations, API endpoints)
  - 10-03-PLAN (Frontend UI & E2E)
tech-stack:
  added: []
  patterns:
    - Append-only ledger entities with private setters, Guid.CreateVersion7(), and caller-supplied timestamps
    - Result<T> domain factories with explicit error codes
key-files:
  created:
    - backend/src/Taza.Domain/Billing/BillingEnums.cs
    - backend/src/Taza.Domain/Billing/Invoice.cs
    - backend/src/Taza.Domain/Billing/ChequeEvent.cs
    - backend/src/Taza.Domain/Billing/Payment.cs
    - backend/src/Taza.Domain/Billing/CreditAuthorization.cs
    - backend/src/Taza.Domain/Billing/RefundDecision.cs
    - backend/src/Taza.Domain/Billing/PaymentRules.cs
    - backend/tests/Taza.Domain.Tests/Billing/PaymentRulesTests.cs
    - backend/tests/Taza.Domain.Tests/Billing/DepositPolicyTests.cs
    - backend/tests/Taza.Domain.Tests/Billing/ChequeStatusTests.cs
    - backend/tests/Taza.Domain.Tests/Billing/InvoiceTests.cs
    - backend/tests/Taza.Domain.Tests/Billing/ReversalTests.cs
    - backend/tests/Taza.Domain.Tests/Billing/ReadyForDeliveryTests.cs
  modified:
    - backend/src/Taza.Domain/Orders/IDepositPolicy.cs
    - backend/src/Taza.Domain/Orders/Order.cs
    - backend/src/Taza.Domain/Orders/OrderStateMachine.cs
    - .planning/phases/10-p09-billing-payments/10-VALIDATION.md
decisions:
  - Kept IDepositPolicy/DefaultDepositPolicy intact for backwards compatibility with existing domain tests and added static DepositPolicy.IsSatisfied(Order, decimal).
  - Used a tiny local TestTimeProvider : TimeProvider in PaymentRulesTests instead of adding Microsoft.Extensions.TimeProvider.Testing to Taza.Domain.Tests (zero new NuGet packages).
  - Deferred git commit to the orchestrator as instructed.
completed: "2026-12-22"
---

# Phase 10 Plan 01: Billing Domain & State Machine Summary

Pure domain billing ledger (`Invoice`, `Payment`, `ChequeEvent`, `CreditAuthorization`, `RefundDecision`, `PaymentRules`), real `DepositPolicy`, `Order.SetPaymentStatus`, and `OrderStateMachine` updates (`FullUpfront` `BeforeProduction` deposit guard fix and active `auto-ready-for-delivery` system rule) implemented via strict TDD.

## Tasks Completed

| Task | Name | Status | Tests |
|------|------|--------|-------|
| `10-01-01` | Billing Entities, `PaymentRules`, Real `DepositPolicy` | Complete (RED -> GREEN) | 24 passed (`UT-09-01..17`, `UT-09-22`, `UT-09-24..29`) |
| `10-01-02` | `Order.SetPaymentStatus`, `OrderStateMachine` FullUpfront Fix & `auto-ready-for-delivery` | Complete (RED -> GREEN) | 4 passed (`UT-09-18..20` + `FullUpfront` guard) |

## Verification Results

- `dotnet build backend/Taza.sln --disable-build-servers -m:1`: **Succeeded (0 warnings, 0 errors)**
- `dotnet test backend/tests/Taza.Domain.Tests --no-build --disable-build-servers -m:1 --filter "Phase=P09"`: **28 passed, 0 failed, 0 skipped**
- `dotnet test backend/tests/Taza.Domain.Tests --no-build --disable-build-servers -m:1`: **145 passed, 0 failed, 0 skipped** (zero regressions)
- `dotnet format backend/Taza.sln --verify-no-changes --no-restore`: **exit 0**

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] `Microsoft.Extensions.TimeProvider.Testing` not referenced by `Taza.Domain.Tests`**
- **Found during:** Task 1 RED run
- **Issue:** `PaymentRulesTests.cs` initially imported `Microsoft.Extensions.Time.Testing.FakeTimeProvider`, which is not a dependency of `Taza.Domain.Tests.csproj` (and zero new NuGet packages are allowed).
- **Fix:** Replaced with a minimal local `private sealed class TestTimeProvider(DateTimeOffset startUtc) : TimeProvider` inside `PaymentRulesTests.cs`.
- **Files modified:** `backend/tests/Taza.Domain.Tests/Billing/PaymentRulesTests.cs`

## Notes

- Zero new NuGet packages added.
- Zero `DateTime.Now`, `DateTime.UtcNow`, or `Guid.NewGuid()` calls introduced.
- No git commit created (orchestrator commits after all waves pass).

## Self-Check: PASSED
- All 13 created files and 4 modified files exist on disk.
- All 28 P09 domain tests and all 145 total domain tests pass.
- Build and formatting checks pass cleanly.
