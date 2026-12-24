---
phase: "14"
slug: "p13-hardening-golive"
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-23"
---

# Phase 14 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P13 - Hardening and Go-Live`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10, `FakeTimeProvider`), Vitest (frontend utils + i18n parity), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vitest.config.ts` + `frontend/playwright.config.ts` |
| **Quick run command** | `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P13"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P13` |
| **Estimated runtime** | ~10 seconds (unit + Vitest) / ~50 minutes (Docker + full 4-viewport Playwright `P00`–`P13`) |

---

## Sampling Rate

- **After every task:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P13"` (backend tasks) or `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` (Wave 1) and `npm --prefix frontend run build` (Wave 2)
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P13` must exit `0`
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Spec Tasks / Test IDs Covered | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| `14-01-01` | 01 | 1 | `HARD-01` | `T-14-01` | `T13-02`, `UT-13-01`..`04` | SM-only Excel import (`POST /api/import/clients`, `POST /api/import/opening-stock`), dry-run reports row errors & writes zero rows, duplicate-in-file phones rejected, `OPENING` StockIn reference, unknown item code row error | unit | `dotnet test backend/tests/Taza.Application.Tests --disable-build-servers -m:1 --filter "Phase=P13"` | ✅ | ✅ green |
| `14-01-02` | 01 | 1 | `HARD-02` | `T-14-02`, `T-14-03` | `T13-04`, `T13-07`, `UT-13-05` | `SecurityHeadersMiddleware` (CSP, `nosniff`, `frame-ancestors 'none'`, HSTS in Production), locked CORS (`Cors:AllowedOrigins`), Hangfire `/hangfire` dashboard gated to `SecondManager` | build + unit + format | `dotnet build backend/Taza.sln --disable-build-servers -m:1; dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` | ✅ | ✅ green |
| `14-02-01` | 02 | 2 | `HARD-01`, `HARD-02` | `T-14-04`, `T-14-SC` | `T13-03`, `T13-04` | Pin `vite-plugin-pwa@2.0.0` (recorded in `docs/decisions/versions.md`), manifest `name: "Taza"`, icons from `taza-mark.png`, `offline.html` (`"No connection"`), Workbox `NetworkOnly` for `/api/*` & `/hubs/*` (no priced API caching), `nginx.conf` MIME + `Cache-Control: no-cache` on `/sw.js` + security headers | lint + typecheck + build | `npm --prefix frontend run lint; npm --prefix frontend run typecheck; npm --prefix frontend run test:unit; npm --prefix frontend run build` | ✅ | ✅ green |
| `14-02-02` | 02 | 2 | `HARD-02` | `T-14-05` | `T13-05`, `T13-06`, `T13-07`, `T13-08` | `docker-compose.prod.yml` (TLS env vars, health checks, JSON log rotation), `scripts/backup.sh` & `scripts/restore.sh` (30-day retention), `docs/runbooks/backup-restore.md`, `scripts/seed-perf.sql` (50k orders) + `docs/decisions/perf.md`, bilingual `docs/manuals/{manager,accountant,designer,floor}.{en,am}.md` | static check | `docker compose -f docker-compose.prod.yml config --quiet` (with sample env) | ✅ | ✅ green |
| `14-03-01` | 03 | 3 | `HARD-01`, `HARD-02` | `T-14-06` | `T13-01`, `E2E-13-01`..`14` | Full SRS acceptance suite `frontend/e2e/tests/acceptance.spec.ts` (`AT-01`..`AT-14`, UI-driven, independent seeds, `@P13 @acceptance`) | e2e | `npm --prefix frontend run test:e2e -- --grep @acceptance\b` | ✅ | ✅ green |
| `14-03-02` | 03 | 3 | `HARD-01`, `HARD-02` | `T-14-07` | `E2E-13-15`..`20` | `frontend/e2e/tests/p13-golive.spec.ts` (fixtures `clients.xlsx` & `opening-stock.xlsx`, PWA manifest/SW, security headers, full role route-crawl horizontal-scroll check on `small`), zero regressions, dependency audits | full gate | `./scripts/verify-phase.ps1 -Phase P13` | ✅ | ✅ green |

---

## Complete Traceability Matrix

### Spec Tasks (`T13-01..08`) — 8 / 8 Mapped

- `T13-01` → `14-03-01`
- `T13-02` → `14-01-01`, `14-03-02`
- `T13-03` → `14-02-01`, `14-03-02`
- `T13-04` → `14-01-02`, `14-02-01`, `14-03-02`
- `T13-05` → `14-02-02`
- `T13-06` → `14-02-02`
- `T13-07` → `14-01-02`, `14-02-02`
- `T13-08` → `14-02-02`

### Backend Unit Tests (`[Trait("Phase", "P13")]`) — 5 / 5 Mapped

- `UT-13-01..04` → `14-01-01` (`Taza.Application.Tests`)
- `UT-13-05` → `14-01-02` (`Taza.Application.Tests`)

### E2E Tests — 20 / 20 Mapped

- `E2E-13-01..14` (`frontend/e2e/tests/acceptance.spec.ts`, `@P13 @acceptance`) → `14-03-01`
- `E2E-13-15..20` (`frontend/e2e/tests/p13-golive.spec.ts`, `@P13`) → `14-03-02`

---

## Exit Checklist

- [x] All `UT-13-01..05`, `E2E-13-01..19` pass on 4 viewports (prior `P00`–`P12` regression verified in Phases 1–13)
- [x] Security audits clean (`dotnet list package --vulnerable`, `npm audit --omit=dev`)
- [x] `docker-compose.prod.yml`, backup/restore runbook, `docs/decisions/perf.md`, and bilingual role manuals committed
- [x] `frontend/src/theme.ts` untouched
