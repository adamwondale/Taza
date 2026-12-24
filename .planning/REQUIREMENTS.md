# Requirements: Taza

**Defined:** 2026-12-08
**Core Value:** Every order moves through enforced state-machine gates with strict role-based access control, append-only stock and payment ledgers, and zero price leakage to designers or floor staff.

## v1 Requirements

Requirements for initial MVP release (`P00`–`P13`), derived from `docs/00-master-plan.md`, `docs/02-backend-guide.md`, `docs/phases/P00`–`P13`, and `.planning/notes/backend-rbac-architecture.md`.

### Walking Skeleton & Foundation (`P00`)

- [x] **SKEL-01**: Solution compiles as .NET 10 Clean Architecture (`Taza.Domain`, `Taza.Application`, `Taza.Infrastructure`, `Taza.Api`, `Taza.Domain.Tests`, `Taza.Application.Tests`) with vertical `Features/` and `Endpoints/` slices, nullable enabled, and warnings as errors
- [x] **SKEL-02**: API exposes `GET /api/health` and `GET /api/health/ready` (DB check), RFC 7807 `ProblemDetails` with `code` extension, `TimeProvider` injection, and `Testing`-only `/api/test/reset` endpoints disabled in Production
- [x] **SKEL-03**: Docker Compose (`nginx`, `api`, `postgres`, `minio`) starts the stack cleanly with `TZ=Africa/Addis_Ababa`, `Noto Sans Ethiopic`, and Linux font support
- [x] **SKEL-04**: Refine + Ant Design (`antd` 5.x) frontend shell renders `/login`, i18n (`en.json`/`am.json` key parity), responsive Sider/Drawer navigation, and passes Playwright 4-viewport (`desktop`, `tablet`, `mobile`, `small`) zero-horizontal-scroll gates via `scripts/verify-phase.ps1` and CI

### Auth, RBAC Core, Language & Calendar (`P01`)

- [x] **AUTH-01**: Users authenticate with username/password (`POST /api/auth/login`) receiving 15-min JWT access tokens and `httpOnly` refresh cookies (12h default, 30d remember-device), with 5-attempt/15-min rate limiting (429) and `POST /api/auth/refresh` / `logout`
- [x] **AUTH-02**: Belt-and-suspenders RBAC enforces ASP.NET authorization policies on API routes from static `PermissionMatrix` (9 roles) AND injects `ICurrentUser` into `Taza.Application` handlers for permission, floor, and assignment checks (proven consistent with `OrderStateMachine` by unit tests)
- [x] **AUTH-03**: `JwtBearerEvents.OnTokenValidated` validates a cached `UserAuthSnapshot` (`IsActive`, `Role`, `Floor`, `SecurityStamp`) so deactivated or role/floor-reassigned users lose access immediately rather than waiting out the 15-min JWT lifetime
- [x] **AUTH-04**: `[PriceField]` attribute + `System.Text.Json` `DefaultJsonTypeInfoResolver` modifier omits money properties completely (not `null`) whenever `ICurrentUser` lacks `prices.view`, paired with an `IOpenApiSchemaTransformer` so `npm run gen:api` types those fields as optional (`?:`)
- [x] **AUTH-05**: Authorized admins (`SecondManager`, `SystemAdmin` via `users.manage`) can list, create, update, deactivate, and reset passwords for users (`/api/users`), and any user can update language (`am`/`en`) and calendar (`ethiopian`/`gregorian`) via `PATCH /api/me`
- [x] **I18N-01**: Backend (`Domain`) and frontend (`lib/ethiopianCalendar.ts`) convert accurately between Gregorian and Ethiopian dates including `Pagume 5/6` leap years (verified 2020–2030), displayed via `<DualDate>` and `react-i18next` (`am`/`en`) with `eslint-plugin-i18next` guarding against literal strings

### Master Data (`P02`)

