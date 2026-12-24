# Roadmap: Taza

## Overview

Taza replaces paper and spreadsheet job tracking at **Taza Printing and Advertising** with a 14-phase vertical-slice Clean Architecture platform (.NET 10 Web API, PostgreSQL, MinIO, Hangfire, SignalR + React/Refine/Ant Design 5 SPA). Starting from a walking skeleton and 9-role RBAC/calendar foundation (`P00`–`P01`), the roadmap builds master data (`P02`), order intake & state machine (`P03`), Gate 1 design proofs (`P04`), append-only multi-store inventory (`P05`), atomic material allocation (`P06`), Gate 2 floor-isolated sample production (`P07`), SM-authorized mass production (`P08`), append-only billing/cheques/credit (`P09`), delivery closure (`P10`), transactional outbox notifications (`P11`), role dashboards/reports/bilingual PDFs/audit log (`P12`), and go-live hardening across all 4 viewports (`P13`).

## Phases

**Phase Numbering:**
- Integer phases (1–14): Planned MVP vertical-slice work (`P00`–`P13` from `docs/00-master-plan.md`)
- Decimal phases (e.g., 2.1): Urgent insertions (marked with INSERTED)

- [x] **Phase 1: P00 - Walking Skeleton** - .NET 10 Clean Architecture solution, PostgreSQL/MinIO/Nginx Docker stack, Refine/AntD shell, i18n scaffold, and 4-viewport Playwright/CI harness
- [x] **Phase 2: P01 - Auth, RBAC Core, Language & Calendar** - Identity + JWT + `UserAuthSnapshot`, 9-role belt-and-suspenders RBAC, `[PriceField]` JSON/OpenAPI redaction, user admin, Amharic/English i18n, and Ethiopian calendar (completed 2026-12-14)
- [x] **Phase 3: P02 - Master Data** - Client directory with Ethiopian phone/duplicate warnings, item catalog with `STORE_2F`/`STORE_6F` reorder thresholds, and suppliers (completed 2026-12-18)
- [x] **Phase 4: P03 - Order Intake & State Machine Core** - `TZ-YYYY-NNNNN` orders, garment size breakdowns, server-computed quotations, `OrderStateMachine` (hold/resume/cancel), list & board views (completed 2026-12-18)
- [x] **Phase 5: P04 - Design & Gate 1** - MinIO `IFileStore` with RBAC file access, designer queue, versioned proofs with thumbnails, share log, and Gate 1 client decision (completed 2026-12-19)
- [x] **Phase 6: P05 - Inventory** - Append-only `StockLedger` with `SELECT ... FOR UPDATE`, stock-in, photo-backed damage approval, two-step inter-store transfers, stock counts, and alerts (completed 2026-12-19)
- [x] **Phase 7: P06 - Materials & Allocation** - Order `MaterialRequirement` lines, deadlock-free atomic reservations, derived `MaterialStatus`, oldest-deadline-first auto-allocation, and client material receipts (completed 2026-12-21)
- [x] **Phase 8: P07 - Samples & Gate 2** - Floor-routed sample tickets (`2F`/`6F`), mobile floor queue (`360x640`), sample photo evidence, sample-stage stock issue, and Gate 2 client approval/loopback/skip (completed 2026-12-21)
- [x] **Phase 9: P08 - Mass Production** - Second Manager authorization gate, atomic bulk stock issue, daily good/waste output logging (per-size for garments), completion & SM override (completed 2026-12-22)
- [x] **Phase 10: P09 - Billing & Payments** - Deposit/final invoices, immutable `Payment` rows + reversals, cheque clearing lifecycle, credit authorization, real `IDepositPolicy`, auto-ready-for-delivery, and refunds (completed 2026-12-23)
- [x] **Phase 11: P10 - Delivery & Closure** - Partial/full delivery logging with signed-note photo, early SM closure, `ORDER_LOCKED` immutability, and full cancellation cleanup (completed 2026-12-23)
- [x] **Phase 12: P11 - Notifications** - Transactional `NotificationOutbox`, Hangfire `08:00 EAT` reminders, user-scoped price-safe SignalR `/hubs/notifications`, Telegram Bot pairing, and mute settings (completed 2026-12-23)
- [x] **Phase 13: P12 - Dashboards, Reports & Audit** - Role dashboards, 11 XLSX/PDF/JSON reports gated by `prices.view`, bilingual Amharic/English Quotation & Delivery Note PDFs, linked orders, and `AuditLog` viewer (completed 2026-12-23)
- [x] **Phase 14: P13 - Hardening & Go-Live** - Excel opening data import, `vite-plugin-pwa` mobile shell, backup/restore rehearsal, security/Hangfire hardening, and full `AT-01`..`AT-14` 4-viewport acceptance suite (completed 2026-12-24)
- [ ] **Phase 14.1: Close audit gaps: order notifications, deposit policy in order responses, P02 verification**

