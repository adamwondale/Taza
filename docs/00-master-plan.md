# Taza – Master Plan (PRD)

> Source of truth for requirements: **SRS v0.1** (`Taza_SRS_v0.1.docx`, kept outside git). Requirement IDs such as `FR-ORD-01`, `NFR-02`, `AT-05` refer to that document. This file summarizes it for planning.

## 1. Product

A web application for **Taza Printing and Advertising** that manages printing and garment jobs from client intake to delivery: design approval, sample production, mass production, inventory, payment and delivery.

**Users:** about 15–30 staff. Office staff use desktop browsers. Floor staff (2nd floor printing, 6th floor garment) use their own phones.

**Languages:** Amharic and English, switchable per user. **Dates:** Ethiopian and Gregorian calendars. **Currency:** ETB.

## 2. Roles

| Code | Held by |
|---|---|
| `FirstManager` | First Manager: client intake, quotations, sharing proofs and samples, logging client decisions, delivery |
| `SecondManager` | Second Manager: order review, materials, production authorization (Production Supervisor), credit, stock approvals, all reports, user admin |
| `Designer` | Two designers |
| `Accountant` | Accountant |
| `PrintLead` | 2nd-floor assistant supervisor |
| `PrintOperator` | 2nd-floor machine operator and assistant |
| `GarmentLead` | 6th-floor tailoring specialist |
| `GarmentOperator` | 6th-floor assistant tailor and machine operator |
| `SystemAdmin` | Technical admin (may be the Second Manager) |

Designers and floor roles never see prices, invoices or payments.

## 3. MVP scope

**In:** users and permissions; clients; orders (Printing, Garment) with quotation and payment terms; design proofs and client design approval; sample tickets per floor and client sample approval; mass production authorization, output logging, completion; materials per order (Taza stock reserved then deducted, client material recorded only); inventory per store (2nd floor, 6th floor); invoices, payments (cash, bank transfer, cheque), deposits, credit; delivery and closure; in-app and Telegram notifications; dashboards, reports, PDFs; audit log.

**Out (later releases):** counter sales of materials, tenders, advertising, new business lines (newspaper, EGP, events, interior design), purchase-order workflow, official tax invoicing, client portal, payroll/HR/ledger.

## 4. Order lifecycle (summary)

```
PENDING_REVIEW → DESIGN_IN_PROGRESS → PROOF_UPLOADED → AWAITING_DESIGN_APPROVAL → DESIGN_APPROVED
→ SAMPLE_IN_PRODUCTION → SAMPLE_READY → AWAITING_SAMPLE_APPROVAL → SAMPLE_APPROVED
→ MASS_PRODUCTION_ACTIVE → PRODUCTION_COMPLETED → READY_FOR_DELIVERY → DELIVERED_AND_CLOSED
Any active state → ON_HOLD (resume to previous) | CANCELLED
```

