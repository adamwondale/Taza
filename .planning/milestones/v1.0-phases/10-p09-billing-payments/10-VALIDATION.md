---
phase: "10"
slug: "p09-billing-payments"
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-22"
---

# Phase 10 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P09 - Billing and Payments`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10, `FakeTimeProvider`), Vitest (frontend utils + i18n parity), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vitest.config.ts` + `frontend/playwright.config.ts` |
| **Quick run command** | `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P09"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P09` |
| **Estimated runtime** | ~10 seconds (unit + Vitest) / ~45 minutes (Docker + full 4-viewport Playwright `P00`–`P09`) |

---

## Sampling Rate

- **After every task:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P09"` (backend tasks) or `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` (Waves 1–2) and `npm --prefix frontend run build` (Wave 3)
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P09` must exit `0`
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Spec Tasks / Test IDs Covered | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| `10-01-01` | 01 | 1 | `BILL-01`, `BILL-02` | `T-10-01` | `T09-01`..`05`, `UT-09-01`..`17`, `UT-09-22`, `UT-09-24`..`29` | Pure domain `Invoice`, `Payment`, `ChequeEvent`, `CreditAuthorization`, `RefundDecision`, `PaymentRules` (`Paid`, `Pending`, `Balance`, `Collectable`, statuses), real `DepositPolicy`, append-only cheque sequence + bounce reason | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P09"` | ✅ | ✅ green |
| `10-01-02` | 01 | 1 | `BILL-01`, `BILL-02` | `T-10-02` | `T09-05`, `T09-07`, `UT-09-18`..`20` | `OrderStateMachine` `FullUpfront` deposit gate fix, `auto-ready-for-delivery` system transition when `ProductionCompleted` + (`Paid` or `CreditAuthorized`) | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P09|Phase=P08|Phase=P07|Phase=P06|Phase=P05|Phase=P04|Phase=P03|Phase=P02|Phase=P01|Phase=P00"` | ✅ | ✅ green |
| `10-02-01` | 02 | 2 | `BILL-01`, `BILL-02` | `T-10-03`, `T-10-04` | `T09-01`..`09`, `UT-09-21`, `UT-09-23`, `UT-09-30`..`32` | Row-locked billing handlers, immutable payments (no PUT/PATCH/DELETE), `CreditLimit` exposure check, bounced cheque alert to Accountant+SM, real `IDepositPolicy` wiring in `StartDesign`/`AuthorizeMassProduction`/`Preview`/`OrderDetail`, `RefundDecision`, client balance DTO | unit | `dotnet test backend/tests/Taza.Application.Tests --disable-build-servers -m:1 --filter "Phase=P09"` | ✅ | ✅ green |
| `10-02-02` | 02 | 2 | `BILL-01`, `BILL-02` | `T-10-05`, `T-10-SC` | `T09-01`..`10` | `P09_BillingPayments` migration (`invoices`, `payments`, `cheque_events`, `credit_authorizations`, `refund_decisions`), `BillingEndpoints` + `ReceivablesEndpoints`, `order-production-completed-unpaid` seed (50k total, 25k deposit paid), FK-safe `IdentitySeedService.ResetAsync`, `[PriceField]` + RBAC `403` for non-finance roles, zero new packages | build + unit + format | `dotnet build backend/Taza.sln --disable-build-servers -m:1; dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` | ✅ | ✅ green |
| `10-03-01` | 03 | 3 | `BILL-01`, `BILL-02` | `T-10-06`, `T-10-SC` | `VT-01-03` (parity), `E2E-09-01`..`15` (spec) | API client `billing.ts` + contracts, `en.json`/`am.json` parity (all `PAYMENT_*` codes + billing labels), TDD E2E spec `p09-billing.spec.ts` | unit + lint + typecheck | `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` | ✅ | ✅ green |
| `10-03-02` | 03 | 3 | `BILL-01`, `BILL-02` | `T-10-06`, `T-10-07` | `T09-11` | `OrderBillingTab.tsx` (hidden without `prices.view`, FM read-only, bottom drawer on phones), `ReceivablesPage`, Client balance & credit exposure card, Credit dialog (SM), all 21 `data-testid`s, `theme.ts` untouched | lint + typecheck + build | `npm --prefix frontend run lint; npm --prefix frontend run typecheck; npm --prefix frontend run test:unit; npm --prefix frontend run build` | ✅ | ✅ green |
| `10-03-03` | 03 | 3 | `BILL-01`, `BILL-02` | `T-10-04`, `T-10-06` | `E2E-09-01`..`15` + `E2E-04-08` + `E2E-08-02` + `P00`..`P08` | 4-viewport Playwright pass, zero horizontal scroll, AT-12 zero money leakage, full regression gate | full gate | `./scripts/verify-phase.ps1 -Phase P09` | ✅ | ✅ green |