## Phase Details

### Phase 1: P00 - Walking Skeleton

**Goal:** Establish an empty, end-to-end wired .NET 10 Clean Architecture backend, PostgreSQL + MinIO Docker stack, Refine + Ant Design 5 shell, i18n scaffold, and 4-viewport Playwright/CI test harness with zero business features.
**Mode:** mvp
**Depends on:** Nothing (first phase)
**Requirements:** [SKEL-01, SKEL-02, SKEL-03, SKEL-04]
**UI hint:** yes
**Spec:** [docs/phases/P00-walking-skeleton.md](../docs/phases/P00-walking-skeleton.md)
**Success Criteria** (what must be TRUE):
  1. `backend/Taza.sln` (`Domain`, `Application`, `Infrastructure`, `Api`, `Domain.Tests`, `Application.Tests`) compiles cleanly with vertical `Features/` and `Endpoints/` structure, nullable enabled, warnings as errors, and pinned package versions in `docs/decisions/versions.md`.
  2. `GET /api/health` returns `200 { status: "ok" }`, `GET /api/health/ready` verifies PostgreSQL connectivity, unknown API routes return RFC 7807 `ProblemDetails` with `code`, and `/api/test/reset` is registered only in `Testing` (absent in `Production`).
  3. `docker compose -f docker-compose.test.yml up` boots `nginx`, `api`, `postgres`, and `minio` with `TZ=Africa/Addis_Ababa` and `Noto Sans Ethiopic` fonts.
  4. Opening `/` redirects to `/login` rendering `login-logo` and `"Taza"`, `/_shell` switches between `nav-sider` on desktop and `nav-menu-button`/`nav-drawer` on smaller viewports, `en.json`/`am.json` keys match, and `scripts/verify-phase.ps1 -Phase P00` + CI pass across all 4 viewports with zero horizontal scroll.

**Plans:** 3/3 complete

- [x] [01-01 Backend foundation](phases/01-p00-walking-skeleton/01-01-PLAN.md)
- [x] [01-02 Frontend shell](phases/01-p00-walking-skeleton/01-02-PLAN.md)
- [x] [01-03 Full-stack verification](phases/01-p00-walking-skeleton/01-03-PLAN.md)

### Phase 2: P01 - Auth, RBAC Core, Language & Calendar

**Goal:** Implement ASP.NET Core Identity + JWT + `UserAuthSnapshot` validation, belt-and-suspenders 9-role RBAC (`Api` policies + `ICurrentUser` handlers), zero-leak `[PriceField]` JSON/OpenAPI redaction, user administration, Amharic/English i18n, and Ethiopian/Gregorian dual calendar support.
**Mode:** mvp
**Depends on:** Phase 1
**Requirements:** [AUTH-01, AUTH-02, AUTH-03, AUTH-04, AUTH-05, I18N-01]
**UI hint:** yes
**Spec:** [docs/phases/P01-auth-roles-i18n.md](../docs/phases/P01-auth-roles-i18n.md), [.planning/notes/backend-rbac-architecture.md](../.planning/notes/backend-rbac-architecture.md)
**Success Criteria** (what must be TRUE):
  1. Users log in via `POST /api/auth/login` with username/password (receiving 15-min JWT + `httpOnly` refresh cookie), hit `429` after 5 failed attempts in 15 minutes, and immediately lose access upon deactivation or role/floor change via `UserAuthSnapshot` checks in `JwtBearerEvents.OnTokenValidated`.
  2. Every API endpoint enforces `PermissionMatrix` policies while `Taza.Application` handlers (`Auth/`, `Users/`, `Profile/`) enforce `ICurrentUser` permission/floor rules, verified by unit tests (`UT-01-01..06`) and an `OrderStateMachine`-to-`PermissionMatrix` consistency test.
  3. DTO properties tagged with `[PriceField]` are completely omitted from serialized JSON (not `null`) when the caller lacks `prices.view`, and `IOpenApiSchemaTransformer` marks them optional (`?:`) for `npm run gen:api`.
  4. `SecondManager` and `SystemAdmin` can create, edit, deactivate, and reset passwords for users (`/api/users`), while floor roles see only floor navigation and receive `403 AUTH_FORBIDDEN` on office APIs.
  5. Users can switch `am`/`en` (`lang-switch`) and `ethiopian`/`gregorian` (`PATCH /api/me`) with persistence across reload, and both backend and frontend render accurate Ethiopian/Gregorian `<DualDate>` values across 2020–2030 including `Pagume 5/6` leap years.

