# Phase 1 (`P00`): Walking Skeleton — Research

**Researched:** 2026-12-10
**Phase Spec:** [docs/phases/P00-walking-skeleton.md](../../../docs/phases/P00-walking-skeleton.md)
**Requirement IDs:** `SKEL-01`, `SKEL-02`, `SKEL-03`, `SKEL-04`
**Codebase Status:** Greenfield (only planning docs, `assets/brand/taza-logo.jpg`, `.gitignore`, and `build_srs.js` exist on disk; `backend/`, `frontend/`, `scripts/`, and Docker files are created in `P00`).

---

## 1. Executive Summary: What You Need to Know to Plan `P00` Well

`P00` builds the empty, end-to-end wired skeleton across `.NET 10`, PostgreSQL, MinIO, Nginx, React/Refine/Ant Design 5, Vitest, Playwright (4 viewports), PowerShell gate script, and GitHub Actions CI—with **zero business features** (`docs/phases/P00-walking-skeleton.md`). Five technical findings must drive the plan:

1. **Explicitly pin `.NET 10` (`10.0.x`) NuGet versions and `@refinedev/*` + `antd@5.x` npm versions:**
   - NuGet already serves `11.0.x` packages (`Npgsql.EntityFrameworkCore.PostgreSQL` `11.0.0`, `EFCore.NamingConventions` `11.0.0`, `Microsoft.AspNetCore.OpenApi` `11.0.1`, `Serilog.AspNetCore` `11.0.1`), while the workspace SDK is `.NET 10.0.403`. Every `dotnet add package` command MUST specify `--version 10.0.*` so `net10.0` restores cleanly.
   - `dotnet new sln` on .NET 10 SDK defaults to `.slnx`; pass `--format sln` to produce `backend/Taza.sln` expected by `docs/02-backend-guide.md`, `docs/04-test-strategy.md`, and Phase 2 (`P01`) plans.
   - On npm, `@refinedev/antd@6.0.3` peers on `@refinedev/core@^5.0.0`, `antd@^5.23.0` (`5.29.3`, **never `antd@6.x`**), and `@refinedev/react-router@2.0.4` peers on `react-router@^7.0.2`. Pin `react@^18.3.1` (or `react@^19` + `@ant-design/v5-patch-for-react-19`) and `react-router@^7.0.2` to avoid peer conflicts.
2. **Error pipeline & `404` `ProblemDetails` on unmatched `/api/*` routes (`UT-00-05..06`, `E2E-00-04`):**
   - ASP.NET Core returns an empty body on unmatched routes by default. Pair `AddProblemDetails()` + `ProblemDetailsMapper` with `UseStatusCodePages` (scoped to `/api` paths) or an `/api/{**slug}` fallback endpoint returning `404 application/problem+json` with `code = "NOT_FOUND"`, and ensure Nginx `/api/` proxy does **not** set `proxy_intercept_errors on`.
3. **`Testing`-only `/api/test/reset` isolation (`UT-00-03`, `UT-00-04`):**
   - Implement `MapTestSupportEndpoints(this IEndpointRouteBuilder endpoints, IHostEnvironment environment)` so `TestEndpointRegistrationTests` can verify with a fake `IHostEnvironment` that `Production` registers zero `/api/test*` routes while `Testing` registers `POST /api/test/reset` (`204`).
4. **Offline-safe `Noto Sans Ethiopic` & `Africa/Addis_Ababa` Docker setup (`SKEL-03`, `T00-07`, `T00-08`):**
   - Bundle `@fontsource/noto-sans-ethiopic` (`5.3.1`) directly in `frontend/` instead of relying on Google Fonts CDN so headless Playwright Linux containers and offline LAN phones render Ge'ez glyphs cleanly.
   - Use Debian-based `mcr.microsoft.com/dotnet/aspnet:10.0` (not Alpine) in `backend/src/Taza.Api/Dockerfile`, installing `tzdata`, `fontconfig`, `fonts-dejavu-core`, `fonts-noto-core`, and `curl`, with `ENV TZ=Africa/Addis_Ababa`, so ICU timezone resolution (`Africa/Addis_Ababa`) and future `ClosedXML`/`QuestPDF` fonts work out of the box.
5. **Deterministic 4-viewport Playwright harness & `P01` seams (`SKEL-04`, `T00-06`, `T00-09..11`):**
   - Reserve `Features/` (`Taza.Application`), `Endpoints/` (`Taza.Api`), `providers/`, `components/` (`ResponsiveList`, `MobileActionBar`), and `e2e/support/` (`expectNoHorizontalScroll`, `expectTouchTarget`, `resetDb`, `expectProblem`, `openNav`) so Phase 2 (`P01`) plugs in without restructuring.
   - In `playwright.config.ts`, configure `grepInvert: /@api|@desktop-only/` on `tablet`, `mobile`, and `small` projects so `@api` tests (`E2E-00-01`, `02`, `04`) run once on `desktop` while UI tests (`E2E-00-03`, `05`) run on all 4 viewports.

