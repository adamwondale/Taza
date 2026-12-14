---
phase: 02-p01-auth-rbac-core-language-calendar
status: passed
score: 5/5
verified: "2026-12-14T08:08:15Z"
head_commit: 4ee65ae
---

# Phase 2 (`P01`) Goal-Backward Verification

**Phase Goal:** Implement ASP.NET Core Identity + JWT + `UserAuthSnapshot` validation, belt-and-suspenders 9-role RBAC (`Api` policies + `ICurrentUser` handlers), zero-leak `[PriceField]` JSON/OpenAPI redaction, user administration, Amharic/English i18n, and Ethiopian/Gregorian dual calendar support.

**Verdict:** `PASSED` — All 5 roadmap success criteria, all 6 phase requirements (`AUTH-01`..`AUTH-05`, `I18N-01`), all 7 threat mitigations (`T-02-01`..`T-02-07`), and all plan prohibitions are verified against on-disk code and live verification command outputs at commit `4ee65ae`.

---

## 1. Roadmap Success Criteria Verification

| # | Success Criterion | Status | Evidence |
|---|---|---|---|
| 1 | Login (`POST /api/auth/login`) issues 15-min JWT + `httpOnly` refresh cookie, triggers `429` after 5 failed attempts in 15 min, and immediately revokes access on deactivation or role/floor change via `UserAuthSnapshot` in `JwtBearerEvents.OnTokenValidated`. | PASS | `JwtTokenService.cs` (15-min HMAC-SHA256 JWT + SHA-256 hashed 32-byte CSPRNG refresh token); `CookieHelper.cs` (`HttpOnly = true`, `SameSite = SameSiteMode.Lax`, `Path = "/api/auth"`); `LoginRateLimiter.cs` + `AuthEndpoints.cs` (`429 AUTH_RATE_LIMITED` + `Retry-After`); `AuthServiceCollectionExtensions.cs` (`ValidateSnapshotAsync` checks `IsActive`, `Role`, `Floor`, `SecurityStamp`); `UT-01-14..16`, `UT-01-21..22`, `E2E-01-01..03`, `E2E-01-08`, `E2E-01-10`. |
| 2 | Every API endpoint enforces `PermissionMatrix` policies while `Taza.Application` handlers (`Auth/`, `Users/`, `Profile/`) enforce `ICurrentUser` rules, proven consistent with `OrderStateMachine`. | PASS | `AuthServiceCollectionExtensions.cs` registers a policy for every string in `Permissions.All` (38 permissions across 9 roles); `UsersEndpoints.cs` requires `Permissions.UsersManage`; `ProfileEndpoints.cs` requires auth; every `Users/` and `Profile/` handler injects and enforces `ICurrentUser`; `UT-01-01..06`, `UT-01-23`, `UT-01-29`, `OrderStateMachineConsistencyTests`, `E2E-01-06..07`. |
| 3 | `[PriceField]` DTO properties are omitted completely from JSON (never `null`) when caller lacks `prices.view`, and `IOpenApiSchemaTransformer` marks them optional (`?:`) for `npm run gen:api`. | PASS | `PriceFieldJsonTypeInfoModifier.cs` evaluates `currentUserAccessor()` dynamically inside `prop.ShouldSerialize` and fails closed when `null` or lacking `prices.view`; `PriceFieldOpenApiSchemaTransformer.cs` removes `[PriceField]` properties from `schema.Required`; wired in `Program.cs`; verified by `PriceFieldSerializationTests` (`UT-01-17..20`). |
| 4 | `SecondManager` and `SystemAdmin` can create, edit, deactivate, and reset passwords (`/api/users`), while floor roles see only floor navigation and receive `403 AUTH_FORBIDDEN` on office APIs. | PASS | `UsersEndpoints.cs` + `Users/` handlers + `UsersPage` / `UserDrawer.tsx` (`ResponsiveList`: `Table` on `>= 768px`, `user-card` List with zero `<table>` on `< 768px`); `accessControl.ts` + `AppLayout.tsx` filter nav items (`nav-item-users`, `nav-item-orders` hidden for `printop`, `nav-item-floor` visible); `TazaAuthorizationMiddlewareResultHandler.cs` returns `403 AUTH_FORBIDDEN` `ProblemDetails`; `E2E-01-04..06`, `E2E-01-09`, `E2E-01-10`, `E2E-01-13`. |
| 5 | Users can switch `am`/`en` (`lang-switch`) and `ethiopian`/`gregorian` (`PATCH /api/me`) with reload persistence, and backend/frontend render accurate Ethiopian/Gregorian `<DualDate>` values across 2020–2030 including `Pagume 5/6`. | PASS | `LanguageSwitch.tsx` + `ProfilePage` call `PATCH /api/me` and update `i18n` + `localStorage('taza_lang')`; `EthiopianCalendar.cs` & `ethiopianCalendar.ts` use identical `1723856` JDN math; `DashboardPage` renders `<DualDate>` from `GET /api/me` `serverToday`; `UT-01-07..13`, `UT-01-27..28`, `VT-01-01..03`, `E2E-01-11..12`. |