**Plans:** 3/3 plans complete
- [x] 02-01-PLAN.md
- [x] 02-02-PLAN.md
- [x] 02-03-PLAN.md

### Phase 3: P02 - Master Data

**Goal:** Enable office staff to manage clients (with Ethiopian phone validation and duplicate warnings), the bilingual item catalog with per-store reorder levels (`STORE_2F`, `STORE_6F`), and suppliers.
**Mode:** mvp
**Depends on:** Phase 2
**Requirements:** [MAST-01, MAST-02]
**UI hint:** yes
**Spec:** [docs/phases/P02-master-data.md](../docs/phases/P02-master-data.md)
**Success Criteria** (what must be TRUE):
  1. Authorized office roles (`FirstManager`, `SecondManager`, `Accountant`) can search, page (`{ items, total }`), create, and edit clients with Ethiopian phone validation (`09`/`07`/`+251`), while non-authorized roles (e.g., `Designer`) receive `403 AUTH_FORBIDDEN`.
  2. Creating a client with an existing normalized phone or TIN surfaces a non-blocking duplicate warning (`client-duplicate-warning`) allowing `"Save anyway"`.
  3. Authorized roles can create and update items with unique uppercased codes, required Amharic/English names, suppliers, and per-store reorder thresholds for seeded `STORE_2F` and `STORE_6F` locations, rendering cleanly as cards on mobile/small viewports.

**Plans:** TBD

### Phase 4: P03 - Order Intake & State Machine Core

**Goal:** Enable managers to create Printing and Garment orders (`TZ-YYYY-NNNNN`) with server-computed quotations and payment terms, manage orders via list and board views, and enforce `OrderStateMachine` lifecycle transitions (`create`, `hold`, `resume`, `cancel`).
**Mode:** mvp
**Depends on:** Phase 3
**Requirements:** [ORDR-01, ORDR-02]
**UI hint:** yes
**Spec:** [docs/phases/P03-orders-intake.md](../docs/phases/P03-orders-intake.md)
**Success Criteria** (what must be TRUE):
  1. `FirstManager` and `SecondManager` can create Printing and Garment orders (with garment size breakdown summing to quantity, server-computed half-away-from-zero quotation totals, duplicate-order support, and `isOverdue` evaluation) receiving sequential `TZ-YYYY-NNNNN` numbers.
  2. `OrderStateMachine` in `Taza.Domain` owns all 15 statuses, `OrderStatusHistory`, `RowVersion` concurrency, `allowedActions[]` and `blockedActions[]` (with reason codes); `hold` stores `PreviousStatus`, `resume` restores it, `cancel` is restricted to `SecondManager`, and invalid transitions return `409 ORDER_INVALID_TRANSITION`.
  3. Order list, board (`orders-board` with desktop columns and mobile segmented cards), and single-column mobile intake form with sticky `mobile-action-bar` pass across all 4 viewports while omitting all `[PriceField]` values for `Designer` and floor roles.

**Plans:** 3/3 plans complete
- [x] [04-01 Domain & State Machine Core](phases/04-p03-order-intake-state-machine-core/04-01-PLAN.md)
- [x] [04-02 Application, Infrastructure & API](phases/04-p03-order-intake-state-machine-core/04-02-PLAN.md)
- [x] [04-03 Frontend & E2E](phases/04-p03-order-intake-state-machine-core/04-03-PLAN.md)

### Phase 5: P04 - Design & Gate 1

