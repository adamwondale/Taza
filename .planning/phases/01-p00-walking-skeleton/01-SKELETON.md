# Walking Skeleton — Taza

**Phase:** 1
**Generated:** 2026-12-10

## Capability Proven End-to-End

A visitor opening the deployed app at `/` is redirected to `/login` rendering the Taza logo (`login-logo`) and `"Taza"` heading, can switch between desktop `nav-sider` and mobile `nav-menu-button`/`nav-drawer` navigation on `/_shell` across all 4 viewports with zero horizontal scroll, and queries live `/api/health`, PostgreSQL-backed `/api/health/ready`, and RFC 7807 `ProblemDetails` 404 endpoints behind Nginx.

## Architectural Decisions

| Decision | Choice | Rationale |
|---|---|---|
| Framework | .NET 10 ASP.NET Core Web API (Clean Architecture + vertical `Features/` & `Endpoints/` slices) + React 18 + TypeScript (`strict: true`) + Refine 5 (`@refinedev/antd@6`, `antd@5.x`, `react-router@7`) | Repo-mandated stack (`docs/00-master-plan.md`, `docs/02-backend-guide.md`, `docs/03-frontend-guide.md`); keeps business rules/RBAC in C# API while Refine/AntD 5 delivers responsive mobile-first admin/floor UIs and `openapi-typescript` generates typed clients from `/openapi/v1.json`. |
| Data layer | PostgreSQL 17 (`postgres:17-alpine`) + EF Core 10 + Npgsql (`UseSnakeCaseNamingConvention()`) + `TazaDbContext` (`InitialCreate` migration) + MinIO S3 container | Enforces snake_case relational schema, `Guid.CreateVersion7()` UUID v7 keys, explicit `SELECT ... FOR UPDATE` ledger transactions in later phases, and S3-compatible file storage starting in `P04`. |
| Auth | Deferred to `P01`; `P00` reserves `Taza.Application/Common/Auth/`, `Taza.Infrastructure`, and `TestSupportEndpoints` (`ASPNETCORE_ENVIRONMENT=Testing` only) | Preserves clean Phase 1 walking-skeleton scope while creating exact extension seams for `PermissionMatrix`, `ICurrentUser`, `UserAuthSnapshot`, and `[PriceField]` redaction in `P01` without restructuring. |
| Deployment target | Docker Compose (`nginx:1.27-alpine`, `api` on `mcr.microsoft.com/dotnet/aspnet:10.0` with `TZ=Africa/Addis_Ababa` & Linux/Ethiopic fonts, `postgres:17-alpine`, `minio`) + GitHub Actions CI | Matches `docker-compose.test.yml` and local `scripts/verify-phase.ps1` execution so CI, local verification, and 4-viewport Playwright (`desktop`, `tablet`, `mobile`, `small`) run against identical containerized services. |
| Directory layout | `backend/Taza.sln` (`Domain`, `Application`, `Infrastructure`, `Api`, `Domain.Tests`, `Application.Tests`) + `frontend/src/{api,providers,components,pages}` + `frontend/e2e/{support,tests}` + `scripts/` | Vertical feature slices inside Clean Architecture (`Taza.Domain` zero dependencies; `Taza.Application` depends on `Domain`; `Infrastructure` & `Api` depend on `Application`) paired with Refine `providers/`, responsive primitives, and Playwright helpers. |

## Stack Touched in Phase 1

- [ ] Project scaffold (`backend/Taza.sln` with 4 src + 2 test projects, `Directory.Build.props`, `.editorconfig`, Vite + React + TypeScript + ESLint `i18next` + Vitest + Playwright 4-viewport harness, `docs/decisions/versions.md`)
- [ ] Routing — real backend routes (`GET /api/health`, `GET /api/health/ready`, `/openapi/v1.json`, `Testing`-only `POST /api/test/reset`, RFC 7807 404 fallback) and frontend routes (`/` → `/login`, `/login`, `/_shell`)
- [ ] Database — PostgreSQL `TazaDbContext` with `InitialCreate` migration executed on API startup and real PostgreSQL connectivity check (`CanConnectAsync`) via `GET /api/health/ready` (zero business writes in `P00` per spec; `POST /api/test/reset` is a `Testing`-only 204 stub until `P01` seeds users)
- [ ] UI — `/login` brand shell (`login-logo`, `"Taza"`), `/_shell` responsive `AppLayout` (`nav-sider` ≥ lg, `nav-menu-button` + `nav-drawer` < lg), `en.json`/`am.json` i18n scaffold with `@fontsource/noto-sans-ethiopic`, `<ResponsiveList>`, `<MobileActionBar>`, and `openapi-fetch` client wired to `/api`
- [ ] Deployment — `docker-compose.yml` (dev), `docker-compose.test.yml` (Nginx `:8080` → API `:5000` + PostgreSQL + MinIO), `scripts/verify-phase.ps1`, and `.github/workflows/ci.yml`