---

## 2. Verified Toolchain & Package Versions (For `docs/decisions/versions.md`)

Local environment verified via CLI:
- **.NET SDK:** `10.0.403` (`net10.0`)
- **Node.js / npm:** `v24.16.0` / `12.0.2`
- **Docker:** `29.9.3`

Exact stable versions queried from NuGet & npm (`2026-12-10`):

### Backend NuGet Packages (`net10.0`)

| Project | Package | Exact Version | Notes |
|---|---|---|---|
| `Taza.Application` | `FluentValidation` | `12.2.0` | Request/DTO validation returning `VALIDATION_FAILED` |
| `Taza.Application` | `FluentValidation.DependencyInjectionExtensions` | `12.2.0` | Validator DI registration |
| `Taza.Infrastructure` | `Npgsql.EntityFrameworkCore.PostgreSQL` | `10.0.4` | **Must pin `10.0.x`** (`11.0.0` targets .NET 11) |
| `Taza.Infrastructure` | `EFCore.NamingConventions` | `10.0.1` | `UseSnakeCaseNamingConvention()`; **pin `10.0.x`** |
| `Taza.Infrastructure` | `Microsoft.EntityFrameworkCore.Design` | `10.0.16` | EF Core migrations (`PrivateAssets=all` on `Api` if startup) |
| `Taza.Api` | `Microsoft.AspNetCore.OpenApi` | `10.0.16` | Native `/openapi/v1.json`; **pin `10.0.x`**, no Swashbuckle |
| `Taza.Api` | `Serilog.AspNetCore` | `10.0.0` | Structured JSON logging; **pin `10.0.x`** |
| `Taza.Domain.Tests` & `Taza.Application.Tests` | `Microsoft.NET.Test.Sdk` | `18.13.0` | Test runner host |
| `Taza.Domain.Tests` & `Taza.Application.Tests` | `xunit` | `2.9.3` | xUnit v2 matching `[Trait("Phase", "P00")]` |
| `Taza.Domain.Tests` & `Taza.Application.Tests` | `xunit.runner.visualstudio` | `3.1.0` / `4.0.2` | Verify `dotnet test` clean discovery with `xunit` 2.9.3 |
| `Taza.Domain.Tests` & `Taza.Application.Tests` | `Shouldly` | `4.3.0` | Assertions per `docs/02-backend-guide.md` |
| `Taza.Application.Tests` | `Microsoft.Extensions.TimeProvider.Testing` | `10.11.1` | `FakeTimeProvider` aligned with .NET 10 |

*(Also record planned P01+/infrastructure pins in `docs/decisions/versions.md` or add per phase: `Microsoft.AspNetCore.Identity.EntityFrameworkCore` `10.0.16`, `Microsoft.AspNetCore.Authentication.JwtBearer` `10.0.16`, `Hangfire.AspNetCore` `1.8.25`, `Hangfire.PostgreSql` `1.21.1`.)*

### Frontend npm Packages (`Node 24.x`)

| Package | Version | Notes |
|---|---|---|
| `react` / `react-dom` | `^18.3.1` | Compatible with `@refinedev/antd@6.0.3` (`^18 || ^19`) and `antd@5.x` with zero React 19 wave warnings |
| `antd` | `~5.29.3` (`<6.0.0`) | **Must stay on `5.x`**; `@refinedev/antd` peers on `antd: ^5.23.0` |
| `@refinedev/core` | `^5.0.12` | Matches `@refinedev/antd@6.0.3` peer `^5.0.0` |
| `@refinedev/antd` | `^6.0.3` | Latest Refine AntD adapter |
| `@refinedev/react-router` | `^2.0.4` | Peers on `react-router: ^7.0.2` |
| `react-router` | `^7.0.2` | **Pin `7.x`** (not `8.x`) for `@refinedev/react-router` peer alignment |
| `openapi-fetch` | `^0.17.0` | Typed HTTP client over generated schema |
| `openapi-typescript` | `^7.13.0` | `npm run gen:api` codegen (`devDependency`) |
| `react-i18next` / `i18next` | `^18.0.3` / `^27.2.11` | `en`/`am` translations (verify peer alignment on install) |
| `@fontsource/noto-sans-ethiopic` | `^5.3.1` | Bundles Ethiopic WOFF2 fonts locally |
| `vite` / `@vitejs/plugin-react` | `^8.4.2` / `^6.3.1` | Fast SPA bundler (or `vite@7.x` if `vitest`/`vite-plugin-pwa` peers require; verify on `npm install`) |
| `vitest` | `^5.1.2` | Pure utility tests (`VT-00-01`) |
| `@playwright/test` | `^1.65.2` | 4-viewport E2E harness (`chromium`) |
| `eslint-plugin-i18next` | `^6.1.5` | Enforces `i18next/no-literal-string` (`devDependency`) |
| `vite-plugin-pwa` | `^2.0.0` | Reserved config only in `P00`; activated in `P13` |

