---
phase: 14-p13-hardening-golive
plan: "02"
subsystem: pwa-nginx-prod-ops-manuals
tags:
  - p13
  - pwa
  - workbox
  - nginx
  - docker-compose
  - backups
  - perf
  - manuals
requires:
  - 14-01
provides:
  - vite-plugin-pwa@2.0.0 app-shell-only PWA with NetworkOnly API rules
  - frontend/public/offline.html and square PNG icons
  - Hardened frontend/nginx.conf (manifest MIME, no-cache sw.js, repeated security headers)
  - docker-compose.prod.yml and .env.prod.example
  - scripts/backup.sh, scripts/restore.sh, docs/runbooks/backup-restore.md
  - scripts/seed-perf.sql and docs/decisions/perf.md
  - Bilingual EN/AM role manuals under docs/manuals/
affects:
  - 14-03-PLAN.md
key-files:
  created:
    - frontend/public/offline.html
    - frontend/public/pwa-192x192.png
    - frontend/public/pwa-512x512.png
    - frontend/public/pwa-512x512-maskable.png
    - docker-compose.prod.yml
    - .env.prod.example
    - scripts/backup.sh
    - scripts/restore.sh
    - docs/runbooks/backup-restore.md
    - scripts/seed-perf.sql
    - docs/decisions/perf.md
    - docs/manuals/README.md
    - docs/manuals/manager.en.md
    - docs/manuals/manager.am.md
    - docs/manuals/accountant.en.md
    - docs/manuals/accountant.am.md
    - docs/manuals/designer.en.md
    - docs/manuals/designer.am.md
    - docs/manuals/floor.en.md
    - docs/manuals/floor.am.md
  modified:
    - frontend/package.json
    - frontend/package-lock.json
    - docs/decisions/versions.md
    - frontend/vite.config.ts
    - frontend/index.html
    - frontend/nginx.conf
    - .planning/phases/14-p13-hardening-golive/14-VALIDATION.md
decisions:
  - "Pinned exact vite-plugin-pwa@2.0.0 (peer-compatible with vite@8.4.2) with explicit NetworkOnly runtimeCaching for /api/*, /hubs/*, and /openapi/* plus navigateFallbackDenylist including /hangfire."
  - "Generated square PWA icons from frontend/public/taza-mark.png using PowerShell System.Drawing (zero extra npm packages)."
  - "Matched scripts/seed-perf.sql directly to TazaDbContextModelSnapshot.cs exact snake_case columns and PascalCase HasConversion<string>() enum values."
status: complete
metrics:
  tasks: 2
  completed: "2026-12-23"
---

# Phase 14 Plan 02: PWA, Nginx, Prod Compose, Backups, Perf & Manuals Summary

Configured the frontend as an installable app-shell-only PWA (`vite-plugin-pwa@2.0.0`) with strict `NetworkOnly` Workbox rules so priced API responses are never cached offline, hardened `frontend/nginx.conf`, and delivered all production ops artifacts (`docker-compose.prod.yml`, `.env.prod.example`, backup/restore scripts & runbook, 50k-order perf seed SQL & decision report, and bilingual EN/AM role manuals).

## Verification

| Check | Result |
|---|---|
| `npm.cmd --prefix frontend run lint` | Passed (exit `0`) |
| `npm.cmd --prefix frontend run typecheck` | Passed (exit `0`) |
| `npm.cmd --prefix frontend run test:unit` | Passed (2 files, 4 tests, exit `0`) |
| `npm.cmd --prefix frontend run build` | Passed (exit `0`; emitted `dist/manifest.webmanifest`, `dist/sw.js`, `dist/workbox-abeb32eb.js`) |
| `dist/manifest.webmanifest` check | Valid JSON with `"name":"Taza"`, `display: "standalone"`, `192x192`, `512x512`, and `512x512` maskable icons |
| `dist/sw.js` `NetworkOnly` & denylist check | Contains `NetworkOnly`, `/api/`, `/hubs/`, `/openapi/`, and `hangfire` |
| `git diff -- frontend/src/theme.ts` | Empty (untouched) |
| `docker compose -f docker-compose.prod.yml config --quiet` (dummy env) | Passed (exit `0`) |

## Deviations from Plan

None — plan executed as written.

## Notes

- Zero new NuGet packages installed.
- Only `vite-plugin-pwa@2.0.0` (exact pin) added to `frontend/package.json` `devDependencies` and recorded in `docs/decisions/versions.md`.
- `frontend/src/theme.ts` is completely untouched.
- No git commit created (delegated to orchestrator after all waves pass).

## Self-Check: PASSED
