# Stack Research

**Domain:** Internal Order, Production & Inventory Management Web Application (Printing & Garment Manufacturing — Taza Printing and Advertising)
**Researched:** 2026-12-10
**Confidence:** HIGH (architecture & stack choices specified in repo docs) / MEDIUM (framework integration patterns) / LOW — Verify in P00 (exact NuGet/npm patch versions until pinned in `docs/decisions/versions.md`)

## Recommended Stack

### Core Technologies

| Technology | Version | Purpose | Why Recommended |
|------------|---------|---------|-----------------|
| **.NET / ASP.NET Core Web API** | `10.0.x` (`net10.0`, LTS) — **HIGH** | Backend API, Clean Architecture (`Domain`, `Application`, `Infrastructure`, `Api`), Identity, SignalR, OpenAPI | Repo-mandated (`docs/00-master-plan.md`, `docs/decisions/versions.md`). .NET 10 provides native `TimeProvider`, `Guid.CreateVersion7()` (time-ordered UUID v7 keys per `docs/02-backend-guide.md` §2), and built-in `Microsoft.AspNetCore.OpenApi` without Swashbuckle dependency bloat. |
| **PostgreSQL** | `17.x` (Docker `postgres:17-alpine`) — **LOW / Verify in P00** | Primary relational database & Hangfire job storage | Repo-mandated (`docs/02-backend-guide.md`). Native `SELECT ... FOR UPDATE` row locking for `StockLedger` concurrency (`§6`), `jsonb` for `Order.Specifications` and `AuditLog` snapshots, and reliable transactional guarantees for append-only ledgers. |
| **EF Core + Npgsql** | `Microsoft.EntityFrameworkCore` + `Npgsql.EntityFrameworkCore.PostgreSQL` `10.0.x` — **MEDIUM** | ORM, code-first migrations, `SaveChanges` audit interceptor | Matches .NET 10 (`EF Core 10`). Supports native PostgreSQL `jsonb` complex-type mapping, `RowVersion` (`xmin` or concurrency token), and `EFCore.NamingConventions` (`10.0.x`) for `UseSnakeCaseNamingConvention()` required by `P00 T00-03`. |
| **ASP.NET Core Identity + JWT Bearer** | `Microsoft.AspNetCore.Identity.EntityFrameworkCore` + `Microsoft.AspNetCore.Authentication.JwtBearer` `10.0.x` — **MEDIUM** | Password hashing, user store, 15m JWT access tokens + httpOnly refresh tokens | Repo-mandated (`P01 T01-01`). Integrates with `PermissionMatrix` policy registration and `JwtBearerEvents.OnTokenValidated` + cached `UserAuthSnapshot` for instant lockout on user deactivation or role/floor change (`.planning/notes/backend-rbac-architecture.md`). |
| **React + Vite + TypeScript** | React `19.x` or `18.x` (match `@refinedev/antd` peer deps) + Vite `6.x`/`7.x` + TypeScript `5.x` (`strict: true`) on Node `24.x` — **LOW / Verify in P00** | Single-page frontend shell, strict typing, fast bundling | Repo-mandated (`docs/03-frontend-guide.md`, `docs/decisions/versions.md`). Node `24.x` satisfies Vite 6/7 and `vite-plugin-pwa` v1.x requirements. |
| **Refine + Ant Design** | `@refinedev/core` `4.x` + `@refinedev/antd` `5.x` + `antd` `5.x` (`^5.23+`) — **MEDIUM** | Admin/operations CRUD hooks (`useTable`, `useForm`, `useCustomMutation`), `accessControlProvider`, responsive UI kit | Repo-mandated (`docs/03-frontend-guide.md`). Provides built-in `Sider`/`Drawer`, `Table`/`List`/`Card` for `<ResponsiveList>`, `ConfigProvider` theming from the Taza palette in `frontend/src/theme.ts` (tokens in `docs/05-ui-screens.md` §1; change colours only there), and Refine cache invalidation from SignalR events. **Pin `antd` v5** (see Version Compatibility). |

