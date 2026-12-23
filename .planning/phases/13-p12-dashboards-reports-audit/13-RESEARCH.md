# Phase 13: P12 – Dashboards, Reports, Documents and Audit Log - Research

**Researched:** 2026-12-23
**Domain:** .NET 10 EF Core `SaveChangesInterceptor` audit logging, role dashboards, 11 operational/finance/stock reports with JSON/XLSX/PDF export, QuestPDF Amharic/English Quotation & Delivery Note PDFs, bidirectional linked orders, and React/Ant Design UI
**Confidence:** HIGH (domain entities, auth matrix, Dockerfile, calendar, and package gaps verified directly in repo; external NuGet/npm versions cited via NuGet/npm)

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| T12-01 | EF Core `SaveChanges` interceptor writes `AuditLog` (user, entity, id, action, old JSON, new JSON, at) for every insert/update; no update/delete API; `GET /api/audit?entity=&entityId=&userId=&from=&to=` (SM) | §1 Audit Log Architecture, `TazaDbContext.cs`, `Permissions.AuditView` (`audit.view` — `SecondManager` only) |
| T12-02 | `GET /api/dashboards/manager`, `/floor`, `/designer` | §2 Dashboards API, `[PriceField]` redaction on receivables total |
| T12-03 | `GET /api/reports/{name}?from=&to=&format=json\|xlsx\|pdf` for all 11 reports; money reports require `prices.view`; floor leads scoped to own store only | §3 Reports API & Export Matrix |
| T12-04 | `GET /api/orders/{id}/quotation.pdf?lang=am\|en` with logo, both calendar dates, lines, totals | §4 Quotation & Delivery Note PDFs (`QuestPDF`, `Noto Sans Ethiopic`, `EthiopianCalendar`) |
| T12-05 | `GET /api/orders/{id}/deliveries/{deliveryId}/note.pdf?lang=` with receiver signature box | §4 Quotation & Delivery Note PDFs |
| T12-06 | `POST /api/orders/{id}/links {linkedOrderId}`; shown on both orders | §5 Linked Orders + `IdentitySeedService.ResetAsync` |
| T12-07 | UI: role dashboard cards, Reports page (filters drawer on mobile, table/cards, export buttons), Audit log viewer (SM), quotation/delivery note buttons, linked orders panel | §7 Frontend UI & Route/Nav Integration |
| UT-12-01..11 | 11 backend unit tests (`[Trait("Phase","P12")]`) | `## Validation Architecture` |
| E2E-12-01..11 | 11 Playwright E2E tests across 4 viewports (2 `@desktop-only`) | `## Validation Architecture` |
</phase_requirements>

## Summary