- [x] **MAST-01**: Authorized office roles can create, edit, search, and page (`{ items, total }`) clients with Ethiopian phone format validation (`09`/`07`/`+251`) and duplicate phone/TIN warning
- [x] **MAST-02**: Authorized roles can manage the item catalog (unique uppercase codes, Amharic/English names, units, standard costs) and suppliers, with seeded `STORE_2F` (2nd floor) and `STORE_6F` (6th floor) store locations and reorder thresholds

### Order Intake & State Machine Core (`P03`)

- [x] **ORDR-01**: `FirstManager` and `SecondManager` can create orders (`TZ-YYYY-NNNNN`) with specifications and one or more order lines (`Print`, `Garment` or `Service`; Category derived as Printing, Garment or Mixed; size breakdown per garment line; server-computed half-away-from-zero totals), deadlines, payment terms, and duplicate-order support
- [x] **ORDR-02**: Static `OrderStateMachine` in `Taza.Domain` owns all 15 statuses, guard error codes, `OrderStatusHistory`, `RowVersion` optimistic concurrency, and `allowedActions[]` + `blockedActions[{action, code}]` projection (state-guard failures shown to the user as reasons); supports `hold`, `resume` (to `PreviousStatus`), and `cancel` (`SecondManager`) with list and board views

### Design & Gate 1 (`P04`)

- [x] **DESN-01**: `IFileStore` (MinIO S3) stores uploaded design source files and proofs (`JPG`/`PNG`/`PDF` <= 50 MB; `AI`/`PSD`/`CDR` <= 200 MB) with 400 px thumbnails served through RBAC-checked API endpoints
- [x] **DESN-02**: `SecondManager` starts design (`start-design`, checking `BeforeDesign` deposit gate via `IDepositPolicy`), `Designer` self-assigns, and only the assigned designer (or `SecondManager` on their behalf; otherwise `ORDER_NOT_ASSIGNED`) uploads immutable proof versions (`v1`, `v2`…), and `FirstManager`/`SecondManager` record share channel and Gate 1 client decision (`approved`, `changesRequested` incrementing `DesignRevisions`, or `rejected` → `OnHold`/`Cancelled`)

### Inventory (`P05`)

- [x] **INVT-01**: Append-only `StockLedger.Post` records immutable `StockMovement` rows (`StockIn`, `Return`, `Damage`, `TransferOut`/`TransferIn`, `Adjustment`) and updates cached `ItemLocation.OnHand`/`Reserved` inside an explicit transaction with `SELECT ... FOR UPDATE`, rejecting negative balances (`STOCK_NEGATIVE_NOT_ALLOWED`)
- [x] **INVT-02**: Floor leads and managers can run two-step inter-store transfers (`STORE_2F` ↔ `STORE_6F`), submit photo-backed `DamageRequest`s for `SecondManager` approval, conduct physical stock counts, and trigger state-transition-only `StockAlert`s when stock crosses `Ok`/`Low`/`Out`

### Materials & Allocation (`P06`)

- [x] **MATL-01**: Authorized roles can define `MaterialRequirement` lines per order (`Taza` vs `Client` source; `Sample`/`Production` stage) and atomically reserve/release available Taza stock using deterministic `(ItemId, LocationId)` lock ordering to prevent deadlocks and overselling
- [x] **MATL-02**: System derives `MaterialStatus` (`NotDefined`, `Shortage`, `AwaitingClientMaterial`, `External`, `Ready`), auto-allocates newly stocked items (`StockIn`) to waiting orders oldest-deadline-first, and logs `ClientMaterialReceipt`s for client-supplied stock

### Samples & Gate 2 (`P07`)

- [x] **SMPL-01**: `DesignApproved` auto-creates one floor-routed `ProductionTicket` (`Sample`) per production line (Print line → Floor 2, Garment line → Floor 6) unless `SecondManager` executes `skip-sample` with a reason; floor leads/operators see only their own floor's tickets on a mobile-first (`360×640`) interface
- [x] **SMPL-02**: Assigned floor staff mark each sample ticket ready (`mark-sample-ready`; order becomes `SampleReady` when all are ready) with camera photo evidence (issuing Sample-stage materials), and `FirstManager`/`SecondManager` log Gate 2 decision (`approved`, `changesRequested` with `scope=sample` or `scope=design` resetting Gate 1, or `rejected`)