### Supporting Libraries

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| **FluentValidation** | `FluentValidation` + `FluentValidation.DependencyInjectionExtensions` `12.x` — **MEDIUM** | Request DTO shape/range validation returning `VALIDATION_FAILED` | Always in `Taza.Application` handlers/validators (`docs/02-backend-guide.md` §3). Do **not** use deprecated `FluentValidation.AspNetCore`. |
| **Microsoft.AspNetCore.OpenApi** | `10.0.x` — **MEDIUM** | Generates `/openapi/v1.json` natively in .NET 10 | Always in `Taza.Api` (`docs/02-backend-guide.md` §8). Hosts custom `IOpenApiSchemaTransformer` for `[PriceField]` redaction typing. |
| **openapi-typescript + openapi-fetch** | `openapi-typescript` `7.x` + `openapi-fetch` `0.13.x` — **LOW / Verify in P00** | `npm run gen:api` codegen + zero-bloat typed HTTP client | Used by `frontend/src/api/` and wrapped in `providers/dataProvider.ts` (`docs/03-frontend-guide.md` §1). Lightweight and keeps Refine's `dataProvider` in control of pagination/error mapping. |
| **Hangfire + Hangfire.PostgreSql** | `Hangfire.AspNetCore` `1.8.x` + `Hangfire.PostgreSql` `1.20.x` — **LOW / Verify in P00** | Transactional outbox worker, daily 08:00 EAT reminders, overdue credit job | Used from `P00`/`P11` onward (`docs/02-backend-guide.md` §1, `P11 T11-01/T11-07`). Dashboard mounted behind `SecondManager` auth (`P13 T13-07`). |
| **SignalR** | Built into `Microsoft.AspNetCore.App` (`10.0.x`) + `@microsoft/signalr` `10.x` (or `9.x`) — **MEDIUM** | Real-time user-scoped notification hub `/hubs/notifications` | Used in `P11` (`P11 T11-03`). Triggers Refine `invalidate` and toast notifications without polling. |
| **Telegram.Bot** | `22.x` — **MEDIUM** | Bot webhook `/api/telegram/webhook`, deep-link verification, outbound alerts | Used in `P11` (`P11 T11-04/T11-05`). Behind `ITelegramSender` interface for unit/E2E outbox testing. |
| **AWSSDK.S3** (or **Minio**) | `AWSSDK.S3` `3.7.x` / `4.x` (with `ForcePathStyle = true`) — **LOW / Verify in P00** | S3-compatible file store for design proofs, sample photos, delivery evidence | Used from `P04` onward via `IFileStore` against MinIO container (`docs/02-backend-guide.md` §1). `AWSSDK.S3` gives cloud-portable S3 support; `Minio` SDK is a valid lighter alternative if strictly MinIO-only. |
| **QuestPDF** | `2025.x` / `2026.x` (Community License if < $1M USD revenue) — **MEDIUM** | Quotation PDF, delivery note PDF, PDF report exports | Used in `P12` (`P12 T12-03..05`). Must bundle `Noto Sans Ethiopic` TTF and register via `FontManager` for Amharic text. Record license eligibility in `docs/decisions/versions.md`. |
| **ClosedXML** | `0.104.x` / `0.105.x` — **MEDIUM** | XLSX report exports (`P12`) and Excel template parsing for client/opening-stock import (`P13`) | Used in `P12` and `P13`. Note `SixLabors.Fonts` requirement on Linux Docker images when calling `AdjustToContents()`. |
| **Serilog.AspNetCore** | `9.x` / `10.x` — **LOW / Verify in P00** | Structured JSON logging + log rotation | Used from `P00` onward (`docs/02-backend-guide.md` §1, `P13 T13-07`). Never log JWTs, passwords, or Telegram bot tokens. |
| **react-i18next + i18next** | `react-i18next` `15.x` + `i18next` `24.x`/`25.x` — **LOW / Verify in P00** | Amharic (`am`) and English (`en`) UI translations | Used from `P00 T00-07` (`docs/03-frontend-guide.md` §1). Enforced with `eslint-plugin-i18next` (`i18next/no-literal-string`) and Vitest key-parity test `VT-00-01`/`VT-01-03`. |
| **vite-plugin-pwa** | `1.x` — **MEDIUM** | PWA manifest ("Taza"), installable mobile shell, offline fallback page | Reserved in `P00`, activated in `P13 T13-03`. Configure Workbox `NetworkOnly` for `/api/*` so price data is never cached offline. |
| **qrcode.react** (or `qrcode`) | `4.x` / `1.x` — **LOW / Verify in P00** | Renders Telegram deep-link QR code on desktop profile card | Used in `P11 T11-08` (`telegram-qr`, hidden on `< md` / `small` viewports). |

