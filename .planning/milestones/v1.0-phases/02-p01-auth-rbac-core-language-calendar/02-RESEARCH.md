# Phase 2 (`P01`): Auth, RBAC Core, Language & Calendar — Research

**Researched:** 2026-12-10
**Phase Spec:** [docs/phases/P01-auth-roles-i18n.md](../../../docs/phases/P01-auth-roles-i18n.md)
**Requirement IDs:** `AUTH-01`, `AUTH-02`, `AUTH-03`, `AUTH-04`, `AUTH-05`, `I18N-01`
**Prerequisite Phase:** `P00 - Walking Skeleton` (Note: `backend/` and `frontend/` do not exist on disk yet; `P01` plans build on the exact solution layout, error pipeline, Docker/Nginx setup, i18n scaffold, and Playwright 4-viewport harness established in `P00`.)

---

## 1. Executive Summary: What You Need to Know to Plan `P01` Well

`P01` establishes the security, RBAC, serialization, localization, and dual-calendar foundation used by all subsequent vertical slices (`P02`–`P13`). Five architectural details require explicit planning so later phases never retrofit core infrastructure:

1. **Belt-and-suspenders RBAC + `OrderStateMachine` consistency target:** `Taza.Domain/Users/Role.cs` defines the 9 roles, `Taza.Application/Common/Auth/PermissionMatrix.cs` is the single source of truth derived from SRS §3, `Taza.Api/Auth/` registers one ASP.NET authorization policy per permission string, and handlers inject `ICurrentUser` (`Taza.Application/Common/Auth/ICurrentUser.cs`). To give the `OrderStateMachine`–`PermissionMatrix` consistency test an unambiguous target in `P01` without implementing `P03` order CRUD early, `Taza.Domain/Orders/OrderStateMachine.cs` should define the static `OrderTransitionMetadata` / `AllowedRoles` table (or `OrderAction` ↔ `Role[]` declarations) so `Taza.Application.Tests` can prove alignment immediately in `P01`.
2. **Instant revocation via `UserAuthSnapshot` + `JwtBearerEvents.OnTokenValidated`:** Access tokens (`15m`) carry minimal claims (`sub`, `jti`, `security_stamp`). On every request, `JwtBearerEvents.OnTokenValidated` loads a cached `UserAuthSnapshot` (`IsActive`, `Role`, `Floor`, `SecurityStamp`, `Language`, `CalendarPref`), rejects inactive or stamp-mismatched tokens with `401 AUTH_UNAUTHENTICATED`, and populates `ICurrentUser`. User mutations (`Deactivate`, `Update`, `ResetPassword`) rotate `SecurityStamp`, revoke all active `RefreshToken` rows in PostgreSQL, and evict the snapshot cache immediately after commit.
3. **Zero-leak `[PriceField]` serialization + `.NET 10` `IOpenApiSchemaTransformer`:** `PriceFieldJsonTypeInfoModifier` uses `DefaultJsonTypeInfoResolver` to attach a `prop.ShouldSerialize` delegate that resolves `ICurrentUser` **per serialization call** (never captured at `JsonTypeInfo` build time) and **fails closed** (`false`) when `HttpContext` or `ICurrentUser` is absent (protecting SignalR/Hangfire in `P11`). `PriceFieldOpenApiSchemaTransformer` removes `[PriceField]` camelCase property names from `OpenApiSchema.Required` in `/openapi/v1.json` so `npm run gen:api` generates optional (`?:`) TypeScript fields.
4. **Username-scoped failed-login rate limiting (`429`) + `ProblemDetails` auth responses:** ASP.NET Core's middleware `UseRateLimiter` runs before body parsing and cannot distinguish failed vs. successful logins. Implement an explicit `ILoginRateLimiter` backed by `TimeProvider` + `IMemoryCache` (5 failed attempts per normalized username per 15 min → `429 AUTH_RATE_LIMITED` `ProblemDetails` + `Retry-After` header), cleared on `/api/test/reset`. Also register an `IAuthorizationMiddlewareResultHandler` + `JwtBearerEvents` handlers so `401` and `403` responses always emit RFC 7807 `ProblemDetails` with `code = "AUTH_UNAUTHENTICATED"` / `"AUTH_FORBIDDEN"` (satisfying `E2E-01-06` and `E2E-01-07`).
5. **Exact Ethiopian calendar math (`Pagume 5/6`) + server-time `<DualDate>`:** Both C# (`Taza.Domain/Common/EthiopianCalendar.cs`) and TS (`frontend/src/lib/ethiopianCalendar.ts`) use the identical `1723856` JDN epoch formula (`ethYear % 4 == 3` leap years: `2015`, `2019`, `2023`), verified across all `2020-01-01`..`2030-12-31` dates. Crucially, `dashboard-today` (`E2E-01-12`) must read the server's `Africa/Addis_Ababa` (`EAT`) date from the API (`TimeProvider`), **not** browser `new Date()`, so `POST /api/test/clock` works in E2E tests.

---

## 2. Exact File Layout & Layer Ownership (`P01`)

Building on the `P00` solution (`backend/Taza.sln` and `frontend/`):