### Infrastructure Images

| Service | Image | Purpose |
|---|---|---|
| PostgreSQL | `postgres:17-alpine` | Primary DB (`TZ=Africa/Addis_Ababa`) |
| MinIO | `minio/minio:RELEASE.2025-04-22T22-12-26Z` (or pinned stable tag) | S3-compatible object store (`P04`+) |
| .NET Build / Runtime | `mcr.microsoft.com/dotnet/sdk:10.0` / `aspnet:10.0` | API container (`TZ=Africa/Addis_Ababa`, `fontconfig`, `fonts-dejavu-core`) |
| Frontend Build / Nginx | `node:24-alpine` / `nginx:1.27-alpine` | SPA build + reverse proxy on `:8080` |

---

## 3. Exact Target File Layout (`P00`)

Aligned with `docs/02-backend-guide.md` §1, `docs/03-frontend-guide.md` §1, and Phase 2 (`P01`) prerequisites:

```text
.github/
└── workflows/
    └── ci.yml                               # Build, format, unit tests, frontend lint/build/Vitest, Docker Compose + Playwright
assets/
└── brand/
    └── taza-logo.jpg                        # Existing brand asset (copied/referenced by frontend)
backend/
├── Taza.sln                                 # Created via `dotnet new sln -n Taza --format sln`
├── Directory.Build.props                    # net10.0, Nullable=enable, ImplicitUsings=enable, TreatWarningsAsErrors=true
├── .editorconfig                            # File-scoped namespaces, C# formatting rules for `dotnet format`
├── src/
│   ├── Taza.Domain/
│   │   ├── Taza.Domain.csproj               # Zero external dependencies
│   │   └── Common/
│   │       ├── DomainError.cs               # sealed record DomainError(string Code, string Message, IReadOnlyDictionary<string, string[]>? Errors = null)
│   │       └── Result.cs                    # Result + Result<T> (Success/Failure factories matching UT-00-01..02)
│   ├── Taza.Application/
│   │   ├── Taza.Application.csproj          # Refs Taza.Domain + FluentValidation
│   │   ├── DependencyInjection.cs           # Registers FluentValidation validators from assembly
│   │   ├── Common/
│   │   │   ├── Auth/.gitkeep                # Ready for P01 (PermissionMatrix, ICurrentUser, [PriceField])
│   │   │   ├── Behaviors/.gitkeep           # Ready for P01 (IUnitOfWork)
│   │   │   └── Interfaces/.gitkeep
│   │   └── Features/.gitkeep                # Vertical feature slice root (Auth/, Users/, Profile/ in P01)
│   ├── Taza.Infrastructure/
│   │   ├── Taza.Infrastructure.csproj       # Refs Taza.Application + Npgsql + EFCore.NamingConventions
│   │   ├── DependencyInjection.cs           # AddDbContext<TazaDbContext>(UseNpgsql + UseSnakeCaseNamingConvention)
│   │   └── Persistence/
│   │       ├── TazaDbContext.cs             # Empty DbContext with snake_case convention ready for P01 entities
│   │       └── Migrations/                  # InitialCreate empty migration
│   └── Taza.Api/
│       ├── Taza.Api.csproj                  # Refs Application + Infrastructure + OpenApi + Serilog + EF.Design
│       ├── Dockerfile                       # sdk:10.0 -> aspnet:10.0 + tzdata + fontconfig + fonts-dejavu-core + Noto Sans Ethiopic + curl
│       ├── Program.cs                       # Serilog, TimeProvider.System, AddOpenApi, AddProblemDetails, CORS/JSON camelCase, MigrateAsync, endpoints + public partial class Program
│       ├── appsettings.json                 # Base config + Serilog + ConnectionStrings
│       ├── appsettings.Testing.json         # Testing environment overrides
│       ├── Errors/
│       │   └── ProblemDetailsMapper.cs      # Maps DomainError & FluentValidation ValidationResult -> RFC 7807 ProblemDetails + code
│       ├── Middleware/
│       │   └── ExceptionHandlingMiddleware.cs # Unhandled exceptions -> 500 ProblemDetails; unknown /api/* 404 -> ProblemDetails(NOT_FOUND)
│       └── Endpoints/
│           ├── HealthEndpoints.cs           # GET /api/health, GET /api/health/ready
│           └── TestSupportEndpoints.cs      # MapTestSupportEndpoints(IHostEnvironment): Testing-only POST /api/test/reset (204)
└── tests/
    ├── Taza.Domain.Tests/
    │   ├── Taza.Domain.Tests.csproj         # Refs Taza.Domain
    │   └── Common/
    │       └── ResultTests.cs               # UT-00-01, UT-00-02 ([Trait("Phase", "P00")])
    └── Taza.Application.Tests/
        ├── Taza.Application.Tests.csproj    # Refs Taza.Application + Taza.Api
        ├── Endpoints/
        │   └── TestEndpointRegistrationTests.cs # UT-00-03, UT-00-04 ([Trait("Phase", "P00")])
        └── Errors/
            └── ProblemDetailsMapperTests.cs     # UT-00-05, UT-00-06 ([Trait("Phase", "P00")])
frontend/
├── Dockerfile                               # node:24-alpine build -> nginx:1.27-alpine
├── nginx.conf                               # Proxies /api/, /hubs/, /openapi/ -> api:5000; SPA fallback on /
├── package.json                             # dev, build, lint, test:unit (vitest run), gen:api
├── tsconfig.json                            # strict: true, noUnusedLocals, noUnusedParameters
├── vite.config.ts                           # React plugin + Vitest config + reserved VitePWA comment/stub
├── eslint.config.js                         # TS + React + eslint-plugin-i18next
├── playwright.config.ts                     # 4 projects (desktop, tablet, mobile, small), baseURL from BASE_URL ?? http://localhost:8080
├── index.html                               # <title>Taza</title>, viewport width=device-width, initial-scale=1
├── public/
│   └── taza-logo.jpg                        # Copied from assets/brand/taza-logo.jpg
├── src/
│   ├── main.tsx                             # Imports @fontsource/noto-sans-ethiopic (400, 700), AntD reset/styles, i18n
│   ├── index.css                            # Global font-family, min-width:0 safety, 14px base font
│   ├── App.tsx                              # ConfigProvider (#111111 / #FFFFFF), <Refine>, routes: / -> /login, /login, /_shell
│   ├── api/
│   │   ├── schema.d.ts                      # Generated via `npm run gen:api` (gitignored or committed snapshot)
│   │   └── client.ts                        # openapi-fetch createClient<paths>({ baseUrl: '' })
│   ├── providers/
│   │   ├── dataProvider.ts                  # Minimal Refine DataProvider skeleton using openapi-fetch
│   │   ├── i18n.ts                          # react-i18next init with en.json / am.json
│   │   ├── i18n.test.ts                     # VT-00-01 recursive key parity test
│   │   └── locales/
│   │       ├── en.json                      # { "app": { "title": "Taza", ... }, "nav": { ... } }
│   │       └── am.json                      # { "app": { "title": "ታዛ", ... }, "nav": { ... } }
│   ├── components/
│   │   ├── AppLayout.tsx                    # Responsive shell: Sider >= lg (nav-sider), Header + nav-menu-button + Drawer (nav-drawer) < lg
│   │   ├── ResponsiveList.tsx               # Reusable Table >= md / Card List < md primitive ready for P01+
│   │   └── MobileActionBar.tsx              # Sticky bottom bar primitive (< md) with reserved bottom padding
│   └── pages/
│       ├── login/index.tsx                  # Placeholder login page: img[data-testid="login-logo"], Typography.Title "Taza"
│       └── shell-test/index.tsx             # Route /_shell rendering AppLayout for E2E-00-05
└── e2e/
    ├── support/
    │   ├── helpers.ts                       # expectNoHorizontalScroll, expectTouchTarget, resetDb, expectProblem, openNav
    └── tests/
        └── p00-skeleton.spec.ts             # E2E-00-01..05 (@P00)
scripts/
└── verify-phase.ps1                         # -Phase PNN gate runner (phase unit, Vitest, phase E2E, then full regression)
docker-compose.yml                           # Local dev stack (postgres, minio, api, nginx)
docker-compose.test.yml                      # Test stack (api in Testing env, postgres, minio, nginx on :8080)
docs/decisions/versions.md                   # Updated with all pinned versions & date
```