**Goal:** Implement MinIO `IFileStore` with RBAC-checked file access, designer queues, immutable proof versioning (`v1`, `v2`…), share logging, and the Gate 1 client design approval workflow.
**Mode:** mvp
**Depends on:** Phase 4
**Requirements:** [DESN-01, DESN-02]
**UI hint:** yes
**Spec:** [docs/phases/P04-design-and-gate1.md](../docs/phases/P04-design-and-gate1.md)
**Success Criteria** (what must be TRUE):
  1. `IFileStore` (MinIO) stores uploaded proofs and design source files (`JPG`/`PNG`/`PDF` <= 50 MB; `AI`/`PSD`/`CDR` <= 200 MB; invalid types/sizes rejected with `400 VALIDATION_FAILED`), generates 400 px thumbnails, and streams files exclusively via RBAC-checked `GET /api/files/{id}`.
  2. `SecondManager` can start design (`start-design`, enforcing `BeforeDesign` deposit gate via `IDepositPolicy`), and `Designer` users can view unassigned/assigned queues (`GET /api/design-queue`), self-assign, and upload immutable proof versions (`v1`, `v2`…) via desktop dropzone or mobile file picker.
  3. `FirstManager` and `SecondManager` can download proofs, log share channels (`mark-proof-shared`), and log Gate 1 client decisions (`approved` → `DesignApproved`, `changesRequested` → `DesignInProgress` incrementing `DesignRevisions`, `rejected` → `OnHold` or SM-only `Cancelled`), blocking non-decision actions while in `AwaitingDesignApproval`.

**Plans:** 3/3 plans complete
- [x] [05-01 Domain & Gate 1 State Machine](phases/05-p04-design-and-gate1/05-01-PLAN.md)
- [x] [05-02 MinIO Storage, Thumbnails, Design Queue & API](phases/05-p04-design-and-gate1/05-02-PLAN.md)
- [x] [05-03 Design Queue & Gate 1 UI + E2E](phases/05-p04-design-and-gate1/05-03-PLAN.md)

### Phase 6: P05 - Inventory

**Goal:** Build the append-only `StockLedger` per store (`STORE_2F`, `STORE_6F`) with row-locked balance updates, stock-in, photo-backed damage approvals, two-step inter-store transfers, physical stock counts, and state-transition alerts.
**Mode:** mvp
**Depends on:** Phase 3
**Requirements:** [INVT-01, INVT-02]
**UI hint:** yes
**Spec:** [docs/phases/P05-inventory.md](../docs/phases/P05-inventory.md)
**Success Criteria** (what must be TRUE):
  1. `StockLedger.Post` appends immutable `StockMovement` rows (no PUT/PATCH/DELETE API routes) and updates cached `ItemLocation.OnHand`/`Reserved` inside explicit `SELECT ... FOR UPDATE` transactions, rejecting any movement that drives balance negative with `409 STOCK_NEGATIVE_NOT_ALLOWED`.
  2. `SecondManager` and store-scoped floor leads (`PrintLead` for `STORE_2F`, `GarmentLead` for `STORE_6F`, `403` across stores) can record `StockIn`, initiate/receive two-step `STORE_2F` ↔ `STORE_6F` transfers, submit photo-backed `DamageRequest`s for SM approval, and run SM physical stock counts.
  3. Crossing `Ok`/`Low`/`Out` thresholds raises `StockAlert` notifications exactly once per state transition, and all stock screens (including mobile camera damage upload and numeric inputs) pass on all 4 viewports.

**Plans:** 3/3 plans complete
- [x] [06-01 Domain: StockLedger, Entities, State & Alert Events](phases/06-p05-inventory/06-01-PLAN.md)
- [x] [06-02 Row-Locked Ledger, Handlers, API, Seed & Notifications](phases/06-p05-inventory/06-02-PLAN.md)
- [x] [06-03 Stock UI, Notifications & 4-Viewport E2E](phases/06-p05-inventory/06-03-PLAN.md)

### Phase 7: P06 - Materials & Allocation

