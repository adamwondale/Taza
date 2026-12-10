# Feature Research

**Domain:** Internal Printing & Garment Production / Order / Inventory Operations (Taza Printing and Advertising, Ethiopia)
**Researched:** 2026-12-10
**Confidence:** HIGH (v1 MVP scope, state machine, RBAC, and phase plan are explicitly specified across `PROJECT.md`, `docs/00-master-plan.md`, `docs/02-backend-guide.md`, `docs/05-ui-screens.md`, and `docs/phases/P00`–`P13`; general print-shop ERP comparison notes are MEDIUM)

## Feature Landscape

### Table Stakes (v1 MVP across P00–P13)

Core operational capabilities expected by Taza's 15–30 internal staff so the system replaces paper/spreadsheet tracking from client intake through delivery closure. Missing any of these leaves a broken gap in the order-to-cash chain (Confidence: **HIGH** — mapped directly to `P00`–`P13`).

| Feature | Why Expected | Complexity | Notes |
|---|---|---|---|
| **Authentication, Session & User Admin (P01)** | Secure login, role assignment, password reset, instant deactivation, and brute-force protection | MEDIUM | ASP.NET Core Identity + JWT (15 min access, 12h/30d refresh cookie), 5-attempt/15-min login rate limit, `UserAuthSnapshot` cache for immediate deactivation (`users.manage` for SM/SystemAdmin) |
| **Client & Supplier Master Data (P02)** | Reusable client directory, Ethiopian phone validation (`09`/`07`/`+251`), duplicate-phone/TIN warning, supplier list | LOW | Duplicate check warns but allows "Save anyway"; client balance summary added in P09 (`C1`–`C3`, `H10`) |
| **Item Catalog & Multi-Store Setup (P02)** | Standard materials catalog (code, En/Am names, unit, standard cost) with per-store reorder thresholds | LOW | Seeds `STORE_2F` (2nd floor printing) and `STORE_6F` (6th floor garment); uppercase unique item codes (`H2`, `H3`) |
| **Order Intake, Specs & Quotations (P03)** | Structured intake for Printing and Garment jobs, garment size breakdowns, line-item quotations, payment terms | MEDIUM | Sequential `TZ-YYYY-NNNNN` order numbers, half-away-from-zero line math, overdue flag, duplicate order, hold/resume/cancel, list & Kanban/card board (`D1`–`D4`) |
| **Design Queue & Proof Versioning (P04)** | Assigning designers, self-assigning unassigned jobs, uploading design proofs (JPG/PNG/PDF ≤ 50 MB; AI/PSD/CDR ≤ 200 MB) | MEDIUM | MinIO S3 storage, 400 px thumbnails, immutable approved proof versions (`v1`, `v2`…), revision counter (`F1`, `F2`, `D5`) |
| **Per-Store Inventory Operations (P05)** | Stock-in, inter-store transfers with two-step receive confirmation, damage requests with photo + SM approval, stock counts, low/out alerts | MEDIUM | Balances derived from ledger (`Available = OnHand - Reserved`); negative stock rejected (`STOCK_NEGATIVE_NOT_ALLOWED`); alerts fire once per threshold crossing (`H1`, `H4`–`H9`) |
| **Order Material Requirements & Allocation (P06)** | Defining Taza vs. Client-supplied materials per stage (`Sample`/`Production`), reserving available stock, handling shortages | HIGH | Row-locked atomic reservation (`MaterialAllocator`), `MaterialStatus` (`NotDefined`/`Shortage`/`AwaitingClientMaterial`/`External`/`Ready`), auto-allocation on `StockIn` oldest-deadline-first, client receipt logging (`D6`) |
| **Sample Production Tracking (P07)** | Auto-created sample tickets when design is approved (or SM `skip-sample`), worker assignment, pause reasons, sample ready photo | MEDIUM | Mobile-first floor queue (`G1`–`G5`), sample-stage material issue on `mark-sample-ready` |
| **Mass Production Authorization & Output Logging (P08)** | SM production authorization gate, bulk stock issue on start, daily good/waste output (per-size for garments), planned vs. actual usage | HIGH | Enforces `MaterialStatus ∈ {Ready, External}` + deposit gate; converts Production reservations to `Issue` movements atomically; below-target completion requires SM override + reason (`E5`, `G6`, `G7`, `D7`) |
| **Invoicing, Payments, Cheques & Credit (P09)** | Deposit/final invoices, Cash/Bank Transfer/Cheque recording, cheque clearing lifecycle, credit authorization, ageing receivables, refunds | HIGH | Final invoice locked until `ProductionCompleted`; only `Cleared` cheques count toward `Paid`; `Bounced` cheques reopen balance; credit/paid state auto-advances order to `ReadyForDelivery` (`D8`, `E6`, `E8`, `E9`, `I1`, `I2`) |
| **Partial/Full Delivery & Order Closure (P10)** | Recording deliveries with receiver details & signed note photo, partial delivery tracking, early close, full order lock | MEDIUM | `DeliveredAndClosed` locks all edits (`ORDER_LOCKED`) except payments against open credit; cancellation closes tickets & releases reservations (`D9`, `E7`) |
| **In-App Real-Time & Telegram Notifications (P11)** | Instant notifications and daily 08:00 EAT scheduled reminders for deadlines, stale approvals, low stock, and overdue credit | MEDIUM | Transactional `NotificationOutbox` + Hangfire + SignalR (`/hubs/notifications`) + `Telegram.Bot` deep-link pairing (`A4`, `A5`) |
| **Role Dashboards, Reports, PDFs & Audit Log (P12)** | Role-tailored home views, 11 operational/financial reports (JSON/XLSX/PDF), bilingual Quotation & Delivery Note PDFs, linked orders, audit trail | MEDIUM | ClosedXML (XLSX), QuestPDF (PDF), EF Core `SaveChanges` `AuditLog` interceptor (SM-only viewer), money reports blocked without `prices.view` (`B1`–`B4`, `J1`–`J4`, `K3`) |
| **Data Import, PWA, Backups & Go-Live Hardening (P13)** | Opening clients/stock Excel import with dry-run validation, installable mobile PWA shell, 4-viewport acceptance suite, backups | MEDIUM | `vite-plugin-pwa` offline shell (API responses never cached), nightly `pg_dump` + MinIO mirror, AT-01..AT-14 verification (`K4`, `L4`) |

