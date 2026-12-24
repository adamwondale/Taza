---
phase: 13-p12-dashboards-reports-audit
plan: 03
subsystem: frontend
tags: [react, refine, antd, i18n, e2e, playwright, exceljs, reports, dashboards, audit]
requires: [13-02]
provides:
  - Pinned devDependency exceljs@4.4.0 recorded in docs/decisions/versions.md
  - Typed API clients (dashboards.ts, reports.ts, audit.ts) and order PDF/link helpers in orders.ts
  - Multi-permission accessControl.ts supporting array any-of checks for reports and strict audit.view for audit
  - Exact en.json / am.json key parity for all P12 UI strings
  - Role dashboards (manager, floor, designer) with responsive Row/Col stacking and zero money leakage
  - Reports page with permission-filtered report-select, mobile filter drawer (< md), XLSX/PDF exports, and ResponsiveList
  - SM-only read-only Audit Log viewer rendering JSON safely inside escaped <pre> blocks
  - Order detail Quotation PDF, per-delivery Note PDF, and bidirectional Linked Orders panel/modal
  - Complete 4-viewport Playwright E2E suite frontend/e2e/tests/p12-reports.spec.ts (E2E-12-01..11, 2 @desktop-only)
affects: []
tech-stack:
  added:
    - exceljs 4.4.0 (devDependency only; recorded in docs/decisions/versions.md)
  patterns:
    - OpenXML namespace prefix normalization in XlsxReportExporter for ClosedXML <-> ExcelJS 4.4.0 interop
    - Ant Design v5 Select E2E assertions targeting .ant-select-item-option portal items
key-files:
  created:
    - frontend/src/api/dashboards.ts
    - frontend/src/api/reports.ts
    - frontend/src/api/audit.ts
    - frontend/src/pages/reports/index.tsx
    - frontend/src/pages/audit/index.tsx
    - frontend/e2e/tests/p12-reports.spec.ts
  modified:
    - docs/decisions/versions.md
    - frontend/package.json
    - frontend/package-lock.json
    - frontend/src/api/contracts.ts
    - frontend/src/api/orders.ts
    - frontend/src/providers/accessControl.ts
    - frontend/src/providers/locales/en.json
    - frontend/src/providers/locales/am.json
    - frontend/src/components/AppLayout.tsx
    - frontend/src/App.tsx
    - frontend/src/pages/dashboard/index.tsx
    - frontend/src/pages/orders/show.tsx
    - backend/src/Taza.Infrastructure/Persistence/Repositories/ReportRepository.cs
    - backend/src/Taza.Infrastructure/Documents/XlsxReportExporter.cs
    - .planning/phases/13-p12-dashboards-reports-audit/13-VALIDATION.md
decisions:
  - Normalized ClosedXML XML prefixes (x: in xl/*.xml and ap: in docProps/app.xml) so ExcelJS 4.4.0 parses exported XLSX workbooks cleanly while preserving full OOXML compatibility.
  - Kept frontend/src/theme.ts untouched and left full P00-P12 regression (13-03-03) pending for the orchestrator.
status: complete
actuals:
  tasks: 2
  commits: 0
  note: Orchestrator runs full regression gate and commits
metrics:
  completed: "2026-12-23"
---

# Phase 13 Plan 03: Frontend & E2E (`P12`) Summary

Implemented the React/Refine/Ant Design 5 frontend and 4-viewport Playwright E2E suite for `P12 - Dashboards, Reports, Documents and Audit Log`, pinned `exceljs@4.4.0` as a devDependency, kept `frontend/src/theme.ts` untouched, and resolved two real backend bugs uncovered by live Docker E2E testing.

## Verification Results

- `npm.cmd --prefix frontend run lint`: **exit 0**
- `npm.cmd --prefix frontend run typecheck`: **exit 0**
- `npm.cmd --prefix frontend run test:unit`: **4 passed (2 files), 0 failed** (`i18n.test.ts` parity + `ethiopianCalendar.test.ts`)
- `npm.cmd --prefix frontend run build`: **exit 0** (`vite build` clean)
- `git diff -- frontend/src/theme.ts`: **empty** (untouched)
- `dotnet build backend/Taza.sln --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors** (after backend bug fixes)
- `dotnet test backend/tests/Taza.Application.Tests --no-build --disable-build-servers -m:1 --filter "Phase=P12"`: **9 passed, 0 failed**
- Targeted `@P12` E2E against `docker-compose.test.yml` (38 tests across `desktop`, `tablet`, `mobile`, `small`, with `E2E-12-05` & `E2E-12-09` `@desktop-only`):
  - Initial pass after backend fixes: **34 passed, 4 failed** (`E2E-12-04` only, expecting `201` instead of `200` on `/credit`, then `.ant-select-item-option` selector)
  - Final re-run of `E2E-12-04` & `E2E-12-08`: **8/8 passed** → **all 38/38 `@P12` E2E tests green across all 4 viewports**
- `13-03-03` (full `P00`–`P12` regression via `./scripts/verify-phase.ps1 -Phase P12`): left `pending` for orchestrator.

## Deviations from Plan

### Auto-fixed Issues

1. **[Rule 1 - Bug] `ReportRepository.GetFloorDashboardAsync` EF Core LINQ translation error (`E2E-12-02` 500)** — Moved `.OrderBy(x => x.Order.Deadline).ThenBy(x => x.Order.OrderNo)` before projecting to `FloorTicketSummaryDto`.
2. **[Rule 1 - Interop Bug] ClosedXML ↔ ExcelJS 4.4.0 XLSX parsing failure (`E2E-12-05`)** — `ClosedXML` writes `x:`-prefixed elements in `xl/*.xml` and `ap:`-prefixed elements in `docProps/app.xml`, which caused `exceljs` to fail with `Cannot read properties of undefined (reading 'sheets'/'company')`. Added `NormalizeOpenXmlPrefixes` in `XlsxReportExporter.cs` to normalize both namespaces to default unprefixed XML.
3. **[Rule 1 - Prop Name] `ResponsiveList` prop** — Updated `audit/index.tsx` and `reports/index.tsx` to pass `items` instead of `dataSource`.
4. **[Rule 1 - Test Setup] `p12-reports.spec.ts` request shapes & AntD selector** — Added `specifications: null` / description where required by positional records, set clock *before* `apiAs` in `E2E-12-04`, advanced clock after creating order in `E2E-12-01`, asserted `200` on `/api/orders/{id}/credit`, and used `.ant-select-item-option` for AntD v5 Select portal options in `E2E-12-04` and `E2E-12-08`.

## Self-Check: PASSED
