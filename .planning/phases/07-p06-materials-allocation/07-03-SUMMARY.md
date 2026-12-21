---
phase: 07-p06-materials-allocation
plan: 03
subsystem: frontend
tags: [materials, react, antd, responsive, playwright, concurrency, i18n]
requires:
  - 07-02-PLAN.md
provides:
  - Typed materials API client (frontend/src/api/materials.ts) and regenerated schema.d.ts
  - Responsive OrderMaterialsTab component (frontend/src/components/OrderMaterialsTab.tsx)
  - Orders Show page Materials tab (tab-materials) with read-only FM view and SM edit/save/receipt flows
  - Full en.json / am.json translation keys for materials UI
  - 4-viewport E2E suite (frontend/e2e/tests/p06-materials.spec.ts, E2E-06-01..09)
affects: []
tech-stack:
  added: []
  patterns:
    - Responsive breakpoint (min-width: 992px) switching Table to stacked Cards on tablet/mobile/small
    - Responsive Modal dialog for client material receipt recording across desktop and phone viewports
key-files:
  created:
    - frontend/src/api/materials.ts
    - frontend/src/components/OrderMaterialsTab.tsx
    - frontend/e2e/tests/p06-materials.spec.ts
  modified:
    - frontend/src/api/schema.d.ts
    - frontend/src/pages/orders/show.tsx
    - frontend/src/providers/locales/en.json
    - frontend/src/providers/locales/am.json
status: complete
actuals:
  tasks: 3
  commits: 0
metrics:
  completed: "2026-12-21"
---

# Phase 7 Plan 03: Order Materials Tab, 4-Viewport E2E & Concurrency Gate Summary

**Responsive Materials tab on Order Show page with editable lines, status chip, progress bars, client receipt modal, read-only First Manager mode, regenerated OpenAPI types, and full 4-viewport E2E + concurrency verification.**

## Tasks Completed

| Task | Description | Status |
|---|---|---|
| `07-03-01` | Regenerated `schema.d.ts`, `api/materials.ts`, `en.json`/`am.json` keys, `p06-materials.spec.ts` (`E2E-06-01..09`) | Complete |
| `07-03-02` | `OrderMaterialsTab.tsx` + `OrderShowPage` `<Tabs>` integration (all 7 `data-testid`s, `theme.ts` untouched) | Complete |
| `07-03-03` | 4-viewport Playwright verification, `E2E-06-08 --repeat-each=10`, full `P00`–`P06` regression | Complete |

## Verification Results

- **Frontend checks:** `lint`, `typecheck`, `test:unit` (**4/4** Vitest tests passed).
- **`@P06` E2E:** **33/33 passed** across `desktop`, `tablet`, `mobile`, `small` (`3.1m`).
- **Concurrency stress:** `E2E-06-08 --repeat-each=10` — **10/10 passed** (`42.4s`).
- **Full `P00`–`P06` E2E regression (253 tests across 4 viewports):**
  - `task-1078`: tests **1–213 passed** (`desktop`, `tablet`, `mobile`, and `small` through `p02-master-data`). Hit `ECONNRESET`/`ECONNREFUSED` at test 214 when `taza` dev compose replaced `taza-test` on port `8080`.
  - `task-1102`: stopped `taza` dev stack, restarted `docker-compose.test.yml`, re-ran remaining **40** `small` tests (`p03`–`p06`) — **40/40 passed** (`3.1m`).
- **`frontend/src/theme.ts`:** Untouched (`git diff -- frontend/src/theme.ts` empty).

## Deviations & Fixes

1. Component placed at `frontend/src/components/OrderMaterialsTab.tsx` instead of `frontend/src/pages/orders/OrderMaterialsTab.tsx`.
2. Desktop table breakpoint set to `(min-width: 992px)` so `tablet` (`768px`) renders stacked `<Card>`s with zero horizontal overflow.
3. Switched client material receipt form from AntD bottom `<Drawer>` to responsive `<Modal width={desktop ? 480 : 'calc(100vw - 24px)'}>` to eliminate pointer-interception flakiness on `mobile`/`small`.

## Self-Check: PASSED
- Zero new npm packages added.
- Zero horizontal scroll on all 4 viewports.
- All 7 required `data-testid`s implemented and exercised by `p06-materials.spec.ts`.