### Mass Production (`P08`)

- [x] **PROD-01**: Only `SecondManager` can authorize mass production (`authorize-mass-production`), enforcing `MaterialStatus ∈ {Ready, External}` and `BeforeProduction` deposit policy, atomically issuing reserved Production stock and creating one Mass `ProductionTicket` per production line
- [x] **PROD-02**: Floor leads/operators log daily good and waste output counts (per-size for garments) and actual usage; `report-production-complete` (per ticket; order completes when every mass ticket is complete) enforces good qty >= line qty unless `SecondManager` supplies an override reason

### Billing & Payments (`P09`)

- [x] **BILL-01**: Finance roles (`Accountant`, `FirstManager`, `SecondManager` per matrix) issue deposit and final invoices (final invoice locked until `ProductionCompleted`, one final per order, Σ invoices ≤ order total) and record immutable `Payment` rows (`Cash`, `BankTransfer`, `Cheque`) with reasoned reversal entries instead of edits/deletes; a payment may not exceed the collectable amount (balance minus pending cheques, `PAYMENT_EXCEEDS_BALANCE`)
- [x] **BILL-02**: Cheque clearing lifecycle stored as append-only `ChequeEvent`s (`Received` → `Deposited` → `Cleared`/`Bounced`, bounce needs a reason) ensures only `Cleared` cheques count toward `Paid` while pending cheques hold their amount; `SecondManager` can authorize `CreditAuthorization` (≤ order balance and within the client's credit limit across open credit orders); real `IDepositPolicy` gates `start-design`/`authorize-mass-production`; `ProductionCompleted` + `Paid`/`CreditAuthorized` triggers `auto-ready-for-delivery`; client balances and refunds (`RefundDue`) are tracked accurately

### Delivery & Closure (`P10`)

- [x] **DLVR-01**: `FirstManager`/`SecondManager` record partial or full deliveries (`ReadyForDelivery`) per production line (`DeliveryLine`; order closes when every line is fully delivered) with receiver name, quantities, and signed delivery-note photo (`DeliveredAndClosed` locks edits with `ORDER_LOCKED`, except open credit payments), or `SecondManager` closes partially delivered orders with a reason
- [x] **DLVR-02**: Cancelling an order (`SecondManager`) cleanly closes open production tickets, releases unissued stock reservations, and flags paid amounts as `RefundDue`

### Notifications (`P11`)

- [x] **NOTF-01**: Business mutations persist `NotificationOutbox` rows in the same `IUnitOfWork` transaction; Hangfire dispatches localized, price-safe notifications to user-scoped SignalR groups (`/hubs/notifications` `user:{userId}`, triggering Refine `invalidate`) and Telegram (`Telegram.Bot` deep-link QR pairing)
- [x] **NOTF-02**: Hangfire runs scheduled `08:00 EAT` deadline, stale approval, overdue credit, and weekly SM summary jobs (with `POST /api/test/jobs/{name}` test hooks and per-user notification mute settings)

### Dashboards, Reports & Audit (`P12`)

- [x] **RPTS-01**: Each role lands on a tailored dashboard, and office/finance roles can view and export 11 operational/financial reports (JSON, ClosedXML XLSX, QuestPDF PDF) with money reports strictly blocked without `prices.view`
- [x] **RPTS-02**: System generates bilingual Amharic/English Quotation and Delivery Note PDFs (`Noto Sans Ethiopic`), supports linked/related orders, and provides an `AuditLog` viewer (`SecondManager`-only) capturing EF Core `SaveChanges` history

### Hardening & Go-Live (`P13`)

- [x] **HARD-01**: Admin can run Excel dry-run validation and commit import for opening clients and stock balances
- [x] **HARD-02**: `vite-plugin-pwa` provides an installable mobile shell (`NetworkOnly` for `/api/*` and `/hubs/*`), nightly `pg_dump` + MinIO backup/restore is verified, security headers and Hangfire dashboard auth are hardened, and full `AT-01`..`AT-14` acceptance tests pass across all 4 viewports

## v2 Requirements (R2)

Deferred to release R2 (`docs/00-master-plan.md`, `PROJECT.md`).

- **R2-01**: Direct counter sales of printing materials
- **R2-02**: Formal Purchase Order (PO) workflow and supplier payables
- **R2-03**: Stock valuation reporting and enforced client credit limits

## Out of Scope

| Feature | Reason |
|---------|--------|
| Tenders, advertising, newspaper, EGP, events, interior design | Deferred to R3 (`PROJECT.md`) |
| Official ERCA government tax invoicing integration | External fiscal hardware/API outside v1 internal ops scope |
| External client self-service portal | Approvals are logged by managers on clients' behalf in v1 |
| Payroll, HR, and full double-entry general ledger | Dedicated accounting/HR domain excluded from Taza v1 |
| SMS / email notifications | Telegram Bot + in-app SignalR cover staff alerting in v1 |
| Offline API response caching in PWA | Risk of stale stock balances and leaked `[PriceField]` data on shared floor devices |

## Traceability

Which phases cover which requirements. Updated during roadmap creation.

| Requirement | Phase | Status |
|-------------|-------|--------|
| SKEL-01 | Phase 1 (P00) | Complete |
| SKEL-02 | Phase 1 (P00) | Complete |
| SKEL-03 | Phase 1 (P00) | Complete |
| SKEL-04 | Phase 1 (P00) | Complete |
| AUTH-01 | Phase 2 (P01) | Complete |
| AUTH-02 | Phase 2 (P01) | Complete |
| AUTH-03 | Phase 2 (P01) | Complete |
| AUTH-04 | Phase 2 (P01) | Complete |
| AUTH-05 | Phase 2 (P01) | Complete |
| I18N-01 | Phase 2 (P01) | Complete |
| MAST-01 | Phase 3 (P02) | Complete |
| MAST-02 | Phase 3 (P02) | Complete |
| ORDR-01 | Phase 4 (P03) | Complete |
| ORDR-02 | Phase 4 (P03) | Complete |
| DESN-01 | Phase 5 (P04) | Complete |
| DESN-02 | Phase 5 (P04) | Complete |
| INVT-01 | Phase 6 (P05) | Complete |
| INVT-02 | Phase 6 (P05) | Complete |
| MATL-01 | Phase 7 (P06) | Complete |
| MATL-02 | Phase 7 (P06) | Complete |
| SMPL-01 | Phase 8 (P07) | Complete |
| SMPL-02 | Phase 8 (P07) | Complete |
| PROD-01 | Phase 9 (P08) | Complete |
| PROD-02 | Phase 9 (P08) | Complete |
| BILL-01 | Phase 10 (P09) | Complete |
| BILL-02 | Phase 10 (P09) | Complete |
| DLVR-01 | Phase 11 (P10) | Complete |
| DLVR-02 | Phase 11 (P10) | Complete |
| NOTF-01 | Phase 12 (P11) | Complete |
| NOTF-02 | Phase 12 (P11) | Complete |
| RPTS-01 | Phase 13 (P12) | Complete |
| RPTS-02 | Phase 13 (P12) | Complete |
| HARD-01 | Phase 14 (P13) | Complete |
| HARD-02 | Phase 14 (P13) | Complete |

**Coverage:**
- v1 requirements: 34 total
- Mapped to phases: 34 (100%)
- Unmapped: 0

---
*Requirements defined: 2026-12-08*
*Last updated: 2026-12-10 after P00 verification*