### Development Tools

| Tool | Purpose | Notes |
|------|---------|-------|
| **xUnit + Shouldly + Microsoft.Extensions.TimeProvider.Testing** | Backend unit tests (`Taza.Domain.Tests`, `Taza.Application.Tests`) | Repo-mandated (`docs/02-backend-guide.md` §1, §9). `FakeTimeProvider` enables deterministic `UT-01-12` calendar, `UT-11-*` reminder, and `UT-12-10` PDF date tests. |
| **Vitest** | Frontend pure utility tests (`ethiopianCalendar`, `format`, `i18n` parity) | Repo-mandated (`docs/04-test-strategy.md` §1). Runs in seconds on every commit; no component tests. |
| **Playwright (`@playwright/test`) + ExcelJS (`exceljs`)** | 4-viewport E2E suite (`desktop`, `tablet`, `mobile`, `small`) + XLSX export assertions | Repo-mandated (`docs/04-test-strategy.md` §2, `P12 E2E-12-05`). Runs against `docker-compose.test.yml`. |
| **Docker Compose + Nginx** | Local dev/test/prod orchestration (`nginx`, `api`, `postgres`, `minio`) | Repo-mandated (`docs/00-master-plan.md` §5, `P00 T00-08`). Nginx serves built Vite SPA, proxies `/api` and `/hubs` (WebSocket upgrade headers for SignalR), and enforces security headers (`P13 T13-04`). |
| **ESLint (`eslint-plugin-i18next`) + Prettier + `dotnet format`** | Formatting & hard-coded string enforcement | Repo-mandated (`docs/01-conventions-and-tdd.md` §3, `P01` exit checklist). |

## Installation

*(Exact patch versions must be resolved and recorded in `docs/decisions/versions.md` during `P00 T00-01`.)*

```powershell
# Backend — Domain / Application
dotnet add backend/src/Taza.Application package FluentValidation
dotnet add backend/src/Taza.Application package FluentValidation.DependencyInjectionExtensions

# Backend — Infrastructure
dotnet add backend/src/Taza.Infrastructure package Npgsql.EntityFrameworkCore.PostgreSQL
dotnet add backend/src/Taza.Infrastructure package EFCore.NamingConventions
dotnet add backend/src/Taza.Infrastructure package Microsoft.AspNetCore.Identity.EntityFrameworkCore
dotnet add backend/src/Taza.Infrastructure package Hangfire.AspNetCore
dotnet add backend/src/Taza.Infrastructure package Hangfire.PostgreSql
dotnet add backend/src/Taza.Infrastructure package Telegram.Bot
dotnet add backend/src/Taza.Infrastructure package AWSSDK.S3
dotnet add backend/src/Taza.Infrastructure package ClosedXML
dotnet add backend/src/Taza.Infrastructure package QuestPDF

# Backend — Api
dotnet add backend/src/Taza.Api package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add backend/src/Taza.Api package Microsoft.AspNetCore.OpenApi
dotnet add backend/src/Taza.Api package Serilog.AspNetCore

# Backend — Tests
dotnet add backend/tests/Taza.Domain.Tests package xunit
dotnet add backend/tests/Taza.Domain.Tests package Shouldly
dotnet add backend/tests/Taza.Application.Tests package xunit
dotnet add backend/tests/Taza.Application.Tests package Shouldly
dotnet add backend/tests/Taza.Application.Tests package Microsoft.Extensions.TimeProvider.Testing

# Frontend — Core & Supporting (in frontend/)
npm install @refinedev/core @refinedev/antd @refinedev/react-router antd@^5.23.0 react-router openapi-fetch react-i18next i18next @microsoft/signalr qrcode.react

# Frontend — Dev Dependencies (in frontend/)
npm install -D typescript vite @vitejs/plugin-react vite-plugin-pwa openapi-typescript vitest @playwright/test exceljs eslint eslint-plugin-i18next prettier
```

