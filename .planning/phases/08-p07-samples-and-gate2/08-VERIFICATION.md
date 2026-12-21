---
phase: 8
slug: p07-samples-and-gate2
status: passed
verified: "2026-12-21"
score: 3/3
---

# Phase 8 (`P07 - Samples & Gate 2`) Verification

## Success Criteria

| # | Criterion | Status | Evidence |
|---|---|---|---|
| 1 | `DesignApproved` (when `SampleRequired=true`) automatically moves orders to `SampleInProduction` and creates a floor-routed `ProductionTicket` (Printing → Floor 2, Garment → Floor 6), while `SecondManager` can waive samples (`skip-sample` with reason) when `SampleRequired=false`. | PASS | `UT-07-01..04`, `UT-07-18`; `E2E-07-01`, `E2E-07-02`, `E2E-07-10`, `E2E-07-13` passed across all 4 viewports. |
| 2 | Floor leads/operators see only their own floor's tickets on `/floor` with zero price fields, can assign workers (lead), start/pause with reason, and mark sample ready (`mark-sample-ready`) with camera photo evidence (`capture="environment"`), atomically issuing Sample-stage Taza materials. | PASS | `UT-07-05..08`, `UT-07-14..17`, `UT-07-19..20`; `E2E-07-03`, `E2E-07-04`, `E2E-07-05`, `E2E-07-11`, `E2E-07-12` passed across all 4 viewports. |
| 3 | `FirstManager` and `SecondManager` can present samples and log Gate 2 decisions (`approved` → `SampleApproved`, `changesRequested` with `scope=sample` or `scope=design` resetting Gate 1, `rejected` → `OnHold`/SM `Cancelled`), and mass production remains blocked (`409 ORDER_INVALID_TRANSITION`) until `SampleApproved`. | PASS | `UT-07-09..13`; `E2E-07-06`, `E2E-07-07`, `E2E-07-08`, `E2E-07-09` passed across all 4 viewports. |

## Test & Gate Summary

- `dotnet build backend/Taza.sln`: **0 warnings, 0 errors**
- `dotnet format backend/Taza.sln --verify-no-changes`: **exit 0**
- `dotnet test backend/Taza.sln --no-build --filter "Phase=P07"`: **20/20** `Taza.Domain.Tests`, **3/3** `Taza.Application.Tests` (**23/23**)
- `dotnet test backend/Taza.sln --no-build`: **96/96** `Taza.Domain.Tests`, **87/87** `Taza.Application.Tests` (**183/183**)
- Frontend `lint`, `typecheck`, `test:unit`: **4/4** Vitest tests passed
- `@P07` E2E: **49/49** passed across `desktop`, `tablet`, `mobile`, `small`
- Full `P00`–`P07` E2E regression (`302` tests):
  - `task-1174`: **294/302 passed**; all 8 failures were `E2E-04-03` and `E2E-04-05` across 4 viewports asserting pre-P07 `"Design approved"` badge instead of `"Sample in production"` (auto-start-sample transition).
  - `task-1184`: after updating those 2 assertions in `frontend/e2e/tests/p04-design.spec.ts`, re-ran `E2E-04-03` and `E2E-04-05` — **8/8 passed** (`1.6m`).
- `git diff -- frontend/src/theme.ts`: **empty** (untouched)
- Zero new NuGet or npm packages added.

## Result

**PASS** — Phase 8 (`P07 - Samples & Gate 2`) meets all spec and roadmap requirements.