**Goal:** Enable the Second Manager to define order `MaterialRequirement` lines, atomically reserve/release Taza stock without overselling or deadlocks, record client-supplied material receipts, and maintain exact derived `MaterialStatus`.
**Mode:** mvp
**Depends on:** Phase 4, Phase 6
**Requirements:** [MATL-01, MATL-02]
**UI hint:** yes
**Spec:** [docs/phases/P06-materials-allocation.md](../docs/phases/P06-materials-allocation.md)
**Success Criteria** (what must be TRUE):
  1. `SecondManager` can define `MaterialRequirement` lines (`Taza` vs `Client`, `Sample` vs `Production` stage; read-only for `FirstManager`; locked with `ORDER_LOCKED` after mass production authorization), automatically routing Printing to `STORE_2F` and Garment to `STORE_6F`.
  2. `MaterialAllocator` reserves/releases available Taza stock atomically using deterministic `(ItemId, LocationId)` `SELECT ... FOR UPDATE` lock ordering so parallel reservations never oversell or deadlock (`E2E-06-08 --repeat-each=10` passes).
  3. `MaterialStatus` (`NotDefined`, `Shortage`, `AwaitingClientMaterial`, `External`, `Ready`) derives accurately, shortage raises notifications for SM/FM, `StockIn` auto-allocates waiting orders oldest-deadline-first, and `ClientMaterialReceipt` updates client-supplied progress without touching Taza stock.

**Plans:** 3/3 plans complete
- [x] [07-01 Domain: MaterialRequirement, Receipts, Status & Lock](phases/07-p06-materials-allocation/07-01-PLAN.md)
- [x] [07-02 MaterialAllocator, Auto-Allocate, Cancel Release & API](phases/07-p06-materials-allocation/07-02-PLAN.md)
- [x] [07-03 Order Materials Tab, 4-Viewport E2E & Concurrency Gate](phases/07-p06-materials-allocation/07-03-PLAN.md)

### Phase 8: P07 - Samples & Gate 2

**Goal:** Automatically route sample production tickets to the 2nd or 6th floor upon Gate 1 approval, deliver a mobile-first (`360x640`) floor interface with photo evidence, and enforce the Gate 2 sample approval loop/skip rules.
**Mode:** mvp
**Depends on:** Phase 5, Phase 7
**Requirements:** [SMPL-01, SMPL-02]
**UI hint:** yes
**Spec:** [docs/phases/P07-samples-and-gate2.md](../docs/phases/P07-samples-and-gate2.md)
**Success Criteria** (what must be TRUE):
  1. `DesignApproved` (when `SampleRequired=true`) automatically moves orders to `SampleInProduction` and creates a floor-routed `ProductionTicket` (Printing → Floor 2, Garment → Floor 6), while `SecondManager` can waive samples (`skip-sample` with reason) when `SampleRequired=false`.
  2. Floor leads/operators see only their own floor's tickets on `/floor` with zero price fields, can assign workers (lead), start/pause with reason, and mark sample ready (`mark-sample-ready`) with camera photo evidence (`capture="environment"`), atomically issuing Sample-stage Taza materials.
  3. `FirstManager` and `SecondManager` can present samples and log Gate 2 decisions (`approved` → `SampleApproved`, `changesRequested` with `scope=sample` or `scope=design` resetting Gate 1, `rejected` → `OnHold`/SM `Cancelled`), and mass production remains blocked (`409 ORDER_INVALID_TRANSITION`) until `SampleApproved`.

**Plans:** 3/3 plans complete
- [x] [08-01 Domain: ProductionTicket, Sample Flow & Gate 2](phases/08-p07-samples-and-gate2/08-01-PLAN.md)
- [x] [08-02 Tickets API, Sample Material Issue, Gate 2 & Seeds](phases/08-p07-samples-and-gate2/08-02-PLAN.md)
- [x] [08-03 Floor Queue UI, Sample Panel & 4-Viewport E2E](phases/08-p07-samples-and-gate2/08-03-PLAN.md)

### Phase 9: P08 - Mass Production

**Goal:** Enforce Second Manager mass production authorization (materials ready + deposit gate), convert reserved production stock into `Issue` movements, track daily per-size/per-floor output, and enforce target completion or SM override.
**Mode:** mvp
**Depends on:** Phase 7, Phase 8
**Requirements:** [PROD-01, PROD-02]
**UI hint:** yes
**Spec:** [docs/phases/P08-mass-production.md](../docs/phases/P08-mass-production.md)
**Success Criteria** (what must be TRUE):
  1. Only `SecondManager` can execute `authorize-mass-production`, previewing and atomically converting Production-stage Taza reservations into `Issue` movements and creating the Mass `ProductionTicket`, while rejecting unready materials (`ORDER_MATERIALS_NOT_READY`) or unmet deposit (`ORDER_DEPOSIT_NOT_RECEIVED`).
  2. Client-material (`External`) orders authorize cleanly with zero stock movement mutations, and failed stock issue rolls back the status transition atomically (`UT-08-18`).
  3. Assigned floor staff log daily good/waste outputs (with per-size tracking for garments) on mobile-friendly numeric keypads; `report-production-complete` enforces `good >= target` unless `SecondManager` supplies an override reason, posts extra/returned material movements, and alerts SM, FM, and Accountant.

