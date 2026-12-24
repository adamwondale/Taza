# Taza

## What This Is

Order, production, and inventory management web application for **Taza Printing and Advertising**. It tracks every printing and garment job from client intake through quotation, design proof approval, sample production and approval, material allocation, mass production, billing/payments, and delivery closure—supporting Amharic and English interfaces, Ethiopian and Gregorian calendars, and mobile-first floor workflows on 2nd floor (printing) and 6th floor (garment).

## Core Value

Every order moves through enforced state-machine gates with strict role-based access control, append-only stock and payment ledgers, and zero price leakage to designers or floor staff.

## Business Context

- **Customer**: Internal staff at Taza Printing and Advertising (~15–30 users: First Manager, Second Manager, Designers, Accountant, 2nd-floor Print Lead/Operators, 6th-floor Garment Lead/Operators, System Admin).
- **Revenue model**: Internal operations platform managing B2B/B2C printing and garment production jobs (currency: ETB).
- **Success metric**: End-to-end order traceability from intake to delivery/payment with all AT-01..AT-14 acceptance tests passing across 4 viewports.
- **Strategy notes**: Source of truth is `Taza_SRS_v0.1.docx` (kept outside git) and summarized in `docs/00-master-plan.md` through `docs/phases/P13-hardening-golive.md`.

## Current State

**Shipped:** `v1.0 MVP` (2026-12-24) — 15 phases (`P00`–`P13` + `14.1`), 40/40 plans, 34/34 v1 requirements validated.
- Backend: `dotnet build` 0 warnings/0 errors, `dotnet format --verify-no-changes` exit 0, **362/362** backend tests passing (`207` Domain, `155` Application), 0 vulnerable NuGet packages.
- Frontend: `lint`, `typecheck`, **4/4** Vitest tests passing, clean Vite + PWA build, 0 production npm vulnerabilities, `frontend/src/theme.ts` untouched.
- E2E: Full `P00`–`P13` Playwright suite (`E2E-13-20`) **574/575** passed + `[tablet] E2E-10-09` **1/1** passed after `topRight` → `bottomRight` SignalR toast fix.
- Operational sign-off items remaining on live target VM: 3 consecutive CI runs, timed backup/restore rehearsal, live 50k-order p95 perf report, and First/Second Manager manual & SRS sign-off.

## Next Milestone Goals (`v2.0` / R2)

- **R2-01:** Direct counter sales of printing materials
- **R2-02:** Formal Purchase Order (PO) workflow and supplier payables
- **R2-03:** Stock valuation reporting and enforced client credit limits

## Requirements

### Validated

- [x] **Infrastructure & Skeleton (P00):** .NET 10 Clean Architecture backend, PostgreSQL + EF Core, MinIO, Docker Compose, Refine + Ant Design frontend, i18n scaffold, Playwright 4-viewport harness, CI — *v1.0*
- [x] **Auth, RBAC, Language & Calendar (P01):** ASP.NET Core Identity + JWT + `UserAuthSnapshot` validation cache, static `PermissionMatrix` across 9 roles, belt-and-suspenders `Api` + `ICurrentUser` handler enforcement, `[PriceField]` JSON redaction, user admin, Amharic/English + Ethiopian/Gregorian dates — *v1.0*
- [x] **Master Data (P02):** Clients (with duplicate phone warning), item catalog, 2nd/6th floor store locations — *v1.0*
- [x] **Order Intake & State Machine Core (P03):** Orders (`TZ-YYYY-NNNNN`) with print/garment/service lines (mixed orders), payment terms, list/board, hold/resume/cancel — *v1.0*
- [x] **Design & Gate 1 (P04):** Design queue, proof versioning, share log, client design approval gate — *v1.0*
- [x] **Inventory (P05):** Append-only `StockLedger`, stock in, damage approval, transfers, stock counts, low/out-of-stock alerts — *v1.0*
- [x] **Materials & Allocation (P06):** Material requirements, Taza stock reservation, shortage detection, client-supplied material receipts — *v1.0*
- [x] **Samples & Gate 2 (P07):** Floor-routed sample tickets, mobile floor UI, sample photo evidence, client sample approval/skip — *v1.0*
- [x] **Mass Production (P08):** Second Manager authorization gate, stock issue on start, output logging, completion & override — *v1.0*
- [x] **Billing & Payments (P09):** Invoices, immutable payment rows (cash/bank transfer/cheque), deposit gates, credit authorization, refunds — *v1.0*
- [x] **Delivery & Closure (P10):** Delivery records, partial deliveries, order closure, cancellation side effects — *v1.0*
- [x] **Notifications (P11):** In-app real-time SignalR (price-safe payloads), Telegram bot alerts, reminders via Hangfire — *v1.0*
- [x] **Dashboards, Reports & Audit (P12):** Role dashboards, ClosedXML XLSX & QuestPDF exports, quotation/delivery PDFs, full audit log — *v1.0*
- [x] **Hardening & Go-Live (P13 + 14.1):** Full AT-01..AT-14 suite, data import, backup/restore scripts & runbook, PWA, security hardening, all 21 P11 matrix notification senders, and live deposit evaluation across all order mutation responses — *v1.0*