```text
backend/
├── src/
│   ├── Taza.Domain/
│   │   ├── Common/
│   │   │   ├── EthiopianCalendar.cs          # EthDate(Year, Month, Day), FromGregorian, ToGregorian, IsLeapYear
│   │   │   └── TimeProviderExtensions.cs     # GetAddisAbabaToday(this TimeProvider) ("Africa/Addis_Ababa")
│   │   ├── Users/
│   │   │   ├── Role.cs                       # Exact 9-value enum from docs/02-backend-guide.md §2
│   │   │   └── FloorRules.cs                 # Default/valid floors (1 = office, 2 = printing, 6 = garment)
│   │   └── Orders/
│   │       └── OrderStateMachine.cs          # Static transition role metadata table (Target for PermissionMatrix consistency test; Order entity/Apply comes in P03)
│   ├── Taza.Application/
│   │   ├── Common/
│   │   │   ├── Auth/
│   │   │   │   ├── Permissions.cs            # Constant strings (e.g. "orders.authorize-production", "prices.view", "users.manage")
│   │   │   │   ├── PermissionMatrix.cs       # Static IReadOnlyDictionary<Role, IReadOnlySet<string>> (SRS §3)
│   │   │   │   ├── ICurrentUser.cs           # UserId, UserName, Role, Floor, IsAuthenticated, HasPermission()
│   │   │   │   ├── PriceFieldAttribute.cs    # [AttributeUsage(AttributeTargets.Property)]
│   │   │   │   ├── IUserAuthSnapshotStore.cs # GetAsync(userId), InvalidateAsync(userId)
│   │   │   │   ├── ILoginRateLimiter.cs      # IsLimited(userName), RecordFailure(userName), Reset(userName), ClearAll()
│   │   │   │   ├── ITokenService.cs          # IssueAccessToken, GenerateRefreshToken, HashRefreshToken
│   │   │   │   └── IUserRepository.cs / IRefreshTokenRepository.cs
│   │   │   └── Models/
│   │   │       └── PagedResult.cs            # PagedResult<T>(IReadOnlyList<T> Items, int Total)
│   │   └── Features/
│   │       ├── Auth/                         # LoginCommand/Handler/Validator, RefreshCommand/Handler, LogoutCommand/Handler, AuthDto
│   │       ├── Users/                        # ListUsersQuery, CreateUserCommand, UpdateUserCommand, DeactivateUserCommand, ResetPasswordCommand + Validators
│   │       └── Profile/                      # GetMeQuery, UpdateMeCommand/Handler/Validator (language, calendarPref)
│   ├── Taza.Infrastructure/
│   │   ├── Auth/
│   │   │   ├── TazaUser.cs                   # IdentityUser<Guid> + Name, Role, Floor, Language, CalendarPref, IsActive, SecurityStamp
│   │   │   ├── RefreshToken.cs               # Id, UserId, TokenHash, ExpiresAt, RememberDevice, RevokedAt, CreatedAt
│   │   │   ├── JwtOptions.cs                 # Issuer, Audience, SigningKey, AccessMinutes=15, RefreshHours=12, RememberDays=30
│   │   │   ├── JwtTokenService.cs
│   │   │   ├── UserAuthSnapshotStore.cs      # IMemoryCache + DbContext fallback
│   │   │   ├── LoginRateLimiter.cs           # TimeProvider + IMemoryCache per-username sliding/fixed 15m counter
│   │   │   └── IdentitySeedService.cs        # Seeds 9 test users (Password: Test@12345 in Testing) + STORE_2F/STORE_6F prep if needed
│   │   └── Persistence/
│   │       ├── TazaDbContext.cs              # IdentityDbContext<TazaUser, IdentityRole<Guid>, Guid> + RefreshTokens + snake_case
│   │       └── Migrations/                   # P01_AuthAndUsers migration
│   └── Taza.Api/
│       ├── Auth/
│       │   ├── AuthServiceCollectionExtensions.cs # Registers Identity, JWT Bearer, OnTokenValidated snapshot check, Policy per PermissionMatrix, AuthorizationMiddlewareResultHandler
│       │   ├── CurrentUserHttpAdapter.cs     # Reads validated ClaimsPrincipal/UserAuthSnapshot from HttpContext.Items
│       │   └── CookieHelper.cs               # Sets/clears httpOnly refresh cookie (Secure = Request.IsHttps unless forced)
│       ├── Serialization/
│       │   ├── PriceFieldJsonTypeInfoModifier.cs # DefaultJsonTypeInfoResolver modifier (per-call ShouldSerialize, fail-closed)
│       │   └── PriceFieldOpenApiSchemaTransformer.cs # .NET 10 IOpenApiSchemaTransformer removing [PriceField] from schema.Required
│       └── Endpoints/
│           ├── AuthEndpoints.cs              # POST /api/auth/login, /refresh, /logout
│           ├── UsersEndpoints.cs             # GET/POST/PATCH /api/users, POST /api/users/{id}/reset-password, /deactivate
│           ├── ProfileEndpoints.cs           # GET /api/me, PATCH /api/me (includes serverTodayEat)
│           └── TestSupportEndpoints.cs       # Extend P00 POST /api/test/reset to truncate/re-seed 9 users + clear rate limiter & snapshot cache; add POST /api/test/clock
└── tests/
    ├── Taza.Domain.Tests/
    │   └── Common/EthiopianCalendarTests.cs  # UT-01-07..13
    └── Taza.Application.Tests/
        ├── Common/Auth/
        │   ├── PermissionMatrixTests.cs      # UT-01-01..06
        │   ├── OrderStateMachineConsistencyTests.cs # Role consistency against PermissionMatrix
        │   └── PriceFieldSerializationTests.cs      # Fail-closed & multi-role STJ non-caching proof
        └── Features/Auth/
            └── LoginHandlerTests.cs          # UT-01-14..16 (+ rate-limiter tests)

frontend/
├── src/
│   ├── api/                                  # Regenerated via npm run gen:api after P01 endpoints
│   ├── lib/
│   │   ├── ethiopianCalendar.ts              # Pure TS conversion + Amharic/English month names
│   │   └── ethiopianCalendar.test.ts         # VT-01-01, VT-01-02 (+ 2020-2030 round-trip)
│   ├── providers/
│   │   ├── authProvider.ts                   # Memory accessToken + httpOnly refresh bootstrap on reload
│   │   ├── accessControl.ts                  # can({ resource, action }) from permissions[]
│   │   ├── dataProvider.ts                   # Attaches Bearer token, handles 401 refresh-retry & ProblemDetails.code
│   │   ├── i18n.ts                           # en.json / am.json + persisted language switch
│   │   ├── i18n.test.ts                      # VT-01-03 (key parity)
│   │   └── locales/{en,am}.json              # All P01 labels, roles, errors.<CODE>
│   ├── components/
│   │   ├── DualDate.tsx                      # Primary calendar per user pref + secondary muted text
│   │   ├── Money.tsx                         # Renders nothing if undefined (prepares contract for P03)
│   │   └── AppHeader.tsx / AppLayout.tsx     # lang-switch, user-menu, logout, nav-item-<resource>
│   └── pages/
│       ├── login/index.tsx                   # login-username, login-password, login-remember, login-submit, login-error, lang-switch
│       ├── dashboard/index.tsx               # Role placeholder + dashboard-today (<DualDate value={serverToday} />)
│       ├── users/                            # ResponsiveList (table >= md, user-card < md), create/edit Drawer, deactivate, reset password
│       ├── profile/index.tsx                 # Language + calendarPref switcher (PATCH /api/me)
│       └── floor/index.tsx                   # Minimal role-gated placeholder route so nav-item-floor works for E2E-01-04
└── e2e/
    ├── support/                              # auth.ts (loginAs, apiAs), clock.ts (setClock)
    └── tests/p01-auth.spec.ts                # E2E-01-01..13
```

