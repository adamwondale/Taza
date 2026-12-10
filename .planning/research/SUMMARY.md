# Project Research Summary

**Project:** Taza (Taza Printing and Advertising)
**Domain:** Internal Printing & Garment Order, Production & Inventory Management Web Application
**Researched:** 2026-12-10
**Confidence:** HIGH (domain, architecture, RBAC, state machine, and `P00`–`P13` roadmap explicitly specified in repo docs; MEDIUM on third-party library integration mechanics; LOW on exact patch versions until pinned in `docs/decisions/versions.md` during `P00`)

## Executive Summary

Taza is an internal operations platform for a 15–30 person printing and garment job shop in Ethiopia, replacing paper and spreadsheet tracking from client intake through quotation, two-gate client approvals (design proof and physical sample), multi-store material allocation (`STORE_2F` printing on 2nd floor, `STORE_6F` garment on 6th floor), mass production output logging, append-only billing/cheques, and delivery closure. Rather than adapting a generic print MIS or ERP—which typically lacks native Amharic/Ethiopic dual-calendar support, garment size workflows, two-gate sample loopback, and strict floor-role price secrecy—the research supports building a modular Clean Architecture monolith on **.NET 10** (`Taza.Domain`, `Taza.Application`, `Taza.Infrastructure`, `Taza.Api`) paired with a **React + Vite + TypeScript + Refine + Ant Design (`antd` v5)** single-page frontend, **PostgreSQL**, **MinIO (S3)**, **Hangfire**, and **SignalR**.

The recommended engineering approach centers on server-owned invariants and belt-and-suspenders authorization. All order lifecycle transitions, `allowedActions` projections, and guards live in a static `OrderStateMachine` in `Taza.Domain` validated by unit tests against `PermissionMatrix` (`Taza.Application`). Stock and payment balances are strictly append-only (`StockLedger.Post` under PostgreSQL `SELECT ... FOR UPDATE` row locks, and immutable `Payment` + reversal rows). Price secrecy (`prices.view`) is enforced at serialization time using a `[PriceField]` attribute and `System.Text.Json` `DefaultJsonTypeInfoResolver` modifier that omits money keys completely (never returning `null` or `0`) while an `.NET 10` `IOpenApiSchemaTransformer` marks those fields optional (`?:`) in generated TypeScript types.

The main implementation risks identified in research are: (1) stale JWT permissions after user deactivation or role/floor changes; (2) `[PriceField]` caching bugs in `System.Text.Json`, TypeScript runtime crashes if OpenAPI emits required money fields, or WebSocket price leaks via SignalR outside `HttpContext`; (3) EF Core `SELECT ... FOR UPDATE` staleness or multi-line deadlocks during concurrent stock reservations; (4) Ethiopian `Pagume 6` leap-year and `Africa/Addis_Ababa` (`EAT`) timezone drift; and (5) Ant Design horizontal overflow or touch-target failures on `360×640` mobile floor devices. Addressing these foundations upfront in `P00`–`P01` and enforcing the mandatory TDD and 4-viewport Playwright gates per phase prevents costly late-stage rework.

## Key Findings

### Recommended Stack