---

### Differentiators (Taza-Specific Rules & Competitive Advantage)

These features directly encode Taza Printing & Advertising's physical factory workflow, financial confidentiality, and Ethiopian operating context (`PROJECT.md` Core Value; Confidence: **HIGH**).

| Feature | Value Proposition | Complexity | Notes |
|---|---|---|---|
| **9-Role Belt-and-Suspenders RBAC (`Api` + `Application`)** | Prevents unauthorized approvals, price access, or cross-role mutations even if UI or API routes change | HIGH | Static `PermissionMatrix` shared across ASP.NET policies and `ICurrentUser` handler checks; `OrderStateMachine` enforces per-transition actor roles; unit tests assert matrix/state-machine consistency (`P01`, `.planning/notes/backend-rbac-architecture.md`) |
| **2nd/6th Floor Physical Store & Ticket Isolation** | Mirrors the real building layout (2nd floor Printing / `STORE_2F`, 6th floor Garment / `STORE_6F`) so operators see zero clutter from the other floor | MEDIUM | `OrderCategory` routes sample/mass tickets and stock reservations (`Printing → Floor 2 / STORE_2F`, `Garment → Floor 6 / STORE_6F`); handlers enforce `ticket.Floor == currentUser.Floor` and store-lead location scoping (`P02`, `P05`, `P06`, `P07`) |
| **Two Enforced Client Approval Gates (Gate 1 & Gate 2)** | Eliminates costly reprints/remakes by blocking sample production until design proof is approved, and blocking mass production until sample is approved (or waived) | HIGH | Gate 1 (`AwaitingDesignApproval`): tracks share channel, decision, revision count; Gate 2 (`AwaitingSampleApproval`): supports `changesRequested` with `scope=sample` (new sample ticket) vs. `scope=design` (resets design approval and loops back to `DesignInProgress`) (`P04`, `P07`) |
| **Zero-Leak `[PriceField]` JSON Redaction** | Guarantees Designers and 2nd/6th floor staff never see unit prices, totals, invoices, payments, or money reports in UI, API JSON, or Telegram notifications | MEDIUM | `System.Text.Json` `DefaultJsonTypeInfoResolver` modifier sets `ShouldSerialize = false` on `[PriceField]` properties when caller lacks `prices.view` (property omitted completely, not `null`, keeping a single OpenAPI schema); Telegram templates also omit amounts for floor/design roles (`P01`, `P03`, `P09`, `P11`) |
| **Bilingual Amharic/English + Dual Ethiopian/Gregorian Calendar** | Eliminates language and date-conversion friction across office and floor staff and client-facing PDFs | MEDIUM | `react-i18next` (`am`/`en`) with `Noto Sans Ethiopic`, ESLint `i18next/no-literal-string`, backend + frontend Ethiopian calendar converters (Pagume 5/6 leap-year verified 2020–2030), `<DualDate>` showing primary user preference + secondary date, bilingual Quotation/Delivery PDFs (`P01`, `P12`) |
| **Append-Only Stock & Payment Ledgers** | Ensures full financial and material accountability with zero silent edits or deletions | HIGH | No `PUT`/`PATCH`/`DELETE` routes on `StockMovement` or `Payment`; corrections use `Adjustment`/`Return` or negative reversal payment rows (`POST /api/payments/{id}/reverse`); derived balances + `ItemLocation` row-locked cache (`P05`, `P09`) |
| **API-Owned State Machine with `allowedActions`** | Prevents frontend/backend rule drift; UI only renders actions computed by the domain state machine for the current order state, guards, and user role | MEDIUM | Static `OrderStateMachine` table in `Taza.Domain` handles 15 statuses, guard error codes (`ORDER_DEPOSIT_NOT_RECEIVED`, `ORDER_MATERIALS_NOT_READY`, etc.), and `OrderStatusHistory` (`docs/02-backend-guide.md` §5) |
| **Mobile-First 4-Viewport Floor Experience (≥ 44 px, Zero Horizontal Scroll)** | Floor staff work on personal Android phones (360–393 px) in noisy workshops without desktop access | MEDIUM | Card layouts (`ResponsiveList`) on `< md`, `inputmode=numeric`, bottom-sheet pause reasons, native camera `capture` for sample photos/damage evidence/delivery notes, sticky mobile action bars (`docs/05-ui-screens.md`, `P00`–`P13`) |