---

## Complete Traceability Matrix

### Spec Tasks (`T09-01..11`) — 11 / 11 Mapped

| Task | Description | Plan / Task |
|---|---|---|
| `T09-01` | Invoices (`deposit`/`final`, locks & total cap) | `10-01` / `10-01-01`, `10-02` / `10-02-01`, `10-02` / `10-02-02` |
| `T09-02` | Append-only payments + reversal with reason | `10-01` / `10-01-01`, `10-02` / `10-02-01`, `10-02` / `10-02-02` |
| `T09-03` | Append-only cheque lifecycle + bounce reason & alerts | `10-01` / `10-01-01`, `10-02` / `10-02-01`, `10-02` / `10-02-02` |
| `T09-04` | Pure domain `PaymentRules` | `10-01` / `10-01-01` |
| `T09-05` | Real `IDepositPolicy` wired into gates | `10-01` / `10-01-01`, `10-01` / `10-01-02`, `10-02` / `10-02-01` |
| `T09-06` | Credit authorization + client exposure & limit check | `10-02` / `10-02-01`, `10-02` / `10-02-02` |
| `T09-07` | `auto-ready-for-delivery` system transition | `10-01` / `10-01-02`, `10-02` / `10-02-01` |
| `T09-08` | Cancel money decision (`refund`/`retain`) | `10-01` / `10-01-01`, `10-02` / `10-02-02` |
| `T09-09` | Client balances & credit exposure | `10-02` / `10-02-01`, `10-03` / `10-03-02` |
| `T09-10` | Seed `order-production-completed-unpaid` | `10-02` / `10-02-02` |
| `T09-11` | Billing tab, Credit dialog, Receivables page | `10-03` / `10-03-01`, `10-03` / `10-03-02` |

### Backend Unit Tests (`[Trait("Phase", "P09")]`) — 32 / 32 Mapped

- `UT-09-01`..`17`, `UT-09-22`, `UT-09-24`..`29` → `10-01` (`Taza.Domain.Tests`)
- `UT-09-18`..`20` → `10-01` (`Taza.Domain.Tests` `ReadyForDeliveryTests`)
- `UT-09-21`, `UT-09-23`, `UT-09-30`..`32` → `10-02` (`Taza.Application.Tests`)

### E2E Tests (`frontend/e2e/tests/p09-billing.spec.ts`) — 15 / 15 Mapped

`E2E-09-01`..`15` → `10-03` (`10-03-01`, `10-03-03`)

### Required `data-testid`s — 21 / 21 Mapped

`tab-billing`, `invoice-create`, `payment-create`, `payment-method`, `payment-amount`, `payment-reference`, `cheque-status`, `cheque-history`, `cheque-bounce-reason`, `order-pending-cheques`, `client-credit-exposure`, `payment-reverse`, `order-balance`, `payment-status-badge`, `action-authorize-credit`, `credit-due-date`, `receivables-list`, `refund-decision`, `client-billed`, `client-paid`, `client-outstanding`.

---

## Exit Checklist

- [x] All `UT-09-01..32`, `E2E-09-01..15` pass on 4 viewports + full `P00`–`P08` regression
- [x] Deposit guard from P04/P08 now driven by real payments (`E2E-04-08` and `E2E-08-02` pass)
- [x] `frontend/src/theme.ts` untouched
- [x] Zero new NuGet or npm packages added
