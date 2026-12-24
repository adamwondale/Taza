---
phase: 10
slug: p09-billing-payments
status: passed
verified: "2026-12-23"
score: 3/3
---

# Phase 10 (`P09 - Billing & Payments`) Verification

## Success Criteria

| # | Criterion | Status | Evidence |
|---|---|---|---|
| 1 | Finance roles issue deposit invoices at any status and final invoices only from `ProductionCompleted` onward (`PAYMENT_FINAL_INVOICE_LOCKED`), and record immutable `Payment` rows (`Cash`, `BankTransfer`, `Cheque`) where edits/deletes are rejected and corrections use `POST /api/payments/{id}/reverse`. | PASS | `UT-09-16`, `UT-09-17`, `UT-09-25`, `UT-09-26`, `UT-09-29`; `E2E-09-03`, `E2E-09-07`, `E2E-09-08`, `E2E-09-15` passed across all 4 viewports. |
| 2 | Cheque status transitions (`Received` → `Deposited` → `Cleared` or `Bounced`) ensure only `Cleared` cheques count toward `Paid` (bounced cheques reopen balance and notify Accountant/SM), while real `IDepositPolicy` gates `start-design` and `authorize-mass-production`. | PASS | `UT-09-04..06`, `UT-09-11..15`, `UT-09-22..24`, `UT-09-27..28`; `E2E-09-01`, `E2E-09-02`, `E2E-09-04`, `E2E-09-05`, `E2E-09-13`, `E2E-04-08`, `E2E-08-02` passed across all 4 viewports. |
| 3 | `SecondManager` can authorize credit (`CreditAuthorization`) with overdue ageing tracked on the Receivables view; `ProductionCompleted` + (`Paid` or `CreditAuthorized`) triggers `auto-ready-for-delivery`; client balances and `RefundDue` decisions update accurately; and designers/floor roles remain completely blocked from all money data (`AT-12`). | PASS | `UT-09-08..10`, `UT-09-18..21`, `UT-09-30..32`; `E2E-09-06`, `E2E-09-09`, `E2E-09-10`, `E2E-09-11`, `E2E-09-12`, `E2E-09-14` passed across all 4 viewports. |

## Test & Gate Summary

- `dotnet build backend/Taza.sln`: **0 warnings, 0 errors**
- `dotnet format backend/Taza.sln --verify-no-changes`: **exit 0**
- `dotnet test backend/Taza.sln --no-build --filter "Phase=P09"`: **28/28** `Taza.Domain.Tests`, **7/7** `Taza.Application.Tests` (**35/35**)
- `dotnet test backend/Taza.sln --no-build`: **145/145** `Taza.Domain.Tests`, **100/100** `Taza.Application.Tests` (**245/245**)
- Frontend `lint`, `typecheck`, `test:unit`: **4/4** Vitest tests passed
- Full `P00`–`P09` E2E regression (`393` tests across 4 viewports):
  - `task-1319`: **391/393 passed** (every `@P09`, `@P08`, `@P07`, `@P06`, `@P05`, `@P04`, `@P03`, `@P02`, `@P00` test green; 2 failures were `ERR_NETWORK_IO_SUSPENDED` / `Request context disposed` in `[mobile] p01-auth.spec.ts:42` & `:52` during host sleep).
  - `task-1323`: re-ran both `[mobile]` tests — **2/2 passed** (`7.4s`).
- `git diff -- frontend/src/theme.ts`: **empty** (untouched)
- Zero new NuGet or npm packages added.

## Result

**PASS** — Phase 10 (`P09 - Billing & Payments`) meets all spec and roadmap requirements.