---

### Anti-Features (Out of Scope & Deliberately Excluded Patterns)

Items explicitly deferred to R2/R3, explicitly excluded from Taza (`PROJECT.md`, `docs/00-master-plan.md`), or architectural anti-patterns that would undermine correctness.

| Anti-Feature | Why Requested / Temptation | Why Problematic for Taza v1 | Alternative in v1 |
|---|---|---|---|
| **Counter Sales, PO Workflow & Supplier Payables (R2)** | Natural adjacency to inventory & clients | Doubles accounting/POS scope before core job-shop order flow is validated; introduces walk-in POS receipts and AP ledgers | Defer to **R2**; v1 tracks `Supplier` master data and `StockIn` references/unit costs only (`P02`, `P05`) |
| **Tenders, Advertising, Newspaper, EGP, Events, Interior Design (R3)** | Future business lines of Taza | Each line has distinct workflows (bid bonds, ad slot scheduling, event milestones) that dilute the Printing + Garment state machine | Defer to **R3**; v1 restricts `OrderCategory` to `{Printing, Garment}` (`P03`) |
| **Official Gov Tax Invoicing, Client Portal, Payroll/HR/GL (Excluded)** | Standard full-ERP modules | Regulatory fiscal integration (ERCA), external client auth/support, and full double-entry GL/payroll add massive compliance and maintenance burden for a 15–30 person shop | Explicitly **excluded**; v1 records `fiscalReceiptNo` / VAT / withholding fields on internal `Invoice` rows (`P09`) and logs manager-mediated client approvals (`P04`, `P07`) |
| **Editable/Deletable Stock or Payment Rows** | "Quick fix" for operator typos | Destroys auditability and creates balance drift between physical stock/cash and system totals | Append-only `StockMovement` and `Payment` tables with explicit `Adjustment` / `Return` / reversal entries (`P05`, `P09`) |
| **Returning `null` or `0` for Redacted Price Fields** | Simpler DTO mapping without custom JSON contract modifier | Leaks field existence or misleads callers (`0 ETB` looks like a free order); splitting DTOs breaks single-schema OpenAPI codegen (`npm run gen:api`) | `[PriceField]` attribute + `System.Text.Json` `ShouldSerialize = false` omits keys completely (`P01`) |
| **SMS / Email Notifications & Stock Valuation Report** | Extra notification channels or inventory accounting reports | SMS gateways in Ethiopia add cost/reliability friction; weighted-average/FIFO valuation is unneeded until R2 purchasing | In-app SignalR + Telegram Bot (`P11`); stock quantities + unit cost on `StockIn` (`P05`, `P12`) |
| **Client-Side State Transition / Permission Logic** | Responsive UX by checking rules in React | Rules inevitably diverge from API; security bypass risk on API calls | API `OrderStateMachine` computes `allowedActions[]` and enforces all guards server-side (`P03`) |
| **Caching API Responses in PWA Service Worker** | Offline read access on phones | Stale stock balances, stale permissions, or cached price data create severe operational and security bugs | `vite-plugin-pwa` caches static app shell + offline fallback (`L4`) only; API responses are never cached (`P13`) |