**Plans:** 3/3 plans complete
- [x] [09-01 Domain: Mass Tickets, Outputs, Material Returns & Gates](phases/09-p08-mass-production/09-01-PLAN.md)
- [x] [09-02 Atomic Authorize, Outputs, Row-Locked Complete & API](phases/09-p08-mass-production/09-02-PLAN.md)
- [x] [09-03 Authorize Modal, Floor Output UI, Usage Panel & E2E](phases/09-p08-mass-production/09-03-PLAN.md)

### Phase 10: P09 - Billing & Payments

**Goal:** Deliver deposit and final invoicing, immutable append-only `Payment` rows with reversals, full cheque clearing lifecycle, credit authorization, real `IDepositPolicy` gates, auto-ready-for-delivery transitions, and client balances/refunds.
**Mode:** mvp
**Depends on:** Phase 9
**Requirements:** [BILL-01, BILL-02]
**UI hint:** yes
**Spec:** [docs/phases/P09-billing-payments.md](../docs/phases/P09-billing-payments.md)
**Success Criteria** (what must be TRUE):
  1. Finance roles issue deposit invoices at any status and final invoices only from `ProductionCompleted` onward (`PAYMENT_FINAL_INVOICE_LOCKED`), and record immutable `Payment` rows (`Cash`, `BankTransfer`, `Cheque`) where edits/deletes are rejected and corrections use `POST /api/payments/{id}/reverse`.
  2. Cheque status transitions (`Received` → `Deposited` → `Cleared` or `Bounced`) ensure only `Cleared` cheques count toward `Paid` (bounced cheques reopen balance and notify Accountant/SM), while real `IDepositPolicy` gates `start-design` and `authorize-mass-production`.
  3. `SecondManager` can authorize credit (`CreditAuthorization`) with overdue ageing tracked on the Receivables view; `ProductionCompleted` + (`Paid` or `CreditAuthorized`) triggers `auto-ready-for-delivery`; client balances and `RefundDue` decisions update accurately; and designers/floor roles remain completely blocked from all money data (`AT-12`).

**Plans:** 3/3 plans complete
- [x] [10-01 Domain: Billing Entities, PaymentRules, DepositPolicy & Gates](phases/10-p09-billing-payments/10-01-PLAN.md)
- [x] [10-02 Billing API, Real DepositPolicy Wiring, Alerts & Seed](phases/10-p09-billing-payments/10-02-PLAN.md)
- [x] [10-03 Billing Tab, Receivables, Client Balances & 4-Viewport E2E](phases/10-p09-billing-payments/10-03-PLAN.md)

### Phase 11: P10 - Delivery & Closure

**Goal:** Complete the physical order lifecycle with partial and full delivery recording, early Second Manager closure, full post-closure immutability (`ORDER_LOCKED`), and complete cancellation cleanup.
**Mode:** mvp
**Depends on:** Phase 10
**Requirements:** [DLVR-01, DLVR-02]
**UI hint:** yes
**Spec:** [docs/phases/P10-delivery-closure.md](../docs/phases/P10-delivery-closure.md)
**Success Criteria** (what must be TRUE):
  1. `FirstManager` and `SecondManager` record partial or full deliveries on `ReadyForDelivery` orders (requiring receiver name/phone, quantity, and optional signed delivery-note camera photo), auto-closing the order (`DeliveredAndClosed`) when cumulative delivered >= ordered, or allowing `SecondManager` to close early with a reason.
  2. Orders in `DeliveredAndClosed` or `Cancelled` reject all edits (`409 ORDER_LOCKED`) except payments against an open credit balance.
  3. Cancelling any non-terminal order (`SecondManager`) releases all unissued stock reservations, closes/pauses open floor production tickets while preserving issued stock, and flags received money as `RefundDue`; the full UI-driven printing happy path (`E2E-10-09`) passes end-to-end.

