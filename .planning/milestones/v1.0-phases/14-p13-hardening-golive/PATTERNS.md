# Phase 14: P13 – Hardening and Go-Live - Pattern Map

**Mapped:** 2026-12-23
**Files analyzed:** 26 (backend import + security + tests, frontend PWA + nginx + E2E, infra + scripts + docs)
**Analogs found:** 24 / 26

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|---|---|---|---|---|
| `backend/src/Taza.Application/Features/Imports/ClientImportHandler.cs` | handler / service | file-I/O + CRUD | `backend/src/Taza.Application/Features/Clients/ClientHandlers.cs` | exact |
| `backend/src/Taza.Application/Features/Imports/OpeningStockImportHandler.cs` | handler / service | file-I/O + CRUD | `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` (`StockInHandler`) | exact |
| `backend/src/Taza.Infrastructure/Documents/ExcelImportReader.cs` (or `ClosedXML` parser) | utility / adapter | file-I/O / transform | `backend/src/Taza.Infrastructure/Documents/XlsxReportExporter.cs` | role-match (reverse direction) |
| `backend/src/Taza.Api/Endpoints/ImportEndpoints.cs` | endpoint | request-response (multipart) | `backend/src/Taza.Api/Endpoints/FilesEndpoints.cs` | exact |
| `backend/src/Taza.Api/Middleware/SecurityHeadersMiddleware.cs` | middleware | request-response | `backend/src/Taza.Api/Middleware/ExceptionHandlingMiddleware.cs` | exact |
| `backend/src/Taza.Api/Program.cs` (modified: middleware order, CORS, Hangfire dashboard) | config / host | request-response | `backend/src/Taza.Api/Program.cs` | exact (self) |
| `backend/src/Taza.Api/Auth/HangfireDashboardAuthFilter.cs` | auth filter | request-response | `backend/src/Taza.Api/Auth/AuthServiceCollectionExtensions.cs` | role-match |
| `backend/src/Taza.Application/DependencyInjection.cs` (modified) | config / DI | N/A | `backend/src/Taza.Application/DependencyInjection.cs` | exact (self) |
| `backend/src/Taza.Infrastructure/DependencyInjection.cs` (modified) | config / DI | N/A | `backend/src/Taza.Infrastructure/DependencyInjection.cs` | exact (self) |
| `backend/tests/Taza.Application.Tests/P13/ClientImportTests.cs` | test | unit | `backend/tests/Taza.Application.Tests/` (xUnit + Shouldly + `FakeTimeProvider`) | role-match |
| `backend/tests/Taza.Application.Tests/P13/OpeningStockImportTests.cs` | test | unit | `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` | role-match |
| `backend/tests/Taza.Application.Tests/P13/SecurityHeadersTests.cs` | test | unit | `backend/src/Taza.Api/Middleware/ExceptionHandlingMiddleware.cs` | role-match |
| `frontend/vite.config.ts` (modified: `vite-plugin-pwa`) | config | build | `frontend/vite.config.ts` | exact (self) |
| `frontend/index.html` (modified: manifest/theme-color/icons) | shell HTML | static | `frontend/index.html` | exact (self) |
| `frontend/public/` (PWA icons from `taza-mark.png` / `taza-logo.png`, offline shell) | static assets | static | `frontend/public/taza-mark.png` | exact (existing) |
| `frontend/nginx.conf` (modified: security headers, SW `Cache-Control`, `manifest.webmanifest` MIME) | config | proxy / static | `frontend/nginx.conf` | exact (self) |
| `frontend/src/App.tsx` (modified if adding offline/import routes) | router / shell | request-response | `frontend/src/App.tsx` | exact (self) |
| `frontend/src/components/AppLayout.tsx` (modified if adding nav item) | component | UI layout | `frontend/src/components/AppLayout.tsx` | exact (self) |
| `frontend/e2e/tests/acceptance.spec.ts` | E2E test | UI + API | `frontend/e2e/tests/p10-delivery.spec.ts` & `frontend/e2e/tests/p12-reports.spec.ts` | exact |
| `frontend/e2e/tests/p13-golive.spec.ts` | E2E test | UI + API + XLSX | `frontend/e2e/tests/p12-reports.spec.ts` (`ExcelJS` already in `devDependencies`) | exact |
| `docker-compose.prod.yml` | infra config | orchestration | `docker-compose.yml` & `docker-compose.test.yml` | exact |
| `docs/decisions/versions.md` (modified: `vite-plugin-pwa` if added) | docs | N/A | `docs/decisions/versions.md` | exact (self) |
| `docs/decisions/perf.md` | docs / report | N/A | None | no analog |
| `docs/runbooks/backup-restore.md` + backup script | ops docs / script | batch / file-I/O | `scripts/verify-phase.ps1` | role-match |
| `scripts/seed-perf-orders.ps1` (or C#/SQL script for 50k orders) | script | batch | `scripts/verify-phase.ps1` | role-match |
| `docs/manuals/` (AM + EN per-role manuals) | docs | static | None | no analog |

---

## Pattern Assignments

### 1. Client Import Handler & Phone Normalization (`ClientImportHandler.cs`)

**Analogs:**
- `backend/src/Taza.Application/Features/Clients/ClientHandlers.cs` (lines 19–70)
- `backend/src/Taza.Domain/Clients/Client.cs` (lines 41–140)
- `backend/src/Taza.Domain/Clients/PhoneNormalizer.cs` (lines 1–54)

**Reuse `PhoneNormalizer.Normalize` directly** (do not reimplement Ethiopian phone validation):
```csharp
// backend/src/Taza.Domain/Clients/PhoneNormalizer.cs:5-53
public static string? Normalize(string? phone)
// Accepts 10-digit 09xxxxxxxx / 07xxxxxxxx -> +2519xxxxxxxx / +2517xxxxxxxx
// Accepts 13-char +2519xxxxxxxx / +2517xxxxxxxx -> +251...
// Returns null otherwise.
public static bool IsValidEthiopian(string? phone) => Normalize(phone) is not null;
```

**Handler permission & transaction pattern** (`ClientHandlers.cs:19-69`):
```csharp
public sealed class CreateClientHandler(
    ICurrentUser currentUser,
    IClientRepository clients,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<ClientDto>> HandleAsync(
        CreateClientCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ClientsManage))
        {
            return Result.Failure<ClientDto>(ClientErrors.Forbidden);
        }
        // ... validate, create via Client.Create(...), persist inside unitOfWork.WithTransactionAsync
    }
}
```
Note for `P13 T13-02`: Import endpoints are **SM-only** (check `currentUser.Role == UserRole.SecondManager` or dedicated permission consistent with `PermissionMatrix`).

For **duplicate detection within the file** (`UT-13-02`): track a `Dictionary<string, List<int>>` mapping `normalizedPhone -> rowNumbers`, and emit row errors for **both** rows when count > 1. For **dry-run** (`UT-13-01`): return row errors and zero inserts without calling `unitOfWork.WithTransactionAsync` / `AddAsync`.

---

### 2. Opening Stock Import Handler (`OpeningStockImportHandler.cs`)

**Analog:** `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` (`StockInHandler`, lines 126–217)

**Core StockIn ledger posting pattern** (`StockHandlers.cs:172-198`):
```csharp
return await unitOfWork.WithTransactionAsync(async ct =>
{
    var itemLocation = await stock.LockOrCreateItemLocationAsync(item.Id, location.Id, ct);
    var posted = StockLedger.Post(
        itemLocation,
        new StockPostRequest(
            ItemCode: item.Code,
            LocationCode: location.Code,
            Type: StockMovementType.StockIn,
            Quantity: command.Quantity,
            At: now,
            UnitCost: command.UnitCost,
            Reference: command.Reference, // P13 T13-02: "OPENING"
            SupplierId: command.SupplierId,
            ApprovedBy: currentUser.UserId,
            MovementDate: movementDate));

    if (!posted.IsSuccess)
    {
        return Result.Failure<StockBalanceDto>(posted.Error!);
    }

    await stock.AddMovementAsync(posted.Value.Movement, ct);
    await StockAlertNotifier.PersistAlertAsync(posted.Value.Alert, location.Floor, now, notifications, ct);
    await materialAllocator.AutoCompleteShortageOrdersAsync(item, location, itemLocation, currentUser.UserId ?? Guid.Empty, now, ct);
    await unitOfWork.SaveChangesAsync(ct);
    // ...
}, cancellationToken);
```
Key details for `UT-13-03` & `UT-13-04`:
- Post `StockMovementType.StockIn` with `Reference: "OPENING"`.
- Validate all item codes and location codes **before** committing any row so unknown item code fails cleanly with a row-level error and zero partial writes (unless dry-run returns all row errors).
- Use `StockRepository.LockOrCreateItemLocationAsync` inside `unitOfWork.WithTransactionAsync` for row-locked concurrency.

---

### 3. ClosedXML Reading Pattern (`ExcelImportReader.cs`)

**Analog:** `backend/src/Taza.Infrastructure/Documents/XlsxReportExporter.cs` (lines 1–46)

`ClosedXML` `0.105.1` is already referenced in `Taza.Infrastructure` (see `docs/decisions/versions.md:12`). Note the Linux font rule already documented there: do not manually pin `SixLabors.Fonts` 3.x; wrap `AdjustToContents()` in try/catch if writing template files. When reading uploaded `.xlsx` streams:
- Use `using var workbook = new XLWorkbook(stream);`
- Always handle `FormatException` / `InvalidDataException` / empty worksheet gracefully and return `VALIDATION_FAILED`.
- Trim header names and cell string values; report 1-based Excel row numbers matching the spreadsheet rows (row 2 = first data row when row 1 is header).

---

### 4. Multipart Upload Endpoints (`ImportEndpoints.cs`)

**Analogs:**
- `backend/src/Taza.Api/Endpoints/FilesEndpoints.cs` (lines 12–58)
- `backend/src/Taza.Api/Endpoints/ClientsEndpoints.cs` (lines 11–45)
- `backend/src/Taza.Api/Endpoints/StockEndpoints.cs` (lines 9–92)

**Multipart upload pattern** (`FilesEndpoints.cs:17-58`):
```csharp
group.MapPost("", UploadAsync)
    .DisableAntiforgery()
    .WithMetadata(new RequestSizeLimitAttribute(MaxMultipartBytes))
    .WithName("UploadFile")
    .Produces<FileDto>(StatusCodes.Status201Created)
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status403Forbidden);

private static async Task<IResult> UploadAsync(
    IFormFile? file,
    UploadFileHandler handler,
    CancellationToken cancellationToken)
{
    if (file is null)
    {
        return ProblemDetailsMapper.ToResult(ValidationErrors.For("file", "File is required."));
    }

    await using var stream = file.OpenReadStream();
    // ...
    return result.IsSuccess
        ? Results.Ok(result.Value) // or Created
        : ProblemDetailsMapper.ToResult(result.Error!);
}
```
Use a smaller `RequestSizeLimitAttribute` for `.xlsx` imports (e.g., 10 MB) and validate `?dryRun=true` query parameter plus file extension/content-type.

---

### 5. Security Headers Middleware & `Program.cs` Pipeline Order

**Analogs:**
- `backend/src/Taza.Api/Middleware/ExceptionHandlingMiddleware.cs` (lines 6–37)
- `backend/src/Taza.Api/Program.cs` (lines 100–226)
- `backend/src/Taza.Api/Endpoints/AuthEndpoints.cs` (lines 33–54) — **login rate limiting is ALREADY implemented** (`ILoginRateLimiter`, returns `AUTH_RATE_LIMITED` -> HTTP 429 with `Retry-After` header via `ProblemDetailsMapper.cs:71`).

**Current `Program.cs` middleware order** (lines 102–226):
1. `app.UseMiddleware<ExceptionHandlingMiddleware>();` (line 102)
2. `app.UseStatusCodePages(...)` (lines 104–132)
3. DB migrations & seed on startup (lines 134–174)
4. `app.UseAuthentication();` (line 176)
5. `app.UseAuthorization();` (line 177)
6. Endpoint mappings (lines 179–200)
7. Hangfire recurring jobs registration (lines 202–224)

**Recommended additions in `Program.cs` for P13 T13-04 & T13-07:**
- **HSTS / HTTPS redirection**: Only when `!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing")` (behind reverse proxy, configure `ForwardedHeaders` or terminate TLS at nginx and emit HSTS from nginx + API).
- **SecurityHeadersMiddleware**: Register right after `ExceptionHandlingMiddleware` (before `UseStatusCodePages` and `UseAuthentication`) so 4xx/5xx API responses also carry `X-Content-Type-Options: nosniff`, `Content-Security-Policy` (`frame-ancestors 'none'`), `Referrer-Policy`, etc.
- **CORS**: No CORS middleware is currently registered (same-origin via nginx proxy). Add `builder.Services.AddCors(...)` locked to configured `Cors:AllowedOrigins` (never `AllowAnyOrigin()`), and call `app.UseCors()` **after** `UseRouting` / before `UseAuthentication` and `UseAuthorization`.
- **Hangfire Dashboard**: Currently NOT mapped (`UseHangfireDashboard` is absent). Mount `/hangfire` only when Hangfire is enabled, protected by a custom `IDashboardAuthorizationFilter` requiring authenticated `SecondManager` (note: Hangfire dashboard requests in browser do not automatically attach Bearer tokens from SPA memory; either check the refresh cookie / dedicated admin auth or restrict to internal network + basic/cookie auth).

---

### 6. Frontend PWA (`vite-plugin-pwa`) + `nginx.conf` Interaction

**Current state:**
- `frontend/vite.config.ts` (line 6): already contains comment `// P13: app-shell-only PWA with NetworkOnly for /api/* and /hubs/*.`
- `frontend/package.json` (line 51): **uses `"vite": "^8.4.2"` and `"@vitejs/plugin-react": "^6.3.1"`**. Verify `vite-plugin-pwa` peer dependency compatibility with Vite 8 before installing (may need `--legacy-peer-deps` or a compatible release; record exact pinned version in `docs/decisions/versions.md`).
- `frontend/index.html` (lines 1–12): bare HTML with `<title>Taza</title>`, no manifest link or theme-color meta tag yet.
- `frontend/public/`: already contains `taza-logo.png` (23.8 KB), `taza-logo-white.png` (14.6 KB), `taza-mark.png` (8.5 KB), `taza-mark-white.png` (5.2 KB). Generate `pwa-192x192.png`, `pwa-512x512.png`, and maskable icon from `taza-mark.png`.

**Critical `frontend/nginx.conf` interactions (current file lines 1–39):**
1. **Service Worker (`sw.js`) caching**: `sw.js` and `workbox-*.js` MUST be served with `Cache-Control: no-cache, no-store, must-revalidate` so clients always pick up new deployments instead of pinning a stale SW.
2. **Manifest MIME type**: Add explicit `types { application/manifest+json webmanifest; }` (nginx 1.27 alpine does not always map `.webmanifest` correctly without it) and `location = /manifest.webmanifest { add_header Cache-Control "no-cache"; }`.
3. **SW scope**: Serving `/sw.js` from root gives scope `/` covering all SPA routes. Do **not** intercept `/api/`, `/hubs/`, or `/openapi/` in the service worker; configure Workbox `navigateFallbackDenylist: [/^\/api\//, /^\/hubs\//, /^\/openapi\//]` and `runtimeCaching` with `handler: 'NetworkOnly'` for `/api/*` and `/hubs/*` so price data is **never** cached offline.
4. **Security headers in nginx (`E2E-13-18`)**: Add `X-Content-Type-Options "nosniff" always`, `Content-Security-Policy "default-src 'self'; ...; frame-ancestors 'none';" always`, `Referrer-Policy "strict-origin-when-cross-origin" always`, and `Strict-Transport-Security` in the TLS/prod server block. Note nginx quirk: an `add_header` inside a `location` block **overrides** all parent `server`-level `add_header` directives unless repeated or placed in an included snippet.

---

### 7. Frontend Shell & E2E Patterns

**App shell & routing:**
- `frontend/src/App.tsx`: `resources` array (lines 36–50), route guards `RequireSession`, `RequireResource`, `RequirePermission` (lines 61–81).
- `frontend/src/components/AppLayout.tsx`: `navigation` array (lines 13–27) drives both desktop `Layout.Sider` and mobile `Drawer`; links use `data-testid={'nav-item-' + resource}`.

**E2E helpers & specs:**
- `frontend/e2e/support/helpers.ts`: `expectNoHorizontalScroll(page)`, `expectTouchTarget(locator)`, `resetDb(request)`, `seed(request, scenario)`, `expectProblem(response, status, code)`, `openNav(page)`.
- `frontend/e2e/tests/p12-reports.spec.ts` (lines 1–58): shows `ExcelJS` import (already pinned at `4.4.0` in `frontend/package.json:47`), `setClock`, `getServerToday`, `addDays`, `apiAs`, `loginAs`, and `resetDb` in `beforeEach`.
- `frontend/e2e/tests/p10-delivery.spec.ts` (lines 1–100): shows multi-role workflow helpers (`TINY_PNG` upload buffer, `getOrder`, `getBilling`, `expectProblem`, `logout`).
- Tagging convention: `@P13`, `@acceptance`, `@api`, `@floor` (matched by `scripts/verify-phase.ps1:28`: `--grep "@$Phase\b"`).

---

### 8. Docker Compose & Scripts

**Analogs:**
- `docker-compose.yml` (dev): `postgres:17-alpine`, custom `infra/minio` build, `api` (`backend/src/Taza.Api/Dockerfile`), `nginx` (`frontend/Dockerfile`) with `127.0.0.1:8080:80` and healthchecks (`pg_isready`, `/minio/health/live`, `/api/health/ready`).
- `docker-compose.test.yml` (test): same services using `tmpfs` for Postgres/MinIO and `ASPNETCORE_ENVIRONMENT: Testing`.
- `scripts/verify-phase.ps1`: PowerShell verification gate running `dotnet build`, `dotnet format --verify-no-changes`, `dotnet test --filter Phase=$Phase`, `npm run lint`, `npm run typecheck`, `npm run test:unit`, `docker compose -f docker-compose.test.yml up -d --build --wait`, Playwright `--grep "@$Phase\b"`, then full backend & E2E suites.

---

## Shared Patterns

### Error Handling & Problem Details
**Source:** `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` (lines 8–80)
**Apply to:** All new endpoints (`ImportEndpoints.cs`), middleware (`SecurityHeadersMiddleware.cs`), and handlers.
- Always return `application/problem+json` via `ProblemDetailsMapper.ToResult(error)`.
- Status code mapping: `VALIDATION_FAILED` -> `400`, `AUTH_UNAUTHENTICATED` -> `401`, `AUTH_FORBIDDEN` -> `403`, `NOT_FOUND` -> `404`, `CONCURRENCY_CONFLICT` / `STOCK_*` -> `409`, `AUTH_RATE_LIMITED` -> `429`, `SERVICE_UNAVAILABLE` -> `503`.

### Handler DI Registration
**Source:** `backend/src/Taza.Application/DependencyInjection.cs` (lines 25–129)
**Apply to:** Every new handler (`ClientImportHandler`, `OpeningStockImportHandler`, etc.) must be explicitly registered with `services.AddScoped<...>()` (no MediatR).

### Deterministic Time & IDs
**Source:** `GEMINI.md` constraints & `ClientHandlers.cs`
- Inject `TimeProvider` (never `DateTime.Now` / `DateTime.UtcNow`).
- Use `Guid.CreateVersion7()` for new entity IDs.

---

## No Analog Found

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `docs/decisions/perf.md` | docs / report | N/A | First performance benchmark report |
| `docs/manuals/` | docs | static | First end-user role manuals (AM + EN) |
| `docs/runbooks/backup-restore.md` | ops runbook | N/A | First backup/restore runbook |

## Metadata

**Analog search scope:** `graphify-out/graph.json`, `backend/src/Taza.Api/`, `backend/src/Taza.Application/`, `backend/src/Taza.Domain/`, `backend/src/Taza.Infrastructure/`, `frontend/`, `docs/`, `scripts/`, root compose files
**Files scanned:** 20 source/config files read directly after graphify lookup
**Pattern extraction date:** 2026-12-23