## Out of Scope (Deferred to Later Slices)

- User authentication, ASP.NET Core Identity, JWT/refresh cookies, login rate limiting, `PermissionMatrix`, `UserAuthSnapshot`, `[PriceField]` redaction, user admin, and Ethiopian calendar / language switcher UI (`P01`)
- Clients, bilingual item catalog, `STORE_2F`/`STORE_6F` locations, and suppliers (`P02`)
- Order intake (`TZ-YYYY-NNNNN`), quotations, garment size breakdowns, and `OrderStateMachine` (`P03`)
- MinIO `IFileStore` uploads, proof versioning, and Gate 1 design approvals (`P04`)
- Append-only `StockLedger`, transfers, damage requests, stock counts, and alerts (`P05`)
- Order `MaterialRequirement` lines, deadlock-free reservations, and client-supplied materials (`P06`)
- Floor-routed sample production tickets (`/floor`) and Gate 2 sample approvals (`P07`)
- Mass production authorization, bulk stock issue, and daily output logging (`P08`)
- Invoices, append-only `Payment` rows/reversals, cheque clearing, credit authorization, and real `IDepositPolicy` (`P09`)
- Partial/full deliveries, early SM closure, `ORDER_LOCKED` immutability, and cancellation cleanup (`P10`)
- Transactional `NotificationOutbox`, Hangfire scheduled reminders, SignalR `/hubs/notifications`, and Telegram Bot pairing (`P11`)
- Role dashboards, 11 XLSX/PDF/JSON reports, bilingual QuestPDF Quotation/Delivery Note PDFs, linked orders, and `AuditLog` viewer (`P12`)
- Excel opening data import, `vite-plugin-pwa` offline shell activation, backup/restore rehearsal, production HTTPS/CSP hardening, and full `AT-01`..`AT-14` sign-off (`P13`)

## Subsequent Slice Plan

Each later phase adds one vertical slice on top of this skeleton without altering its architectural decisions:

- Phase 2 (`P01`): Identity + JWT + `UserAuthSnapshot`, 9-role belt-and-suspenders RBAC, `[PriceField]` redaction, user admin, Amharic/English switch, and Ethiopian calendar (`<DualDate>`).
- Phase 3 (`P02`): Client directory, item catalog with `STORE_2F`/`STORE_6F` reorder levels, and suppliers.
- Phase 4 (`P03`): Printing & Garment order intake (`TZ-YYYY-NNNNN`), server-computed quotations, and `OrderStateMachine` lifecycle.
- Phase 5 (`P04`): MinIO `IFileStore`, designer queue, proof versioning, and Gate 1 approval flow.
- Phase 6 (`P05`): Append-only `StockLedger` with `SELECT ... FOR UPDATE`, transfers, damage approval, and stock counts.
- Phase 7 (`P06`): Order `MaterialRequirement` lines, atomic reservations, derived `MaterialStatus`, and auto-allocation.
- Phase 8 (`P07`): Floor-routed sample tickets (`2F`/`6F`), mobile floor queue (`360×640`), and Gate 2 approval.
- Phase 9 (`P08`): Second Manager mass production authorization, bulk issue, and daily good/waste output logging.
- Phase 10 (`P09`): Deposit/final invoices, immutable payments + reversals, cheque lifecycle, and credit authorization.
- Phase 11 (`P10`): Partial/full deliveries, early SM closure, `ORDER_LOCKED` immutability, and cancellation cleanup.
- Phase 12 (`P11`): Transactional `NotificationOutbox`, Hangfire `08:00 EAT` reminders, SignalR push, and Telegram Bot pairing.
- Phase 13 (`P12`): Role dashboards, 11 XLSX/PDF/JSON reports, bilingual Quotation/Delivery Note PDFs, and `AuditLog` viewer.
- Phase 14 (`P13`): Excel opening import, PWA shell, backup/restore rehearsal, security hardening, and `AT-01`..`AT-14` acceptance.