See [STACK.md](file:///D:/project/Taza%20Printing/.planning/research/STACK.md) for full package matrix, alternatives, and version compatibility constraints.

**Core technologies:**
- **.NET 10 / ASP.NET Core Web API (`net10.0`, LTS):** Clean Architecture monolith, ASP.NET Core Identity + JWT Bearer (`15m` access + `httpOnly` refresh), native `TimeProvider`, `Guid.CreateVersion7()`, SignalR, and built-in `Microsoft.AspNetCore.OpenApi` (avoiding `Swashbuckle.AspNetCore` and deprecated `FluentValidation.AspNetCore`).
- **PostgreSQL (`17.x`) + EF Core + Npgsql (`10.0.x`):** Primary ACID relational store (`snake_case` via `EFCore.NamingConventions`), `jsonb` snapshots, `SELECT ... FOR UPDATE` stock locking, and `Hangfire.PostgreSql` job/outbox persistence (eliminating Redis for 15–30 users).
- **React + Vite + TypeScript (`strict: true`) + `@refinedev/antd` (`5.x`) + `antd` (`^5.23.0`):** Admin/operations SPA wired via `openapi-typescript` + `openapi-fetch` (`npm run gen:api`). Pin `antd` to v5 to avoid dual-package conflicts with `@refinedev/antd`, and avoid third-party UI kits (MUI/Tailwind/Chakra).
- **Supporting services & libraries:** `FluentValidation` v12, `AWSSDK.S3` (or `Minio`) for S3 file storage, `Hangfire` + `Telegram.Bot` v22 + SignalR for outbox notifications, `QuestPDF` (with bundled `Noto Sans Ethiopic` TTF) + `ClosedXML` (with Linux font packages) for PDF/XLSX exports, `react-i18next` (`am`/`en`), `vite-plugin-pwa` (app-shell only; `NetworkOnly` on `/api/*`), and xUnit/Shouldly/Vitest/Playwright + ExcelJS for TDD.

### Expected Features

See [FEATURES.md](file:///D:/project/Taza%20Printing/.planning/research/FEATURES.md) for the complete MVP inventory, dependency graph, and competitor comparison.

**Must have (table stakes across `P00`–`P13`):**
- Auth/session management with instant deactivation and user admin (`P01`), client/supplier master data with Ethiopian phone validation & duplicate warning (`P02`), and item catalog with `STORE_2F`/`STORE_6F` thresholds (`P02`).
- Order intake (`TZ-YYYY-NNNNN`), quotations, hold/resume/cancel (`P03`), design proof versioning + Gate 1 (`P04`), per-store append-only inventory with transfers/damage/counts (`P05`), and atomic material allocation + client material receipts (`P06`).
- Sample production tracking + Gate 2 (`P07`), SM-authorized mass production + daily good/waste output logging (`P08`), invoicing, cash/transfer/cheque lifecycle, credit authorization & refunds (`P09`), and partial/full delivery closure + order lock (`P10`).
- Transactional outbox notifications (SignalR + Telegram + Hangfire `08:00 EAT` reminders) (`P11`), role dashboards, 11 XLSX/PDF reports, quotation/delivery PDFs, audit log viewer (`P12`), and opening data import, PWA shell, backups, and `AT-01`..`AT-14` (`P13`).

**Should have (Taza differentiators):**
- Belt-and-suspenders 9-role RBAC (`Api` policies + `ICurrentUser` handler scope) and physical 2nd/6th floor ticket & store isolation.
- Enforced two-gate client approval (`AwaitingDesignApproval` and `AwaitingSampleApproval` with `scope=sample` vs. `scope=design` loopback or `skip-sample`).
- Zero-leak `[PriceField]` JSON redaction, API-owned `OrderStateMachine` with `allowedActions`, append-only stock/payment ledgers, bilingual Amharic/English + dual Ethiopian/Gregorian calendar, and `360×640` mobile-first floor UI.

**Defer (v2+ / R2 & R3 / Excluded):**
- **R2:** Direct counter sales of printing materials, formal Purchase Order (PO) workflow, supplier payables, stock valuation report, and enforced client credit limits.
- **R3:** Tenders, advertising, newspaper printing, EGP, event planning, and interior design.
- **Excluded:** Official government tax invoicing (ERCA fiscal integration), external client self-service portal, payroll/HR/general ledger, SMS/email notifications, and offline API caching.

### Architecture Approach

See [ARCHITECTURE.md](file:///D:/project/Taza%20Printing/.planning/research/ARCHITECTURE.md) for system diagrams, vertical slice layout, and data flows.

Taza uses a Clean Architecture monolith (`Domain ← Application ← Infrastructure / Api`) organized internally by vertical feature slices (`Features/` and `Endpoints/`) paired with a Refine SPA (`frontend/`), served behind Nginx in Docker Compose (`nginx`, `api`, `postgres`, `minio`).

**Major components:**
1. **`Taza.Domain`:** Dependency-free core holding aggregates, UUID v7 entities, `EthiopianCalendar`, `Result<T>`/`DomainError`, static `OrderStateMachine` (15 statuses, guards, `allowedActions`, `DomainEvent`s), `StockLedger`, and `PaymentRules`.
2. **`Taza.Application`:** Vertical `Features/` commands/queries/validators, `PermissionMatrix`, `ICurrentUser` floor/ownership checks, `[PriceField]` attribute, and port interfaces (`IUnitOfWork`, `IFileStore`, `INotifier`, `ITelegramSender`, `IOrderNumberGenerator`, `IDepositPolicy`).
3. **`Taza.Infrastructure` & `Taza.Api`:** EF Core Npgsql `DbContext` (`snake_case`, `AuditLog` `SaveChanges` interceptor, `SELECT ... FOR UPDATE` helpers), ASP.NET Identity + `UserAuthSnapshot` validation in `JwtBearerEvents.OnTokenValidated`, `DefaultJsonTypeInfoResolver` `[PriceField]` modifier + `IOpenApiSchemaTransformer`, RFC 7807 `ProblemDetails` code mapper, Hangfire outbox/reminder workers, SignalR `/hubs/notifications`, MinIO, Telegram Bot, ClosedXML/QuestPDF, and `Testing`-only `/api/test/*` endpoints.
4. **`frontend/`:** Refine (`dataProvider`, `authProvider`, `accessControlProvider`), generated OpenAPI client (`npm run gen:api`), `react-i18next` (`am`/`en`), `<ResponsiveList>`, `<MobileActionBar>`, `<DualDate>`, `<Money>`, `<AllowedActions>`, and 4-viewport Playwright harness.

### Critical Pitfalls

See [PITFALLS.md](file:///D:/project/Taza%20Printing/.planning/research/PITFALLS.md) for all 8 critical pitfalls, warning signs, and recovery strategies.

1. **Stale JWT claims after deactivation or role/floor change** — Populate `ICurrentUser` in `JwtBearerEvents.OnTokenValidated` from a `UserAuthSnapshot` cache, validate `IsActive` + `SecurityStamp`, revoke refresh tokens and evict cache on user mutations, and disconnect active SignalR sessions (`P01`, `P11`).
2. **`[PriceField]` `System.Text.Json` caching, OpenAPI `?:` mismatch, and SignalR price leaks** — Evaluate `ICurrentUser.HasPermission("prices.view")` dynamically inside `prop.ShouldSerialize` (failing closed when `HttpContext` is null), remove `[PriceField]` keys from OpenAPI `required` via `IOpenApiSchemaTransformer`, render money exclusively via `<Money />`, and send only non-priced, per-recipient localized payloads over user-scoped SignalR groups `user:{userId}` (`P01`, `P03`, `P11`).
3. **`OrderStateMachine` vs `PermissionMatrix` drift & missing floor context** — Enforce a unit test verifying every state-machine role transition matches `PermissionMatrix`, and pass actor floor/assignment context into `AllowedActions` (`P03`–`P10`).
4. **EF Core `SELECT ... FOR UPDATE` stale tracking & multi-line deadlocks** — Begin an explicit `IDbContextTransaction`, sort `(ItemId, LocationId)` deterministically, and issue `FromSqlInterpolated(... FOR UPDATE)` *before* EF Core loads `ItemLocation` into the change tracker; back with PostgreSQL `CHECK` constraints (`P05`, `P06`, `P08`).
5. **Ethiopian `Pagume 6` leap-year, `EAT` timezone, and `360×640` mobile regressions** — Use verified JDN math tested across `2020–2030` (`UT-01-12` + Vitest), centralize `"Africa/Addis_Ababa"` (`EAT`) date helpers on `TimeProvider`, bundle `Noto Sans Ethiopic`, lock `<ResponsiveList>`/`<MobileActionBar>`/`Drawer` patterns in `P00`, and gate every phase on all 4 Playwright viewports (`P00`–`P13`).

## Implications for Roadmap

The research validates the 14-phase vertical-slice roadmap (`P00`–`P13`) already defined in `docs/00-master-plan.md` and `PROJECT.md`. Each phase builds an end-to-end testable slice gated by `UT-*`, `VT-*`, and 4-viewport `E2E-*` specs.

### Phase 1 (`P00`): Walking Skeleton & Test Harness
**Rationale:** Locks down cross-cutting constraints (Clean Architecture, `TimeProvider`, RFC 7807 `ProblemDetails`, Testing-only `/api/test/*`, `<ResponsiveList>`/`<MobileActionBar>`, `i18n` scaffold, Docker timezone/fonts, and 4-viewport Playwright harness) before any domain code is written.
**Delivers:** Compiling `Taza.sln` (4 src + 2 test projects), PostgreSQL + EF Core `snake_case` setup, OpenAPI `/openapi/v1.json` + `npm run gen:api`, Refine + AntD v5 shell, Docker Compose (`nginx`, `api`, `postgres`, `minio`), CI.
**Addresses:** Foundation & 4-viewport zero-scroll requirement.
**Avoids:** Late mobile regressions at `360×640`, `Testing` endpoints leaking to `Production` (`UT-00-03`), `Africa/Addis_Ababa` or `Noto Sans Ethiopic` Docker gaps, and `antd` v5/v6 conflicts (pin exact versions in `docs/decisions/versions.md`).

### Phase 2 (`P01`): Auth, 9-Role RBAC, `[PriceField]`, i18n & Ethiopian Calendar
**Rationale:** Every downstream vertical slice depends on `PermissionMatrix` policies, `ICurrentUser` scoping, `[PriceField]` serialization, and bilingual/dual-calendar primitives.
**Delivers:** Identity + JWT + `UserAuthSnapshot`, `PermissionMatrix` + `ICurrentUser`, `[PriceField]` STJ modifier + `IOpenApiSchemaTransformer`, Users/Profile slices, login rate limiting, C#/TS `EthiopianCalendar` + `<DualDate>`/`<Money>`, `en.json`/`am.json` parity.
**Uses:** `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `JwtBearer`, `react-i18next`, `eslint-plugin-i18next`.
**Avoids:** Stale JWT claims after deactivation, STJ `ShouldSerialize` caching bug, OpenAPI required-field TS runtime crash, `Pagume 6` leap-year drift (`2015`/`2019`).

### Phase 3 (`P02`): Master Data (Clients, Items & Multi-Store Setup)
**Rationale:** Orders (`P03`) and Inventory (`P05`) both depend on `Client`, `Item`, and the fixed physical store locations (`STORE_2F`, `STORE_6F`).
**Delivers:** Client CRUD with Ethiopian phone validation and duplicate-phone/TIN warning, Supplier directory, Item catalog, seeded `STORE_2F` / `STORE_6F` locations with reorder thresholds.
**Addresses:** Master data prerequisites (`C1`–`C3`, `H2`, `H3`, `H10`).
**Avoids:** Unbounded client/item table scans via mandatory server-side `{ items, total }` paging.

### Phase 4 (`P03`): Order Intake, Quotations & State Machine Core
**Rationale:** Establishes the central `Order` aggregate and `OrderStateMachine` before branching into design (`P04`) and material allocation (`P06`).
**Delivers:** Sequential `TZ-YYYY-NNNNN` order generator, Printing & Garment order intake/specs/quotations, `OrderStateMachine` core (`create`/`hold`/`resume`/`cancel`) + `allowedActions`, `RowVersion` concurrency, list & board views.
**Implements:** Pattern 2 (`OrderStateMachine`) + `OrderStateMachine`–`PermissionMatrix` consistency test.
**Avoids:** Client-side state transition logic, client-trusted `LineTotal`/`TotalAmount` tampering, and `OrderStateMachine` vs `PermissionMatrix` drift.

### Phase 5 (`P04`): Design Queue, Proofs & Gate 1
**Rationale:** Implements S3 file storage (`IFileStore`) and Gate 1 (`AwaitingDesignApproval`) required to trigger sample production (`P07`).
**Delivers:** MinIO `IFileStore` integration (proxied/RBAC-checked file access), designer queue & self-assignment, immutable proof versioning (`v1`, `v2`…), thumbnails, share log, `BeforeDesign` deposit stub check, Gate 1 decision logging.
**Uses:** `AWSSDK.S3` (or `Minio`).
**Avoids:** Exposing unauthenticated/internal-hostname MinIO presigned URLs to browser/mobile clients.

### Phase 6 (`P05`): Per-Store Append-Only Inventory
**Rationale:** Depends only on `P02`; builds and concurrency-tests the append-only `StockLedger` before `P06` introduces multi-line order reservations.
**Delivers:** Immutable `StockMovement` ledger (`StockIn`, `DamageRequest` + SM photo approval, two-step inter-store transfers, physical stock counts), cached `ItemLocation` balances under `SELECT ... FOR UPDATE`, state-transition-only `StockAlert`s.
**Implements:** Pattern 3 (`StockLedger` + row-level locking).
**Avoids:** Mutable stock rows, `SUM(StockMovements)` list bottlenecks, and STJ `[PriceField]` omissions on `UnitCost`.

### Phase 7 (`P06`): Order Material Requirements & Stock Allocation
**Rationale:** Converges `P03` (Orders) and `P05` (Inventory) to enforce material readiness before mass production (`P08`).
**Delivers:** `MaterialRequirement` lines (`Taza` vs `Client`-supplied, `Sample`/`Production` stages), atomic multi-line stock reservation (`Reserve`/`Release`), `MaterialStatus` computation, oldest-deadline-first auto-allocation on `StockIn`, client material receipt logging.
**Avoids:** Parallel overselling and multi-line PostgreSQL deadlocks (deterministic `(ItemId, LocationId)` lock sorting verified via `E2E-06-08 --repeat-each=10`).

### Phase 8 (`P07`): Sample Production & Gate 2
**Rationale:** Connects Gate 1 (`P04`) and sample-stage materials (`P06`) to floor-isolated mobile execution and Gate 2 approval.
**Delivers:** Floor-routed `ProductionTicket` (Sample), mobile-first `360×640` floor queues (`PrintLead`/`PrintOperator` 2F, `GarmentLead`/`GarmentOperator` 6F), pause reasons, camera photo evidence, sample-stage stock issue, Gate 2 (`scope=sample` vs `scope=design` loopback, SM `skip-sample`).
**Avoids:** Cross-floor ticket visibility leaks and desktop-only floor UIs (`inputMode="numeric"`, `>= 44×44` targets, image size guards).

### Phase 9 (`P08`): Mass Production Authorization & Output Logging
**Rationale:** Requires Gate 2 (`P07`) and ready materials (`P06`) before authorizing bulk stock issue and output tracking.
**Delivers:** SM `authorize-mass-production` gate (`MaterialStatus` + deposit policy), atomic bulk `Issue` of reserved production stock, daily good/waste output logging (per-size for garments), planned vs. actual usage, completion & SM below-target override.
**Avoids:** Bypassing material/deposit readiness gates or unrecorded stock consumption.

### Phase 10 (`P09`): Billing, Append-Only Payments, Cheques & Credit
**Rationale:** Closes the financial loop on completed production (`P08`) and upgrades the `IDepositPolicy` stub used in `P04`/`P08` to real cleared payment checks.
**Delivers:** Deposit & Final invoices (locked until `ProductionCompleted`), append-only `Payment` rows + reversals, cheque lifecycle (`Received`/`Deposited`/`Cleared`/`Bounced`), `CreditAuthorization`, overdue ageing, refunds, `auto-ready-for-delivery`, client balance summaries.
**Implements:** Pattern 3 (`PaymentRules`).
**Avoids:** Mutable payment deletes/edits and uncleared/bounced cheques inflating `Paid`.

### Phase 11 (`P10`): Partial/Full Delivery & Order Closure
**Rationale:** Completes the physical order lifecycle (`ReadyForDelivery` → `DeliveredAndClosed`) and cancellation cleanup once billing/credit rules (`P09`) are in place.
**Delivers:** Partial & full `Delivery` logging with signed note photo, early `close-order` SM override, full `ORDER_LOCKED` immutability (except credit payments), cancellation ticket closure + reservation release + `RefundDue` flagging.
**Avoids:** Post-closure order tampering and orphaned stock reservations on cancelled orders.

### Phase 12 (`P11`): Transactional Outbox, SignalR & Telegram Notifications
**Rationale:** Unifies notification hooks from `P05`–`P10` into a reliable transactional outbox, real-time SignalR push, Telegram Bot alerts, and Hangfire scheduled reminders.
**Delivers:** `NotificationOutbox` + Hangfire processor, `08:00 EAT` daily deadline/stale-approval reminders, overdue credit & weekly SM summaries, SignalR `/hubs/notifications` (`user:{userId}` groups triggering Refine `invalidate`), `Telegram.Bot` deep-link QR pairing, localized price-safe templates, mute settings.
**Uses:** `Hangfire.AspNetCore`, `Hangfire.PostgreSql`, `Telegram.Bot`, `@microsoft/signalr`, `qrcode.react`.
**Avoids:** Holding DB `FOR UPDATE` locks during Telegram HTTP calls, SignalR price leaks (`SEED-261201-xbp`), and stale SignalR sessions after user deactivation.

### Phase 13 (`P12`): Role Dashboards, Reports, Bilingual PDFs & Audit Log
**Rationale:** Aggregates stabilized operational, production, delivery, and financial workflows (`P03`–`P11`) into dashboards, exports, and compliance logs.
**Delivers:** Role-tailored dashboards, 11 operational/financial reports (JSON, ClosedXML XLSX, QuestPDF PDF) gated by `prices.view`, bilingual Amharic/English Quotation & Delivery Note PDFs, linked orders, EF Core `SaveChanges` `AuditLog` viewer (SM-only).
**Uses:** `ClosedXML`, `QuestPDF` (with `Noto Sans Ethiopic`).
**Avoids:** Ethiopic "tofu" boxes in PDFs, missing Linux fonts for `ClosedXML.AdjustToContents()`, and money report exposure to non-financial roles.

### Phase 14 (`P13`): Data Import, PWA, Backups & Go-Live Hardening
**Rationale:** Final acceptance and operational readiness gate across the entire integrated platform.
**Delivers:** Opening clients & stock Excel dry-run/commit importer, `vite-plugin-pwa` installable app shell (`NetworkOnly` for `/api/*` and `/hubs/*`), nightly `pg_dump` + MinIO backup/restore verification, security headers, Hangfire dashboard auth, full `AT-01`..`AT-14` acceptance pass across all 4 viewports.
**Avoids:** PWA caching priced API responses across shared devices and unverified restore procedures.

### Phase Ordering Rationale

- **Foundation-first (`P00`–`P01`):** Establishing RBAC, `[PriceField]` redaction, `EthiopianCalendar`, `TimeProvider`, and `<ResponsiveList>`/`<MobileActionBar>` upfront eliminates systemic retrofits across 12 business phases.
- **Independent Inventory Track (`P05` before `P06`):** `P05` depends only on `P02`, allowing row-locked `StockLedger` mechanics to stabilize independently before converging with `P03` orders in `P06` (`MaterialAllocator`).
- **Stub-to-Real Upgrade Path:** `IDepositPolicy` (`P04`/`P08` → `P09`) and notifications (`P05`/`P06`/`P08` → `P11`) are cleanly isolated behind interfaces so early phases pass strict TDD gates without pulling billing or Hangfire/Telegram complexity forward.
- **Aggregation Last (`P12`–`P13`):** Reports, PDFs, dashboards, imports, and PWA hardening sit at the end once domain schemas and state transitions are frozen.

### Research Flags

Phases needing deeper verification / spike attention during phase planning:
- **`P00` (Walking Skeleton):** Verify exact NuGet/npm patch versions in `docs/decisions/versions.md`, `Npgsql` 10 + `Hangfire.PostgreSql` `LegacyDateAndTimeResolverFactory` compatibility, `Africa/Addis_Ababa` ICU timezone in Linux Docker, and `Noto Sans Ethiopic` + `fonts-dejavu` rendering in Docker/Playwright.
- **`P01` (Auth & `[PriceField]`):** Verify `.NET 10` `Microsoft.AspNetCore.OpenApi` `IOpenApiSchemaTransformer` behavior with `Microsoft.OpenApi` v2.x so `[PriceField]` properties are omitted from `required` and generate `?:` in `openapi-typescript`.
- **`P05`–`P06` (Inventory & Material Allocation):** Verify `FromSqlInterpolated(... FOR UPDATE)` change-tracker interaction in `EF Core 10` and `ItemLocation` `CHECK` constraint invariants (`reserved <= on_hand`) under `E2E-06-08 --repeat-each=10`.
- **`P11` (Notifications):** Verify `Telegram.Bot` v22 webhook secret verification + API surface (`SendMessage`), and ensure SignalR hub payloads/serialization fail closed if `HttpContext` is absent.
- **`P12` (PDF/XLSX Exports):** Verify `QuestPDF` Community License revenue threshold (< $1M USD) for Taza Printing & Advertising and bilingual Amharic layout wrapping in `QuestPDF`.

Phases with standard patterns (skip deep external research):
- **`P02`, `P03`, `P04`, `P07`, `P08`, `P09`, `P10`:** Fully specified domain rules, state transitions, error codes, and UI screens in `docs/02-backend-guide.md`, `docs/05-ui-screens.md`, and `docs/phases/P02`–`P10`.

## Confidence Assessment

| Area | Confidence | Notes |
|------|------------|-------|
| Stack | MEDIUM | Core technologies are repo-mandated (`HIGH`); .NET 10 / `Hangfire.PostgreSql` / `ClosedXML` / `QuestPDF` integration nuances verified via web search (`MEDIUM`); exact patch versions remain `LOW` until pinned in `P00 T00-01`. |
| Features | HIGH | Full `P00`–`P13` MVP scope, 9-role rules, R2/R3 boundaries, and acceptance criteria (`AT-01`..`AT-14`) are explicitly documented in `PROJECT.md` and `docs/`. |
| Architecture | HIGH | Clean Architecture layers, vertical slices, `PermissionMatrix`, `UserAuthSnapshot`, `OrderStateMachine`, `StockLedger`, and `NotificationOutbox` are thoroughly specified and cross-checked. |
| Pitfalls | HIGH | Grounded directly in Taza's architecture notes (`backend-rbac-architecture.md`, `SEED-261201-xbp`), phase test specs, and established STJ / EF Core / Playwright failure modes. |

**Overall confidence:** HIGH (for architecture, scope, and sequencing) / MEDIUM (for third-party library details pending `P00` container & smoke verification).

### Gaps to Address

- **Exact package version lock (`P00 T00-01`):** Resolve and record exact NuGet and npm patch versions (including React `18.x` vs `19.x` compatibility with `@refinedev/antd` peer dependencies) in `docs/decisions/versions.md`.
- **QuestPDF license eligibility (`P00`/`P12`):** Confirm Taza Printing and Advertising qualifies for the QuestPDF Community License (< $1M USD annual gross revenue) or budget for a commercial license before `P12`.
- **Hangfire + `Npgsql` 10 ADO.NET date/time mapping (`P00`/`P11`):** Smoke-test `Hangfire.PostgreSql` startup on `.NET 10` / `Npgsql 10`; configure `LegacyDateAndTimeResolverFactory` on Hangfire's `NpgsqlDataSource` if timestamp casts fail.
- **MinIO public vs internal URL strategy (`P04`):** Decide whether uploaded proofs/photos/receipts stream strictly through RBAC-checked `/api/files/{id}` endpoints (recommended in `PITFALLS.md`) or use separate public/LAN presigned endpoint configuration.

## Sources

### Primary (HIGH confidence)
- [PROJECT.md](file:///D:/project/Taza%20Printing/.planning/PROJECT.md) — Active `P00`–`P13` scope, R2/R3/excluded boundaries, TDD and mobile-first constraints
- [STACK.md](file:///D:/project/Taza%20Printing/.planning/research/STACK.md) — Technology stack, alternatives, compatibility, and `[PriceField]`/OpenAPI patterns
- [FEATURES.md](file:///D:/project/Taza%20Printing/.planning/research/FEATURES.md) — Table stakes, differentiators, anti-features, dependencies, and MVP definition
- [ARCHITECTURE.md](file:///D:/project/Taza%20Printing/.planning/research/ARCHITECTURE.md) — Clean Architecture layout, patterns, data flows, build order, and scaling
- [PITFALLS.md](file:///D:/project/Taza%20Printing/.planning/research/PITFALLS.md) — Critical pitfalls, integration gotchas, checklist, and pitfall-to-phase mapping
- Repo specs (`docs/00-master-plan.md`, `docs/01-conventions-and-tdd.md`, `docs/02-backend-guide.md`, `docs/03-frontend-guide.md`, `docs/04-test-strategy.md`, `docs/05-ui-screens.md`, `docs/phases/P00`–`P13`, `.planning/notes/backend-rbac-architecture.md`, `.planning/seeds/SEED-261201-xbp-signalr-price-redaction.md`)

### Secondary (MEDIUM confidence)
- Framework integration findings verified via web search (2026-12-10) in `STACK.md`: `.NET 10` `IOpenApiSchemaTransformer`, `Npgsql` 10 `LegacyDateAndTimeResolverFactory`, `@refinedev/antd` + `antd` v5 peer constraints, `FluentValidation` v12, `QuestPDF` `FontManager` & Community License, `ClosedXML` + `SixLabors.Fonts` Linux font requirements, `Telegram.Bot` v22 API changes, and `vite-plugin-pwa` v1.x Node requirements.

### Tertiary (LOW confidence)
- Exact NuGet/npm patch versions and `PostgreSQL` container minor tags (`postgres:17-alpine`) — pending pinning in `docs/decisions/versions.md` during `P00`.

---
*Research completed: 2026-12-10*
*Ready for roadmap: yes*