---

## Feature Dependencies

```
P00 (Walking Skeleton, ProblemDetails, 4-Viewport Harness, i18n Scaffold)
 └──requires──> P01 (Identity/JWT, 9-Role PermissionMatrix, [PriceField], Amharic/Ethiopian Calendar)
                 ├──requires──> P02 (Clients, Items, Suppliers, STORE_2F / STORE_6F)
                 │               ├──requires──> P03 (Order Intake, Quotations, State Machine Core: hold/resume/cancel)
                 │               │               ├──requires──> P04 (MinIO FileStore, Design Queue, Proofs, Gate 1)
                 │               │               └──enhances──> P06 (Order Materials & Stock Allocation)
                 │               └──requires──> P05 (Append-Only StockLedger, StockIn, Damage, Transfers, Counts)
                 │                               └──requires──> P06 (MaterialAllocator, Shortage Alerts, Client Receipts)
                 │
                 ├──P04 + P06──requires──> P07 (Floor-Isolated Sample Tickets, Mobile Floor UI, Gate 2)
                 │                          └──requires──> P08 (SM Mass Auth Gate, Stock Issue, Output Logging, Completion)
                 │                                          └──requires──> P09 (Invoices, Append-Only Payments, Cheques, Credit, Real Deposit Gate)
                 │                                                          └──requires──> P10 (Partial/Full Delivery, Order Lock, Cancel Side Effects)
                 │                                                                          └──requires──> P11 (Outbox, SignalR, Telegram Bot, Hangfire Reminders)
                 │                                                                                          └──requires──> P12 (Role Dashboards, 11 Reports, PDFs, AuditLog)
                 │                                                                                                          └──requires──> P13 (AT-01..AT-14, Import, PWA, Backups)

Cross-Phase Rule Upgrades (Stub -> Real):
- P04/P08 Deposit Gate ──upgraded by──> P09 (IDepositPolicy reads real cleared payments)
- P05/P06/P08 Notification Records ──upgraded by──> P11 (Outbox -> SignalR + Telegram + Hangfire reminders)
- P02 Client Show (empty orders/balances) ──enhanced by──> P03 (orders) & P09 (billed/paid/outstanding)
```

### Dependency Notes