---

## 2. Independent Verification Commands (Executed on `4ee65ae`)

| Check | Command | Result | Observed Output Summary |
|---|---|---|---|
| Backend build | `dotnet build backend/Taza.sln` | PASS | Build succeeded: `0 Warning(s)`, `0 Error(s)` |
| Backend format | `dotnet format backend/Taza.sln --verify-no-changes` | PASS | Exited `0` (clean) |
| Backend full test suite | `dotnet test backend/Taza.sln --no-build --verbosity normal` | PASS | **47/47 passed**: `Taza.Domain.Tests` `10/10` (2 P00 + 8 P01), `Taza.Application.Tests` `37/37` (4 P00 + 32 P01 + 1 shared `P00`/`P01`) |
| Backend P01-filtered suite | `dotnet test backend/Taza.sln --no-build --filter "Phase=P01"` | PASS | **41/41 passed**: `Taza.Domain.Tests` `8/8`, `Taza.Application.Tests` `33/33` |
| Backend P00-filtered suite | `dotnet test backend/Taza.sln --no-build --filter "Phase=P00"` | PASS | **7/7 passed**: `Taza.Domain.Tests` `2/2`, `Taza.Application.Tests` `5/5` |
| Frontend ESLint | `npm --prefix frontend run lint` | PASS | `eslint .` exited `0` (`i18next/no-literal-string: error` active in `frontend/eslint.config.js`) |
| Frontend TypeScript | `npm --prefix frontend run typecheck` | PASS | `tsc --noEmit` exited `0` |
| Frontend Vitest | `npm --prefix frontend run test:unit` | PASS | **4/4 passed**: `i18n.test.ts` (2 tests: `VT-00-01`, `VT-01-03`), `ethiopianCalendar.test.ts` (2 tests: `VT-01-01`, `VT-01-02`) |
| Full Docker + 4-viewport Playwright gate | `./scripts/verify-phase.ps1 -Phase P01` | PASS (prior run on `4ee65ae`) | Exited `0`: `43/43` `@P01` Playwright executions (`10` UI tests × `4` viewports + `3` `@api` tests on `desktop`) and `54/54` full-regression (`@P00` + `@P01`) across `desktop` (`1366x768`), `tablet` (`768x1024`), `mobile` (`393x851`), and `small` (`360x640`), recorded in `02-03-SUMMARY.md` & `02-VALIDATION.md` (Docker stack torn down after gate). |

---

## 3. Requirement Coverage Matrix