## Alternatives Considered

| Recommended | Alternative | When to Use Alternative |
|-------------|-------------|-------------------------|
| **`Microsoft.AspNetCore.OpenApi` + `openapi-typescript` + `openapi-fetch`** | **Swashbuckle.AspNetCore + Orval / `@hey-api/openapi-ts`** | Use `@hey-api/openapi-ts` or `orval` if you want generated React Query hooks directly rather than routing CRUD through Refine's `DataProvider`. Stick with `Microsoft.AspNetCore.OpenApi` on .NET 10 because Swashbuckle lags `Microsoft.OpenApi` v2/v3 model shifts. |
| **`@refinedev/antd` + `antd` v5** | **`@refinedev/core` (headless) + `antd` v6** | Use headless `@refinedev/core` + `antd` v6 only if a specific AntD v6 feature is required; otherwise `@refinedev/antd` + `antd` v5 gives turnkey Refine table/form/layout integration with zero dual-package hazard. |
| **`AWSSDK.S3` (`ForcePathStyle = true`)** | **`Minio` (.NET SDK)** | Use `Minio` if Taza is guaranteed to run strictly against MinIO long-term and you want a smaller dependency footprint; use `AWSSDK.S3` if switching to managed AWS S3 / DigitalOcean Spaces / Wasabi later is likely. |
| **Hand-written `ICurrentUser` + `Result<T>` handlers** | **MediatR** | Use MediatR only if a large team needs generic pipeline behaviors across 100+ handlers; for Taza's 9-role vertical slices, explicit handler classes injected into endpoints avoid reflection magic and keep `Taza.Application.Tests` trivial. |

## What NOT to Use

| Avoid | Why | Use Instead |
|-------|-----|-------------|
| **`FluentValidation.AspNetCore`** | Officially deprecated and removed for modern .NET; couples validation to MVC model-binding and fails async pipelines. | `FluentValidation` + `FluentValidation.DependencyInjectionExtensions` invoked in handlers or endpoint filters returning `VALIDATION_FAILED`. |
| **`Swashbuckle.AspNetCore`** | Redundant in .NET 10 and prone to `MissingMethodException` / `Microsoft.OpenApi` v2 version clashes when mixed with `Microsoft.AspNetCore.OpenApi`. | Built-in `Microsoft.AspNetCore.OpenApi` (`AddOpenApi()` / `MapOpenApi("/openapi/v1.json")`). |
| **`antd` v6 alongside `@refinedev/antd`** | `@refinedev/antd` peers on `antd` v5; mixing installs both `antd@5` and `antd@6` and breaks `ConfigProvider` theme tokens. | Pin `antd` `5.x` (`^5.23.0`) in `frontend/package.json`. |
| **`DateTime.Now` / `DateTime.UtcNow` / `Guid.NewGuid()`** | Breaks deterministic clock testing (`UT-01-12`, `UT-11-*`, `/api/test/clock`) and causes PostgreSQL B-tree index fragmentation. | Inject `TimeProvider` (`FakeTimeProvider` in tests) and use `Guid.CreateVersion7()`. |
| **Third-party UI kits (MUI, Tailwind, Chakra) alongside AntD** | Explicitly banned by `docs/01-conventions-and-tdd.md` §3 (`Ant Design components only`); bloats bundle on mobile floor phones. | Ant Design (`antd` v5) components + AntD layout/grid tokens. |
| **Caching `/api/*` in Service Worker (`vite-plugin-pwa`)** | Risks leaking redacted/stale price responses across sessions or roles (`docs/03-frontend-guide.md` §5, `P13 T13-03`). | App-shell precaching only with `NetworkOnly` runtime rule for `/api/*` and `/hubs/*`. |