- **P01 RBAC & `[PriceField]` before all business modules:** Every subsequent API endpoint relies on `PermissionMatrix` policies, `ICurrentUser` floor/ownership checks, and `[PriceField]` JSON redaction so price secrecy (AT-12) holds from day one (`P03` onward).
- **P02 + P05 before P06:** Material allocation (`P06`) cannot reserve stock without store locations (`STORE_2F`/`STORE_6F` in `P02`) and the row-locked append-only `StockLedger` (`P05`).
- **P04 + P06 before P07 & P08:** Gate 1 (`P04`) triggers `auto-start-sample` (`P07`), and mass production authorization (`P08`) requires both Gate 2 (`SampleApproved` in `P07`) and `MaterialStatus ∈ {Ready, External}` (`P06`).
- **Deposit Gate progressive activation (`P04` → `P08` → `P09`):** `IDepositPolicy` is checked in `start-design` (`P04`) and `authorize-mass-production` (`P08`); until `P09` implements real `Payment` rows, orders requiring upfront/before-production deposits are intentionally blocked by the policy stub (documented in `P04` and `P08`).
- **Notifications (`P05`/`P06`/`P08` → `P11`):** Earlier phases record domain events / simple in-app notifications; `P11` unifies delivery via `NotificationOutbox` + SignalR + Telegram + Hangfire reminders.
- **P10 closure unlocks clean P12 reporting:** Turnaround metrics, receivables ageing, and `ProductionCompleted` → `ReadyForDelivery` → `DeliveredAndClosed` flows must stabilize in `P09`–`P10` before `P12` aggregates them.

---

## MVP Definition

### Launch With (v1 — Complete P00–P13 Acceptance Scope)

Because Taza is an internal single-company operations replacement (`AT-01`..`AT-14`), v1 launch requires the full end-to-end order lifecycle across `P00`–`P13`:

- [x] **P00–P01 Foundation:** Clean Architecture skeleton, 9-role RBAC, `UserAuthSnapshot`, `[PriceField]` redaction, Amharic/English + Ethiopian/Gregorian dates
- [x] **P02–P03 Intake:** Clients (with Ethiopian phone validation & duplicate warning), item catalog (`STORE_2F`/`STORE_6F`), orders (`TZ-YYYY-NNNNN`), quotations, hold/resume/cancel
- [x] **P04–P08 Production Pipeline:** MinIO design proofs + Gate 1, append-only `StockLedger`, atomic material allocation + client material tracking, floor-isolated mobile sample tickets + Gate 2, SM-authorized mass production + output logging
- [x] **P09–P10 Cash & Closure:** Invoices, append-only payments (cash/transfer/cheque lifecycle), credit authorization, partial/full delivery, closed-order locking, cancellation cleanup
- [x] **P11–P13 Visibility & Go-Live:** SignalR + Telegram + Hangfire reminders, role dashboards, 11 XLSX/PDF reports, quotation & delivery PDFs, audit log, Excel opening data import, PWA shell, backups, and AT-01..AT-14 passing on all 4 viewports

### Add After Validation (v1.x / R2)

- [ ] **Direct Counter Sales of Printing Materials** — Needed once internal job-order inventory balances are trusted in production (`PROJECT.md` Out of Scope → R2)
- [ ] **Purchase Order (PO) Workflow & Supplier Payables** — Triggered when management wants formal PO approvals and vendor ageing beyond simple `StockIn` references (R2)
- [ ] **Stock Valuation Report & Client Credit Limits** — Explicitly deferred from `P02` (`CreditLimit` field exists on `Client` in schema sketch) and `P12` ("stock valuation report — later release")

### Future Consideration (v2+ / R3 & Excluded)

- [ ] **New Business Lines (R3):** Tenders, advertising, newspaper printing, EGP, event planning, interior design
- [ ] **Excluded Integrations:** Official government tax invoicing (ERCA fiscal API), external client self-service portal, payroll/HR/general ledger

---

## Feature Prioritization Matrix

