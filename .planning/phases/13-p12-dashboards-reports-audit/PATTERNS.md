# Phase 13: P12 – Dashboards, Reports, Documents and Audit Log - Pattern Map

**Mapped:** 2026-12-23
**Files analyzed:** 21
**Analogs found:** 18 / 21 (3 net-new capabilities: Audit interceptor, QuestPDF, ClosedXML)

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|-------------------|------|-----------|----------------|---------------|
| `backend/src/Taza.Domain/Audit/AuditLog.cs` | model | CRUD (append-only) | `backend/src/Taza.Domain/Orders/OrderStatusHistory.cs` | exact |
| `backend/src/Taza.Domain/Orders/OrderLink.cs` | model | CRUD (join entity) | `backend/src/Taza.Domain/Orders/OrderStatusHistory.cs` | role-match |
| `backend/src/Taza.Infrastructure/Persistence/Interceptors/AuditSaveChangesInterceptor.cs` | middleware/interceptor | event-driven (EF SaveChanges) | None (net-new) | none |
| `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | config/persistence | CRUD | Self (modify existing) | exact |
| `backend/src/Taza.Infrastructure/Persistence/Migrations/*_P12_AuditAndLinks.cs` | migration | schema | `backend/src/Taza.Infrastructure/Persistence/Migrations/20261223064856_P11_Notifications.cs` | exact |
| `backend/src/Taza.Application/Features/Reports/ReportHandlers.cs` | service/handler | request-response (query/aggregate) | `backend/src/Taza.Application/Features/Materials/MaterialHandlers.cs` | role-match |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/BillingRepository.cs` | repository | CRUD/aggregate | Self (extend `ListReceivablesAsync` for ageing) | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs` | repository | CRUD/query | Self (reuse `ListBalancesAsync`, `ListMovementsAsync`) | exact |
| `backend/src/Taza.Application/Features/Dashboards/DashboardHandlers.cs` | service/handler | request-response (aggregate) | `backend/src/Taza.Application/Features/Materials/MaterialHandlers.cs` | role-match |
| `backend/src/Taza.Infrastructure/Documents/QuotationPdfGenerator.cs` | utility/document | transform (PDF) | `backend/src/Taza.Domain/Common/EthiopianCalendar.cs` (dual-date helper) | none (QuestPDF net-new) |
| `backend/src/Taza.Infrastructure/Documents/DeliveryNotePdfGenerator.cs` | utility/document | transform (PDF) | `backend/src/Taza.Domain/Common/EthiopianCalendar.cs` (dual-date helper) | none (QuestPDF net-new) |
| `backend/src/Taza.Infrastructure/Documents/XlsxReportExporter.cs` | utility/document | transform (XLSX) | None (ClosedXML net-new) | none |
| `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | controller/endpoint | request-response | Self (add links + PDF endpoints) | exact |
| `backend/src/Taza.Api/Endpoints/ReportsEndpoints.cs` | controller/endpoint | request-response | `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | exact |
| `backend/src/Taza.Api/Endpoints/DashboardsEndpoints.cs` | controller/endpoint | request-response | `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | exact |
| `backend/src/Taza.Api/Endpoints/AuditEndpoints.cs` | controller/endpoint | request-response | `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | exact |
| `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | config/seed | batch | Self (add new tables to `TRUNCATE TABLE` in `ResetAsync`) | exact |
| `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | config/seed | batch | Self (add P12 E2E seed scenarios) | exact |
| `frontend/src/pages/dashboard/index.tsx` | component/page | request-response | Self (replace single card with role-based dashboards) | exact |
| `frontend/src/pages/reports/index.tsx` | component/page | request-response | `frontend/src/components/ResponsiveList.tsx` | role-match |
| `frontend/src/pages/audit/index.tsx` | component/page | request-response | `frontend/src/components/ResponsiveList.tsx` | role-match |
| `frontend/src/pages/orders/show.tsx` | component/page | request-response | Self (add quotation PDF, delivery note PDF, linked orders panel) | exact |
| `frontend/src/components/AppLayout.tsx` | component/layout | UI shell | Self (add `reports`, `audit` nav items) | exact |
| `frontend/src/App.tsx` | config/routes | routing | Self (add `/reports`, `/audit` routes + guards) | exact |
| `frontend/src/providers/accessControl.ts` | provider/auth | RBAC gate | Self (add `reports`, `audit` resources) | exact |
| `frontend/src/api/reports.ts` & `frontend/src/api/audit.ts` & `frontend/src/api/dashboards.ts` | utility/API client | request-response | `frontend/src/api/billing.ts` & `frontend/src/api/files.ts` (blob download) | exact |
| `frontend/e2e/tests/p12-reports.spec.ts` | test | E2E | `frontend/e2e/tests/p11-notifications.spec.ts` | exact |

## Permissions Check (`Permissions.cs` & `PermissionMatrix.cs`)

Verified in [Permissions.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Application/Common/Auth/Permissions.cs) (lines 37-42) and [PermissionMatrix.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs) (lines 12-82):

| Constant | String Value | Roles Granted | P12 Usage |
|----------|--------------|---------------|-----------|
| `Permissions.ReportsOperational` | `"reports.operational"` | `FirstManager`, `SecondManager` | Operational reports (`orders`, `revisions`, `turnaround`, etc.) |
| `Permissions.ReportsFinance` | `"reports.finance"` | `FirstManager`, `SecondManager`, `Accountant` | Money reports (`sales-by-client`, `sales-by-category`, `payments-by-method`, `receivables-ageing`) |
| `Permissions.ReportsStockOwn` | `"reports.stock-own"` | `FirstManager`, `SecondManager`, `PrintLead`, `GarmentLead` | Stock reports (`stock-balance`, `stock-movements`, `material-usage`, `damage`); floor leads scoped to own store (`STORE_2F` / `STORE_6F`) |
| `Permissions.AuditView` | `"audit.view"` | `SecondManager` | `GET /api/audit` + Audit Log viewer UI |
| `Permissions.PricesView` | `"prices.view"` | `FirstManager`, `SecondManager`, `Accountant` | Money visibility on dashboards & money reports (enforce zero-leak!) |
| *(no `orders.link` constant)* | — | — | **Gap:** No dedicated `orders.link` permission exists in `Permissions.cs`. Reuse `Permissions.OrdersCreate` (or `OrdersView` for read) on `POST /api/orders/{id}/links` matching `UpdateOrder`/`DuplicateOrder` in `OrdersEndpoints.cs` lines 35-36, 70-71. |
| *(no `dashboards.*` constant)* | — | — | Gate `/api/dashboards/manager` by `ReportsOperational`/`OrdersView` (with money redacted unless `PricesView`), `/floor` by `TicketsViewOwn`, `/designer` by `OrdersUploadProof`. |

---

## Pattern Assignments

### Backend Models (`AuditLog.cs`, `OrderLink.cs`)

**Analog:** `backend/src/Taza.Domain/Orders/OrderStatusHistory.cs` (lines 1-44)

- Private parameterless constructor for EF Core.
- Private setters on all properties; factory method `Create(...)` using `Guid.CreateVersion7()`.
- Immutable append-only shape (no mutators).

```csharp
public sealed class OrderStatusHistory
{
    private OrderStatusHistory() { }
    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    // ...
    internal static OrderStatusHistory Create(..., DateTimeOffset at) =>
        new() { Id = Guid.CreateVersion7(), ... };
}
```

### Dual Dates in PDFs (`QuotationPdfGenerator.cs`, `DeliveryNotePdfGenerator.cs`)

**Analog:** `backend/src/Taza.Domain/Common/EthiopianCalendar.cs` (lines 3-87)

Use `EthiopianCalendar.FromGregorian(DateOnly)` and `EthiopianCalendar.Format(EthDate, string language)`:
- `EthiopianCalendar.Format(ethDate, "am")` produces e.g. `"ኅዳር 19, 2019"` (matches `UT-12-10`!).
- `EthiopianCalendar.Format(ethDate, "en")` produces e.g. `"Hidar 19, 2019"`.
- Format Gregorian alongside (e.g. `date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)` → `"28 Nov 2026"`).

### Fonts & Logo Asset Path (`Taza.Api/Dockerfile` & `frontend/public/`)

- **Container fonts:** [Taza.Api/Dockerfile](file:///d:/project/Taza%20Printing/backend/src/Taza.Api/Dockerfile) line 17 already installs `fontconfig fonts-dejavu-core fonts-noto-core`.
- **Bundled assets:** `backend/src/Taza.Infrastructure/Assets/` does **not** exist yet. If QuestPDF needs explicit `NotoSansEthiopic-*.ttf` registration via `FontManager.RegisterFontsFromDirectory(...)`, bundle the TTFs under `backend/src/Taza.Infrastructure/Assets/Fonts/` (and copy to output in `.csproj`).
- **Logo asset:** Existing logos live in `frontend/public/`: `taza-logo.png`, `taza-logo-white.png`, `taza-mark.png`, `taza-mark-white.png`. Copy `taza-logo.png` (or `taza-mark.png`) into `backend/src/Taza.Infrastructure/Assets/` so QuestPDF can embed it offline inside the API container without touching `frontend/`.
- **Packages:** `backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj` currently has `SkiaSharp` `4.159.0`, `SkiaSharp.NativeAssets.Linux.NoDependencies`, `AWSSDK.S3`, `Npgsql.EntityFrameworkCore.PostgreSQL` `10.0.4`, `EFCore.NamingConventions` `10.0.1`, `Telegram.Bot` `22.5.0`. It does **not** yet have `QuestPDF` or `ClosedXML` — add both in P12 and record QuestPDF Community License eligibility in `docs/decisions/versions.md`.

### `TazaDbContext.cs` & Migration (`20261223064856_P11_Notifications.cs`)

**Analog:** `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` (lines 18-120) & `20261223064856_P11_Notifications.cs` (lines 1-117)

- Snake_case naming convention via `EFCore.NamingConventions` (`pk_`, `fk_`, `ix_`, `character varying`, `timestamp with time zone`, `uuid`).
- `Id` uses `.ValueGeneratedNever()` (UUID v7 assigned in domain).
- Use `jsonb` for `AuditLog` old/new JSON snapshots.
- Add `public DbSet<AuditLog> AuditLogs => Set<AuditLog>();` and `public DbSet<OrderLink> OrderLinks => Set<OrderLink>();`.
- Preserve `SaveChangesAsync` `DbUpdateConcurrencyException` -> `ConcurrencyConflictException` wrapper (lines 55-65).

### `IdentitySeedService.cs` & `MasterDataSeedService.cs`

**Analog:**
- [IdentitySeedService.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs) lines 54-62: append new tables (`audit_logs`, `order_links`) to the `TRUNCATE TABLE ... RESTART IDENTITY;` list in `ResetAsync` so E2E resets stay clean.
- [MasterDataSeedService.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs) lines 47-68: add new named scenarios to the `switch` in `SeedScenarioAsync(...)` (e.g., for `E2E-12-01`..`E2E-12-10`).

### Repositories (`BillingRepository.cs`, `StockRepository.cs`) & Handlers (`MaterialHandlers.cs`)

- **Receivables ageing:** [BillingRepository.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Infrastructure/Persistence/Repositories/BillingRepository.cs) lines 176-250 already implements `ListReceivablesAsync(DateOnly today)` computing balance via `PaymentRules.Calculate(...)` and returning `ReceivableRecord` with `Credit.DueDate` and `isOverdue`. Compute ageing days as `Math.Max(0, today.DayNumber - record.DueDate.DayNumber)` and bucket into `0-30`, `31-60`, `61-90`, `90+`.
- **Stock reports:** [StockRepository.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs) lines 77-160 already provides `ListBalancesAsync(locationCode, itemQuery, state)` and `ListMovementsAsync(itemId, locationCode, from, to)` returning `StockBalanceDto`/`StockMovementDto`. Reuse directly and pass `locationCode = "STORE_2F"` or `"STORE_6F"` for floor leads (`UT-12-05`).
- **Handlers:** [MaterialHandlers.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Application/Features/Materials/MaterialHandlers.cs) lines 108-120 shows the exact primary-constructor handler pattern returning `Task<Result<TDto>>`, checking `currentUser.HasPermission(...)` first and returning `Result.Failure<T>(Errors.Forbidden)`.
- **Order entity & status history:** [Order.cs](file:///d:/project/Taza%20Printing/backend/src/Taza.Domain/Orders/Order.cs) lines 12-68 exposes `OrderNo`, `Category`, `Title`, `Deadline`, `Status`, `PaymentStatus`, `DesignRevisions`, `SampleRevisions`, `AssignedDesignerId`, `Subtotal`, `Discount`, `TotalAmount`, `Lines`, `History`, `Deliveries`. Compute turnaround days per phase directly from `OrderStatusHistories` ordered by `At`.

### Endpoints (`OrdersEndpoints.cs`)

**Analog:** `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` (lines 11-120)

- Static extension `Map*Endpoints(this IEndpointRouteBuilder endpoints)` with `endpoints.MapGroup("/api/...")`.
- Every route sets `.RequireAuthorization(Permissions.Xxx)`, `.WithName("...")`, `.Produces<T>()`, and `.ProducesProblem(...)`.
- For PDF/XLSX binary downloads, return `Results.File(bytes, contentType, fileName)` (`application/pdf` or `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`).

### Frontend Shell, Routes & RBAC (`AppLayout.tsx`, `App.tsx`, `accessControl.ts`)

- [accessControl.ts](file:///d:/project/Taza%20Printing/frontend/src/providers/accessControl.ts) lines 5-17: add `reports` and `audit` keys (note: `reports` can gate on `'reports.operational'` or allow `canAccess` check to handle any of `reports.operational` | `reports.finance` | `reports.stock-own` — update `canAccess` if multi-permission union is needed!). `audit` maps to `'audit.view'`.
- [AppLayout.tsx](file:///d:/project/Taza%20Printing/frontend/src/components/AppLayout.tsx) lines 13-25: append `{ resource: 'reports', icon: BarChartOutlined }` and `{ resource: 'audit', icon: AuditOutlined }` to `navigation` array. Links automatically get `data-testid={'nav-item-' + resource}`.
- [App.tsx](file:///d:/project/Taza%20Printing/frontend/src/App.tsx) lines 34-46 & 101-140: register `reports` and `audit` in `resources`, and wrap `<Route path="/reports">` and `<Route path="/audit">` in `<RequireResource resource="..." />`.

### Frontend Pages (`dashboard/index.tsx`, `orders/show.tsx`, `ResponsiveList.tsx`)

- [dashboard/index.tsx](file:///d:/project/Taza%20Printing/frontend/src/pages/dashboard/index.tsx) lines 10-82: uses `useQuery`, `useSession`, `<DualDate />`, AntD `Card`/`List`/`Spin`/`Alert`/`Empty`. Expand to branch by role (`manager`, `floor`, `designer`) with `data-testid="dash-widget-<name>"`, responsive AntD `Row`/`Col` (`xs={24} md={12} lg={8}`) so cards stack on `< md`.
- [orders/show.tsx](file:///d:/project/Taza%20Printing/frontend/src/pages/orders/show.tsx) lines 1-120: uses `useOne`, `useInvalidate`, `useMediaQuery('(min-width: 768px)')`, AntD `Tabs`, `Descriptions`, `Steps`, `Timeline`, and `downloadFile` from `../../api/files`. Add quotation PDF button (`data-testid="order-quotation-pdf"`), delivery note PDF button per delivery (`data-testid="delivery-note-pdf"`), and Linked Orders panel (`data-testid="linked-orders"`, `data-testid="link-order"`).
- [ResponsiveList.tsx](file:///d:/project/Taza%20Printing/frontend/src/components/ResponsiveList.tsx) lines 17-52: switches automatically between AntD `<Table>` at `>= 768px` and `<List><Card>` on mobile/small. Reuse for Reports and Audit viewer.

### Frontend API Clients (`billing.ts`, `files.ts`)

- [billing.ts](file:///d:/project/Taza%20Printing/frontend/src/api/billing.ts) lines 57-70: local `request(path, method, body)` wrapper over `authenticatedFetch` + `readProblem(response)`. Copy for `reports.ts`, `dashboards.ts`, `audit.ts`.
- [files.ts](file:///d:/project/Taza%20Printing/frontend/src/api/files.ts) lines 20-41: `fetchFileBlob` + `downloadFile` (creates object URL, clicks hidden `<a download>` element, revokes URL). Copy for downloading `orders-*.xlsx`, `quotation.pdf`, and `note.pdf` with auth header.

### E2E Tests (`p11-notifications.spec.ts`)

**Analog:** `frontend/e2e/tests/p11-notifications.spec.ts` (lines 1-100)

- Imports `{ apiAs, loginAs, logout } from '../support/auth'` and `{ expectNoHorizontalScroll, openNav, resetDb, seed } from '../support/helpers'`.
- Uses `resetDb(request)` and `seed(request, scenario)` per test, asserts API status + UI `data-testid`s, and calls `expectNoHorizontalScroll(page)` on mobile/small viewports.
- Note `E2E-12-05` (`@desktop-only` ExcelJS header check) and `E2E-12-09` (`@desktop-only` dense audit viewer).

---

## No Analog Found

| File | Role | Data Flow | Reason |
|------|------|-----------|--------|
| `backend/src/Taza.Infrastructure/Persistence/Interceptors/AuditSaveChangesInterceptor.cs` | interceptor | event-driven | First EF Core `SaveChangesInterceptor` in repo; register via `options.AddInterceptors(...)` in `DependencyInjection.AddInfrastructure` |
| `backend/src/Taza.Infrastructure/Documents/*PdfGenerator.cs` | utility | transform (PDF) | `QuestPDF` not yet installed in `Taza.Infrastructure.csproj`; bundle `NotoSansEthiopic-*.ttf` + logo asset |
| `backend/src/Taza.Infrastructure/Documents/XlsxReportExporter.cs` | utility | transform (XLSX) | `ClosedXML` not yet installed in `Taza.Infrastructure.csproj`; `fonts-dejavu-core` already installed in `Taza.Api/Dockerfile` |

## Shared Patterns

- **Zero-leak price redaction:** Any money field in dashboards or reports requires `Permissions.PricesView`. Return 403 (`AUTH_FORBIDDEN`) for money report endpoints when the user lacks `Permissions.PricesView` / `Permissions.ReportsFinance`.
- **Deterministic clock:** Inject `TimeProvider` everywhere (`ageing`, `overdue`, PDF issue dates, `AuditLog.At`) — never `DateTime.Now`/`UtcNow`.
- **UUID v7 keys:** Use `Guid.CreateVersion7()` for `AuditLog.Id` and `OrderLink.Id`.
- **i18n parity:** Add all new UI strings to both `en` and `am` translation files; no hardcoded literals.
- **4-viewport responsiveness:** All new UI uses `<ResponsiveList>` and AntD `Row`/`Col` (`xs={24}`) with filter drawer on `< md` (`E2E-12-11`).

## Metadata

**Analog search scope:** `backend/src/Taza.{Domain,Application,Infrastructure,Api}`, `frontend/src`, `frontend/e2e/tests`, `docs/phases`
**Graphify used:** Yes (`graphify-out/graph.json`, 6068 nodes)
**Pattern extraction date:** 2026-12-23