| Requirement | Plan(s) | Key Implementation Artifacts | Test Evidence | Status |
|---|---|---|---|---|
| `AUTH-01` | `02-02`, `02-03` | `backend/src/Taza.Api/Endpoints/AuthEndpoints.cs`, `backend/src/Taza.Application/Features/Auth/{LoginHandler,RefreshHandler,LogoutHandler}.cs`, `backend/src/Taza.Infrastructure/Auth/{JwtTokenService,LoginRateLimiter,RefreshTokenRepository}.cs`, `backend/src/Taza.Api/Auth/CookieHelper.cs`, `frontend/src/api/session.ts`, `frontend/src/providers/authProvider.ts` | `UT-01-14..16`, `UT-01-21..22`, `RefreshHandlerTests` (3), `E2E-01-01..03`, `E2E-01-08` | Verified |
| `AUTH-02` | `02-01`, `02-02`, `02-03` | `backend/src/Taza.Domain/Users/{Role,FloorRules}.cs`, `backend/src/Taza.Domain/Orders/{OrderStatus,OrderStateMachine}.cs`, `backend/src/Taza.Application/Common/Auth/{Permissions,PermissionMatrix,ICurrentUser}.cs`, `backend/src/Taza.Api/Auth/{AuthServiceCollectionExtensions,CurrentUserHttpAdapter,TazaAuthorizationMiddlewareResultHandler}.cs`, `frontend/src/providers/accessControl.ts`, `frontend/src/components/AppLayout.tsx` | `UT-01-01..06`, `All_ContainsEveryPermissionStringExactlyOnce`, `OrderStateMachineConsistencyTests` (3), `UT-01-23`, `UT-01-29`, `E2E-01-04..07` | Verified |
| `AUTH-03` | `02-02`, `02-03` | `backend/src/Taza.Api/Auth/AuthServiceCollectionExtensions.cs` (`ValidateSnapshotAsync`), `backend/src/Taza.Infrastructure/Auth/UserAuthSnapshotStore.cs`, `backend/src/Taza.Application/Features/Users/UserAdminMutations.cs`, `backend/src/Taza.Application/Features/Profile/UpdateMeHandler.cs` | `UT-01-24..26`, `UT-01-28`, `RefreshHandlerTests.Refresh_RejectsTokenWhenUserSecurityStampChanged`, `E2E-01-10` | Verified |
| `AUTH-04` | `02-01`, `02-02` | `backend/src/Taza.Application/Common/Auth/PriceFieldAttribute.cs`, `backend/src/Taza.Api/Serialization/{PriceFieldJsonTypeInfoModifier,PriceFieldOpenApiSchemaTransformer}.cs`, `backend/src/Taza.Api/Program.cs`, `frontend/src/components/Money.tsx` | `UT-01-17..20` (`PriceFieldSerializationTests`) | Verified |
| `AUTH-05` | `02-02`, `02-03` | `backend/src/Taza.Api/Endpoints/{UsersEndpoints,ProfileEndpoints,TestSupportEndpoints}.cs`, `backend/src/Taza.Application/Features/Users/*`, `backend/src/Taza.Application/Features/Profile/*`, `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs`, `frontend/src/pages/users/{index,UserDrawer}.tsx`, `frontend/src/pages/profile/index.tsx`, `frontend/src/components/ResponsiveList.tsx` | `UT-01-23..28`, `E2E-01-09..11`, `E2E-01-13` | Verified |
| `I18N-01` | `02-01`, `02-02`, `02-03` | `backend/src/Taza.Domain/Common/{EthiopianCalendar,TimeProviderExtensions}.cs`, `frontend/src/lib/ethiopianCalendar.ts`, `frontend/src/components/{DualDate,LanguageSwitch}.tsx`, `frontend/src/providers/{i18n.ts,locales/en.json,locales/am.json}`, `frontend/eslint.config.js` | `UT-01-07..13`, `Format_Hidar19_2019_Amharic_UsesExactMonthSpelling`, `UT-01-27`, `VT-01-01..03`, `E2E-01-11..12` | Verified |

---

## 4. Threat Mitigation Verification (`T-02-01`..`T-02-07`)

| Threat ID | Mitigation Verified in Code | Verification Evidence |
|---|---|---|
| `T-02-01` | `PermissionMatrix` defines all 38 permissions across 9 roles; `OrderStateMachine.Transitions` declares all 18 order actions; `AuthServiceCollectionExtensions.AddTazaAuth` registers policies for every `Permissions.All` item. | `OrderStateMachineConsistencyTests` (3 tests), `UT-01-01..06`, `UT-01-29`. |
| `T-02-02` | `PriceFieldJsonTypeInfoModifier` invokes `currentUserAccessor()` inside `prop.ShouldSerialize` on every call, returns `false` (property omitted) if user is null/unauthenticated/lacks `prices.view`; `PriceFieldOpenApiSchemaTransformer` strips `[PriceField]` from `schema.Required`. | `PriceFieldSerializationTests` (`UT-01-17..20`) including same-`JsonSerializerOptions` multi-role + `null` test (`UT-01-19`). |
| `T-02-03` | `LoginRateLimiter` enforces 5 failed attempts / 15 min per normalized username -> `429 AUTH_RATE_LIMITED` + `Retry-After`; refresh tokens are 32-byte CSPRNG values hashed with SHA-256 in PostgreSQL, rotated on `/refresh`, and sent only via `httpOnly` `SameSite=Lax` cookies; generic `401 AUTH_INVALID_CREDENTIALS` on wrong password or inactive user. | `UT-01-14..15`, `UT-01-21..22`, `RefreshHandlerTests`, `E2E-01-08`. |
| `T-02-04` | `ValidateSnapshotAsync` in `JwtBearerEvents.OnTokenValidated` checks `UserAuthSnapshot` (`IsActive`, `Role`, `Floor`, `SecurityStamp`); `UserAdminMutations` rotates `SecurityStamp`, revokes all refresh tokens, saves UoW, and invalidates snapshot cache. | `UT-01-24..26`, `E2E-01-10` (active token immediately returns `401 AUTH_UNAUTHENTICATED` after deactivation). |
| `T-02-05` | Policies from `PermissionMatrix` guard endpoints, `ICurrentUser` checks guard handlers, `TazaAuthorizationMiddlewareResultHandler` emits RFC 7807 `ProblemDetails` (`AUTH_UNAUTHENTICATED`/`AUTH_FORBIDDEN`), and `TestSupportEndpoints` returns immediately if `!environment.IsEnvironment("Testing")`. | `UT-00-03`, `UT-00-04`, `MapTestEndpoints_InTestingEnvironment_RegistersClock`, `UT-01-23`, `E2E-01-06..07`. |
| `T-02-06` | `frontend/src/api/session.ts` stores `accessToken` strictly in module-scoped memory; refresh tokens remain in `httpOnly` cookies; `logout` awaits `POST /api/auth/logout` and clears memory state. | Recursive scan of `frontend/src` confirms `localStorage` stores only `taza_lang` and `sessionStorage` is unused; `E2E-01-03`. |
| `T-02-07` | `DashboardPage` renders `dashboard-today` strictly from `GET /api/me` `serverToday` (powered by `TimeProviderExtensions.GetAddisAbabaToday`); `eslint-plugin-i18next` enforces `'i18next/no-literal-string': ['error', { mode: 'jsx-text-only' }]`. | Recursive scan of `frontend/src` confirms zero unseeded `new Date()` calls; ESLint + `VT-01-03` + `UT-01-27` + `E2E-01-12`. |