**Plans:** 3/3 plans complete
- [x] [11-01 Domain: Delivery Entities, Close-on-Cancel & State Machine](phases/11-p10-delivery-closure/11-01-PLAN.md)
- [x] [11-02 Delivery API, Ticket Closure, Lock Enforcement & Seed](phases/11-p10-delivery-closure/11-02-PLAN.md)
- [x] [11-03 Delivery Drawer, Progress UI, Lifecycle Smoke & E2E](phases/11-p10-delivery-closure/11-03-PLAN.md)

### Phase 12: P11 - Notifications

**Goal:** Deliver every SRS event to the right users via transactional `NotificationOutbox`, Hangfire workers, user-scoped price-safe SignalR push, Telegram Bot deep-link pairing, and `08:00 EAT` scheduled reminders.
**Mode:** mvp
**Depends on:** Phase 11
**Requirements:** [NOTF-01, NOTF-02]
**UI hint:** yes
**Spec:** [docs/phases/P11-notifications.md](../docs/phases/P11-notifications.md), [.planning/seeds/SEED-261201-xbp-signalr-price-redaction.md](../.planning/seeds/SEED-261201-xbp-signalr-price-redaction.md)
**Success Criteria** (what must be TRUE):
  1. Business mutations persist `NotificationOutbox` rows in the same `IUnitOfWork` transaction; Hangfire reliably processes retries and dispatches localized, price-safe messages (zero ETB amounts for designers/floor roles) to SignalR `/hubs/notifications` (`user:{userId}` groups) and `Telegram.Bot`.
  2. Real-time alerts increment `notif-bell` and invalidate Refine queries within 5 seconds without page reload, and users can pair/unlink Telegram via 15-minute `t.me/` deep links (QR on desktop, link on mobile) and manage non-critical mute toggles while critical alerts remain locked.
  3. Hangfire runs daily `08:00 EAT` reminders (2-day/passed deadlines, 3-day stale client design approvals, daily Accountant overdue credit) and weekly Monday SM summaries, verifiable via `Testing`-only `POST /api/test/jobs/{name}` hooks.

**Plans:** 3/3 plans complete
- [x] [12-01 Domain: Outbox, Templates, Recipients, Mute & Telegram Tokens](phases/12-p11-notifications/12-01-PLAN.md)
- [x] [12-02 Hangfire, SignalR Hub, Telegram, Reminders & API](phases/12-p11-notifications/12-02-PLAN.md)
- [x] [12-03 SignalR Bell Drawer, Telegram QR, Mutes & 4-Viewport E2E](phases/12-p11-notifications/12-03-PLAN.md)

### Phase 13: P12 - Dashboards, Reports & Audit

**Goal:** Provide tailored role dashboards, 11 operational and financial reports with Excel/PDF exports, bilingual Amharic/English Quotation and Delivery Note PDFs, linked orders, and a read-only `AuditLog` viewer.
**Mode:** mvp
**Depends on:** Phase 12
**Requirements:** [RPTS-01, RPTS-02]
**UI hint:** yes
**Spec:** [docs/phases/P12-dashboards-reports-audit.md](../docs/phases/P12-dashboards-reports-audit.md)
**Success Criteria** (what must be TRUE):
  1. Each role lands on its tailored dashboard (`Manager`, `Accountant`, `Designer`, `Floor`) with live KPIs/queues and zero price leakage to designers or floor roles.
  2. Authorized users can view and export all 11 reports (`json`, ClosedXML `xlsx`, QuestPDF `pdf`), with money reports hidden in UI and returning `403 AUTH_FORBIDDEN` for roles lacking `prices.view`, and stock reports scoped to the lead's own store.
  3. System generates bilingual (`am`/`en`) Quotation and Delivery Note PDFs with `Noto Sans Ethiopic` and dual calendar dates, links related orders bidirectionally, and captures EF Core `SaveChanges` history in a `SecondManager`-only `AuditLog` viewer.

**Plans:** 3/3 plans complete
- [x] [13-01 Domain: AuditLog, OrderLink & Report Calculators](phases/13-p12-dashboards-reports-audit/13-01-PLAN.md)
- [x] [13-02 Audit Interceptor, Dashboards, Reports, PDFs, XLSX & API](phases/13-p12-dashboards-reports-audit/13-02-PLAN.md)
- [x] [13-03 Role Dashboards, Reports, Audit Viewer, Links & E2E](phases/13-p12-dashboards-reports-audit/13-03-PLAN.md)

### Phase 14: P13 - Hardening & Go-Live