Side attributes checked by guards: `MaterialStatus` (NOT_DEFINED, EXTERNAL, AWAITING_CLIENT_MATERIAL, SHORTAGE, READY) and `PaymentStatus` (UNPAID, PARTIAL, PAID, CREDIT_AUTHORIZED, OVERDUE, REFUND_DUE). Full transition table: [02-backend-guide.md §5](02-backend-guide.md#5-order-state-machine).

## 5. Technology

| Layer | Choice |
|---|---|
| Backend | ASP.NET Core Web API, .NET 10, C#, Clean Architecture (Domain, Application, Infrastructure, Api) |
| Database | PostgreSQL, EF Core (Npgsql), code-first migrations |
| Auth | ASP.NET Core Identity + JWT, policy-based permissions |
| Jobs / real time | Hangfire (PostgreSQL storage), SignalR |
| Notifications | Telegram Bot API (`Telegram.Bot`) |
| Files | S3-compatible storage (MinIO locally) |
| Reports | ClosedXML (XLSX), QuestPDF (PDF; check licence) |
| Frontend | Refine (React + Vite), TypeScript, Ant Design (`@refinedev/antd`), react-i18next, `vite-plugin-pwa` |
| Tests | xUnit + Shouldly (backend unit), Playwright (end-to-end, 4 viewports), Vitest (pure frontend utilities only) |
| Hosting | Docker Compose: nginx (frontend + API proxy), api, postgres, minio |

## 6. Constraints

- **TDD is mandatory.** Every phase lists its tests. Tests are written first and must fail before code is written. See [01-conventions-and-tdd.md](01-conventions-and-tdd.md).
- **Mobile is first-class.** Every end-to-end test runs on desktop (1366×768), tablet (768×1024), mobile (393×851) and small (360×640) unless explicitly tagged otherwise. No horizontal page scroll at any size.
- **The API owns business rules.** The frontend never decides whether a transition, stock movement or payment is allowed.
- **Append-only ledgers.** Stock movements and payments are never edited or deleted; corrections are reversal entries.

## 7. Roadmap

Each phase is a vertical slice: domain + API + UI + tests. A phase is complete only when its exit gate passes (see each phase file).

| # | Phase | Goal | Key SRS refs | Success criteria (summary) |
|---|---|---|---|---|
| P00 | Walking skeleton | Repo, solution, Docker, CI, test harness | §9, NFR-10 | Health endpoint; login page renders on 4 viewports without horizontal scroll; CI runs both test layers |
| P01 | Auth, roles, language, calendar | Secure login, role permissions, Amharic/English, Ethiopian dates | FR-USR, §3, NFR-02 | Each role sees only its menus; API returns 403 for forbidden calls; dates show in both calendars |
| P02 | Master data | Clients, item catalog, store locations | FR-CLI, FR-INV-01 | Create/edit/search clients and items on all viewports; duplicate phone warning |
| P03 | Order intake + state machine core | Orders with print/garment/service lines (mixed orders allowed), payment terms, list/board, hold/resume/cancel, blocked-action reasons | FR-ORD, §4 | Order numbers `TZ-YYYY-NNNNN`; totals correct; invalid transitions rejected with codes |
| P04 | Design + Gate 1 | Design queue, proof versions, share log, design decision | FR-DES, FR-APR | Changes requested loops back with revision count; gate blocks progress |
| P05 | Inventory | Stock ledger, stock in, damage approval, transfer, count, alerts | FR-INV | Balances derive from ledger; stock never negative; low/out-of-stock alerts once per change |
| P06 | Materials + allocation | Material lines, reservation, shortage, client material receipts | FR-MAT-01..06, §4.3 | AT-01, AT-02 pass; MaterialStatus correct in all cases |
| P07 | Samples + Gate 2 | Sample tickets per floor, mobile ticket UI, sample decision, skip sample | FR-PRD-01..05/07, FR-APR | AT-03, AT-05 pass; floor screens pass on small viewport |
| P08 | Mass production | Authorization guards, stock issue, output logs, completion, actual usage | FR-PRD-06/08/09/10, FR-MAT-07..09 | AT-06, AT-07, AT-08 pass |
| P09 | Billing + payments | Invoices, payments, cheque event history, pending-cheque holds, overpayment guards, credit with client limit, deposit gate, refunds | FR-PAY | AT-09, AT-10, AT-11 pass; floor roles see no prices (AT-12) |
| P10 | Delivery + closure | Delivery records, partial delivery, close, cancel side effects | FR-DLV, FR-MAT-10 | AT-13 passes; closed orders read-only |
| P11 | Notifications | In-app SignalR, Telegram bot, reminders | FR-NOT, FR-APR-06, FR-PAY-07 | AT-14 passes; event matrix delivered to right roles |
| P12 | Dashboards, reports, audit | Role dashboards, XLSX/PDF reports, quotation/delivery PDFs, audit log | FR-RPT, FR-AUD, FR-ORD-10, FR-DLV-03 | Money reports hidden from non-finance roles; exports open correctly |
| P13 | Hardening + go-live | Full acceptance suite, data import, backups, PWA, security | §11, NFR-03..11 | AT-01..AT-14 pass on all viewports; restore test passes |

Phase files: [phases/](phases/).