---

## 3. Core Architecture & Implementation Mechanics

### 3.1 Roles, `PermissionMatrix`, and `OrderStateMachine` Consistency (`AUTH-02`)

1. **`Role` enum (`Taza.Domain/Users/Role.cs`):**
   Exact values matching `docs/02-backend-guide.md` §2 (`JsonStringEnumConverter(JsonNamingPolicy.CamelCase)` serializes them as `"firstManager"`, `"secondManager"`, `"designer"`, `"accountant"`, `"printLead"`, `"printOperator"`, `"garmentLead"`, `"garmentOperator"`, `"systemAdmin"`):
   ```csharp
   public enum Role
   {
       FirstManager,
       SecondManager,
       Designer,
       Accountant,
       PrintLead,
       PrintOperator,
       GarmentLead,
       GarmentOperator,
       SystemAdmin
   }
   ```
2. **`Permissions` constants & `PermissionMatrix` (`Taza.Application/Common/Auth/`):**
   Exact constant naming aligned across `docs/02-backend-guide.md` §4, `docs/phases/P01-auth-roles-i18n.md`, and SRS §3 (`build_srs.js` lines 210–230):

   | Constant | String Value | Allowed Roles (SRS §3) |
   |---|---|---|
   | `ClientsView` | `"clients.view"` | `FirstManager`, `SecondManager`, `Accountant` |
   | `ClientsManage` | `"clients.manage"` | `FirstManager`, `SecondManager`, `Accountant` |
   | `ItemsView` | `"items.view"` | `FirstManager`, `SecondManager`, `Accountant`, `PrintLead`, `GarmentLead` |
   | `ItemsManage` | `"items.manage"` | `SecondManager` |
   | `SuppliersManage` | `"suppliers.manage"` | `SecondManager` |
   | `OrdersView` | `"orders.view"` | `FirstManager`, `SecondManager`, `Designer`, `Accountant` |
   | `OrdersCreate` | `"orders.create"` | `FirstManager`, `SecondManager` |
   | `OrdersStartDesign` | `"orders.start-design"` | `SecondManager` |
   | `OrdersDefineMaterials` | `"orders.define-materials"` | `SecondManager` |
   | `OrdersReceiveClientMaterial` | `"orders.receive-client-material"` | `FirstManager`, `SecondManager`, `PrintLead`, `GarmentLead` |
   | `OrdersUploadProof` | `"orders.upload-proof"` | `SecondManager`, `Designer` |
   | `OrdersLogDecision` | `"orders.log-decision"` | `FirstManager`, `SecondManager` |
   | `OrdersSkipSample` | `"orders.skip-sample"` | `SecondManager` |
   | `OrdersAuthorizeProduction` | `"orders.authorize-production"` | `SecondManager` |
   | `OrdersDeliver` | `"orders.deliver"` | `FirstManager`, `SecondManager` |
   | `OrdersClose` | `"orders.close"` | `SecondManager` |
   | `OrdersHold` | `"orders.hold"` | `FirstManager`, `SecondManager` |
   | `OrdersCancel` | `"orders.cancel"` | `SecondManager` |
   | `TicketsViewOwn` | `"tickets.view-own"` | `SecondManager`, `PrintLead`, `PrintOperator`, `GarmentLead`, `GarmentOperator` |
   | `TicketsAssign` | `"tickets.assign"` | `SecondManager`, `PrintLead`, `GarmentLead` |
   | `TicketsUpdateOwn` | `"tickets.update-own"` | `SecondManager`, `PrintLead`, `PrintOperator`, `GarmentLead`, `GarmentOperator` |
   | `TicketsReportOutput` | `"tickets.report-output"` | `SecondManager`, `PrintLead`, `PrintOperator`, `GarmentLead`, `GarmentOperator` |
   | `TicketsComplete` | `"tickets.complete"` | `SecondManager`, `PrintLead`, `GarmentLead` |
   | `StockView` | `"stock.view"` | `FirstManager`, `SecondManager`, `PrintLead`, `GarmentLead` |
   | `StockManageOwn` | `"stock.manage-own"` | `SecondManager`, `PrintLead`, `GarmentLead` |
   | `StockRequestDamage` | `"stock.request-damage"` | `SecondManager`, `PrintLead`, `GarmentLead` |
   | `StockApproveDamage` | `"stock.approve-damage"` | `SecondManager` |
   | `StockCount` | `"stock.count"` | `SecondManager` |
   | `InvoicesCreate` | `"invoices.create"` | `SecondManager`, `Accountant` |
   | `PaymentsRecord` | `"payments.record"` | `SecondManager`, `Accountant` |
   | `PaymentsReverse` | `"payments.reverse"` | `SecondManager`, `Accountant` |
   | `OrdersAuthorizeCredit` | `"orders.authorize-credit"` | `SecondManager` |
   | `PricesView` | `"prices.view"` | `FirstManager`, `SecondManager`, `Accountant` |
   | `ReportsOperational` | `"reports.operational"` | `FirstManager`, `SecondManager` |
   | `ReportsFinance` | `"reports.finance"` | `FirstManager`, `SecondManager`, `Accountant` |
   | `ReportsStockOwn` | `"reports.stock-own"` | `FirstManager`, `SecondManager`, `PrintLead`, `GarmentLead` |
   | `AuditView` | `"audit.view"` | `SecondManager` |
   | `UsersManage` | `"users.manage"` | `SecondManager`, `SystemAdmin` |

   - **Key checks verified against `UT-01-01..06`:**
     - `SecondManager` has `orders.authorize-production`; `FirstManager` lacks it (`UT-01-01`, `UT-01-02`).
     - `Designer`, `PrintLead`, `PrintOperator`, `GarmentLead`, `GarmentOperator` (and `SystemAdmin`) lack `prices.view` (`UT-01-03`).
     - `Accountant` has `payments.record` and `prices.view` (`UT-01-04`).
     - Exactly `{SecondManager, SystemAdmin}` have `users.manage` (`UT-01-05`).
     - Every role has >= 1 permission (`UT-01-06`).
