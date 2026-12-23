---
phase: "11"
slug: "p10-delivery-closure"
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-23"
---

# Phase 11 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P10 - Delivery and Closure`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10, `FakeTimeProvider`), Vitest (frontend utils + i18n parity), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vitest.config.ts` + `frontend/playwright.config.ts` |
| **Quick run command** | `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P10"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P10` |
| **Estimated runtime** | ~10 seconds (unit + Vitest) / ~50 minutes (Docker + full 4-viewport Playwright `P00`–`P10`) |

---

## Sampling Rate

- **After every task:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P10"` (backend tasks) or `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` (Waves 1–2) and `npm --prefix frontend run build` (Wave 3)
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P10` must exit `0`
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Spec Tasks / Test IDs Covered | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| `11-01-01` | 01 | 1 | `DLVR-01`, `DLVR-02` | `T-11-01` | `T10-01`..`03`, `UT-10-01`..`06`, `UT-10-11`..`14` | `Delivery`/`DeliveryLine` entities, `record-delivery` (`ORDER_DELIVERY_DETAILS_REQUIRED`, `ORDER_DELIVERY_NOT_ALLOWED`, production lines only & `<= undelivered`), partial/full auto-close, `close-order` SM-only with reason, `CancelDelivered` → `ORDER_INVALID_TRANSITION` | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P10"` | ✅ | ✅ green |
| `11-01-02` | 01 | 1 | `DLVR-02` | `T-11-02` | `T10-04`, `T10-05`, `UT-10-09` | `ProductionTicketStatus.Closed`, `ProductionTicket.CloseOnCancel(...)` terminal guards, `ORDER_LOCKED` on terminal orders | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P10|Phase=P09|Phase=P08|Phase=P07|Phase=P06|Phase=P05|Phase=P04|Phase=P03|Phase=P02|Phase=P01|Phase=P00"` | ✅ | ✅ green |
| `11-02-01` | 02 | 2 | `DLVR-01`, `DLVR-02` | `T-11-03`, `T-11-04` | `T10-01`..`05`, `UT-10-07`..`10` | `RecordDeliveryHandler`, `CloseOrderHandler`, `CancelOrderHandler` closing open tickets without touching issued stock, `ORDER_LOCKED` on edits (credit payments allowed on `DeliveredAndClosed`), `TicketRepository` hiding `Closed` from active floor queue | unit | `dotnet test backend/tests/Taza.Application.Tests --disable-build-servers -m:1 --filter "Phase=P10"` | ✅ | ✅ green |
| `11-02-02` | 02 | 2 | `DLVR-01`, `DLVR-02` | `T-11-05`, `T-11-SC` | `T10-01`..`05` | `P10_DeliveryClosure` migration (`deliveries`, `delivery_lines`), `OrdersEndpoints` (`record-delivery`, `close-order`), `order-ready-for-delivery` seed, FK-safe `IdentitySeedService.ResetAsync`, zero new packages | build + unit + format | `dotnet build backend/Taza.sln --disable-build-servers -m:1; dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` | ✅ | ✅ green |
| `11-03-01` | 03 | 3 | `DLVR-01`, `DLVR-02` | `T-11-06`, `T-11-SC` | `VT-01-03` (parity), `E2E-10-01`..`10` (spec) | API client/contracts, `en.json`/`am.json` parity, TDD E2E spec `p10-delivery.spec.ts` (incl. UI-only `E2E-10-09 full order lifecycle printing @P10`) | unit + lint + typecheck | `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` | ✅ | ✅ green |
| `11-03-02` | 03 | 3 | `DLVR-01`, `DLVR-02` | `T-11-06`, `T-11-07` | `T10-06` | `record-delivery` bottom `Drawer` on mobile/small with `capture="environment"` photo input & pre-filled remaining qty per line, `delivery-progress`, `action-close-order` (SM), `order-readonly-banner`, `floor` hiding closed tickets, all 8 `data-testid`s, `theme.ts` untouched | lint + typecheck + build | `npm --prefix frontend run lint; npm --prefix frontend run typecheck; npm --prefix frontend run test:unit; npm --prefix frontend run build` | ✅ | ✅ green |
| `11-03-03` | 03 | 3 | `DLVR-01`, `DLVR-02` | `T-11-04`, `T-11-06` | `E2E-10-01`..`10` + `P00`..`P09` | 4-viewport Playwright pass, zero horizontal scroll, `E2E-10-09` full UI happy path green, full regression gate | full gate | `./scripts/verify-phase.ps1 -Phase P10` | ✅ | ✅ green |

---

## Complete Traceability Matrix

### Spec Tasks (`T10-01..06`) — 6 / 6 Mapped

- `T10-01` → `11-01-01`, `11-02-01`, `11-02-02`
- `T10-02` → `11-01-01`, `11-02-01`, `11-02-02`
- `T10-03` → `11-01-01`, `11-02-01`
- `T10-04` → `11-01-02`, `11-02-01`
- `T10-05` → `11-01-02`, `11-02-01`
- `T10-06` → `11-03-01`, `11-03-02`

### Backend Unit Tests (`[Trait("Phase", "P10")]`) — 14 / 14 Mapped

- `UT-10-01..06`, `UT-10-11..14` → `11-01` (`Taza.Domain.Tests`)
- `UT-10-07..10` → `11-02` (`Taza.Application.Tests`)

### E2E Tests (`frontend/e2e/tests/p10-delivery.spec.ts`) — 10 / 10 Mapped

`E2E-10-01..08`, `E2E-10-09` (full UI happy path), `E2E-10-10` → `11-03`

### Required `data-testid`s — 8 / 8 Mapped

`action-record-delivery`, `delivery-qty-<lineNo>`, `delivery-receiver`, `delivery-phone`, `delivery-photo`, `delivery-progress`, `action-close-order`, `order-readonly-banner`.

---

## Exit Checklist

- [x] All `UT-10-01..14`, `E2E-10-01..10` pass on 4 viewports + full `P00`–`P09` regression
- [x] Full happy path (create → delivered) runs green as `E2E-10-09 full order lifecycle printing @P10` (UI only)
- [x] `frontend/src/theme.ts` untouched
- [x] Zero new NuGet or npm packages added