**Goal:** Validate the complete integrated platform against `AT-01`..`AT-14` across all 4 viewports, enable opening data Excel imports, installable PWA shell, verified backups/restore, production security hardening, and bilingual manuals.
**Mode:** mvp
**Depends on:** Phase 13
**Requirements:** [HARD-01, HARD-02]
**UI hint:** yes
**Spec:** [docs/phases/P13-hardening-golive.md](../docs/phases/P13-hardening-golive.md)
**Success Criteria** (what must be TRUE):
  1. `SecondManager` can run Excel dry-run validation (reporting exact row errors without writes) and commit opening clients and opening stock (`OPENING` reference `StockIn`) imports.
  2. `vite-plugin-pwa` serves an installable `"Taza"` app shell with offline fallback and `NetworkOnly` for `/api/*` and `/hubs/*` (never caching priced API responses).
  3. Production Docker Compose enforces HTTPS/HSTS, CSP/nosniff/frame-ancestors security headers, SM-gated Hangfire dashboard, clean dependency vulnerability audits, p95 < 2s performance at 50k-order scale, and a timed/verified `pg_dump` + MinIO restore rehearsal.
  4. Full `AT-01`..`AT-14` acceptance tests and complete `P00`–`P13` route-crawl horizontal-scroll checks pass across all 4 viewports (`desktop`, `tablet`, `mobile`, `small`) with role manuals in Amharic and English ready for manager sign-off.

**Plans:** 3/3 plans complete
- [x] [14-01 Backend Import, Security Headers, CORS & Hangfire Auth](phases/14-p13-hardening-golive/14-01-PLAN.md)
- [x] [14-02 PWA, Nginx, Prod Compose, Backups, Perf & Manuals](phases/14-p13-hardening-golive/14-02-PLAN.md)
- [x] [14-03 Acceptance Suite, Excel Fixtures & Go-Live E2E](phases/14-p13-hardening-golive/14-03-PLAN.md)

## Progress

**Execution Order:**
Phases execute in numeric order: 1 (`P00`) → 2 (`P01`) → 3 (`P02`) → ... → 14 (`P13`) → 14.1 (`INSERTED`).

| Phase | Plans Complete | Status | Completed |
|-------|----------------|--------|-----------|
| 1. P00 - Walking Skeleton | 3/3 | Complete | 2026-12-10 |
| 2. P01 - Auth, RBAC Core, Language & Calendar | 3/3 | Complete    | 2026-12-14 |
| 3. P02 - Master Data | 1/1 | Complete | 2026-12-18 |
| 4. P03 - Order Intake & State Machine Core | 3/3 | Complete | 2026-12-18 |
| 5. P04 - Design & Gate 1 | 3/3 | Complete | 2026-12-19 |
| 6. P05 - Inventory | 3/3 | Complete | 2026-12-19 |
| 7. P06 - Materials & Allocation | 3/3 | Complete | 2026-12-21 |
| 8. P07 - Samples & Gate 2 | 3/3 | Complete | 2026-12-21 |
| 9. P08 - Mass Production | 3/3 | Complete | 2026-12-22 |
| 10. P09 - Billing & Payments | 3/3 | Complete | 2026-12-23 |
| 11. P10 - Delivery & Closure | 3/3 | Complete | 2026-12-23 |
| 12. P11 - Notifications | 3/3 | Complete | 2026-12-23 |
| 13. P12 - Dashboards, Reports & Audit | 3/3 | Complete | 2026-12-23 |
| 14. P13 - Hardening & Go-Live | 3/3 | Complete | 2026-12-24 |
| 14.1. Close audit gaps: order notifications, deposit policy in order responses, P02 verification | 1/1 | Complete | 2026-12-24 |

### Phase 14.1: Close audit gaps: order notifications, deposit policy in order responses, P02 verification (INSERTED)

**Goal:** Close the milestone v1.0 audit gaps by passing live `IBillingRepository` deposit checks to all order mutation responses, wiring all missing `P11` notification senders, and backfilling Phase 3 (`P02`) verification.
**Requirements**: [MAST-01, MAST-02, ORDR-02, DESN-01, PROD-01, BILL-01, BILL-02, NOTF-01, NOTF-02]
**Depends on:** Phase 14
**Plans:** 1/1 plans complete

Plans:
- [x] [14.1-01 Close audit gaps](phases/14.1-close-audit-gaps-order-notifications-deposit-policy-in-order/14.1-01-PLAN.md)
