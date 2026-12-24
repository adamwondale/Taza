# Phase 14 (P13): Hardening and Go-Live - Research

**Researched:** 2026-12-23
**Domain:** Acceptance testing, XLSX data import (`ClosedXML`), PWA (`vite-plugin-pwa`), HTTP security headers / CORS / Hangfire auth, production Docker Compose & backups, performance seeding, bilingual manuals
**Confidence:** HIGH

## Summary

Phase 14 (`P13 – Hardening and Go-Live`) delivers the final hardening, verification, operational readiness, and go-live artifacts specified in `docs/phases/P13-hardening-golive.md` (`T13-01..08`, `UT-13-01..05`, `E2E-13-01..20`). No new domain features are introduced. Almost all underlying infrastructure is already in place: `ClosedXML` (`0.105.1`) is already installed in `Taza.Infrastructure` for XLSX reading/writing, `PhoneNormalizer.IsValidEthiopian` and `StockLedger.Post` already enforce client phone validation and append-only `StockIn` movements, login rate limiting (`AUTH_RATE_LIMITED` / HTTP `429`) already exists in `AuthEndpoints.cs`, and both `dotnet list backend/Taza.sln package --vulnerable` and `npm --prefix frontend audit --omit=dev` report **0 vulnerabilities**.

For PWA support (`T13-03`), `vite-plugin-pwa@2.0.0` explicitly supports Vite 8 (`"vite": "^3.1.0 || ^4.0.0 || ^5.0.0 || ^6.0.0 || ^7.0.0 || ^8.0.0"`), matching the project's pinned `vite@^8.4.2` with zero peer-dependency conflicts. The Workbox runtime caching configuration MUST use `NetworkOnly` for `/api/*` and `/hubs/*` so priced API responses are never cached in the browser service worker.

**Primary recommendation:** Implement P13 across focused vertical tasks: (1) backend `ClosedXML` import endpoints (`POST /api/import/clients`, `POST /api/import/opening-stock`) with `dryRun` + SM-only authorization and unit tests `UT-13-01..04`, (2) `SecurityHeadersMiddleware` + `nginx.conf` security headers + CORS lockdown + Hangfire SM dashboard auth + `UT-13-05`, (3) `vite-plugin-pwa@2.0.0` with `NetworkOnly` for `/api/*` and `/hubs/*` and offline fallback page, (4) `docker-compose.prod.yml` + backup/restore scripts & runbook + perf seed script/report + bilingual manuals, and (5) `acceptance.spec.ts` (`E2E-13-01..14`) and `p13-golive.spec.ts` (`E2E-13-15..20`).

## Phase Requirements & Spec Scope

