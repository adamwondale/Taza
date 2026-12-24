---
phase: 7
slug: p06-materials-allocation
status: passed
verified: "2026-12-21"
score: 3/3
---

# Phase 7 (`P06 - Materials & Allocation`) Verification

## Success Criteria

| # | Criterion | Status | Evidence |
|---|---|---|---|
| 1 | `SecondManager` can define `MaterialRequirement` lines (`Taza`/`Client`, `Sample`/`Production`; read-only for `FirstManager`; `ORDER_LOCKED` after mass production authorization), routing Printing → `STORE_2F` and Garment → `STORE_6F`. | PASS | `UT-06-08`, `UT-06-14`, `UT-06-15`; `E2E-06-01`, `E2E-06-04`, `E2E-06-07` passed on all 4 viewports. |
| 2 | `MaterialAllocator` reserves/releases available Taza stock atomically using deterministic `(ItemId, LocationId)` `SELECT ... FOR UPDATE` lock ordering so parallel reservations never oversell or deadlock (`E2E-06-08 --repeat-each=10` passes). | PASS | `UT-06-06..10`, `UT-06-13`; `E2E-06-08 --repeat-each=10` passed **10/10** (`42.4s`). |
| 3 | `MaterialStatus` (`NotDefined`, `Shortage`, `AwaitingClientMaterial`, `External`, `Ready`) derives accurately, shortage raises notifications for SM/FM, `StockIn` auto-allocates waiting orders oldest-deadline-first, and `ClientMaterialReceipt` updates client-supplied progress without touching Taza stock. | PASS | `UT-06-01..05`, `UT-06-11`, `UT-06-12`, `UT-06-16`; `E2E-06-02`, `E2E-06-03`, `E2E-06-04`, `E2E-06-05`, `E2E-06-06`, `E2E-06-09` passed on all 4 viewports. |

## Test & Gate Summary

- `dotnet build backend/Taza.sln`: **0 warnings, 0 errors**
- `dotnet format backend/Taza.sln --verify-no-changes`: **exit 0**
- `dotnet test backend/Taza.sln --no-build --filter "Phase=P06"`: **6/6** `Taza.Domain.Tests`, **10/10** `Taza.Application.Tests` (**16/16**)
- `dotnet test backend/Taza.sln --no-build`: **76/76** `Taza.Domain.Tests`, **84/84** `Taza.Application.Tests` (**160/160**)
- Frontend `lint`, `typecheck`, `test:unit`: **4/4** Vitest tests passed
- `@P06` E2E: **33/33** passed across `desktop`, `tablet`, `mobile`, `small` (`3.1m`)
- Concurrency stress (`E2E-06-08 --repeat-each=10`): **10/10** passed (`42.4s`)
- Full `P00`–`P06` E2E regression (`253` tests):
  - `task-1078`: tests **1–213 passed** (interrupted at test 214 when `taza` dev compose took port `8080`)
  - `task-1102`: tests **214–253** (`small` `p03`–`p06`, **40/40**) **passed** (`3.1m`)
- `git diff -- frontend/src/theme.ts`: **empty** (untouched)
- Zero new NuGet or npm packages added.

## Result

**PASS** — Phase 7 (`P06 - Materials & Allocation`) meets all spec and roadmap requirements.