## Stack Patterns by Variant

### 1. `[PriceField]` Zero-Leak Redaction + `.NET 10` OpenAPI + `npm run gen:api` (Resolves `questions.md`)

To satisfy **both** zero price leakage (`docs/02-backend-guide.md` §4: omitted JSON keys, never `null`) **and** strict TypeScript safety in `npm run gen:api` (`docs/02-backend-guide.md` §8):

- **Runtime serialization (`Taza.Api/Serialization/`):**
  - Register a `DefaultJsonTypeInfoResolver` modifier on `JsonOptions` that inspects `prop.AttributeProvider` for `[PriceField]`.
  - **Critical cache-safety rule:** `System.Text.Json` caches `JsonTypeInfo` per `JsonSerializerOptions` instance. **Never** check `ICurrentUser.HasPermission(Permissions.PricesView)` inside the `Modifiers` lambda itself (that would bake the first user's permission into the cache for all users). Instead, set `prop.ShouldSerialize = (_, _) => httpContextAccessor.HttpContext?.RequestServices.GetRequiredService<ICurrentUser>().HasPermission(Permissions.PricesView) ?? false;` so authorization is evaluated per serialization call.
- **OpenAPI schema generation (`.NET 10` `IOpenApiSchemaTransformer`):**
  - Register an `IOpenApiSchemaTransformer` via `builder.Services.AddOpenApi(options => options.AddSchemaTransformer<PriceFieldSchemaTransformer>())`.
  - When `context.JsonTypeInfo?.Kind == JsonTypeInfoKind.Object` and `schema.Required is not null`, iterate `context.JsonTypeInfo.Properties`: for every property with `[PriceField]` on `prop.AttributeProvider`, call `schema.Required.Remove(prop.Name)`.
  - Do **not** rewrite the property schema to `nullable: true` / `type: ["number", "null"]`—because the wire format omits the key (`undefined` in JS) rather than sending `null`.
- **Generated TypeScript (`openapi-typescript`) + UI consumption:**
  - `openapi-typescript` maps non-required properties on shared DTOs (`OrderDto`, `OrderLineDto`, `ManagerDashboardDto`) to **`totalAmount?: number`** (optional `number | undefined`).
  - Under TypeScript `strict: true`, `<Money value={order.totalAmount} />` safely renders nothing when `undefined`, while any accidental `order.totalAmount.toFixed(2)` outside `<Money>` fails `tsc` at compile time instead of crashing at runtime on a Designer or Floor phone.
  - Finance-exclusive endpoints (`InvoiceDto`, `PaymentDto`, `SalesReportDto` behind `prices.view` / `payments.record` policies) do **not** use `[PriceField]`, so `FirstManager`, `SecondManager`, and `Accountant` finance screens retain non-optional `amount: number` types.

### 2. `Hangfire.PostgreSql` + `Npgsql` 10 Date/Time Mapping
- `Npgsql` 10 changed default mappings for PostgreSQL `date` and `time` to `DateOnly` and `TimeOnly`.
- Because `Hangfire.PostgreSql` uses raw ADO.NET/Dapper internally, construct a dedicated `NpgsqlDataSource` for Hangfire storage and register `dataSourceBuilder.AddTypeInfoResolverFactory(new LegacyDateAndTimeResolverFactory())` if any Hangfire schema/job timestamp queries raise `InvalidCastException` during P00/P11 smoke tests.

### 3. Amharic (`am`) & Linux Font Rendering (`QuestPDF` + `ClosedXML`)
- **QuestPDF:** Ships only `Lato` (no Ge'ez/Ethiopic glyphs). Bundle `NotoSansEthiopic-Regular.ttf` and `NotoSansEthiopic-Bold.ttf` in `backend/src/Taza.Infrastructure/Assets/Fonts/`, register at startup with `FontManager.RegisterFontsFromDirectory(...)`, and apply `.FontFamily("Noto Sans Ethiopic")` on Amharic/bilingual PDF spans.
- **ClosedXML:** Uses `SixLabors.Fonts` for `AdjustToContents()`. On slim Linux `aspnet:10.0` Docker images, Microsoft `Calibri` is absent. Install `fontconfig` + `fonts-dejavu` in `Taza.Api/Dockerfile` (or set explicit workbook font to a bundled font) so XLSX exports (`P12`) never throw missing-font exceptions.

## Version Compatibility

| Package A | Compatible With | Notes |
|-----------|-----------------|-------|
| `@refinedev/antd` `5.x` | `antd` `^5.23.0` (5.x only) | **Do not upgrade to `antd` 6.x** while using `@refinedev/antd`; verify single copy via `npm ls antd`. |
| `Microsoft.AspNetCore.OpenApi` `10.0.x` | `Microsoft.OpenApi` `2.x` (transitive) | Do not pin an explicit `Microsoft.OpenApi` 1.x or 3.x package; let `Microsoft.AspNetCore.OpenApi` resolve `2.x` cleanly. |
| `Npgsql.EntityFrameworkCore.PostgreSQL` `10.0.x` | `EFCore.NamingConventions` `10.0.x` + `.NET 10` | Keep both EF Core provider and naming conventions on matching `10.0.x` minor versions. |
| `Hangfire.PostgreSql` `1.20.x` | `Npgsql` `10.0.x` | Targets `.NET Standard 2.0` (runs on `.NET 10`); test Hangfire startup in P00/P11 and apply `LegacyDateAndTimeResolverFactory` on Hangfire's `NpgsqlDataSource` if needed. |
| `vite-plugin-pwa` `1.x` | `Vite` `6.x` / `7.x` + `Node.js` `24.x` | Requires Node `>=20.19.0`; Node `24.x` in `docs/decisions/versions.md` is compatible. |
| `Telegram.Bot` `22.x` | `.NET 10` | Breaking API change vs <=v19 (`SendMessage` instead of `SendTextMessageAsync`, `Message.Id` instead of `MessageId`). |

## Sources

- Repo specs (HIGH confidence): `.planning/PROJECT.md`, `docs/00-master-plan.md`, `docs/01-conventions-and-tdd.md`, `docs/02-backend-guide.md`, `docs/03-frontend-guide.md`, `docs/04-test-strategy.md`, `docs/decisions/versions.md`, `.planning/notes/backend-rbac-architecture.md`, `.planning/research/questions.md`, `docs/phases/P00-walking-skeleton.md`, `docs/phases/P01-auth-roles-i18n.md`, `docs/phases/P11-notifications.md`, `docs/phases/P12-dashboards-reports-audit.md`, `docs/phases/P13-hardening-golive.md`.
- Verified framework behavior (MEDIUM confidence via web search, 2026-12-10):
  - `Microsoft.AspNetCore.OpenApi` (.NET 10) `IOpenApiSchemaTransformer`, `OpenApiSchema.Required`, `JsonPropertyInfo.AttributeProvider`, and `Microsoft.OpenApi` v2.x model.
  - `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0 + `EFCore.NamingConventions` 10.0 + `Npgsql` 10 `LegacyDateAndTimeResolverFactory` for Dapper/Hangfire compatibility.
  - `@refinedev/antd` peer dependency on `antd` v5 (`^5.23.0`) and dual-package hazard with `antd` v6.
  - `FluentValidation.AspNetCore` deprecation in favor of `FluentValidation` + `FluentValidation.DependencyInjectionExtensions` v12.
  - `QuestPDF` Community License (< $1M USD annual gross revenue) & `FontManager` registration for `Noto Sans Ethiopic`.
  - `ClosedXML` + `SixLabors.Fonts` Linux font requirements.
  - `Telegram.Bot` v22 breaking changes (`SendMessage`, `Message.Id`, NuGet.org feed).
  - `vite-plugin-pwa` v1.x compatibility with Vite 6/7 and Node 20.19+/24.

---
*Stack research for: Taza Printing & Advertising internal order/production/inventory platform*
*Researched: 2026-12-10*
