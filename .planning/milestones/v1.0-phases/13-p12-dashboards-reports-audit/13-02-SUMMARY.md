---
phase: 13-p12-dashboards-reports-audit
plan: 02
subsystem: backend
tags: [tdd, questpdf, closedxml, pdfpig, audit-interceptor, reports, dashboards, endpoints, migration]
requires: [13-01]
provides:
  - AuditSaveChangesInterceptor with recursion guard, auth/token skipping, and secret redaction
  - Role dashboards API (/api/dashboards/manager, /floor, /designer) with [PriceField] receivables gating
  - All 11 allowlisted reports (/api/reports/{name}) with json/xlsx/pdf formats, prices.view gating, and floor store scoping
  - QuestPDF bilingual Quotation PDF and Delivery Note PDF generators with dual Ethiopian/Gregorian dates and logo embedding
  - ClosedXML XLSX exporter for all 11 reports
  - Read-only Audit Log API (/api/audit, SM-only)
  - Bidirectional OrderLink API (POST /api/orders/{id}/links) and OrderDetailDto.LinkedOrders
  - EF Core migration 20261223105630_P12_DashboardsReportsAudit
  - MasterDataSeedService scenario order-quotation-pdf and FK-safe IdentitySeedService.ResetAsync
affects: [13-03]
tech-stack:
  added:
    - QuestPDF 2026.9.2 (Community License recorded in docs/decisions/versions.md)
    - ClosedXML 0.105.1 (transitive SixLabors.Fonts < 3.0.0)
    - PdfPig 0.1.16 (test-only in Taza.Application.Tests)
  patterns:
    - Safe PdfFontRegistrar loading Noto Sans Ethiopic from Assets/Fonts/ or /usr/share/fonts/truetype/noto/ with Windows Ebrima fallback
    - EF Core SaveChangesInterceptor with recursion guard and secret sanitization
key-files:
  created:
    - backend/src/Taza.Infrastructure/Assets/taza-logo.png
    - backend/src/Taza.Application/Common/Interfaces/IAuditRepository.cs
    - backend/src/Taza.Application/Common/Interfaces/IReportRepository.cs
    - backend/src/Taza.Application/Common/Interfaces/IDocumentGenerators.cs
    - backend/src/Taza.Application/Features/Audit/AuditHandlers.cs
    - backend/src/Taza.Application/Features/Dashboards/DashboardHandlers.cs
    - backend/src/Taza.Application/Features/Reports/ReportHandlers.cs
    - backend/src/Taza.Application/Features/Orders/OrderLinkHandlers.cs
    - backend/src/Taza.Infrastructure/Persistence/Interceptors/AuditSaveChangesInterceptor.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/AuditRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/ReportRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/OrderLinkRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261223105630_P12_DashboardsReportsAudit.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261223105630_P12_DashboardsReportsAudit.Designer.cs
    - backend/src/Taza.Infrastructure/Documents/PdfFontRegistrar.cs
    - backend/src/Taza.Infrastructure/Documents/QuotationPdfGenerator.cs
    - backend/src/Taza.Infrastructure/Documents/DeliveryNotePdfGenerator.cs
    - backend/src/Taza.Infrastructure/Documents/XlsxReportExporter.cs
    - backend/src/Taza.Infrastructure/Documents/PdfReportExporter.cs
    - backend/src/Taza.Api/Endpoints/AuditEndpoints.cs
    - backend/src/Taza.Api/Endpoints/DashboardsEndpoints.cs
    - backend/src/Taza.Api/Endpoints/ReportsEndpoints.cs
    - backend/tests/Taza.Application.Tests/Features/Reports/ReportAccessTests.cs
    - backend/tests/Taza.Application.Tests/Features/Reports/ManagerDashboardTests.cs
    - backend/tests/Taza.Application.Tests/Features/Reports/QuotationPdfTests.cs
    - backend/tests/Taza.Application.Tests/Features/Reports/XlsxExportTests.cs
    - backend/tests/Taza.Application.Tests/Features/Audit/AuditInterceptorTests.cs
  modified:
    - docs/decisions/versions.md
    - backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj
    - backend/tests/Taza.Application.Tests/Taza.Application.Tests.csproj
    - backend/src/Taza.Application/Features/Orders/OrderDtos.cs
    - backend/src/Taza.Application/Features/Orders/OrderHandlers.cs
    - backend/src/Taza.Application/DependencyInjection.cs
    - backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/TazaDbContextModelSnapshot.cs
    - backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs
    - backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs
    - backend/src/Taza.Infrastructure/DependencyInjection.cs
    - backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs
    - backend/src/Taza.Api/Program.cs
    - .planning/phases/13-p12-dashboards-reports-audit/13-VALIDATION.md
decisions:
  - Recorded QuestPDF 2026.9.2 Community License eligibility (< USD $1M annual revenue) in docs/decisions/versions.md
  - Used FontManager.RegisterFontFromStream (QuestPDF 2026.9+ API) with Windows Ebrima fallback when NotoSansEthiopic TTFs are absent on dev machines
status: complete
actuals:
  tasks: 2
  commits: 0
  note: Orchestrator commits after all waves pass
metrics:
  completed: "2026-12-23"
---

# Phase 13 Plan 02: Application, Infrastructure, QuestPDF, ClosedXML, Audit Interceptor & API Summary

Implemented the complete Wave 2 backend slice for P12: pinned `QuestPDF 2026.9.2`, `ClosedXML 0.105.1`, and test-only `PdfPig 0.1.16`, added `AuditSaveChangesInterceptor`, EF Core migration `20261223105630_P12_DashboardsReportsAudit`, role dashboards, all 11 reports with XLSX/PDF exports, bilingual Quotation & Delivery Note PDFs, bidirectional order links, read-only audit API, and the `order-quotation-pdf` seed scenario.

## Verification Results

- `dotnet build backend/Taza.sln --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P12"`: **28 passed (Domain) + 9 passed (Application), 0 failed, 0 skipped**
  - Includes `UT-12-05..11` (`QuotationPdfTests` extracts `TZ-2026-00001`, `ኅዳር 19, 2019`, and `28 Nov 2026` via `PdfPig`).
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1`: **207 passed (Domain) + 118 passed (Application), 0 failed, 0 skipped**
- `dotnet format backend/Taza.sln --verify-no-changes --no-restore`: **exit 0**

## Deviations from Plan

### Auto-fixed Issues

1. **[Rule 1 - API Match] `FontManager.RegisterFontFromStream`** — QuestPDF `2026.9.2` deprecated `FontManager.RegisterFont(Stream)` in favor of `RegisterFontFromStream(Stream)`.
2. **[Rule 1 - Enum Match] `MaterialSource.Taza` & `OrderStatus.PendingReview`** — Updated report repository filter and dashboard test fixture to match the exact domain enum names.
3. **[Rule 1 - Accessibility] `OrderErrors.NotFound` in `OrdersEndpoints`** — Replaced internal `OrderErrors.NotFound` reference with `new DomainError("NOT_FOUND", "Order not found.")`.
4. **[Rule 1 - Constructor Signature] `PagedResult<AuditLogDto>`** — Passed `(items, total)` matching the existing 2-parameter record.
5. **[Rule 1 - Format] `dotnet format backend/Taza.sln --no-restore`** — Auto-formatted newly generated migration (`LF`, encoding, file-scoped namespace) and sorted usings in `Taza.Application/DependencyInjection.cs`.

## Self-Check: PASSED
