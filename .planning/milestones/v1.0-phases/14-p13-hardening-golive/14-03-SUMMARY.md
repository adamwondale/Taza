---
phase: 14-p13-hardening-golive
plan: "03"
subsystem: acceptance-suite-fixtures-golive-e2e
tags:
  - p13
  - e2e
  - acceptance
  - fixtures
  - security-audit
requires:
  - 14-01
  - 14-02
provides:
  - frontend/e2e/scripts/generate-p13-fixtures.mjs
  - frontend/e2e/fixtures/clients.xlsx
  - frontend/e2e/fixtures/clients-invalid.xlsx
  - frontend/e2e/fixtures/opening-stock.xlsx
  - frontend/e2e/tests/acceptance.spec.ts (E2E-13-01..14, AT-01..AT-14)
  - frontend/e2e/tests/p13-golive.spec.ts (E2E-13-15..19)
affects:
  - scripts/verify-phase.ps1
key-files:
  created:
    - frontend/e2e/scripts/generate-p13-fixtures.mjs
    - frontend/e2e/fixtures/clients.xlsx
    - frontend/e2e/fixtures/clients-invalid.xlsx
    - frontend/e2e/fixtures/opening-stock.xlsx
    - frontend/e2e/tests/acceptance.spec.ts
    - frontend/e2e/tests/p13-golive.spec.ts
  modified: []
decisions:
  - "Generated all three .xlsx fixtures reproducibly with already-installed exceljs@4.4.0 (zero new packages)."
  - "Aligned opening-stock.xlsx location codes to Domain Location constants STORE_2F and STORE_6F and seeded item codes PAPER-A4-80 and FABRIC-COTTON."
  - "Left full P00-P13 regression (./scripts/verify-phase.ps1 -Phase P13 / E2E-13-20) to the orchestrator."
status: blocked-docker-daemon
metrics:
  tasks: 1
  completed: "2026-12-23"
---

# Phase 14 Plan 03: Acceptance Suite, Fixtures & Go-Live E2E Summary

Created the reproducible `.xlsx` E2E fixtures (`clients.xlsx`, `clients-invalid.xlsx`, `opening-stock.xlsx`), the full 14-scenario SRS acceptance E2E suite (`frontend/e2e/tests/acceptance.spec.ts`, `E2E-13-01..14` / `AT-01..AT-14`, `@P13 @acceptance`), and the go-live E2E suite (`frontend/e2e/tests/p13-golive.spec.ts`, `E2E-13-15..19`, `@P13`). Dependency vulnerability audits, ESLint, and TypeScript typechecking all passed cleanly.

**Blocker:** Docker Desktop stopped/exited mid-build (`failed to connect to the docker API at npipe:////./pipe/dockerDesktopLinuxEngine`), so the live `docker-compose.test.yml` rebuild and targeted `npm.cmd --prefix frontend run test:e2e -- --grep @P13\b` run could not execute in this subagent run.

## Artifacts Created

| File | Size / Details |
|---|---|
| `frontend/e2e/scripts/generate-p13-fixtures.mjs` | Reproducible `exceljs` fixture generator matching `ClosedXmlImportReader` headers |
| `frontend/e2e/fixtures/clients.xlsx` | 7,770 bytes — 20 valid clients with distinct Ethiopian phones |
| `frontend/e2e/fixtures/clients-invalid.xlsx` | 7,778 bytes — 20 clients with row 4 invalid phone (`12345`) for dry-run check |
| `frontend/e2e/fixtures/opening-stock.xlsx` | 6,542 bytes — `PAPER-A4-80` @ `STORE_2F` (500) & `FABRIC-COTTON` @ `STORE_6F` (120) |
| `frontend/e2e/tests/acceptance.spec.ts` | 14 independent tests (`E2E-13-01..14`, `AT-01..AT-14`, `@P13 @acceptance`) |
| `frontend/e2e/tests/p13-golive.spec.ts` | 5 tests (`E2E-13-15..19`: client import, opening stock import, PWA installability, security headers + 429 rate limit, 9-role horizontal-scroll route crawl) |

## Verification Results

| Check | Result |
|---|---|
| `node frontend/e2e/scripts/generate-p13-fixtures.mjs` | Passed (exit `0`) |
| `npm.cmd --prefix frontend audit --omit=dev` | Passed (`found 0 vulnerabilities`, exit `0`) |
| `dotnet list backend/Taza.sln package --vulnerable` | Passed (0 vulnerable packages across all 6 projects, exit `0`) |
| `npm.cmd --prefix frontend run lint` | Passed (exit `0`) |
| `npm.cmd --prefix frontend run typecheck` | Passed (exit `0`) |
| `git diff -- frontend/src/theme.ts` | Empty (untouched) |
| `docker compose -f docker-compose.test.yml up -d --build --wait --wait-timeout 120` | **BLOCKED** — `taza-test-minio` built; daemon stopped during concurrent `api` `dotnet publish` / `nginx` `npm ci`. Subsequent check showed `npipe:////./pipe/dockerDesktopLinuxEngine` absent and no Docker process running. |
| `npm.cmd --prefix frontend run test:e2e -- --grep "@P13\b"` | **NOT RUN** — blocked by Docker Desktop daemon being down. |
| `./scripts/verify-phase.ps1 -Phase P13` (`E2E-13-20`) | **PENDING** — left to orchestrator as instructed. |

## Exact Audit Outputs

### `npm.cmd --prefix frontend audit --omit=dev`
```text
found 0 vulnerabilities
```

### `dotnet list backend/Taza.sln package --vulnerable`
```text
The given project `Taza.Domain` has no vulnerable packages given the current sources.
The given project `Taza.Application` has no vulnerable packages given the current sources.
The given project `Taza.Infrastructure` has no vulnerable packages given the current sources.
The given project `Taza.Api` has no vulnerable packages given the current sources.
The given project `Taza.Domain.Tests` has no vulnerable packages given the current sources.
The given project `Taza.Application.Tests` has no vulnerable packages given the current sources.
```

## Notes

- Zero new npm or NuGet packages installed (`exceljs@4.4.0` reused).
- `frontend/src/theme.ts` is completely untouched.
- No git commit created (delegated to orchestrator).
- Note: `frontend/e2e/fixtures/` appears to be gitignored (files are present on disk and reproducible via `node frontend/e2e/scripts/generate-p13-fixtures.mjs`).
- Once Docker Desktop is restarted, run:
  1. `docker compose -f docker-compose.test.yml up -d --build --wait --wait-timeout 120`
  2. `npm.cmd --prefix frontend run test:e2e -- --grep "@P13\b"`
  3. `./scripts/verify-phase.ps1 -Phase P13` (for `E2E-13-20` full regression)

## Self-Check: PARTIAL (awaiting Docker Desktop restart for live @P13 E2E execution)