---

## 4. Detailed Architecture & Implementation Guidance

### 4.1 `DomainError`, `Result<T>`, and `ProblemDetailsMapper` (`T00-04`, `UT-00-01..02`, `UT-00-05..06`)

- **`Result` & `Result<T>` (`Taza.Domain/Common/Result.cs`):**
  - `UT-00-01` invokes `Result.Failure(new DomainError("ORDER_INVALID_TRANSITION", "x"))` (non-generic factory).
  - `UT-00-02` invokes `Result.Success(5)` (generic inferred factory returning `Result<int>`).
  - Model `public class Result` with `public static Result Success()`, `public static Result Failure(DomainError error)`, `public static Result<T> Success<T>(T value)`, and `public static Result<T> Failure<T>(DomainError error)`, with `public sealed class Result<T> : Result` exposing `public T Value`.
- **`ProblemDetailsMapper` (`Taza.Api/Errors/ProblemDetailsMapper.cs`):**
  - Pure static mapper (easy to unit test in `UT-00-05` and `UT-00-06` without HTTP server):
    - `Map(DomainError error)`: maps `error.Code` to HTTP status per `docs/02-backend-guide.md` §7 (`VALIDATION_FAILED` / `*_REQUIRED` → `400`; `AUTH_INVALID_CREDENTIALS` / `AUTH_UNAUTHENTICATED` → `401`; `AUTH_FORBIDDEN` → `403`; `NOT_FOUND` → `404`; `AUTH_RATE_LIMITED` → `429`; conflict codes `ORDER_*`, `STOCK_*`, `PAYMENT_*`, `CONCURRENCY_CONFLICT` → `409`; default → `400`).
    - Sets `problem.Status = status`, `problem.Title = error.Code`, `problem.Detail = error.Message`, `problem.Extensions["code"] = error.Code`.
    - When `error.Errors is not null`, sets `problem.Extensions["errors"] = error.Errors` (or returns `HttpValidationProblemDetails` / `ProblemDetails` with `Extensions["errors"]` containing camelCase keys such as `"title"`).
    - Provide overload `Map(FluentValidation.Results.ValidationResult validationResult)` that converts property names to camelCase (`JsonNamingPolicy.CamelCase.ConvertName(failure.PropertyName)` -> `"Title"` becomes `"title"` for `UT-00-06`), sets `Status = 400`, `Extensions["code"] = "VALIDATION_FAILED"`, and `Extensions["errors"] = Dictionary<string, string[]>`.
