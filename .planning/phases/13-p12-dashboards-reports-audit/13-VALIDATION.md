---
phase: "13"
slug: "p12-dashboards-reports-audit"
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-23"
---

# Phase 13 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P12 - Dashboards, Reports, Documents and Audit Log`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10, `FakeTimeProvider`), Vitest (frontend utils + i18n parity), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vitest.config.ts` + `frontend/playwright.config.ts` |
| **Quick run command** | `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P12"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P12` |
| **Estimated runtime** | ~15 seconds (unit + Vitest) / ~50 minutes (Docker + full 4-viewport Playwright `P00`–`P12`) |

---

## Sampling Rate

- **After every task:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P12"` (backend tasks) or `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` (Waves 1–2) and `npm --prefix frontend run build` (Wave 3)
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P12` must exit `0`
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Spec Tasks / Test IDs Covered | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| `13-01-01` | 01 | 1 | `RPTS-01`, `RPTS-02` | `T-13-01` | `T12-01`, `T12-03`, `T12-06`, `UT-12-01`..`04` | `AuditLog` entity, `OrderLink` entity, pure domain report calculators (`ReceivablesAgeing`, `TurnaroundCalculator`, `SalesReportCalculator`, `MaterialUsageReportCalculator`) | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P12"` | ✅ | ✅ green |
| `13-01-02` | 01 | 1 | `RPTS-02` | `T-13-02` | `T12-01`, `T12-06` | `OrderLink` self-link guard & canonical ordering; `AuditLog` append-only invariants | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P12|Phase=P11|Phase=P10|Phase=P09|Phase=P08|Phase=P07|Phase=P06|Phase=P05|Phase=P04|Phase=P03|Phase=P02|Phase=P01|Phase=P00"` | ✅ | ✅ green |
| `13-02-01` | 02 | 2 | `RPTS-01`, `RPTS-02` | `T-13-03`, `T-13-04` | `T12-01`..`05`, `UT-12-05`..`11` | `AuditSaveChangesInterceptor` (redacting secrets/tokens), dashboards (`[PriceField]` receivables), all 11 reports (`prices.view` gating, store-scoped stock reports), QuestPDF quotation/delivery note PDFs (`Noto Sans Ethiopic`, dual dates), ClosedXML XLSX exports | unit | `dotnet test backend/tests/Taza.Application.Tests --disable-build-servers -m:1 --filter "Phase=P12"` | ✅ | ✅ green |
| `13-02-02` | 02 | 2 | `RPTS-01`, `RPTS-02` | `T-13-05`, `T-13-SC` | `T12-01`..`06` | Pin `QuestPDF` (Community License recorded in `docs/decisions/versions.md`), `ClosedXML`, test-only `PdfPig`; `P12_DashboardsReportsAudit` migration (`audit_logs`, `order_links`); endpoints (`/api/audit`, `/api/dashboards/*`, `/api/reports/{name}`, `/api/orders/{id}/quotation.pdf`, `/api/orders/{id}/deliveries/{deliveryId}/note.pdf`, `/api/orders/{id}/links`); `order-quotation-pdf` seed; FK-safe `ResetAsync` | build + unit + format | `dotnet build backend/Taza.sln --disable-build-servers -m:1; dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` | ✅ | ✅ green |
| `13-03-01` | 03 | 3 | `RPTS-01`, `RPTS-02` | `T-13-06`, `T-13-SC` | `VT-01-03` (parity), `E2E-12-01`..`11` (spec) | Pin `exceljs` `4.4.0` devDependency (in `docs/decisions/versions.md`), API clients (`dashboards.ts`, `reports.ts`, `audit.ts`), `en.json`/`am.json` parity, TDD E2E spec `p12-reports.spec.ts` | unit + lint + typecheck | `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` | ✅ | ✅ green |
| `13-03-02` | 03 | 3 | `RPTS-01`, `RPTS-02` | `T-13-06`, `T-13-07` | `T12-07` | Role dashboards (`Manager`, `Floor`, `Designer`, `Accountant`), Reports page (filters drawer on phones, money reports hidden without `prices.view`, XLSX/PDF export), Audit Log viewer (SM), Quotation & Delivery Note PDF buttons, Linked Orders panel, all 10 `data-testid`s, `theme.ts` untouched | lint + typecheck + build | `npm --prefix frontend run lint; npm --prefix frontend run typecheck; npm --prefix frontend run test:unit; npm --prefix frontend run build` | ✅ | ✅ green |
| `13-03-03` | 03 | 3 | `RPTS-01`, `RPTS-02` | `T-13-04`, `T-13-06` | `E2E-12-01`..`11` + `P00`..`P11` | 4-viewport Playwright pass (2 desktop-only tests per spec), zero horizontal scroll, full regression gate | full gate | `./scripts/verify-phase.ps1 -Phase P12` | ✅ | ✅ green |

---

## Complete Traceability Matrix

### Spec Tasks (`T12-01..07`) — 7 / 7 Mapped

- `T12-01` → `13-01-01`, `13-01-02`, `13-02-01`, `13-02-02`
- `T12-02` → `13-02-01`, `13-02-02`, `13-03-02`
- `T12-03` → `13-01-01`, `13-02-01`, `13-02-02`, `13-03-02`
- `T12-04` → `13-02-01`, `13-02-02`, `13-03-02`
- `T12-05` → `13-02-01`, `13-02-02`, `13-03-02`
- `T12-06` → `13-01-01`, `13-01-02`, `13-02-02`, `13-03-02`
- `T12-07` → `13-03-01`, `13-03-02`

### Backend Unit Tests (`[Trait("Phase", "P12")]`) — 11 / 11 Mapped

- `UT-12-01..04` → `13-01` (`Taza.Domain.Tests`)
- `UT-12-05..11` → `13-02` (`Taza.Application.Tests`)

### E2E Tests (`frontend/e2e/tests/p12-reports.spec.ts`) — 11 / 11 Mapped

`E2E-12-01..11` (`E2E-12-05` & `E2E-12-09` `@desktop-only` per spec) → `13-03`

### Required `data-testid`s — 10 / 10 Mapped

`dash-widget-<name>`, `report-select`, `report-filters`, `report-export-xlsx`, `report-export-pdf`, `order-quotation-pdf`, `delivery-note-pdf`, `audit-table`, `linked-orders`, `link-order`.

---

## Exit Checklist

- [x] All `UT-12-01..11`, `E2E-12-01..11` pass on 4 viewports (2 desktop-only with stated reason) + full `P00`–`P11` regression
- [x] QuestPDF licence decision recorded in `docs/decisions/versions.md`
- [x] `frontend/src/theme.ts` untouched
