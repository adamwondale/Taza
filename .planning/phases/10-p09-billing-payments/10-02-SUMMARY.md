---
phase: 10-p09-billing-payments
plan: 02
subsystem: billing-api
tags: [tdd, application, infrastructure, api, ef-core, migration, rbac, notifications]
status: complete
requires:
  - 10-01-PLAN
provides:
  - IBillingRepository and BillingRepository (EF Core PostgreSQL)
  - Row-locked billing handlers (GetOrderBilling, CreateInvoice, RecordPayment, ReversePayment, AddChequeEvent, AuthorizeCredit, RecordRefundDecision, ListReceivables)
  - Real DepositPolicy.IsSatisfied(order, paidAmount) wiring in OrderHandlerSupport, GetOrderHandler, StartDesignHandler, AuthorizeMassProductionHandler, GetAuthorizationPreviewHandler
  - CancelOrderHandler recalculating PaymentStatus to RefundDue when money was received
  - Bounced cheque in-app notifications to active Accountant and SecondManager users
  - ClientDetailDto [PriceField]-protected TotalBilled, TotalPaid, Outstanding, and CreditExposure
  - P09_BillingPayments EF Core migration, order-production-completed-unpaid seed, FK-safe IdentitySeedService.ResetAsync
  - BillingEndpoints and /api/receivables with strict Permissions policies and no PUT/PATCH/DELETE on /api/payments/{id}
affects:
  - 10-03-PLAN (Frontend UI & E2E)
tech-stack:
  added: []
  patterns:
    - WithTransactionAsync + SELECT ... FOR UPDATE order row locking for all billing write handlers
    - Append-only /api/payments/{id} (no PUT/PATCH/DELETE mapped -> 405 Method Not Allowed)
    - Explicit default values on optional minimal API request record parameters (RespectRequiredConstructorParameters)
key-files:
  created:
    - backend/src/Taza.Application/Features/Billing/IBillingRepository.cs
    - backend/src/Taza.Application/Features/Billing/BillingDtos.cs
    - backend/src/Taza.Application/Features/Billing/BillingValidators.cs
    - backend/src/Taza.Application/Features/Billing/BillingHandlers.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/BillingRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261222184640_P09_BillingPayments.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261222184640_P09_BillingPayments.Designer.cs
    - backend/src/Taza.Api/Endpoints/BillingEndpoints.cs
    - backend/tests/Taza.Application.Tests/Features/Billing/CreditTests.cs
    - backend/tests/Taza.Application.Tests/Features/Billing/PaymentTests.cs
  modified:
    - backend/src/Taza.Application/Features/Orders/OrderDtos.cs
    - backend/src/Taza.Application/Features/Orders/OrderHandlers.cs
    - backend/src/Taza.Application/Features/Clients/ClientDtos.cs
    - backend/src/Taza.Application/Features/Clients/ClientHandlers.cs
    - backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs
    - backend/src/Taza.Application/DependencyInjection.cs
    - backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs
    - backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs
    - backend/src/Taza.Infrastructure/DependencyInjection.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/TazaDbContextModelSnapshot.cs
    - backend/src/Taza.Api/Program.cs
    - backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs
    - backend/tests/Taza.Application.Tests/Features/Clients/ClientsHandlersTests.cs
    - backend/tests/Taza.Application.Tests/Features/Orders/MassProductionIssueTests.cs
    - backend/tests/Taza.Application.Tests/Features/Materials/MaterialAllocatorTests.cs
    - .planning/phases/10-p09-billing-payments/10-VALIDATION.md
decisions:
  - Kept AddChequeEventHandler naming consistent with Payment.AppendChequeEvent.
  - Added optional depositSatisfied parameter to OrderDtoMapper.ToDetailDto and optional billing parameter to OrderHandlerSupport.BuildDetailDtoAsync while making IBillingRepository required on GetOrderHandler, CancelOrderHandler, StartDesignHandler, AuthorizeMassProductionHandler, GetAuthorizationPreviewHandler, and GetClientHandler.
  - Used ProblemDetailsMapper.ToResult(error) (1-argument overload) in BillingEndpoints.
  - Converted generated P09_BillingPayments migration to file-scoped namespace with LF line endings and verified clean dotnet format.
  - Deferred git commit to the orchestrator as instructed.