Phase 13 implements `P12 – Dashboards, Reports, Documents and Audit Log` ([P12-dashboards-reports-audit.md](file:///d:/project/Taza%20Printing/docs/phases/P12-dashboards-reports-audit.md)). All prerequisite domain aggregates (`Order`, `OrderLine`, `OrderStatusHistory`, `Delivery`, `DeliveryLine`, `Invoice`, `Payment`, `ChequeEvent`, `StockMovement`, `DamageRequest`, `MaterialRequirement`, `ProductionTicket`, `ProductionOutput`, `Proof`, `ApprovalLog`, `Client`, `Item`, `ItemLocation`, `Location`) and RBAC permissions (`Permissions.AuditView`, `Permissions.PricesView`, `Permissions.ReportsOperational`, `Permissions.ReportsFinance`, `Permissions.ReportsStockOwn`) are already in place.

The three document/export dependencies (`QuestPDF`, `ClosedXML`, and `exceljs` for `E2E-12-05`) are **not yet installed** in the repo. `backend/src/Taza.Api/Dockerfile` already installs `tzdata fontconfig fonts-dejavu-core fonts-noto-core curl`, which satisfies Linux font measurement for `ClosedXML` (`SixLabors.Fonts`). However, for deterministic cross-platform Amharic rendering in `QuestPDF` (Windows dev, CI, and Linux Docker), bundle `NotoSansEthiopic-Regular.ttf` and `NotoSansEthiopic-Bold.ttf` in `backend/src/Taza.Infrastructure/Assets/Fonts/` and copy `frontend/public/taza-logo.png` into `backend/src/Taza.Infrastructure/Assets/taza-logo.png`.

**Primary recommendation:** Add `QuestPDF` (`2026.9.2`, `LicenseType.Community` recorded in `docs/decisions/versions.md`) and `ClosedXML` (`0.105.1`) to `Taza.Infrastructure`, `PdfPig` (`0.1.16`) to `Taza.Application.Tests` only for `UT-12-10` text extraction, and `exceljs` (`4.4.0`) to `frontend/package.json` devDependencies for `E2E-12-05`.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| `AuditLog` write interceptor & secret redaction | API / Backend (`Taza.Infrastructure`) | Database (`audit_logs` table) | Must capture every EF Core insert/update atomically with the business write |
| `GET /api/audit` read-only viewer | API / Backend | Browser / Client (`audit-table`) | Enforces `audit.view` (`SecondManager` only); zero update/delete endpoints |
| Role dashboards (`/manager`, `/floor`, `/designer`) | API / Backend | Browser / Client (`dash-widget-<name>`) | API computes live counts, floor scoping, and `[PriceField]` redaction |
| 11 Reports (`json\|xlsx\|pdf`) | API / Backend | Browser / Client (`report-select`, exports) | Money gating (`prices.view`), store scoping (`STORE_2F`/`STORE_6F`), and export rendering belong server-side |
| Quotation & Delivery Note PDFs | API / Backend (`QuestPDF`) | Browser / Client download triggers | Dual Ethiopian/Gregorian dates, Amharic glyph shaping, and totals must be authoritative |
| Linked orders (`OrderLink`) | Domain + API / Backend | Browser / Client (`linked-orders`, `link-order`) | Bidirectional uniqueness invariant enforced in DB + API |

## Standard Stack & Package Inventory

### Current Repo Package Status (Inspected Directly)

| Package | Where Needed | Currently Installed? | Status |
|---------|-------------|----------------------|--------|
| `QuestPDF` | `backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj` | **No** (`[VERIFIED: Taza.Infrastructure.csproj:1-33]`) | Add for `T12-03` PDF reports, `T12-04` Quotation PDF, `T12-05` Delivery Note PDF |
| `ClosedXML` | `backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj` | **No** (`[VERIFIED: Taza.Infrastructure.csproj:1-33]`) | Add for `T12-03` XLSX reports |
| `PdfPig` (`UglyToad.PdfPig`) | `backend/tests/Taza.Application.Tests/Taza.Application.Tests.csproj` | **No** (`[VERIFIED: Taza.Application.Tests.csproj:1-31]`) | Add as **test-only** dep for `UT-12-10` compressed/subsetted PDF text extraction |
| `exceljs` | `frontend/package.json` (`devDependencies`) | **No** (`[VERIFIED: frontend/package.json:37-52]`) | Add for `E2E-12-05` header/row assertion on downloaded `orders-*.xlsx` |
| `fontconfig`, `fonts-dejavu-core`, `fonts-noto-core` | `backend/src/Taza.Api/Dockerfile` | **Yes** (`[VERIFIED: Taza.Api/Dockerfile:17]`) | Verbatim: `tzdata fontconfig fonts-dejavu-core fonts-noto-core curl` |
| `taza-logo.png` | `frontend/public/taza-logo.png` | **Yes** (`frontend/public/`) | Copy to `backend/src/Taza.Infrastructure/Assets/taza-logo.png` for QuestPDF |
| `Noto Sans Ethiopic` TTF | `backend/src/Taza.Infrastructure/Assets/Fonts/` | **No** (`.woff2` only in `frontend/node_modules/@fontsource/noto-sans-ethiopic`) | Bundle `NotoSansEthiopic-Regular.ttf` & `NotoSansEthiopic-Bold.ttf` for QuestPDF |

### Core New Packages to Pin (Update `docs/decisions/versions.md`)

| Library | Version | Purpose | Provenance |
|---------|---------|---------|------------|
| `QuestPDF` | `2026.9.2` | Quotation PDF, Delivery Note PDF, PDF report exports | `[CITED: nuget.org/packages/QuestPDF]` |
| `ClosedXML` | `0.105.1` | XLSX report exports (let it resolve compatible `SixLabors.Fonts` `< 3.0.0` automatically; do **not** manually pin `SixLabors.Fonts` `3.x`) | `[CITED: nuget.org/packages/ClosedXML]` |
| `PdfPig` | `0.1.16` | Test-only PDF text extractor for `UT-12-10` | `[CITED: nuget.org/packages/PdfPig]` |
| `exceljs` | `4.4.0` | Dev/E2E XLSX assertion in `E2E-12-05` | `[VERIFIED: npm view exceljs version]` |

### QuestPDF Licence Decision (Exit Checklist Requirement)

- QuestPDF Community License is free for businesses under **USD $1,000,000** annual gross revenue (excludes publicly traded companies and government/public-sector entities) `[CITED: questpdf.com/license]`.
- Must set explicitly at startup (e.g., `QuestPDF.Settings.License = LicenseType.Community;`) in `Program.cs` or PDF generator static init.
- Record this eligibility decision explicitly in `docs/decisions/versions.md` alongside the pinned version (`P12` exit checklist).

### What NOT to Use

- **Do NOT** manually pin `SixLabors.Fonts` `3.2.1` alongside `ClosedXML` `0.105.1` — `ClosedXML` expects `< 3.0.0`.
- **Do NOT** assert Amharic PDF text with naive ASCII regex on raw PDF bytes in `UT-12-10` — QuestPDF compresses streams and subsets Ethiopic glyphs with `ToUnicode` CMap; use `PdfPig`.
- **Do NOT** use `DateTime.Now` / `DateTime.UtcNow` in dashboards, reports, ageing, audit timestamps, or PDFs — always inject `TimeProvider` (`FakeTimeProvider` in unit tests, `MutableTimeProvider` in E2E).

## Architecture & Implementation Details

### 1. Audit Log (`T12-01`, `UT-12-09`)

**Entity (`Taza.Domain/Audit/AuditLog.cs`):**
- Table `audit_logs` (snake_case via `EFCore.NamingConventions`).
- Fields: `Id` (`Guid.CreateVersion7()`), `UserId` (`Guid?`), `EntityName` (`string`, e.g., `Order`), `EntityId` (`string`), `Action` (`string`: `Added` / `Modified` / `Deleted`), `OldValuesJson` (`string?`, PostgreSQL `jsonb`), `NewValuesJson` (`string?`, PostgreSQL `jsonb`), `At` (`DateTimeOffset` from `TimeProvider`).
- Index on `(EntityName, EntityId)`, `(UserId, At)`, and `At DESC`.

**Interceptor (`Taza.Infrastructure/Persistence/AuditSaveChangesInterceptor.cs`):**
- Inherits `SaveChangesInterceptor`, overrides `SavingChangesAsync` (and `SavingChanges` for sync saves).
- Resolves current actor `UserId` lazily from `IHttpContextAccessor`/`IServiceProvider` (nullable during seeds/background jobs).
- Skips:
  - `AuditLog` itself (prevents infinite recursion).
  - Security/ephemeral entities: `RefreshToken`, `TelegramLinkToken`, `IdentityUserToken<Guid>`, `IdentityUserLogin<Guid>`, `NotificationOutbox` (or redact token fields).
- Redacts sensitive properties (case-insensitive substring/exact match): `PasswordHash`, `SecurityStamp`, `ConcurrencyStamp`, `TokenHash`, `RefreshToken`, `Token`, `Secret`, `CodeHash`. Replace values with `"[REDACTED]"` if present.
- For `EntityState.Added`: `OldValuesJson = null`, `NewValuesJson = serialized current values`.
- For `EntityState.Modified`: only changed properties (`property.IsModified` and `!Equals(orig, curr)`) written to `OldValuesJson` and `NewValuesJson`. Skip entry if zero non-ignored properties changed (e.g., row-version-only noise if nothing meaningful changed).
- Register via `options.AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>())` in `DependencyInjection.cs` (`AddDbContext<TazaDbContext>`).
- **Important for `UT-12-09`:** `AuditInterceptorTests` can test `AuditSaveChangesInterceptor` with an in-memory/test `DbContext` or directly inspect captured `AuditLog` rows when updating an `Order.Title` from `"Flyers"` to `"Posters"`.
- **Read-only API:** `GET /api/audit?entity=&entityId=&userId=&from=&to=&page=&pageSize=` requiring `Permissions.AuditView` (`audit.view`, which only `SecondManager` has — `[VERIFIED: PermissionMatrix.cs:28]`). **Zero** `POST`/`PUT`/`PATCH`/`DELETE` endpoints.
- Add `audit_logs` to `IdentitySeedService.ResetAsync` `TRUNCATE TABLE` list!

### 2. Dashboards API (`T12-02`, `UT-12-07..08`)

Existing permissions checked directly in `[VERIFIED: PermissionMatrix.cs:9-82]`:
- `GET /api/dashboards/manager`: requires `Permissions.ReportsOperational` OR `Permissions.ReportsFinance` (FM, SM, Accountant). Returns:
  - `ordersByStatus` (dictionary/list of `{ status, count }`) — exclude/include all statuses accurately (`UT-12-08`).
  - `overdueCount` (`Deadline < today` and status not `DeliveredAndClosed`/`Cancelled`).
  - `awaitingClientDecisionCount` (`AwaitingDesignApproval` or `AwaitingSampleApproval`).
  - `readyToAuthorizeCount` (`SampleApproved` or ready per production gate).
  - `readyForDeliveryCount` (`ReadyForDelivery`).
  - `stockAlertCount` (items with `OnHand <= ReorderPoint` where reorder point > 0).
  - `receivablesTotal` (`decimal?` decorated with `[PriceField]` so `PriceFieldJsonTypeInfoModifier` automatically redacts it if user lacks `prices.view`, and `UT-12-07` confirms presence for `FirstManager` who has `prices.view`).
- `GET /api/dashboards/floor`: requires `Permissions.TicketsViewOwn` (PrintLead, PrintOperator, GarmentLead, GarmentOperator, or SM). Scoped strictly to `currentUser.Floor` (2 or 6). **Zero money fields** in DTO. Returns:
  - `floor` (2 or 6)
  - `openTickets` (non-completed/cancelled tickets for that floor)
  - `upcomingDeadlines` (tickets ordered by order `Deadline` asc)
  - `pausedTickets` (`Status == Paused`)
  - `storeAlerts` (low-stock items for `STORE_2F` when floor 2, `STORE_6F` when floor 6).
- `GET /api/dashboards/designer`: requires `Permissions.OrdersUploadProof` (Designer, SM). **Zero money fields** in DTO. Returns:
  - `queueCount` & `queueItems` (`Pending`, `InDesign`, `AwaitingDesignApproval` assigned to me or unassigned)
  - `revisionRequests` (`Order.DesignRevisions > 0` and still active / latest approval decision is revision requested).

### 3. Reports API (`T12-03`, `UT-12-01..06`, `UT-12-11`)

Single endpoint: `GET /api/reports/{name}?from=&to=&format=json|xlsx|pdf`

| Report `name` | Category | Required Permission | Floor Scoping | Key Logic / Notes |
|---------------|----------|---------------------|---------------|-------------------|
| `orders` | Operational | `reports.operational` (or `reports.finance`? Check: FM/SM have `reports.operational`) | N/A | Order summary rows; `E2E-12-05` checks `orders-*.xlsx` |
| `sales-by-client` | Money | `prices.view` | N/A | Excludes `OrderStatus.Cancelled`; 403 `AUTH_FORBIDDEN` for floor/designer |
| `sales-by-category` | Money | `prices.view` | N/A | Excludes `OrderStatus.Cancelled` (`UT-12-03`) |
| `payments-by-method` | Money | `prices.view` | N/A | Net payments grouped by `PaymentMethod` (reversals negative) |
| `receivables-ageing` | Money | `prices.view` | N/A | Unpaid balance bucketed by due age: `0-30`, `31-60`, `61-90`, `90+` (`UT-12-01`: 0,30→0-30; 31,60→31-60; 61,90→61-90; 91→90+) |
| `stock-balance` | Stock | `stock.view` or `reports.stock-own` | Floor lead (`PrintLead` → `STORE_2F`, `GarmentLead` → `STORE_6F`) (`UT-12-05`) | Current `ItemLocation.OnHand`, `Reserved` |
| `stock-movements` | Stock | `stock.view` or `reports.stock-own` | Floor lead scoped to own store | Ledger entries filtered by `from`/`to` |
| `material-usage` | Operational/Stock | `reports.operational` or `reports.stock-own` | Floor lead scoped to own store | Planned (`MaterialRequirement`) vs net actual issued/returned (`UT-12-04`: planned 1000, net 970 → variance `-30`) |
| `damage` | Stock | `stock.view` or `reports.stock-own` | Floor lead scoped to own store | Approved `DamageRequest` / `StockMovementType.Damage` |
| `revisions` | Operational | `reports.operational` | N/A | Orders with `DesignRevisions > 0` or `SampleRevisions > 0` |
| `turnaround` | Operational | `reports.operational` | N/A | Average days per phase computed from `OrderStatusHistory` (`UT-12-02`: 2 and 4 days in design → `3.0`) |

- **Access control (`UT-12-06`):** If a user lacks `prices.view` and requests any money report (`sales-by-client`, `sales-by-category`, `payments-by-method`, `receivables-ageing`), return **403** with `DomainError("AUTH_FORBIDDEN", ...)`.
- **Export headers:**
  - `format=xlsx`: `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`, `Content-Disposition: attachment; filename="{name}-{YYYYMMDD}.xlsx"` (satisfies `E2E-12-05` `orders-*.xlsx`).
  - `format=pdf`: `application/pdf`, `Content-Disposition: attachment; filename="{name}-{YYYYMMDD}.pdf"`.
  - Unknown `{name}`: return `404 NOT_FOUND`.
- **Pure report builders:** Extract calculation helpers (`AgeingCalculator`, `TurnaroundCalculator`, `SalesReportBuilder`, `MaterialUsageReportBuilder`, `XlsxReportExporter`) into `Taza.Application/Features/Reports/` (or `Taza.Infrastructure/Reports/` for ClosedXML/QuestPDF) so `UT-12-01..06` and `UT-12-11` run in milliseconds without Postgres.

### 4. Quotation PDF (`T12-04`, `UT-12-10`, `E2E-12-06`) & Delivery Note PDF (`T12-05`, `E2E-12-07`)

- **Endpoints:**
  - `GET /api/orders/{id:guid}/quotation.pdf?lang=am|en` — requires `Permissions.OrdersView` AND `Permissions.PricesView` (quotation contains line prices and totals).
  - `GET /api/orders/{id:guid}/deliveries/{deliveryId:guid}/note.pdf?lang=am|en` — requires `Permissions.OrdersView`. Returns 404 if delivery doesn't exist or doesn't belong to `id`.
- **Assets & Font Registration:**
  - Copy `frontend/public/taza-logo.png` → `backend/src/Taza.Infrastructure/Assets/taza-logo.png` (mark as `<EmbeddedResource>` or `<Content CopyToOutputDirectory="PreserveNewest">`).
  - Add `NotoSansEthiopic-Regular.ttf` and `NotoSansEthiopic-Bold.ttf` → `backend/src/Taza.Infrastructure/Assets/Fonts/` and register once via `QuestPDF.Drawing.FontManager.RegisterFont(...)` (thread-safe `Lazy`/static initializer).
  - Use `Noto Sans Ethiopic` font family when `lang=am` (or as fallback on bilingual labels).
- **Dual Calendar Dates (`UT-12-10`):**
  - Reuse existing `[VERIFIED: EthiopianCalendar.cs:45-87]`:
    - `var eth = EthiopianCalendar.FromGregorian(gregorianDate);`
    - `var ethText = EthiopianCalendar.Format(eth, lang);` — returns `"ኅዳር 19, 2019"` for `2026-11-28` in `"am"` (`AmharicMonths[2] = "ኅዳር"`).
    - Gregorian format: `gregorianDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)` → `"28 Nov 2026"`.
- **Quotation content:** Taza logo, bilingual/localized header, order number (`TZ-2026-00001`), dual date (from `TimeProvider`), client name/phone, line items (description, qty, unit price, line total), subtotal, discount, total, payment terms.
- **Delivery note content:** Taza logo, order number, delivery date (dual calendar), receiver name & phone, delivered lines & quantities (**no prices**), notes, and a clear **receiver signature box** (`Signature / ፊርማ`, date line).

### 5. Linked Orders (`T12-06`, `E2E-12-10`)

- **Entity (`Taza.Domain/Orders/OrderLink.cs`):**
  - Table `order_links`: `Id`, `OrderId` (FK → `orders.id`), `LinkedOrderId` (FK → `orders.id`), `CreatedByUserId`, `CreatedAt`.
  - Normalize canonical pair on insert (`min(a,b), max(a,b)`) or enforce unique index on `(OrderId, LinkedOrderId)` + check preventing self-link (`orderId == linkedOrderId` → `VALIDATION_FAILED`).
  - Query returns all links where `OrderId == id || LinkedOrderId == id`, projecting the **other** order (`Id`, `OrderNo`, `Title`, `Category`, `Status`) so both orders always display each other bidirectionally!
- **Endpoint:** `POST /api/orders/{id:guid}/links` with `{ linkedOrderId }` (requires `Permissions.OrdersCreate`).
- **Order detail DTO:** Include `LinkedOrders` list on `OrderDetailDto` (populated in `BuildDetailDtoAsync`).
- **FK-safe Reset:** Add `order_links` (and `audit_logs`) **before** `orders` in `IdentitySeedService.ResetAsync` (`[VERIFIED: IdentitySeedService.cs:54-62]`).

### 6. Test Seed Scenario

- Add `"order-quotation-pdf"` to `MasterDataSeedService.SeedScenarioAsync` (`[VERIFIED: MasterDataSeedService.cs:51-67]`) returning `{ orderId, orderNo }` with a realistic printing order (lines, prices, totals) so `E2E-12-06` works deterministically.

### 7. Frontend UI (`T12-07`)

- **Navigation & Access Control (`frontend/src/providers/accessControl.ts`, `AppLayout.tsx`, `App.tsx`):**
  - Add `reports` (`reports.operational` OR `reports.finance` OR `reports.stock-own` — note `canAccess` currently checks a single permission string; support `readonly string[]` any-of check!).
  - Add `audit` (`audit.view` — SM only).
- **Dashboard (`frontend/src/pages/dashboard/index.tsx`):**
  - Render role-appropriate widgets using `data-testid="dash-widget-<name>"` (e.g., `dash-widget-pending`, `dash-widget-overdue`, `dash-widget-ready-for-delivery`, `dash-widget-receivables`, `dash-widget-open-tickets`, `dash-widget-revisions`, etc.).
  - Cards stack in AntD `Row`/`Col` (`xs={24} sm={12} lg={6}`) with zero horizontal overflow at 360px/393px.
- **Reports Page (`/reports`):**
  - `data-testid="report-select"` (AntD `Select` showing only reports allowed for user's permissions — **money reports hidden** for floor/designers).
  - `data-testid="report-filters"` — inline on `>= md`, inside an AntD `Drawer` on mobile/small (`< md`) for `E2E-12-11`.
  - `data-testid="report-export-xlsx"` and `data-testid="report-export-pdf"` triggering authenticated blob download with `Content-Disposition` filename.
  - Results rendered with responsive table / cards (no horizontal scroll on phones).
- **Audit Log Viewer (`/audit`, SM only):**
  - Filters: entity, entityId, userId, date range.
  - `data-testid="audit-table"` showing timestamp, user, entity, action, old JSON, new JSON.
- **Order Detail Page (`/orders/:id`):**
  - `data-testid="order-quotation-pdf"` (visible when user has `prices.view`; downloads `/api/orders/{id}/quotation.pdf?lang={i18n.language}`).
  - `data-testid="delivery-note-pdf"` (visible per delivery row after delivery; downloads `/api/orders/{id}/deliveries/{deliveryId}/note.pdf?lang={i18n.language}`).
  - `data-testid="linked-orders"` panel listing bidirectional links with clickable navigation to each linked order.
  - `data-testid="link-order"` button/form (for users with `orders.create`) calling `POST /api/orders/{id}/links`.
- **i18n (`en.json` / `am.json`):** Maintain key parity for every new label (zero hard-coded UI strings; enforced by `eslint-plugin-i18next` and Vitest parity test).

## Common Pitfalls

1. **Audit interceptor recursion:** Inserting `AuditLog` entries inside `SavingChangesAsync` triggers `SaveChanges` tracking — always skip `entry.Entity is AuditLog`.
2. **Audit interceptor leaking secrets:** `TazaUser` carries `PasswordHash`, `SecurityStamp`, `ConcurrencyStamp`; `RefreshToken` carries `TokenHash`. Explicitly skip auth-token entities and redact secret-named properties.
3. **QuestPDF Ethiopic tofu boxes:** Default `Lato` font lacks Ge'ez glyphs. Always register bundled `NotoSansEthiopic-Regular.ttf` / `Bold.ttf` before rendering PDFs.
4. **ClosedXML `SixLabors.Fonts` version mismatch:** Do not pin `SixLabors.Fonts` `3.x` manually; let `ClosedXML` `0.105.1` resolve its compatible `< 3.0.0` version.
5. **Truncating `orders` without `order_links`:** `IdentitySeedService.ResetAsync` will fail on FK constraints if `order_links` is not listed before `orders`.
6. **Price leak on Quotation/Reports/Dashboard:** Floor leads and designers must never see `receivablesTotal` (use `[PriceField]` on `ManagerDashboardDto` and don't expose money on `/floor` or `/designer`), must not see money report options in `report-select`, and must get `403 AUTH_FORBIDDEN` from the API.
7. **Horizontal scroll on 360px/393px:** Wrap report filters in an AntD `Drawer` on mobile (`< md`), use `Col xs={24}` for dashboard cards, and render compact mobile cards instead of wide tables.

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Backend unit tests | xUnit `2.9.3` + Shouldly `4.3.0` + `FakeTimeProvider` (`[Trait("Phase","P12")]`) |
| Backend quick run | `dotnet test backend/Taza.sln --filter "Phase=P12"` |
| Frontend E2E | Playwright `1.65.2` + `exceljs` `4.4.0` (`frontend/e2e/tests/p12-reports.spec.ts`) |
| Frontend unit/lint | `npm run lint && npm run typecheck && npm run test:unit` |

### Phase Requirements → Test Map
| ID | Behavior | Test Type | Command / Spec | Status |
|----|----------|-----------|----------------|--------|
| UT-12-01 | `AgeingTests.Bucket_Boundaries` (0,30→0-30; 31,60→31-60; 61,90→61-90; 91→90+) | Unit | `dotnet test --filter "FullyQualifiedName~AgeingTests"` | Wave 0 |
| UT-12-02 | `TurnaroundTests.AverageDaysInDesign_FromStatusHistory` (2,4 → 3.0) | Unit | `dotnet test --filter "FullyQualifiedName~TurnaroundTests"` | Wave 0 |
| UT-12-03 | `SalesReportTests.SalesByCategory_ExcludesCancelledOrders` | Unit | `dotnet test --filter "FullyQualifiedName~SalesReportTests"` | Wave 0 |
| UT-12-04 | `MaterialUsageReportTests.PlannedVsActual_PerOrder` (1000 vs 970 → -30) | Unit | `dotnet test --filter "FullyQualifiedName~MaterialUsageReportTests"` | Wave 0 |
| UT-12-05 | `ReportAccessTests.PrintLead_StockBalance_OnlyStore2F` | Unit | `dotnet test --filter "FullyQualifiedName~ReportAccessTests"` | Wave 0 |
| UT-12-06 | `ReportAccessTests.PrintLead_SalesReport_ReturnsForbidden` (`AUTH_FORBIDDEN`) | Unit | `dotnet test --filter "FullyQualifiedName~ReportAccessTests"` | Wave 0 |
| UT-12-07 | `ManagerDashboardTests.ForFirstManagerWithPricesView_IncludesReceivables` | Unit | `dotnet test --filter "FullyQualifiedName~ManagerDashboardTests"` | Wave 0 |
| UT-12-08 | `ManagerDashboardTests.CountsByStatus_MatchOrders` | Unit | `dotnet test --filter "FullyQualifiedName~ManagerDashboardTests"` | Wave 0 |
| UT-12-09 | `AuditInterceptorTests.UpdatingOrderTitle_WritesOldAndNewValues` | Unit | `dotnet test --filter "FullyQualifiedName~AuditInterceptorTests"` | Wave 0 |
| UT-12-10 | `QuotationPdfTests.Pdf_ContainsOrderNumberAndBothDates` (`TZ-2026-00001`, `ኅዳር 19, 2019`, `28 Nov 2026`) | Unit (`PdfPig`) | `dotnet test --filter "FullyQualifiedName~QuotationPdfTests"` | Wave 0 |
| UT-12-11 | `XlsxExportTests.OrdersReport_HeaderRowAndRowCount` (header + 2 rows) | Unit (`ClosedXML`) | `dotnet test --filter "FullyQualifiedName~XlsxExportTests"` | Wave 0 |
| E2E-12-01..11 | Full P12 E2E suite on 4 viewports (`E2E-12-05`, `E2E-12-09` `@desktop-only`) | E2E | `npx playwright test e2e/tests/p12-reports.spec.ts` | Wave 0 |

### Required `data-testid`s (All 10)
`dash-widget-<name>`, `report-select`, `report-filters`, `report-export-xlsx`, `report-export-pdf`, `order-quotation-pdf`, `delivery-note-pdf`, `audit-table`, `linked-orders`, `link-order`.

## Security Domain

- **Access Control (V4):** `GET /api/audit` strictly `audit.view` (SM only); money reports strictly `prices.view` (403 `AUTH_FORBIDDEN` for floor/designer); floor dashboards & stock reports strictly scoped to caller's floor/store (`STORE_2F` / `STORE_6F`).
- **Immutability:** `audit_logs` has zero update/delete API endpoints.
- **Secret Redaction:** `AuditSaveChangesInterceptor` excludes token tables and redacts `PasswordHash`, `SecurityStamp`, `TokenHash`, etc.
- **Export Safety:** Report `{name}` validated against an allowlist enum/switch (no arbitrary query execution); CSV/XLSX formula-injection defense or safe typed cells in ClosedXML (`SetValue` with numeric/string types).

## Sources

### Primary (Verified in Repo)
- [P12-dashboards-reports-audit.md](file:///d:/project/Taza%20Printing/docs/phases/P12-dashboards-reports-audit.md)
- [Taza.Infrastructure.csproj](file:///d:/project/Taza%20Printing/backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj)
- [Taza.Api.csproj](file:///d:/project/Taza%20Printing/backend/src/Taza.Api/Taza.Api.csproj)
- [Dockerfile](file:///d:/project/Taza%20Printing/backend/src/Taza.Api/Dockerfile)
- [EthiopianCalendar.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Domain/Common/EthiopianCalendar.cs)
- [PermissionMatrix.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs)
- [IdentitySeedService.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs)
- [MasterDataSeedService.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs)
- [frontend/package.json](file:///d:/project/Taza%20Printing/frontend/package.json)
- [versions.md](file:///d:/project/Taza%20Printing/docs/decisions/versions.md)

### External (Cited)
- NuGet: `QuestPDF` `2026.9.2`, `ClosedXML` `0.105.1`, `PdfPig` `0.1.16`
- QuestPDF Community License (< $1M USD annual gross revenue): `questpdf.com/license`
- npm registry: `exceljs` `4.4.0`

## Metadata

**Confidence breakdown:**
- Standard stack & versions: HIGH (repo csproj/package.json verified; npm verified; NuGet cited)
- Architecture & RBAC: HIGH (source-of-truth entities and `PermissionMatrix.cs` read verbatim)
- Pitfalls: HIGH (font bundling, `ClosedXML` dep range, `PdfPig` text extraction, `ResetAsync` FK order)

**Research date:** 2026-12-23
**Valid until:** 2027-01-22 (30 days)