### Active

_(None yet — run `/gsd-new-milestone` to define `v2.0` requirements.)_

### Out of Scope

- Direct counter sales of printing materials, purchase-order workflow, supplier payables — deferred to R2
- Tenders, advertising, newspaper printing, EGP, event planning, interior design — deferred to R3
- Official government tax invoicing, client self-service portal, payroll/HR/general ledger — explicitly excluded from MVP

## Context

- Full `v1.0 MVP` application shipped in `backend/` (.NET 10 Web API, PostgreSQL/EF Core, MinIO, Hangfire, SignalR, ClosedXML, QuestPDF) and `frontend/` (React 19, Vite 8, Refine, Ant Design 5, `react-i18next`, `vite-plugin-pwa`).
- Planning docs in `docs/` (`00-master-plan.md` through `docs/phases/P13-hardening-golive.md`) and `docs/manuals/` (8 bilingual role manuals) serve as operational reference.
- Historical milestone artifacts are archived under `.planning/milestones/v1.0-*`.

## Constraints

- **Tech stack**: .NET 10 / ASP.NET Core Web API, PostgreSQL + EF Core, Hangfire, SignalR, MinIO (S3), ClosedXML, QuestPDF; React + Vite + Refine + Ant Design + react-i18next (`am`/`en`) — per `docs/00-master-plan.md`
- **TDD mandatory**: Tests listed in each phase file (`UT-*`, `VT-*`, `E2E-*`) must be written first and fail before implementation code — per `docs/01-conventions-and-tdd.md`
- **Mobile-first**: Every E2E test runs across desktop (`1366x768`), tablet (`768x1024`), mobile (`393x851`), and small (`360x640`) with zero horizontal scroll
- **API-owned rules**: All business logic, state transitions, permissions, and price redaction live in the C# API; frontend only displays data and calls endpoints
- **Append-only ledgers**: Stock movements and payments are never edited or deleted; corrections use reversal entries

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| Clean Architecture (`Domain`, `Application`, `Infrastructure`, `Api`) with vertical `Features/` & `Endpoints/` slices | Preserves strict dependency direction (`Domain` pure) while keeping each capability (`Auth`, `Users`, `Orders`) cohesive | — Pending |
| Belt-and-suspenders RBAC (`Taza.Api` policies + `ICurrentUser` in `Taza.Application` handlers) | Route policies block unauthorized calls early; handler checks enforce floor/ownership and keep `Taza.Application.Tests` self-contained without HTTP | — Pending |
| Lightweight JWT + per-request cached `UserAuthSnapshot` (`IsActive`, `Role`, `Floor`, `SecurityStamp`) | Instant lockout on deactivation or role/floor change without hitting PostgreSQL on every request | — Pending |
| `[PriceField]` attribute + `System.Text.Json` contract modifier (`ShouldSerialize`) | Completely omits money properties (not `null`) when caller lacks `prices.view`, preserving one OpenAPI schema for `npm run gen:api` | — Pending |

## Evolution

This document evolves at phase transitions and milestone boundaries.

**After each phase transition** (via `/gsd-transition`):
1. Requirements invalidated? → Move to Out of Scope with reason
2. Requirements validated? → Move to Validated with phase reference
3. New requirements emerged? → Add to Active
4. Decisions to log? → Add to Key Decisions
5. "What This Is" still accurate? → Update if drifted

**After each milestone** (via `/gsd-complete-milestone`):
1. Full review of all sections
2. Core Value check — still the right priority?
3. Audit Out of Scope — reasons still valid?
4. Update Context with current state

---
*Last updated: 2026-12-24 after v1.0 MVP shipped*