---

## 5. Prohibitions & Anti-Pattern Scan

- **No JWT in `localStorage`/`sessionStorage`:** Verified via recursive `Select-String` on `frontend/src` — only `window.localStorage.getItem/setItem('taza_lang')` exists in `frontend/src/providers/i18n.ts`; zero `sessionStorage` references.
- **No browser `new Date()` for `dashboard-today`:** Verified in `frontend/src/pages/dashboard/index.tsx` and `frontend/src/components/DualDate.tsx` — renders `profile.data.serverToday` from `GET /api/me`; only `new Date(value)` / UTC JDN math in `ethiopianCalendar.ts` and test loop in `ethiopianCalendar.test.ts`.
- **No `Secure = true` unconditionally breaking HTTP loopback:** Verified in `backend/src/Taza.Api/Auth/CookieHelper.cs#L26`: `Secure = context.Request.IsHttps || !(environment.IsDevelopment() || environment.IsEnvironment("Testing"))`.
- **No `PriceField` fallback/`null` leak:** Verified in `backend/src/Taza.Api/Serialization/PriceFieldJsonTypeInfoModifier.cs#L27-L31` (`ShouldSerialize` resolves `currentUserAccessor()` per call and fails closed) and `frontend/src/components/Money.tsx#L6-L8` (returns `null` when undefined/null).
- **`/api/test/*` gated to `Testing` environment:** Verified in `backend/src/Taza.Api/Endpoints/TestSupportEndpoints.cs#L17-L20` and `TestEndpointRegistrationTests.cs` (`UT-00-03`, `UT-00-04`, `MapTestEndpoints_InTestingEnvironment_RegistersClock`).
- **`schema.d.ts` updated:** Verified `frontend/src/api/schema.d.ts` defines `/api/auth/login`, `/api/auth/refresh`, `/api/auth/logout`, `/api/users`, `/api/users/{id}`, `/api/users/{id}/deactivate`, `/api/users/{id}/reset-password`, and `/api/me`.
- **Clean Architecture & Time/ID hygiene:** `Taza.Application.csproj` has zero dependency on Identity or EF Core; `TazaUser` uses `Guid.CreateVersion7()` for entity keys; `DateTime.Now`/`DateTime.UtcNow` never appear in `backend/src` (`Guid.NewGuid()` appears only for random JWT `jti` and security stamp tokens, not entity primary keys).

---

## 6. Human Verification Note

Per `02-VALIDATION.md` (Manual-Only Verifications), automated tests verify Amharic DOM strings (`"ታዛ"`, `"ኅዳር 19, 2019"`) and zero horizontal scroll across all 4 viewports, while visual glyph crispness of `Noto Sans Ethiopic` on a physical `360x640` mobile screen remains an optional visual spot-check.