- **Unhandled 404 & 500 responses (`E2E-00-04`):**
  - Configure `app.UseStatusCodePages(...)` for `/api` requests when `!response.HasStarted && response.StatusCode == 404`: write `ProblemDetails` with `Content-Type: application/problem+json`, `Status = 404`, `Extensions["code"] = "NOT_FOUND"`.
  - Wrap pipeline in `ExceptionHandlingMiddleware` so unhandled exceptions on `/api/*` emit `500 application/problem+json` with `code = "INTERNAL_ERROR"` (never stack traces in `Production`).

### 4.2 Health, Persistence, `TimeProvider`, and OpenAPI (`T00-02`, `T00-03`)

- **`HealthEndpoints` (`Taza.Api/Endpoints/HealthEndpoints.cs`):**
  - `GET /api/health` → `200 OK`: `{ status: "ok", version: AssemblyVersion }` (`HealthResponse(string Status, string Version)`).
  - `GET /api/health/ready` → checks `await db.Database.CanConnectAsync(ct)`; returns `200 OK` `{ status: "ready" }` or `503 Service Unavailable` `ProblemDetails` (`code = "SERVICE_UNAVAILABLE"`).
  - Both endpoints `.AllowAnonymous()`.
- **`TazaDbContext` & Snake-Case Migration (`T00-03`):**
  - `Taza.Infrastructure/DependencyInjection.cs` registers `AddDbContext<TazaDbContext>(opt => opt.UseNpgsql(connStr).UseSnakeCaseNamingConvention())`.
  - Generate the first empty migration (`InitialCreate`) in `Taza.Infrastructure/Persistence/Migrations/`.
  - On startup (`Program.cs`), apply pending migrations (`using var scope = app.Services.CreateScope(); await scope.ServiceProvider.GetRequiredService<TazaDbContext>().Database.MigrateAsync();`) with a small transient-connect retry loop (e.g., 5 attempts × 2s) so container boot ordering is resilient.
- **`TimeProvider`:**
  - Register `builder.Services.AddSingleton(TimeProvider.System);` in `Program.cs` (using `TryAddSingleton` so tests/P01 `Testing` overrides work cleanly).
- **OpenAPI (`/openapi/v1.json`) & `npm run gen:api`:**
  - `builder.Services.AddOpenApi();` and `app.MapOpenApi("/openapi/v1.json");`.
  - Add `"gen:api": "openapi-typescript ${OPENAPI_URL:-http://localhost:5000/openapi/v1.json} -o src/api/schema.d.ts"` (use cross-platform Node wrapper or PowerShell/bash-friendly script—better yet, in `package.json`, `"gen:api": "openapi-typescript http://localhost:8080/openapi/v1.json -o src/api/schema.d.ts"` or a small `scripts/gen-api.mjs` reading `process.env.OPENAPI_URL ?? 'http://localhost:8080/openapi/v1.json'` so it works identically on Windows PowerShell and Linux CI!).
  - Also verify paths in `/openapi/v1.json` already start with `/api/...` (`GET /api/health`), so `openapi-fetch` `createClient<paths>({ baseUrl: '' })` avoids double `/api/api/...`.

### 4.3 Testing-Only Endpoints (`T00-05`, `UT-00-03`, `UT-00-04`)