3. **`OrderStateMachine`–`PermissionMatrix` consistency target (`P01`):**
   - Create `Taza.Domain/Orders/OrderStateMachine.cs` containing the static `OrderActionRoleRequirement` / `Transitions` declaration table (mapping each SRS §4.2 action suffix like `"create"`, `"hold"`, `"resume"`, `"cancel"`, `"start-design"`, `"upload-proof"`, `"mark-proof-shared"`, `"log-design-decision"`, `"skip-sample"`, `"mark-sample-ready"`, `"mark-sample-presented"`, `"log-sample-decision"`, `"authorize-mass-production"`, `"report-production-complete"`, `"record-delivery"`, `"close-order"` to its `AllowedRoles` array from `docs/02-backend-guide.md` §5, leaving `Order` entity, `Apply()`, and `OrderStatusHistory` for `P03`!).
   - In `Taza.Application.Tests`, `OrderStateMachineConsistencyTests` maps each non-system action suffix to its `Permissions.*` string and asserts `OrderStateMachine.Transitions[action].AllowedRoles` **equals** `PermissionMatrix.RolesWith(permission)` — preventing any drift between `Domain` and `Application` from `P01` onward.

### 3.2 Identity, JWT, `UserAuthSnapshot`, and Rate Limiting (`AUTH-01`, `AUTH-03`)

