---
phase: 14-p13-hardening-golive
plan: "01"
subsystem: backend-import-and-security
tags:
  - p13
  - import
  - closedxml
  - security-headers
  - cors
  - hangfire
requires:
  - 13-p12-dashboards-reports-audit
provides:
  - POST /api/import/clients
  - POST /api/import/opening-stock
  - IStockRepository.FindItemByCodeAsync
  - SecurityHeadersMiddleware
  - SecondManagerHangfireAuthFilter
  - Locked CORS policy (Cors:AllowedOrigins)
affects:
  - 14-02-PLAN.md
  - 14-03-PLAN.md
key-files:
  created:
    - backend/src/Taza.Application/Features/Import/ImportContracts.cs
    - backend/src/Taza.Application/Features/Import/ClientImportHandler.cs
    - backend/src/Taza.Application/Features/Import/OpeningStockImportHandler.cs
    - backend/src/Taza.Infrastructure/Documents/ClosedXmlImportReader.cs
    - backend/src/Taza.Api/Endpoints/ImportEndpoints.cs
    - backend/src/Taza.Api/Middleware/SecurityHeadersMiddleware.cs
    - backend/src/Taza.Api/Auth/SecondManagerHangfireAuthFilter.cs
    - backend/tests/Taza.Application.Tests/Features/Import/ClientImportTests.cs
    - backend/tests/Taza.Application.Tests/Features/Import/OpeningStockImportTests.cs
    - backend/tests/Taza.Application.Tests/Features/Security/SecurityHeadersTests.cs
  modified:
    - backend/src/Taza.Application/Features/Stock/IStockRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs
    - backend/src/Taza.Application/DependencyInjection.cs
    - backend/src/Taza.Infrastructure/DependencyInjection.cs
    - backend/src/Taza.Api/Program.cs
    - backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs
decisions:
  - "ClientImportHandler parses ClientType directly against the domain enum (Individual, Company) rather than nonexistent ngo/gov values."
  - "SecondManagerHangfireAuthFilter validates HttpContext.User.Identity.IsAuthenticated and CurrentUserHttpAdapter.GetSnapshot(httpContext)?.Role == Role.SecondManager to match Taza's snapshot-based JWT auth."
status: complete
metrics:
  tasks: 2
  completed: "2026-12-23"
---

# Phase 14 Plan 01: Backend Import, Security Headers, CORS & Hangfire Auth Summary

Implemented SM-only Excel data import endpoints (`POST /api/import/clients`, `POST /api/import/opening-stock`) using existing `ClosedXML` `0.105.1`, plus `SecurityHeadersMiddleware`, locked `Cors:AllowedOrigins` policy, and `SecondManagerHangfireAuthFilter` for `/hangfire` via strict TDD (`UT-13-01..05`).

## Verification

| Check | Result |
|---|---|
| `dotnet build backend/Taza.sln --disable-build-servers -m:1` | Passed (0 warnings, 0 errors) |
| `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P13"` | Passed (12 passed, 0 failed, 0 skipped) |
| `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1` | Passed (`Taza.Domain.Tests`: 207 passed; `Taza.Application.Tests`: 130 passed; total: 337 passed, 0 failed, 0 skipped) |
| `dotnet format backend/Taza.sln --verify-no-changes --no-restore` | Exit 0 |

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] `ClientType` enum only defines `Individual` and `Company`**
- **Found during:** Task 14-01-01 (RED test authoring)
- **Issue:** Plan text mentioned `ngo`/`gov` client types, but `Taza.Domain.Clients.ClientType` only defines `Individual` and `Company`.
- **Fix:** Validated against `Enum.TryParse<ClientType>(..., ignoreCase: true)` + `Enum.IsDefined` in `ClientImportHandler` and used `"company"` in `UT-13-02`.

**2. [Rule 2 - Correctness] Snapshot-based role check in `SecondManagerHangfireAuthFilter`**
- **Found during:** Task 14-01-02
- **Issue:** Taza's JWTs do not carry a `role` claim; `AuthServiceCollectionExtensions` resolves `UserAuthSnapshot` into `HttpContext.Items` via `CurrentUserHttpAdapter.SetSnapshot`.
- **Fix:** `SecondManagerHangfireAuthFilter` checks `httpContext.User.Identity?.IsAuthenticated == true` and `CurrentUserHttpAdapter.GetSnapshot(httpContext)?.Role == Role.SecondManager`.

## Notes

- Zero new NuGet packages installed.
- Zero `DateTime.Now`, `DateTime.UtcNow`, or `Guid.NewGuid()` calls introduced.
- No git commit created (delegated to orchestrator after all waves pass).

## Self-Check: PASSED