- `TestSupportEndpoints.cs` (`Taza.Api/Endpoints/TestSupportEndpoints.cs`):
  ```csharp
  public static IEndpointRouteBuilder MapTestSupportEndpoints(
      this IEndpointRouteBuilder endpoints,
      IHostEnvironment environment)
  {
      if (!environment.IsEnvironment("Testing"))
      {
          return endpoints;
      }

      var group = endpoints.MapGroup("/api/test")
          .ExcludeFromDescription()
          .AllowAnonymous();

      group.MapPost("/reset", () => Results.NoContent());
      return endpoints;
  }
  ```
- **Why this signature matters:** Passing `IHostEnvironment` explicitly allows `UT-00-03` and `UT-00-04` to construct a lightweight `WebApplication` or `IEndpointRouteBuilder` with a stub `IHostEnvironment` (`Production` vs `Testing`) and assert `endpoints.DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>()` directly in milliseconds with zero network or DB I/O.

### 4.4 Frontend Responsive Shell, Monochrome Theme & i18n (`T00-06`, `T00-07`)

- **Routes (`frontend/src/App.tsx`):**
  - `/` → `<Navigate to="/login" replace />`
  - `/login` → `<LoginPage />` showing `<img src="/taza-logo.jpg" data-testid="login-logo" alt={t('app.title')} />` and `<Typography.Title level={2}>{t('app.title')}</Typography.Title>` (`"Taza"`).
  - `/_shell` → `<AppLayout />` rendering `<Outlet />` with placeholder content (`data-testid="shell-content"`). (Note: keep `/_shell` active or test-only in `P00` so `E2E-00-05` continues passing in full regression during `P01`–`P13`!)
- **Responsive Navigation (`frontend/src/components/AppLayout.tsx`):**
  - Use a synchronous `useIsDesktop()` hook (`window.matchMedia('(min-width: 992px)')`, AntD `lg` breakpoint) rather than async-initialized `Grid.useBreakpoint()` so initial render never flashes `Sider` on `360×640` or `Drawer` on `1366×768`.
  - When `isDesktop === true` (`>= 992px`, `desktop` `1366×768`): render `<Layout.Sider data-testid="nav-sider" width={240}>` with `<Menu />`.
  - When `isDesktop === false` (`< 992px`, `tablet` `768×1024`, `mobile` `393×851`, `small` `360×640`): render `<Layout.Header>` with `<Button data-testid="nav-menu-button" size="large" style={{ minWidth: 44, minHeight: 44 }} icon={<MenuOutlined />} onClick={() => setOpen(true)} />` and `<Drawer data-testid="nav-drawer" placement="left" open={open} onClose={() => setOpen(false)}>`.
  - Wrap `Layout.Content` with `style={{ minWidth: 0 }}` (`overflow-wrap: anywhere`) so flex children never cause horizontal overflow at `360px`.
- **i18n (`frontend/src/providers/i18n.ts`, `locales/en.json`, `locales/am.json`):**
  - Include `app.title` (`"Taza"` in `en.json`, `"ታዛ"` in `am.json`), `login.subtitle`, `nav.home`, `nav.menu`.
  - Configure `eslint-plugin-i18next` (`"i18next/no-literal-string": "error"`) in `eslint.config.js` right in `P00` (ignoring `*.test.ts`, `e2e/**`, and technical attributes like `data-testid`) so literal strings never creep in.
- **Font & Branding:**
  - Import `@fontsource/noto-sans-ethiopic/400.css` and `700.css` in `main.tsx`.
  - Configure AntD `ConfigProvider` theme: `token: { colorPrimary: '#111111', colorBgBase: '#FFFFFF', fontFamily: "'Noto Sans Ethiopic', -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif", fontSize: 14 }`.

### 4.5 Docker Compose, Nginx & Playwright Harness (`T00-08`, `T00-09`)

- **`docker-compose.test.yml`:**
  - Services: `postgres` (`postgres:17-alpine`, `TZ=Africa/Addis_Ababa`, healthcheck `pg_isready`), `minio` (`minio/minio`, healthcheck `/minio/health/live`), `api` (`ASPNETCORE_ENVIRONMENT=Testing`, `TZ=Africa/Addis_Ababa`, depends on `postgres` healthy, healthcheck `curl -sf http://localhost:5000/api/health/ready`), `nginx` (ports `8080:80`, depends on `api` healthy).
  - Do **not** bind-mount source code in `docker-compose.test.yml`—build immutable test images so CI and local `verify-phase.ps1` behave identically from a clean clone.
- **`frontend/nginx.conf`:**
  - Proxy `/api/` and `/hubs/` and `/openapi/` to `http://api:5000` with `proxy_http_version 1.1` and WebSocket `Upgrade`/`Connection` headers on `/hubs/`.
  - Serve SPA static assets with `location / { try_files $uri $uri/ /index.html; }`.