completed: "2026-12-22"
---

# Phase 10 Plan 02: Billing Application, Infrastructure & API Summary

Row-locked billing handlers, EF Core persistence & `P09_BillingPayments` migration, real `IDepositPolicy` wiring into existing order gates, `auto-ready-for-delivery` trigger, bounced-cheque notifications, client balances with `[PriceField]` redaction, `order-production-completed-unpaid` seed, and RBAC-enforced `BillingEndpoints` + `/api/receivables` implemented via strict TDD.

## Tasks Completed

| Task | Name | Status | Tests |
|------|------|--------|-------|
| `10-02-01` | `IBillingRepository`, Row-Locked Billing Handlers, Real `IDepositPolicy` Wiring, Bounced Alerts, Client Balances & `UT-09-21`, `UT-09-23`, `UT-09-30..32` | Complete (RED -> GREEN) | 7 passed in `Taza.Application.Tests` (`Phase=P09`) |
| `10-02-02` | `P09_BillingPayments` Migration, `BillingRepository`, `BillingEndpoints` & `/api/receivables`, Seed & `ResetAsync` | Complete | Full solution build, tests & format clean |

## Verification Results

- `dotnet build backend/Taza.sln --disable-build-servers -m:1`: **Succeeded (0 warnings, 0 errors)**
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P09"`: **28 domain + 7 application = 35 passed, 0 failed, 0 skipped**
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1`: **145 domain + 100 application = 245 passed, 0 failed, 0 skipped** (zero regressions)
- `dotnet format backend/Taza.sln --verify-no-changes --no-restore`: **exit 0**

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] `ProblemDetailsMapper.ToResult` signature in `BillingEndpoints.cs`**
- **Found during:** Initial API build
- **Issue:** `BillingEndpoints.cs` initially passed `(result.Error!, httpContext)` but `ProblemDetailsMapper.ToResult` accepts only `(DomainError error)`.
- **Fix:** Updated all 9 calls in `BillingEndpoints.cs` to `ProblemDetailsMapper.ToResult(result.Error!)` and removed unused `HttpContext` parameters.

**2. [Rule 1 - Bug] `MasterDataSeedService.SeedOrderProductionCompletedUnpaidAsync` domain API alignment**
- **Found during:** Initial Infrastructure build
- **Issue:** Seed method used outdated parameter names (`ProofId`, `Channel`, `ApprovalChannel`, `StoredFile.Create` argument order).
- **Fix:** Aligned with `EnsureDesignApprovedOrderAsync` pattern (`ShareChannel.Telegram`, `Decision: ClientDecision.Approved`, `auto-start-sample`, `mark-sample-ready`, `mark-sample-presented`, `log-sample-decision`, `authorize-mass-production`, `auto-production-completed`) with idempotency check.

**3. [Rule 3 - Blocking] Existing `Taza.Application.Tests` handler instantiations & duplicate fake edit**
- **Found during:** RED/GREEN compilation
- **Fix:** Passed `FakeBillingRepository` to `GetClientHandler`, `AuthorizeMassProductionHandler`, and `CancelOrderHandler` in `ClientsHandlersTests.cs`, `MassProductionIssueTests.cs`, and `MaterialAllocatorTests.cs`, and removed the duplicate `FakeBillingRepository` block in `Fakes.cs`.

**4. [Rule 3 - Blocking] `IDE0161` on generated EF migration**
- **Found during:** `dotnet build` after `dotnet ef migrations add P09_BillingPayments`
- **Fix:** Converted `20261222184640_P09_BillingPayments.cs` to file-scoped namespace with LF line endings and ran `dotnet format` on the migration files.

## Notes

- Zero new NuGet packages added.
- Zero `DateTime.Now`, `DateTime.UtcNow`, or `Guid.NewGuid()` calls introduced.
- Zero `PUT`/`PATCH`/`DELETE` routes mapped on `/api/payments/{id}` (returns `405`).
- No git commit created (orchestrator commits after all waves pass).

## Self-Check: PASSED
- All created and modified files exist on disk.
- All 35 P09 tests (28 domain + 7 application) and all 245 total tests (145 domain + 100 application) pass.
- Build and `dotnet format --verify-no-changes` pass cleanly.