- **Source spec:** [P13-hardening-golive.md](file:///d:/project/Taza%20Printing/docs/phases/P13-hardening-golive.md)
- **SRS refs:** §11 (`AT-01..AT-14`), `NFR-03..NFR-11`, `OI-09`
- **Depends on:** P12 (completed)
- **Out of scope:** new features

## Standard Stack

### Existing & Verified

| Library / Tool | Version | Purpose | Provenance |
|---|---|---|---|
| `ClosedXML` | `0.105.1` | Parse uploaded `.xlsx` templates for client & opening-stock import (`T13-02`) | [VERIFIED: docs/decisions/versions.md:12] |
| `FluentValidation` | `12.2.0` | Validate import row/command constraints | [VERIFIED: docs/decisions/versions.md:8] |
| `Hangfire.AspNetCore` / `Hangfire.PostgreSql` | `1.8.25` / `1.21.1` | Background jobs; dashboard gated behind `SecondManager` auth (`T13-07`) | [VERIFIED: docs/decisions/versions.md:24-25] |
| `vite` | `8.4.2` | Frontend build tool | [VERIFIED: frontend/package.json:51] |
| `exceljs` (devDep) | `4.4.0` | Generate/inspect `.xlsx` fixtures in Playwright E2E tests | [VERIFIED: frontend/package.json:47] |
| `@playwright/test` (devDep) | `1.65.2` | 4-viewport E2E acceptance & go-live suite | [VERIFIED: frontend/package.json:39] |

### New Package to Install (`T13-03`)

| Package | Version | Peer Deps / Engines | Purpose | Provenance |
|---|---|---|---|---|
| `vite-plugin-pwa` (devDep) | `2.0.0` | `vite: "^3.1.0 \|\| ^4.0.0 \|\| ^5.0.0 \|\| ^6.0.0 \|\| ^7.0.0 \|\| ^8.0.0"`, `workbox-build: "^7.4.1"`, `workbox-window: "^7.4.1"`, `node: ">=20.19.0"` | Web App Manifest (`"Taza"`), Service Worker registration, offline fallback shell, Workbox `NetworkOnly` rules for `/api/*` and `/hubs/*` | [VERIFIED: npm registry `npm view vite-plugin-pwa`] (modified `2026-10-03T14:13:40.395Z`) |

**Record in `docs/decisions/versions.md`:** Add `vite-plugin-pwa` (`2.0.0`) under `Frontend (dev)` in the same commit as the install.

## Detailed Findings by Workstream

### 1. Data Import (`T13-02`, `UT-13-01..04`, `E2E-13-15..16`)

**Endpoints (SM-only):**
- `POST /api/import/clients?dryRun=true|false` (`multipart/form-data`, field `file`)
- `POST /api/import/opening-stock?dryRun=true|false` (`multipart/form-data`, field `file`)
- **Authorization:** Second Manager (`Role.SecondManager`) only. Note from [PermissionMatrix.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs#L28-L82): `Role.SecondManager` is the only role with `Permissions.All`; `SystemAdmin` only has `Permissions.UsersManage`, while `FirstManager` and `Accountant` also have `Permissions.ClientsManage`. Use `currentUser.Role == Role.SecondManager` (or an SM-only policy / `Permissions.AuditView` which only SM holds — cleaner: add an explicit `RequireSecondManager` policy or check `currentUser.Role == Role.SecondManager` in handler + endpoint). [VERIFIED: backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:12-82]

**Existing Domain & Repository Hooks:**
- `PhoneNormalizer.Normalize(string? phone)` and `PhoneNormalizer.IsValidEthiopian(string? phone)` already exist [VERIFIED: backend/src/Taza.Domain/Clients/PhoneNormalizer.cs:5-53] — normalize Ethiopian numbers (`09`/`07` 10-digit or `+2519`/`+2517` 13-digit).
- `IClientRepository` has `FindPotentialDuplicatesAsync(normalizedPhones, normalizedTin, excludeClientId, ct)` and `AddAsync(client, ct)` [VERIFIED: backend/src/Taza.Application/Features/Clients/IClientRepository.cs:16-22].
- `IStockRepository` currently has `FindItemByIdAsync` and `FindLocationByCodeAsync` but **does not have `FindItemByCodeAsync(string itemCode, CancellationToken)`** [VERIFIED: backend/src/Taza.Application/Features/Stock/IStockRepository.cs:5-16]. Add `FindItemByCodeAsync` (or resolve via `IItemRepository`) so opening-stock import can look up items by code and report row errors for unknown codes (`UT-13-04`).
- `StockLedger.Post(itemLocation, new StockPostRequest(..., Type: StockMovementType.StockIn, Reference: "OPENING", ...))` handles append-only posting [VERIFIED: backend/src/Taza.Domain/Inventory/StockLedger.cs:23-46].

**Excel Parsing & Validation Rules (`ClosedXML`):**
- Parse inside Application/Infrastructure behind an `IImportSpreadsheetReader` (or directly via `ClosedXML` in `Taza.Infrastructure` so unit tests stay fast and clean, or pass parsed rows into the Application handler).
- **Client import template columns** (row 1 header, data starts at row 2): `Name`, `Type` (`individual`/`company`/`ngo`/`gov` matching `ClientType` enum), `Phone` (required, Ethiopian format), `ContactPerson`, `Telegram`, `WhatsApp`, `Email`, `Address`, `Tin`, `CreditLimit`, `Notes`.
- **Client validation:**
  - Row number reported is the **1-based Excel row number** (header = row 1, first data row = row 2).
  - Invalid phone on row `N` -> row error `{ row: N, field: "phone", message: ... }`; if `dryRun=true`, write zero records (`UT-13-01`).
  - Duplicate normalized phone **within the uploaded file** (e.g. rows 2 and 7) -> report **both** row numbers as errors (`UT-13-02`). Also check existing DB duplicates via `DuplicateClientChecker` if desired (report warning or error on conflict).
- **Opening stock import template columns** (row 1 header, data starts at row 2): `ItemCode`, `LocationCode`, `Quantity`, `UnitCost` (optional).
- **Opening stock validation:**
  - Unknown `ItemCode` -> row error `{ row, field: "itemCode", message: ... }` (`UT-13-04`).
  - Unknown `LocationCode` -> row error.
  - Non-positive `Quantity` -> row error.
  - When valid and `dryRun=false`, post `StockMovementType.StockIn` with `Reference = "OPENING"` inside a single transaction via `IUnitOfWork.WithTransactionAsync` (`UT-13-03`).
- **Response shape:** `{ dryRun: bool, totalRows: int, importedCount: int, errors: [{ row: int, field: string, message: string }] }`. Return `200 OK` on dry-run (or `400` if preferred on non-dry-run errors — `200 OK` with `errors[]` for `dryRun=true` matches `E2E-13-15` cleanly; when `dryRun=false` and `errors.Count > 0`, perform **zero writes** and return `400` / `ProblemDetails` or `422` with `errors` extension).
- **Fixtures:** Generate `frontend/e2e/fixtures/clients.xlsx` (valid 20 clients + optional bad-row fixture or helper) and `frontend/e2e/fixtures/opening-stock.xlsx` using `exceljs` (`4.4.0`) already in `frontend/package.json`.

### 2. PWA (`T13-03`, `E2E-13-17`)

- **Package:** `vite-plugin-pwa@2.0.0` (verified peer-compatible with `vite@^8.4.2`).
- **Existing icon assets in `frontend/public/`:**
  - `taza-mark.png` (8,547 bytes)
  - `taza-mark-white.png` (5,240 bytes)
  - `taza-logo.png` (23,863 bytes)
  - `taza-logo-white.png` (14,603 bytes)
  [VERIFIED: directory listing of `frontend/public/`]
- **Icons:** Generate square PWA icons (`pwa-192x192.png`, `pwa-512x512.png`, `pwa-512x512-maskable.png`) from `frontend/public/taza-mark.png` (transparent mark) and place in `frontend/public/`.
- **Manifest:** `name: "Taza"`, `short_name: "Taza"`, `display: "standalone"`, `start_url: "/"`, `theme_color` / `background_color` matching `frontend/src/theme.ts`.
- **Offline fallback page:** `frontend/public/offline.html` displaying `"No connection"` (bilingual EN/AM optional, must include literal `"No connection"` per `T13-03`).
- **Critical Workbox security rule (zero price leakage):**
  - `navigateFallback: '/index.html'` with `navigateFallbackDenylist: [/^\/api\//, /^\/hubs\//, /^\/openapi\//, /^\/hangfire/]`.
  - `runtimeCaching`:
    - `{ urlPattern: ({ url }) => url.pathname.startsWith('/api/'), handler: 'NetworkOnly' }`
    - `{ urlPattern: ({ url }) => url.pathname.startsWith('/hubs/'), handler: 'NetworkOnly' }`
    - `{ urlPattern: ({ url }) => url.pathname.startsWith('/openapi/'), handler: 'NetworkOnly' }`
  - In `frontend/nginx.conf`, serve `sw.js` and `manifest.webmanifest` with `Cache-Control: no-cache` so updates propagate immediately.
- **Note on `E2E-13-17`:** Service worker registration happens on production builds (`vite build` served by nginx, which is how `docker-compose.test.yml` runs).

### 3. Security (`T13-04`, `UT-13-05`, `E2E-13-18`)

- **Current vulnerability audit (run this session):**
  - `dotnet list backend/Taza.sln package --vulnerable`: **0 vulnerable packages** across all 6 projects (`Taza.Domain`, `Taza.Application`, `Taza.Infrastructure`, `Taza.Api`, `Taza.Domain.Tests`, `Taza.Application.Tests`). [VERIFIED: CLI output]
  - `npm --prefix frontend audit --omit=dev`: **found 0 vulnerabilities**. [VERIFIED: CLI output]
- **API `SecurityHeadersMiddleware` (`backend/src/Taza.Api/Middleware/SecurityHeadersMiddleware.cs`):**
  - Register right after `ExceptionHandlingMiddleware` in `Program.cs`.
  - Always set:
    - `X-Content-Type-Options: nosniff`
    - `X-Frame-Options: DENY`
    - `Referrer-Policy: strict-origin-when-cross-origin`
    - `Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self' data:; connect-src 'self' ws: wss:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'`
  - Set `Strict-Transport-Security: max-age=31536000; includeSubDomains` when `!env.IsDevelopment() && !env.IsEnvironment("Testing")` (or controlled via `Security:EnableHsts` config flag so `E2E-13-18` can assert HSTS in prod profile).
  - Use `context.Response.OnStarting` or set headers before `await next(context)` (setting before `next(context)` guarantees `UT-13-05` sees them even with a minimal test `RequestDelegate` that doesn't trigger `OnStarting`).
- **Nginx headers (`frontend/nginx.conf`):**
  - Add `add_header X-Content-Type-Options "nosniff" always;`, `add_header X-Frame-Options "DENY" always;`, `add_header Referrer-Policy "strict-origin-when-cross-origin" always;`, and matching `Content-Security-Policy` (`frame-ancestors 'none'`) on `location /` (and `location /api/` without duplicating if API already sets them, or consistently with `proxy_hide_header` — simplest is setting on `server` or `location /` so both `GET /` and `GET /api/health` return them cleanly).
  - Keep `client_max_body_size 250m;` (already set in [nginx.conf](file:///d:/project/Taza%20Printing/frontend/nginx.conf#L8)).
- **CORS lockdown (`Taza.Api/Program.cs`):**
  - Read `Cors:AllowedOrigins` (string array, env `Cors__AllowedOrigins__0=https://app.example.com`).
  - Only allow explicitly configured origins with `AllowCredentials()`, `AllowAnyHeader()`, `AllowAnyMethod()`. Never use `AllowAnyOrigin()` with credentials.
- **Hangfire Dashboard SM Auth (`T13-07`):**
  - Mount `app.UseHangfireDashboard("/hangfire", new DashboardOptions { Authorization = [new SecondManagerHangfireAuthFilter()] })` inside the existing Hangfire enabled block in `Program.cs`.
  - In `SecondManagerHangfireAuthFilter : IDashboardAuthorizationFilter`: authenticate from HTTP context (`HttpContext.User` / JWT or cookie) and allow **only** `Role.SecondManager`. Return `false` (401/403) otherwise.
- **Login Rate Limit:**
  - Already implemented in `AuthEndpoints.cs` (`AUTH_RATE_LIMITED` -> HTTP `429 Too Many Requests` + `Retry-After` header) [VERIFIED: backend/src/Taza.Api/Endpoints/AuthEndpoints.cs:46-54]. Verify in `p13-golive.spec.ts` or existing P01 tests.
- **Secrets via environment:** Ensure `docker-compose.prod.yml` uses `${VAR:?required}` syntax for `POSTGRES_PASSWORD`, `MINIO_ROOT_PASSWORD`, `JWT_SIGNING_KEY`, `TELEGRAM_BOT_TOKEN`, etc. — zero hardcoded prod secrets.

### 4. Production Compose & Backups (`T13-06`, `T13-07`)

- **`docker-compose.prod.yml`:**
  - Services: `postgres` (`postgres:17-alpine`), `minio` (`./infra/minio`), `api` (`./backend`, `ASPNETCORE_ENVIRONMENT=Production`, `Auth__SeedDemoUsers=false`), `nginx` (`./frontend`, ports `80:80` and `443:443`, TLS cert volume from Let's Encrypt `/etc/letsencrypt`), optional `certbot` profile for automated issuance/renewal.
  - Required env vars (documented in `.env.prod.example`, gitignored real `.env.prod`).
  - Health checks matching `docker-compose.yml` (`pg_isready`, MinIO live, `/api/health/ready`).
  - JSON log rotation on every service:
    ```yaml
    logging:
      driver: json-file
      options:
        max-size: "10m"
        max-file: "5"
    ```
  - `restart: unless-stopped` on all services.
- **Backup & Restore scripts (`scripts/backup.sh`, `scripts/restore.sh`):**
  - `scripts/backup.sh`: runs `pg_dump -Fc` from the `postgres` container + MinIO mirror (`mc mirror` or `aws s3 sync`) to `$BACKUP_DIR` (or off-server remote target via `rclone`/S3), prunes backups older than 30 days (`find ... -mtime +30 -delete`), logs completion & exit status.
  - `scripts/restore.sh`: takes backup timestamp/archive, runs `pg_restore --clean --if-exists` and restores MinIO objects, verifies table row counts and `/api/health/ready`.
- **Runbook (`docs/runbooks/backup-restore.md`):**
  - Step-by-step nightly cron/systemd timer setup, backup verification, full fresh-VM restore procedure, RTO/RPO targets, and a restore rehearsal log table (timestamp, operator, duration, verification result).

### 5. Performance (`T13-05`)

- **`scripts/seed-perf.sql` (and/or `scripts/seed-perf.ps1`):**
  - Fast PostgreSQL `generate_series(1, 50000)` SQL script inserting 50,000 realistic orders (spread across clients, statuses, floors, dates) directly into PostgreSQL for load testing in seconds.
- **`docs/decisions/perf.md`:**
  - Documents NFR-03 target (`p95 < 2s` for order list and dashboard on throttled 4G profile), benchmark methodology (seeded 50k orders, Playwright/curl or k6 timing table), measured results template/output, and query/index notes (e.g., verify indexes on `orders(status, created_at)`, `orders(client_id)`, `orders(due_date)`).

### 6. Bilingual Manuals (`T13-08`)

- Location: `docs/manuals/`
  - `README.md` (index linking all manuals + screenshot convention)
  - `manager.en.md` / `manager.am.md` (First & Second Manager: order intake, approvals, stock override, reports, imports)
  - `accountant.en.md` / `accountant.am.md` (Invoices, payments, cheques, credit authorization, finance reports)
  - `designer.en.md` / `designer.am.md` (Design queue, proof upload, revisions)
  - `floor.en.md` / `floor.am.md` (Print/Garment Lead & Operator: tickets, output reporting, stock/damage, mobile usage)
- Reference screenshots under `docs/manuals/screenshots/` (captured by Playwright runs or documented placeholder paths ready for CI artifact drops).

### 7. Acceptance Suite (`T13-01`, `E2E-13-01..14`) & Go-Live E2E (`E2E-13-15..20`)

- **`frontend/e2e/tests/acceptance.spec.ts`** — tagged `@P13 @acceptance`, 14 independent tests (`E2E-13-01`..`E2E-13-14`) mapping 1:1 to SRS `AT-01..AT-14`, UI-driven with independent seeds/reset per test, running across all 4 viewports (`desktop`, `tablet`, `mobile`, `small`).
- **`frontend/e2e/tests/p13-golive.spec.ts`:**
  - `E2E-13-15` (`@P13`): SM uploads `fixtures/clients.xlsx` with one bad row -> dry-run lists row error; fix/upload clean 20-client file -> imports 20 clients.
  - `E2E-13-16` (`@P13`): SM imports `fixtures/opening-stock.xlsx` -> balances match file.
  - `E2E-13-17` (`@P13`): mobile project loads app -> `<link rel="manifest">` present, service worker registered, manifest `name === "Taza"`.
  - `E2E-13-18` (`@P13 @api`): `GET /` and `GET /api/health` -> CSP, `X-Content-Type-Options: nosniff` (and HSTS when prod profile header check is enabled).
  - `E2E-13-19` (`@P13 @floor`): crawl every route in the navigation menu for each role on `small` (`360x640`) -> `expectNoHorizontalScroll(page)` passes on all.
  - `E2E-13-20` (`@P13`): full regression command (`npx playwright test`) covering `@P00..@P12` on all 4 viewports.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---|---|---|---|
| `.xlsx` parsing | Custom OpenXML/Zip parser | `ClosedXML` (`0.105.1`, already installed) | Handles shared strings, numeric/date cell types, formulas safely |
| PWA manifest & SW | Manual `sw.js` cache logic | `vite-plugin-pwa` (`2.0.0`) + Workbox | Guarantees precache versioning, `NetworkOnly` enforcement for `/api/*`, and Vite 8 compatibility |
| Phone validation | Regex inside import loop | `PhoneNormalizer.Normalize` / `IsValidEthiopian` | Reuses exact domain rule for Ethiopian `09`/`07`/`+251` numbers |
| Opening stock ledger | Direct SQL/EF inserts into `stock_balances` | `StockLedger.Post` with `StockMovementType.StockIn`, `Reference = "OPENING"` | Preserves append-only ledger invariant |
| E2E XLSX fixtures | Binary blobs committed manually | `exceljs` (`4.4.0`) generator script | Reproducible, inspectable fixtures matching template headers |

## Common Pitfalls

1. **Service worker caching API responses:** Leaving default Workbox runtime caching enabled could cache priced `/api/*` JSON responses and leak them after logout or role change. Always configure explicit `NetworkOnly` rules for `/api/*`, `/hubs/*`, and `/openapi/*`, plus `navigateFallbackDenylist`.
2. **`FirstManager` / `Accountant` accessing import endpoints:** Both have `Permissions.ClientsManage`, so checking `ClientsManage` would violate SM-only requirement (`T13-02`). Enforce `Role.SecondManager` explicitly.
3. **Partial commits on failed import:** If row 7 has an error in `dryRun=false` mode, rows 1–6 must NOT be committed. Validate ALL rows first in memory before opening the write transaction.
4. **CSP blocking Ant Design inline styles or SignalR WebSockets:** AntD v5 CSS-in-JS injects `<style>` tags at runtime, and SignalR uses `ws:`/`wss:`. Include `style-src 'self' 'unsafe-inline'` and `connect-src 'self' ws: wss:` in the CSP header.
5. **Hangfire Dashboard auth on API routes:** Hangfire dashboard uses browser navigation (no `Authorization: Bearer` header). Support `SecondManager` authorization via HTTP cookie or `HttpContext.User`, and never leave the dashboard open with `AllowAll` in Production.
6. **`IStockRepository.FindItemByCodeAsync` missing:** Adding this method to `IStockRepository` and `StockRepository` avoids loading all items or bypassing repository boundaries.

## Validation Architecture

### Test Framework

| Property | Value |
|---|---|
| Backend unit tests | xUnit `2.9.3` + Shouldly `4.3.0` (`[Trait("Phase","P13")]`) |
| Backend quick run | `dotnet test backend/Taza.sln --filter "Phase=P13"` |
| Frontend unit tests | Vitest `5.1.2` (`npm --prefix frontend run test:unit`) |
| E2E tests | Playwright `1.65.2` (4 viewports: `desktop`, `tablet`, `mobile`, `small`) |
| E2E P13 run | `npm --prefix frontend run test:e2e -- --grep "@P13"` |

### Task & Test Map

| Task | Tests | Artifact / Verification |
|---|---|---|
| `T13-01` | `E2E-13-01..14` | `frontend/e2e/tests/acceptance.spec.ts` (`@P13 @acceptance`) |
| `T13-02` | `UT-13-01..04`, `E2E-13-15..16` | `POST /api/import/clients`, `POST /api/import/opening-stock`, `ClientImportTests`, `OpeningStockImportTests`, fixtures `clients.xlsx` & `opening-stock.xlsx` |
| `T13-03` | `E2E-13-17` | `vite-plugin-pwa@2.0.0` in `frontend/vite.config.ts`, icons from `taza-mark.png`, `frontend/public/offline.html`, `docs/decisions/versions.md` |
| `T13-04` | `UT-13-05`, `E2E-13-18` | `SecurityHeadersMiddleware.cs`, `frontend/nginx.conf`, CORS in `Program.cs`, `SecurityHeadersTests`, vulnerability audits (already clean: 0 NuGet, 0 npm) |
| `T13-05` | Manual/scripted benchmark | `scripts/seed-perf.sql`, `docs/decisions/perf.md` (NFR-03 p95 < 2s) |
| `T13-06` | Restore rehearsal | `scripts/backup.sh`, `scripts/restore.sh`, `docs/runbooks/backup-restore.md` |
| `T13-07` | Smoke / config check | `docker-compose.prod.yml`, `.env.prod.example`, Hangfire SM auth filter in `Program.cs` |
| `T13-08` | Review | `docs/manuals/{manager,accountant,designer,floor}.{en,am}.md` |
| Full checks | `E2E-13-19..20` | `frontend/e2e/tests/p13-golive.spec.ts` + full `@P00..@P12` regression |

### Wave 0 Gaps
- `backend/tests/Taza.Application.Tests/Import/ClientImportTests.cs` (`UT-13-01..02`)
- `backend/tests/Taza.Application.Tests/Import/OpeningStockImportTests.cs` (`UT-13-03..04`)
- `backend/tests/Taza.Application.Tests/Security/SecurityHeadersTests.cs` (`UT-13-05`) — or in `Taza.Api` / test project with `Microsoft.AspNetCore.Http`
- `frontend/e2e/fixtures/clients.xlsx` & `frontend/e2e/fixtures/opening-stock.xlsx`
- `frontend/e2e/tests/acceptance.spec.ts`
- `frontend/e2e/tests/p13-golive.spec.ts`

## Sources

- Repo spec: [P13-hardening-golive.md](file:///d:/project/Taza%20Printing/docs/phases/P13-hardening-golive.md)
- Repo versions: [versions.md](file:///d:/project/Taza%20Printing/docs/decisions/versions.md)
- Code inspected: `frontend/package.json`, `frontend/vite.config.ts`, `frontend/nginx.conf`, `docker-compose.yml`, `docker-compose.test.yml`, `backend/src/Taza.Api/Program.cs`, `backend/src/Taza.Api/Dockerfile`, `backend/src/Taza.Api/Endpoints/AuthEndpoints.cs`, `backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs`, `backend/src/Taza.Application/Features/Clients/*`, `backend/src/Taza.Application/Features/Stock/*`, `backend/src/Taza.Domain/Clients/PhoneNormalizer.cs`, `backend/src/Taza.Domain/Inventory/StockLedger.cs`, `backend/src/Taza.Infrastructure/Documents/XlsxReportExporter.cs`, `frontend/e2e/support/{auth,helpers}.ts`
- Registry verification: `npm view vite-plugin-pwa version peerDependencies engines time.modified --json` -> `2.0.0` (Vite 8 supported)
- Security audits: `dotnet list backend/Taza.sln package --vulnerable` (0 vulnerabilities), `npm --prefix frontend audit --omit=dev` (0 vulnerabilities)

## Metadata

**Confidence breakdown:**
- Data import: HIGH — existing `ClosedXML`, `PhoneNormalizer`, `StockLedger.Post` verified directly in repo
- PWA (`vite-plugin-pwa` vs Vite 8): HIGH — verified directly against npm registry (`2.0.0` peers include `^8.0.0`)
- Security & audits: HIGH — both vulnerability audits run and clean this session
- Prod compose / backups / perf / manuals: HIGH — standard Docker/Postgres/MinIO operational artifacts matching existing compose setup

**Research date:** 2026-12-23
**Valid until:** 2027-01-22