- **`frontend/playwright.config.ts`:**
  - `baseURL: process.env.BASE_URL || 'http://localhost:8080'`
  - 4 projects:
    - `desktop`: `1366×768` (`Desktop Chrome`)
    - `tablet`: `768×1024` (`hasTouch: true`, `grepInvert: /@api|@desktop-only/`)
    - `mobile`: `393×851` (`hasTouch: true`, `isMobile: true`, `grepInvert: /@api|@desktop-only/`)
    - `small`: `360×640` (`hasTouch: true`, `isMobile: true`, `grepInvert: /@api|@desktop-only/`)
  - **Touch target & scroll helper gotcha:** In `E2E-00-05`, verify `expectTouchTarget(page.getByTestId('nav-menu-button'))` on `tablet`, `mobile`, `small`, and call `expectNoHorizontalScroll(page)` after opening the drawer too!

---

## 5. Known Pitfalls & Edge Cases to Guard Against in `P00`

| Pitfall | Failure Mode | Prevention in `P00` |
|---|---|---|
| **NuGet `11.0.x` auto-resolution on `.NET 10`** | `dotnet add package Npgsql.EntityFrameworkCore.PostgreSQL` pulls `11.0.0` (incompatible with `net10.0`). | Pin `--version 10.0.*` for all Microsoft/EF/Npgsql/Serilog packages and record exact pins in `docs/decisions/versions.md`. |
| **`.slnx` vs `.sln` default in .NET 10 SDK** | `dotnet new sln` creates `Taza.slnx`, breaking scripts/docs referencing `backend/Taza.sln`. | Run `dotnet new sln -n Taza --format sln`. |
| **`antd@6` / `react-router@8` peer clash** | Unpinned `npm install antd` installs AntD v6, breaking `@refinedev/antd` (`^5.23.0`). | Pin `antd@~5.29.3`, `@refinedev/core@^5.0.12`, `@refinedev/antd@^6.0.3`, `@refinedev/react-router@^2.0.4`, `react-router@^7.0.2`. |
| **ASP.NET 404 returns empty body instead of `application/problem+json`** | `E2E-00-04` (`GET /api/does-not-exist`) fails `expectProblem(res, 404, 'NOT_FOUND')`. | Add `UseStatusCodePages` for `/api/*` returning `ProblemDetails` (`code: "NOT_FOUND"`). |
| **PowerShell swallowing native non-zero exit codes** | `scripts/verify-phase.ps1` reports exit 0 even when `dotnet test` or `playwright test` fails. | Check `$LASTEXITCODE -ne 0` after every native command and `exit $LASTEXITCODE`. |
| **Google Fonts CDN blocked/slow in Docker CI** | Ethiopic glyphs render as fallback boxes (`□□□`) or timeout in CI. | Bundle `@fontsource/noto-sans-ethiopic` locally in Vite and install Linux font packages + TTFs in `Taza.Api/Dockerfile`. |
| **`Grid.useBreakpoint()` hydration/resize flicker** | `nav-sider` flashes or stays mounted on `tablet`/`mobile` first paint. | Use synchronous `window.matchMedia('(min-width: 992px)')` hook for Sider vs Header+Drawer switching. |

---

## 6. Validation Architecture

`P00` follows the 3-layer test strategy in [docs/04-test-strategy.md](../../../docs/04-test-strategy.md) and mandatory TDD loop in [docs/01-conventions-and-tdd.md](../../../docs/01-conventions-and-tdd.md): write each test first with `// UT-00-xx` / `// VT-00-xx` / `// E2E-00-xx` on line 1, observe failure, implement minimal code, verify green, and commit per task.

### 6.1 Backend Unit Tests (`[Trait("Phase", "P00")]`)

**`backend/tests/Taza.Domain.Tests/Common/ResultTests.cs`**
- `UT-00-01`: `Failure_WithCode_ExposesCodeAndIsNotSuccess` — `Result.Failure(new DomainError("ORDER_INVALID_TRANSITION", "x"))` -> `IsSuccess` false, `Error.Code == "ORDER_INVALID_TRANSITION"`.
- `UT-00-02`: `Success_WithValue_ExposesValue` — `Result.Success(5)` -> `IsSuccess` true, `Value == 5`.

**`backend/tests/Taza.Application.Tests/Endpoints/TestEndpointRegistrationTests.cs`**
- `UT-00-03`: `MapTestEndpoints_InProductionEnvironment_RegistersNothing` — `IHostEnvironment` = `Production` -> `MapTestSupportEndpoints` registers zero routes starting with `/api/test`.
- `UT-00-04`: `MapTestEndpoints_InTestingEnvironment_RegistersReset` — `IHostEnvironment` = `Testing` -> `POST /api/test/reset` route is registered.