| Feature Group | User Value | Implementation Cost | Priority |
|---|---|---|---|
| **P00–P01 Auth, 9-Role RBAC, `[PriceField]`, Am/En + Eth Calendar** | HIGH | MEDIUM | P1 |
| **P02–P03 Clients, Catalog, Order Intake & State Machine Core** | HIGH | MEDIUM | P1 |
| **P04 & P07 Design Proofs (Gate 1) & Floor-Isolated Samples (Gate 2)** | HIGH | HIGH | P1 |
| **P05–P06 Append-Only StockLedger & Row-Locked Material Allocation** | HIGH | HIGH | P1 |
| **P08–P10 Mass Production, Append-Only Billing/Cheques & Delivery Lock** | HIGH | HIGH | P1 |
| **P11–P12 SignalR/Telegram Notifications, Role Dashboards, Reports & PDFs** | HIGH | MEDIUM | P1 |
| **P13 Data Import, PWA Shell, Backups & AT-01..AT-14 Hardening** | HIGH | MEDIUM | P1 |
| **R2 Counter Sales, Purchase Orders, Supplier Payables & Stock Valuation** | MEDIUM | HIGH | P2 |
| **R3 Tenders, Advertising, Newspaper, Events & Interior Design** | LOW (for v1) | HIGH | P3 |

---

## Competitor Feature Analysis

Comparison against typical off-the-shelf Print MIS / generic ERP tools (Confidence: **MEDIUM** — standard industry baseline, not a specific vendor audit):

| Feature | Generic Print MIS (e.g., PrintSmith / Pressero) | Generic ERP (e.g., Odoo / ERPNext) | Taza v1 Approach |
|---|---|---|---|
| **Amharic + Ethiopian Calendar** | Absent; English/Gregorian only | Community translations; poor Ethiopic/Pagume dual-date PDF & UI support | Native `Noto Sans Ethiopic`, `<DualDate>`, backend/frontend Pagume-verified converter, bilingual A4 PDFs |
| **Floor Role Price Secrecy** | Often weak or requires paid enterprise tier; null/hidden UI only | Complex record rules; easy to leak totals in shared views/notifications | Compile-time `[PriceField]` + JSON omission (`ShouldSerialize = false`) + redacted Telegram templates |
| **2nd/6th Floor Split (Printing + Garment)** | Print-only (no garment size breakdowns/tailoring) | Requires heavy customization of multi-warehouse + MRP | Purpose-built `OrderCategory` routing to `STORE_2F`/`STORE_6F` and Floor 2/6 mobile queues |
| **Two-Gate Client Approval (Design + Sample)** | Basic proof approval; rarely models physical sample ticket + sample/design rollback scope | No native Gate 1 + Gate 2 state machine | Enforced `OrderStateMachine` with `scope=sample` vs. `scope=design` loopback and `skip-sample` waiver |
| **Telegram Integration** | Email/SMS focused | Requires third-party modules | Built-in `Telegram.Bot` QR/deep-link pairing + language-aware, price-safe alerts (`P11`) |

---

## Sources

- `D:\project\Taza Printing\.planning\PROJECT.md` — Core value, active P00–P13 scope, R2/R3/excluded boundaries, key architectural decisions (**HIGH**)
- `D:\project\Taza Printing\docs\00-master-plan.md` — 9 roles, order lifecycle, technology stack, mandatory constraints, P00–P13 roadmap (**HIGH**)
- `D:\project\Taza Printing\docs\02-backend-guide.md` — Domain model, enums, permissions, static `OrderStateMachine` transition/guard table (**HIGH**)
- `D:\project\Taza Printing\docs\05-ui-screens.md` — Complete MVP screen inventory (`A1`–`L6`), desktop/mobile parity, design tokens (**HIGH**)
- `D:\project\Taza Printing\docs\phases\P00`–`P13` — Detailed tasks, error codes, unit tests (`UT-*`), and E2E/acceptance tests (`AT-01`..`AT-14`) (**HIGH**)
- `D:\project\Taza Printing\.planning\notes\backend-rbac-architecture.md` — Belt-and-suspenders RBAC, `UserAuthSnapshot`, `[PriceField]` serialization decision (**HIGH**)

---
*Feature research for: Taza Printing and Advertising*
*Researched: 2026-12-10*