1. **Identity + Custom Fields (`TazaUser`):**
   - `TazaUser : IdentityUser<Guid>` with UUID v7 `Id = Guid.CreateVersion7()`.
   - Properties: `Name` (string), `Phone` (string?), `Role` (`Role` enum stored as string or int), `Floor` (int: `1`, `2`, `6`), `Language` (`"am"` | `"en"`, default `"en"`), `CalendarPref` (`"ethiopian"` | `"gregorian"`, default `"ethiopian"`), `IsActive` (`bool`, default `true`), `TelegramChatId` (`long?` nullable for `P11`).
   - Password policy: ASP.NET Core Identity default (`PBKDF2-HMAC-SHA512`) supports `"Test@12345"` and admin-created passwords (minimum length 8, require digit/letter; don't block simple valid passwords unnecessarily in `Users/Create` unless validated cleanly).
   - **Login accepts username (or phone if matched, per SRS `FR-USR-01`):** normalize lookup via `UserName` (case-insensitive via `NormalizedUserName`), and check `IsActive` **after** or alongside password verification so deactivated users always receive `401 AUTH_INVALID_CREDENTIALS` (`UT-01-15`, `E2E-01-10`) without leaking account existence.
2. **JWT + Refresh Token Lifecycle (`T01-01`):**
   - Access token lifetime: **15 minutes** (driven by `TimeProvider`!). Claims: `sub` (`UserId`), `unique_name` (`UserName`), `jti`, `security_stamp` (`user.SecurityStamp`). Keep claims minimal—do **not** trust `role`/`floor` from JWT payload directly in handlers.
   - Refresh token: 32-byte `RandomNumberGenerator` opaque token; **SHA-256 hash** stored in `refresh_tokens` table with `ExpiresAt = now + (rememberDevice ? 30d : 12h)`. Raw token sent via `httpOnly` cookie (`Name = "taza_refresh"`, `HttpOnly = true`, `SameSite = SameSiteMode.Lax`, `Path = "/api/auth"`, `Secure = httpContext.Request.IsHttps`).
   - **`POST /api/auth/refresh`:** Reads cookie, hashes token, looks up non-revoked, non-expired `RefreshToken` using `TimeProvider.GetUtcNow()`, verifies `user.IsActive`, rotates refresh token (marks old `RevokedAt = now`, issues new cookie + 15-min JWT), and returns `{ accessToken, user }`. Returns `401 AUTH_UNAUTHENTICATED` if missing/expired/revoked/inactive.
   - **`POST /api/auth/logout`:** Revokes current refresh token row in DB (if cookie present) and clears the cookie (`Expires = UnixEpoch`).
3. **`UserAuthSnapshot` Validation (`JwtBearerEvents.OnTokenValidated`):**
   - `UserAuthSnapshot(Guid UserId, string UserName, string Name, Role Role, int Floor, bool IsActive, string SecurityStamp, string Language, string CalendarPref)`.
   - Cached in `IMemoryCache` keyed by `$"auth-snapshot:{userId}"` (e.g., 5–15 min sliding TTL, evicted explicitly on any mutation).
   - Inside `JwtBearerEvents.OnTokenValidated`:
     1. Parse `sub` (`Guid`) and `security_stamp` from `context.Principal`.
     2. Load `UserAuthSnapshot` from `IUserAuthSnapshotStore` (cache hit or DB load).
     3. If `snapshot is null || !snapshot.IsActive || snapshot.SecurityStamp != tokenStamp`: call `context.Fail("AUTH_UNAUTHENTICATED")`!
     4. Store `snapshot` in `context.HttpContext.Items[typeof(UserAuthSnapshot)]` so `CurrentUserHttpAdapter` constructs `ICurrentUser` (`UserId`, `Role`, `Floor`, `Permissions = PermissionMatrix.For(snapshot.Role)`) with zero extra DB hits.
   - **Immediate invalidation:** `UpdateUserHandler` (when `Role`, `Floor`, or `IsActive` changes), `DeactivateUserHandler`, and `ResetPasswordHandler` MUST:
     1. Rotate `user.SecurityStamp = Guid.NewGuid().ToString("N")`.
     2. Revoke all active `RefreshToken` rows for `user.Id` (`RevokedAt = now`).
     3. Commit `IUnitOfWork`.
     4. Call `await snapshotStore.InvalidateAsync(user.Id, ct)`.
4. **Auth Error `ProblemDetails` (`401` / `403`):**
   - Register custom `IAuthorizationMiddlewareResultHandler` in `Taza.Api/Auth/` to intercept `PolicyAuthorizationResult.Forbidden` → write `403` `application/problem+json` with `code = "AUTH_FORBIDDEN"`, and `Challenged` → write `401` `application/problem+json` with `code = "AUTH_UNAUTHENTICATED"`.
   - Also configure `JwtBearerEvents.OnChallenge` (`context.HandleResponse()` + write `401` `ProblemDetails` with `code = "AUTH_UNAUTHENTICATED"`) and `JwtBearerEvents.OnForbidden` (`403` `AUTH_FORBIDDEN`) so unauthenticated calls (`E2E-01-07`) and policy-blocked calls (`E2E-01-06`) both return exact RFC 7807 `ProblemDetails`.
5. **Login Rate Limiting (`T01-02`, `E2E-01-08`):**
   - `ILoginRateLimiter` partitions by `userName.Trim().ToLowerInvariant()` using `TimeProvider.GetUtcNow()`.
   - Before checking password in `LoginHandler`: if `rateLimiter.IsLimited(cmd.UserName)` (i.e. >= 5 failures within the last 15 minutes) → return `Result.Failure(new DomainError("AUTH_RATE_LIMITED", "Too many failed login attempts"))` mapped to **HTTP 429** (`ProblemDetails` with `code = "AUTH_RATE_LIMITED"` and `Retry-After` header).
   - On wrong password or inactive user → `rateLimiter.RecordFailure(cmd.UserName)`.
   - On successful login → `rateLimiter.Reset(cmd.UserName)`.
   - On `POST /api/test/reset` → `rateLimiter.ClearAll()` and clear `IMemoryCache` snapshots!

### 3.3 `[PriceField]` Redaction & `.NET 10` OpenAPI Schema Transformer (`AUTH-04`)

1. **`PriceFieldJsonTypeInfoModifier` (`Taza.Api/Serialization/`):**
   ```csharp
   public sealed class PriceFieldJsonTypeInfoModifier(Func<ICurrentUser?> currentUserAccessor)
   {
       public void Modify(JsonTypeInfo typeInfo)
       {
           if (typeInfo.Kind != JsonTypeInfoKind.Object) return;
           foreach (var prop in typeInfo.Properties)
           {
               if (prop.AttributeProvider?.IsDefined(typeof(PriceFieldAttribute), inherit: true) == true)
               {
                   prop.ShouldSerialize = (_, _) =>
                   {
                       var user = currentUserAccessor();
                       return user is { IsAuthenticated: true } && user.HasPermission(Permissions.PricesView);
                   };
               }
           }
       }
   }
   ```
   - **Critical pitfalls avoided:**
     - `currentUserAccessor` is invoked **inside `ShouldSerialize` on every property serialization**, never outside during `Modify()`, avoiding the STJ `JsonTypeInfo` static-cache bug.
     - Returns `false` (fail-closed) when `HttpContext` is null (e.g., Hangfire/SignalR) or unauthenticated.
     - Wire into `builder.Services.ConfigureHttpJsonOptions(...)` (and `AddJsonOptions(...)` if controllers exist) with `new DefaultJsonTypeInfoResolver { Modifiers = { modifier.Modify } }` + `JsonNamingPolicy.CamelCase` + `new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)`.
2. **`PriceFieldOpenApiSchemaTransformer` (`Taza.Api/Serialization/`):**
   - Implements `Microsoft.AspNetCore.OpenApi.IOpenApiSchemaTransformer` (available natively in .NET 10 `Microsoft.AspNetCore.OpenApi`).
   - When `context.JsonTypeInfo?.Properties` contains properties decorated with `[PriceField]`, remove each property's serialized JSON name (`prop.Name`) from `schema.Required` (null-safe check `if (schema.Required is not null)`).
   - Register via `builder.Services.AddOpenApi(options => options.AddSchemaTransformer<PriceFieldOpenApiSchemaTransformer>());`.
   - Result: `openapi-typescript` generates `totalAmount?: number` instead of `totalAmount: number`, forcing callers to pass values through `<Money />`.

### 3.4 Users Admin & Profile Endpoints (`AUTH-05`)

- **`GET /api/users`**: Requires `users.manage`. Supports `{ items, total }` paging (`page`, `pageSize`, `q`, `role`, `isActive`). Returns `UserDto` (`id`, `userName`, `name`, `phone`, `role`, `floor`, `language`, `calendarPref`, `isActive`).
- **`POST /api/users`**: Requires `users.manage`. Creates `TazaUser` via `UserManager<TazaUser>`, validates unique `UserName`, valid `Role`, `Floor` (`1` for office, `2` for Print roles, `6` for Garment roles—or explicit floor value from form), and password.
- **`PATCH /api/users/{id}`**: Requires `users.manage`. Updates `Name`, `Phone`, `Role`, `Floor`, `IsActive`; rotates `SecurityStamp`, revokes refresh tokens, and evicts `UserAuthSnapshot` if `Role`, `Floor`, or `IsActive` changed. Prevent self-deactivation if desired or handle cleanly.
- **`POST /api/users/{id}/deactivate`**: Requires `users.manage`. Sets `IsActive = false`, rotates `SecurityStamp`, revokes refresh tokens, evicts `UserAuthSnapshot`.
- **`POST /api/users/{id}/reset-password`**: Requires `users.manage`. Validates new password, resets password tokenless via `UserManager` (`RemovePasswordAsync` + `AddPasswordAsync` or `GeneratePasswordResetTokenAsync` + `ResetPasswordAsync`), rotates `SecurityStamp`, revokes refresh tokens, evicts `UserAuthSnapshot`.
- **`GET /api/me` & `PATCH /api/me`**: Any authenticated user (`RequireAuthorization()`). Updates `Language` (`"am"` | `"en"`) and `CalendarPref` (`"ethiopian"` | `"gregorian"`), updates `UserAuthSnapshot` cache, and returns current user profile **plus `serverToday`** (Gregorian `DateOnly` in `"Africa/Addis_Ababa"` from `TimeProvider`, e.g. `"2026-11-28"`, so `<DualDate>` on `dashboard-today` respects `POST /api/test/clock`!).

### 3.5 Ethiopian Calendar & Localization (`I18N-01`)

1. **Exact JDN Algorithm (`Taza.Domain/Common/EthiopianCalendar.cs` & `frontend/src/lib/ethiopianCalendar.ts`):**
   - Leap-year rule: `IsLeapYear(int ethYear) => ethYear % 4 == 3;` (e.g., `2015` EC and `2019` EC have 6 days in `Pagume`).
   - `FromGregorian(DateOnly g)`:
     - Compute Fliegel–Van Flandern Gregorian JDN (`jdn`).
     - `era = jdn - 1723856`
     - `r = era % 1461`
     - `n = (r % 365) + 365 * (r / 1460)`
     - `year = 4 * (era / 1461) + (r / 365) - (r / 1460)`
     - `month = (n / 30) + 1`
     - `day = (n % 30) + 1`
   - `ToGregorian(EthDate e)`:
     - Validate `year >= 1`, `month` in `1..13`, `day` in `1..30` (or `1..5` / `1..6` for month `13`). Invalid input returns `Result<DateOnly>.Failure(new DomainError("VALIDATION_FAILED", ...))` (`UT-01-13`), never throws.
     - `jdn = 1723856 + 365 * e.Year + (e.Year / 4) + 30 * (e.Month - 1) + (e.Day - 1)`
     - Convert `jdn` back to Gregorian `(y, m, d)`.
   - Verified vectors (`UT-01-07..11` & `VT-01-01`):
     - `2025-09-11` → `(2018, 1, 1)`
     - `2023-09-12` → `(2016, 1, 1)`
     - `2023-09-11` → `(2015, 13, 6)`
     - `2025-09-10` → `(2017, 13, 5)`
     - `2026-11-28` → `(2019, 3, 19)`
2. **Month Names & `<DualDate>` Formatting (`VT-01-02`, `E2E-01-12`):**
   - Month 3 (`Hidar` in `en`, `ኅዳር` [U+1285] in `am`) must match `VT-01-02` (`ኅዳር 19, 2019`) and `E2E-01-12` (`ኅዳር 19, 2019` / `Hidar 19, 2019` primary and `28 Nov 2026` secondary).
   - Full 13-month list:
     - `en`: `Meskerem`, `Tikimt`, `Hidar`, `Tahsas`, `Tir`, `Yekatit`, `Megabit`, `Miazia`, `Ginbot`, `Sene`, `Hamle`, `Nehase`, `Pagume`
     - `am`: `መስከረም`, `ጥቅምት`, `ኅዳር`, `ታኅሣሥ`, `ጥር`, `የካቲት`, `መጋቢት`, `ሚያዝያ`, `ግንቦት`, `ሰኔ`, `ሐምሌ`, `ነሐሴ`, `ጳጉሜ`
   - `<DualDate value={isoDate} />` reads user's `calendarPref` (`ethiopian` | `gregorian`) and current `i18n.language` (`am` | `en`) to display primary text and smaller secondary text beneath/inline.
3. **Time Zone & `POST /api/test/clock`:**
   - Centralize `TimeProviderExtensions.GetAddisAbabaToday(TimeProvider)` using `TimeZoneInfo.FindSystemTimeZoneById("Africa/Addis_Ababa")`.
   - In `Testing`, `POST /api/test/clock { "isoDate": "2026-11-28" }` (or `{ "utcNow": "..." }`) adjusts a singleton `MutableTimeProvider : TimeProvider` registered in DI when `ASPNETCORE_ENVIRONMENT=Testing` (replacing default `TimeProvider.System`). `POST /api/test/reset` resets `MutableTimeProvider` back to real/default time, clears `ILoginRateLimiter`, clears `IMemoryCache` snapshots, truncates business/auth tables, and re-seeds the 9 users from `docs/04-test-strategy.md` §4 (`Password: Test@12345`).

### 3.6 Frontend Auth, Access Control, Responsive UI & i18n (`T01-08`..`T01-11`)

1. **`authProvider.ts` & `dataProvider.ts`:**
   - Store `accessToken` + current `user` in memory (never `localStorage` for tokens).
   - On page load/reload (`check()`), if `accessToken` is null, call `POST /api/auth/refresh` (`credentials: 'include'`). If 200, hydrate `accessToken` + `user` and sync `i18next.changeLanguage(user.language)`. If 401, return `{ authenticated: false, redirectTo: '/login' }`.
   - On `401` during an authenticated API call (not `/api/auth/login`!), attempt one silent `POST /api/auth/refresh` retry before triggering `logout`.
   - On `login`: call `POST /api/auth/login` (`credentials: 'include'`). On non-2xx, return `{ success: false, error: { name: code, message: t(`errors.${code}`) } }` so `login-error` displays `errors.AUTH_INVALID_CREDENTIALS` without leaving `/login`.
   - Note for `E2E-01-01`: `user-menu` must visibly contain the username (e.g., `fm`, or `${user.name} (${user.userName})` — seeding `Name = "fm"` or rendering `user.userName` ensures `"fm"` is present).
2. **`accessControl.ts` & Navigation:**
   - Evaluate `can({ resource, action })` strictly from `user.permissions[]` returned by `/api/auth/login` / `/api/auth/refresh` / `/api/me`:
     - `users` (`nav-item-users`): requires `"users.manage"`
     - `orders` (`nav-item-orders`): requires `"orders.view"`
     - `floor` (`nav-item-floor`): requires `"tickets.view-own"`
     - `dashboard` (`nav-item-dashboard`): allowed for all authenticated users
     - `profile` (`nav-item-profile`): allowed for all authenticated users
   - **Important for `E2E-01-04`:** Include `orders` and `floor` resource definitions in `<Refine resources={[...]}>` (with `/floor` rendering a simple i18n placeholder page in `P01`) so `accessControlProvider` hides `nav-item-users` & `nav-item-orders` and displays `nav-item-floor` for `printop`.
3. **Header Language Switch (`lang-switch`) & ESLint Guard:**
   - `lang-switch` toggles `am` (`አማ`) ↔ `en` (`EN`). When unauthenticated (`/login`), persist choice in `localStorage` (`taza_lang`). When authenticated, call `PATCH /api/me { language }` AND update `i18next` + `localStorage` so `E2E-01-11` persists across reload.
   - Enable `eslint-plugin-i18next` (`i18next/no-literal-string: "error"`) in `frontend/eslint.config.*` so literal user-facing strings fail lint/CI.
4. **Users Admin UI (`T01-10`, `E2E-01-09`, `E2E-01-13`) & Touch Targets:**
   - Use `<ResponsiveList>` (`Table` on `>= md`, stacked `<Card data-testid="user-card">` on `< md` with zero `<table>` rendered on mobile/small).
   - Create/Edit user form in an Ant Design `<Drawer>` (full-width/bottom-friendly on `< md`), single-column vertical form layout.
   - `login-submit`, `users-create`, `user-deactivate`, `user-reset-password`, and header menu controls must use `size="large"` (or min `44×44 px` height/width) on `< md` touch projects to pass `expectTouchTarget` (`E2E-01-01`).

---

## 4. Known Pitfalls & Edge Cases to Guard Against in `P01`

| Pitfall | Failure Mode | Prevention in `P01` |
|---|---|---|
| **STJ `JsonTypeInfo` caching** | Calling `ICurrentUser.HasPermission` outside `prop.ShouldSerialize` freezes the first user's permissions for all subsequent requests. | Resolve `ICurrentUser` dynamically *inside* `prop.ShouldSerialize = (_, _) => ...`; verify with same-process Accountant → Designer → Null-HttpContext unit test. |
| **HTTP Cookie `Secure` on `http://localhost:8080`** | Setting `Secure = true` unconditionally drops `taza_refresh` cookie in HTTP `docker-compose.test.yml`. | Set `Secure = httpContext.Request.IsHttps` (or configurable in Testing) with `HttpOnly = true`, `SameSite = SameSiteMode.Lax`. |
| **Empty 401/403 bodies from ASP.NET Auth** | Default `JwtBearer` / `AuthorizationMiddleware` returns empty 401/403 without JSON `ProblemDetails.code`, breaking `E2E-01-06` and `E2E-01-07`. | Implement custom `IAuthorizationMiddlewareResultHandler` + `JwtBearerEvents.OnChallenge` / `OnForbidden` writing `application/problem+json` with `AUTH_UNAUTHENTICATED` / `AUTH_FORBIDDEN`. |
| **Rate limiter blocking valid logins / leaking across tests** | `UseRateLimiter` counts 200 logins or persists across `POST /api/test/reset`. | Use `ILoginRateLimiter` keyed by normalized username + `TimeProvider`, incremented only on failure, and cleared inside `POST /api/test/reset`. |
| **Browser `new Date()` ignoring `setClock`** | `dashboard-today` shows wall-clock date during `E2E-01-12` despite `POST /api/test/clock`. | Return `serverToday` (`Africa/Addis_Ababa` `DateOnly` from `TimeProvider`) from `GET /api/me` and render `<DualDate value={me.serverToday} />`. |
| **Amharic `ኅ` vs `ህ` in `Hidar`** | Writing `ህዳር` instead of `ኅዳር` fails `VT-01-02` and `E2E-01-12`. | Use exact string `"ኅዳር"` (`\u1285\u12f3\u122d`) for month 3 in both C# and TS. |
| **Deactivated user with live JWT** | Reading role/active from JWT claims lets deactivated/reassigned user act for up to 15m. | Validate `UserAuthSnapshot` in `OnTokenValidated` + rotate `SecurityStamp` + revoke refresh tokens + evict cache on user mutations. |

---

## 5. Validation Architecture

`P01` follows the 3-layer test strategy in [docs/04-test-strategy.md](../../../docs/04-test-strategy.md) and mandatory TDD loop in [docs/01-conventions-and-tdd.md](../../../docs/01-conventions-and-tdd.md) (write failing test first with `// UT-01-xx` / `// VT-01-xx` / `// E2E-01-xx` on line 1, confirm failure, implement minimal code, verify green).

### 5.1 Backend Unit Tests (`[Trait("Phase", "P01")]`)

**`backend/tests/Taza.Application.Tests/Common/Auth/PermissionMatrixTests.cs`**
- `UT-01-01`: `SecondManager_HasAuthorizeProductionPermission`
- `UT-01-02`: `FirstManager_LacksAuthorizeProductionPermission`
- `UT-01-03`: `FloorAndDesignerRoles_LackPricesView` (Designer, PrintLead, PrintOperator, GarmentLead, GarmentOperator)
- `UT-01-04`: `Accountant_HasPaymentsRecordAndPricesView`
- `UT-01-05`: `OnlySecondManagerAndAdmin_HaveUsersManage`
- `UT-01-06`: `EveryRole_HasAtLeastOnePermission`

**`backend/tests/Taza.Domain.Tests/Common/EthiopianCalendarTests.cs`**
- `UT-01-07`: `FromGregorian_2025_09_11_IsMeskerem1_2018` (`(2018, 1, 1)`)
- `UT-01-08`: `FromGregorian_2023_09_12_IsMeskerem1_2016` (`(2016, 1, 1)`)
- `UT-01-09`: `FromGregorian_2023_09_11_IsPagume6_2015` (`(2015, 13, 6)`)
- `UT-01-10`: `FromGregorian_2025_09_10_IsPagume5_2017` (`(2017, 13, 5)`)
- `UT-01-11`: `FromGregorian_2026_11_28_IsHidar19_2019` (`(2019, 3, 19)`)
- `UT-01-12`: `RoundTrip_EveryDayFrom2020To2030_ReturnsSameDate` (`2020-01-01`..`2030-12-31`)
- `UT-01-13`: `ToGregorian_Pagume6InNonLeapYear_Fails` (`(2017, 13, 6)` → `VALIDATION_FAILED`)

**`backend/tests/Taza.Application.Tests/Features/Auth/LoginHandlerTests.cs`**
- `UT-01-14`: `Login_WithWrongPassword_ReturnsInvalidCredentials` (`AUTH_INVALID_CREDENTIALS`)
- `UT-01-15`: `Login_DeactivatedUser_ReturnsInvalidCredentials` (`AUTH_INVALID_CREDENTIALS`)
- `UT-01-16`: `Login_Success_ReturnsPermissionsOfRole` (Accountant permissions == `PermissionMatrix.For(Role.Accountant)`)

**Recommended Additional `P01` Unit Guardrails (`[Trait("Phase", "P01")]`)**
- `OrderStateMachineConsistencyTests`: Verifies every non-System transition in `Taza.Domain.Orders.OrderStateMachine` matches `PermissionMatrix` roles with zero contradiction.
- `PriceFieldSerializationTests`: Proves `[PriceField]` properties are omitted completely (never `null`) when `!prices.view`, included when `prices.view` (using the **same** `JsonSerializerOptions` instance), and fail closed when `ICurrentUser` is null.
- `LoginRateLimiterTests`: Proves 5 failures allow attempts 1–5 and trigger limit on attempt 6 until `FakeTimeProvider` advances 15 minutes.

### 5.2 Frontend Utility Tests (Vitest)

- `VT-01-01` (`frontend/src/lib/ethiopianCalendar.test.ts`): `same vectors as backend` (5 vectors from `UT-01-07..11` + 2020–2030 round-trip & invalid Pagume 6 guard)
- `VT-01-02` (`frontend/src/lib/ethiopianCalendar.test.ts`): `formats Amharic month names` (`(2019, 3, 19)` with `am` → `"ኅዳር 19, 2019"`)
- `VT-01-03` (`frontend/src/providers/i18n.test.ts`): `no missing keys` (extends `VT-00-01` recursive key parity between `en.json` and `am.json`)

### 5.3 E2E Tests Across 4 Viewports (`frontend/e2e/tests/p01-auth.spec.ts`)

Playwright projects: `desktop` (`1366×768`), `tablet` (`768×1024`), `mobile` (`393×851`), `small` (`360×640`). Every UI test asserts `expectNoHorizontalScroll(page)`.

| ID | Title | Tags | Key Assertions |
|---|---|---|---|
| `E2E-01-01` | `user logs in and lands on dashboard` | `@P01` | `/dashboard`, `user-menu` shows `"fm"`, `login-submit` >= 44×44 on touch |
| `E2E-01-02` | `wrong password shows translated error` | `@P01` | `login-error` shows `errors.AUTH_INVALID_CREDENTIALS`, stays on `/login` |
| `E2E-01-03` | `logout returns to login and protects routes` | `@P01` | `user-menu` → `logout`, visiting `/dashboard` redirects to `/login` |
| `E2E-01-04` | `floor operator menu hides office items` | `@P01 @floor` | `openNav`: `nav-item-users` & `nav-item-orders` absent, `nav-item-floor` present |
| `E2E-01-05` | `second manager sees users admin` | `@P01` | `nav-item-users` present |
| `E2E-01-06` | `forbidden api call returns 403` | `@P01 @api` | `apiAs(printop)` `GET /api/users` → `expectProblem(403, 'AUTH_FORBIDDEN')` |
| `E2E-01-07` | `unauthenticated api call returns 401` | `@P01 @api` | `GET /api/users` (no token) → `401 AUTH_UNAUTHENTICATED` |
| `E2E-01-08` | `login is rate limited after five failures` | `@P01 @api` | 5 failed logins for `designer1`, 6th returns `429` |
| `E2E-01-09` | `admin creates a user who can then log in` | `@P01` | Create `newop` (`PrintOperator`, floor `2`), logout, login `newop` → `/dashboard` |
| `E2E-01-10` | `deactivated user cannot log in` | `@P01` | Deactivate `garmentop` via `user-deactivate`; login fails (`login-error`); also verify active token rejected |
| `E2E-01-11` | `language switch changes interface to Amharic and persists` | `@P01` | `lang-switch` → `አማ`, header shows `am.json` `app.title`, persists after reload |
| `E2E-01-12` | `dates show both calendars` | `@P01` | `setClock 2026-11-28`; `dashboard-today` shows `ኅዳር 19, 2019` (am) / `Hidar 19, 2019` (en) primary + `28 Nov 2026` secondary |
| `E2E-01-13` | `users list becomes cards on small screens` | `@P01` | `mobile`/`small`: `user-card` visible & no `<table>`; `desktop`: table rows |

### 5.4 Automated Gate Verification Commands

```powershell
# 1. Backend unit tests (P01) + formatting check
dotnet test backend/Taza.sln --filter "Phase=P01"
dotnet format backend/Taza.sln --verify-no-changes

# 2. Frontend OpenAPI client sync, typecheck, ESLint (i18next/no-literal-string), and Vitest
cd frontend; npm run gen:api; npx tsc --noEmit; npm run lint; npm run test:unit

# 3. E2E suite on all 4 viewports (against docker-compose.test.yml)
docker compose -f docker-compose.test.yml up -d --build
cd frontend; npx playwright test --grep "@P01"

# 4. Full Phase Gate (P01 + full P00/P01 regression)
./scripts/verify-phase.ps1 -Phase P01
```