**`backend/tests/Taza.Application.Tests/Errors/ProblemDetailsMapperTests.cs`**
- `UT-00-05`: `Map_DomainErrorWithConflictCode_Returns409WithCode` — `ORDER_INVALID_TRANSITION` -> `Status == 409`, `Extensions["code"] == "ORDER_INVALID_TRANSITION"`.
- `UT-00-06`: `Map_ValidationError_Returns400WithFieldErrors` — validation failure on `Title` -> `Status == 400`, `Extensions["code"] == "VALIDATION_FAILED"`, `errors["title"]` present.

### 6.2 Frontend Utility Tests (Vitest)

**`frontend/src/providers/i18n.test.ts`**
- `VT-00-01`: `en and am have identical key sets` — recursive sorted key arrays of `locales/en.json` and `locales/am.json` are deeply equal and non-empty (includes `app.title`).

### 6.3 E2E Tests Across 4 Viewports (`frontend/e2e/tests/p00-skeleton.spec.ts`)

Playwright projects: `desktop` (`1366×768`), `tablet` (`768×1024`), `mobile` (`393×851`), `small` (`360×640`).

| ID | Title | Tags | Key Assertions |
|---|---|---|---|
| `E2E-00-01` | `health endpoint reports ok` | `@P00 @api` | `GET /api/health` → `200`, `status === "ok"`, `version` non-empty |
| `E2E-00-02` | `readiness reports database connected` | `@P00 @api` | `GET /api/health/ready` → `200` |
| `E2E-00-03` | `root redirects to login page with logo` | `@P00` | `/` → URL ends `/login`, `login-logo` visible, heading `"Taza"`, `expectNoHorizontalScroll(page)` |
| `E2E-00-04` | `unknown api route returns problem details` | `@P00 @api` | `GET /api/does-not-exist` → `expectProblem(res, 404, 'NOT_FOUND')` |
| `E2E-00-05` | `layout shell uses drawer navigation below large screens` | `@P00` | `/_shell`: `desktop` shows `nav-sider`; `tablet`/`mobile`/`small` shows `nav-menu-button` (`>=44×44`), opens `nav-drawer`, `expectNoHorizontalScroll(page)` |

### 6.4 Automated Gate Verification Commands

```powershell
# 1. Backend build, formatting, and P00 unit tests (fast local loop < 10s)
dotnet build backend/Taza.sln
dotnet format backend/Taza.sln --verify-no-changes
dotnet test backend/Taza.sln --filter "Phase=P00"

# 2. Frontend typecheck, ESLint (i18next), and Vitest (fast local loop < 10s)
npm --prefix frontend run lint
npx --prefix frontend tsc --noEmit
npm --prefix frontend run test:unit

# 3. Docker test stack + 4-viewport Playwright P00 suite
docker compose -f docker-compose.test.yml up -d --build --wait
npx --prefix frontend playwright test --grep "@P00"

# 4. Full Phase Gate (runs P00 phase tests + full regression)
./scripts/verify-phase.ps1 -Phase P00
```

---

## 7. Recommended Plan Breakdown for `P00`

To keep waves clean and TDD-compliant:
- **Plan 01-01 (Wave 1 — Backend Walking Skeleton & TDD Core):** `T00-01`..`T00-05` — `backend/Taza.sln` (4 src + 2 test projects, `Directory.Build.props`, `.editorconfig`, `docs/decisions/versions.md`), `DomainError`/`Result<T>` (`UT-00-01..02`), `ProblemDetailsMapper` (`UT-00-05..06`), `TazaDbContext` + empty `InitialCreate` migration + `TimeProvider`, `HealthEndpoints`, `TestSupportEndpoints` (`UT-00-03..04`), `/openapi/v1.json`.
- **Plan 01-02 (Wave 2 — Frontend Shell, i18n, OpenAPI Client & Responsive Primitives):** `T00-06`, `T00-07` — Vite + React 18 + TypeScript strict + Refine 5 + `@refinedev/antd@6` + `antd@5.x`, `@fontsource/noto-sans-ethiopic`, `i18n` (`en.json`/`am.json`, `VT-00-01`, `eslint-plugin-i18next`), `npm run gen:api`, `/login` (`login-logo`, `"Taza"`), `/_shell` (`AppLayout` with `nav-sider`, `nav-menu-button`, `nav-drawer`), `ResponsiveList`, `MobileActionBar`.
- **Plan 01-03 (Wave 3 — Docker Compose, 4-Viewport Playwright Harness, Gate Script & CI):** `T00-08`..`T00-11` — `Taza.Api/Dockerfile` (`TZ=Africa/Addis_Ababa`, Linux fonts), `frontend/Dockerfile` + `nginx.conf`, `docker-compose.yml` + `docker-compose.test.yml`, `playwright.config.ts` (4 viewports + `@api` desktop-only filter), `e2e/support/helpers.ts`, `p00-skeleton.spec.ts` (`E2E-00-01..05`), `scripts/verify-phase.ps1`, `.github/workflows/ci.yml`.
