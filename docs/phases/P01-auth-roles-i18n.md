# P01 – Auth, Roles, Language and Calendar

**Goal:** users log in, see only what their role allows, switch between Amharic and English, and see dates in Ethiopian and Gregorian calendars.

**SRS refs:** FR-USR-01..06, §3 (permission matrix), NFR-02, NFR-06. **Depends on:** P00. **Out of scope:** Telegram linking (P11).

## Tasks

| ID | Task | Detail |
|---|---|---|
| T01-01 | Identity + JWT | ASP.NET Core Identity on PostgreSQL. `POST /api/auth/login {userName, password}` → `{accessToken, user:{id,name,role,language,calendarPref,permissions[]}}`; refresh token in httpOnly cookie; `POST /api/auth/refresh`, `POST /api/auth/logout`. Access token 15 min; refresh 12 h (30 days if `rememberDevice`) |
| T01-02 | Login rate limit | 5 failed logins per username per 15 min → 429 |
| T01-03 | Permission matrix | `PermissionMatrix` in Application, exactly SRS §3; policies registered from it |
| T01-04 | Users admin API | `GET/POST/PATCH /api/users`, `POST /api/users/{id}/reset-password`, `POST /api/users/{id}/deactivate`. Permission `users.manage` (SM, SystemAdmin) |
| T01-05 | Profile | `PATCH /api/me {language, calendarPref}` |
| T01-06 | Ethiopian calendar (backend) | `EthiopianCalendar.FromGregorian(DateOnly)` / `ToGregorian(EthDate)` in Domain (used by PDFs later) |
| T01-07 | Seed in reset | `/api/test/reset` seeds the 9 users from [04-test-strategy §4](../04-test-strategy.md#4-seed-data) |
| T01-08 | Frontend auth | Login page (username, password, remember device), Refine `authProvider`, redirect to `/dashboard` (empty placeholder per role) |
| T01-09 | Access control UI | `accessControlProvider` from `permissions[]`; menu items hidden when not allowed |
| T01-10 | Users admin UI | Users list (`ResponsiveList`), create/edit drawer, deactivate, reset password |
| T01-11 | Language + calendar UI | Header switch `lang-switch` (አማ / EN); profile setting for calendar; `<DualDate>` component; `lib/ethiopianCalendar.ts` |

## Backend unit tests (`[Trait("Phase","P01")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-01-01 | `PermissionMatrixTests` | `SecondManager_HasAuthorizeProductionPermission` | Given role SM / Then has `orders.authorize-production` |
| UT-01-02 | `PermissionMatrixTests` | `FirstManager_LacksAuthorizeProductionPermission` | Given FM / Then lacks `orders.authorize-production` |
| UT-01-03 | `PermissionMatrixTests` | `FloorAndDesignerRoles_LackPricesView` | For each of Designer, PrintLead, PrintOperator, GarmentLead, GarmentOperator / Then lacks `prices.view` |
| UT-01-04 | `PermissionMatrixTests` | `Accountant_HasPaymentsRecordAndPricesView` | Then has both |
| UT-01-05 | `PermissionMatrixTests` | `OnlySecondManagerAndAdmin_HaveUsersManage` | Then exactly {SecondManager, SystemAdmin} have `users.manage` |
| UT-01-06 | `PermissionMatrixTests` | `EveryRole_HasAtLeastOnePermission` | Then no role maps to an empty set |
| UT-01-07 | `EthiopianCalendarTests` | `FromGregorian_2025_09_11_IsMeskerem1_2018` | 2025-09-11 → (2018, 1, 1) |
| UT-01-08 | `EthiopianCalendarTests` | `FromGregorian_2023_09_12_IsMeskerem1_2016` | 2023-09-12 → (2016, 1, 1) |
| UT-01-09 | `EthiopianCalendarTests` | `FromGregorian_2023_09_11_IsPagume6_2015` | 2023-09-11 → (2015, 13, 6) (leap year) |
| UT-01-10 | `EthiopianCalendarTests` | `FromGregorian_2025_09_10_IsPagume5_2017` | 2025-09-10 → (2017, 13, 5) |
| UT-01-11 | `EthiopianCalendarTests` | `FromGregorian_2026_11_28_IsHidar19_2019` | 2026-11-28 → (2019, 3, 19) |
| UT-01-12 | `EthiopianCalendarTests` | `RoundTrip_EveryDayFrom2020To2030_ReturnsSameDate` | For each Gregorian day 2020-01-01..2030-12-31 / `ToGregorian(FromGregorian(d)) == d` |
| UT-01-13 | `EthiopianCalendarTests` | `ToGregorian_Pagume6InNonLeapYear_Fails` | (2017, 13, 6) → failure `VALIDATION_FAILED` |
| UT-01-14 | `LoginHandlerTests` | `Login_WithWrongPassword_ReturnsInvalidCredentials` | Fake user store / wrong password / `AUTH_INVALID_CREDENTIALS` |
| UT-01-15 | `LoginHandlerTests` | `Login_DeactivatedUser_ReturnsInvalidCredentials` | Inactive user, right password / `AUTH_INVALID_CREDENTIALS` |
| UT-01-16 | `LoginHandlerTests` | `Login_Success_ReturnsPermissionsOfRole` | Accountant / permissions equal matrix set for Accountant |

## Frontend utility tests (Vitest)

| ID | File | Test | Assertion |
|---|---|---|---|
| VT-01-01 | `lib/ethiopianCalendar.test.ts` | `same vectors as backend` | Same 5 vectors as UT-01-07..11 |
| VT-01-02 | `lib/ethiopianCalendar.test.ts` | `formats Amharic month names` | (2019,3,19) with `am` → `ኅዳር 19, 2019` |
| VT-01-03 | `providers/i18n.test.ts` | `no missing keys` | (extends VT-00-01) |

## E2E tests (`e2e/tests/p01-auth.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-01-01 | `user logs in and lands on dashboard` | reset; open `/login`; fill `login-username`=`fm`, `login-password`; tap `login-submit` | URL `/dashboard`; `user-menu` shows "fm"; `login-submit` was ≥44px on touch projects | `@P01` |
| E2E-01-02 | `wrong password shows translated error` | login `fm` with wrong password | `login-error` shows `errors.AUTH_INVALID_CREDENTIALS` text; still on `/login` | `@P01` |
| E2E-01-03 | `logout returns to login and protects routes` | login sm; logout via `user-menu` → `logout`; open `/dashboard` | redirected to `/login` | `@P01` |
| E2E-01-04 | `floor operator menu hides office items` | login `printop`; `openNav` | `nav-item-users`, `nav-item-orders` absent; `nav-item-floor` present | `@P01 @floor` |
| E2E-01-05 | `second manager sees users admin` | login sm; open nav | `nav-item-users` present | `@P01` |
| E2E-01-06 | `forbidden api call returns 403` | `apiAs(printop)` `GET /api/users` | `expectProblem(403,'AUTH_FORBIDDEN')` | `@P01 @api` |
| E2E-01-07 | `unauthenticated api call returns 401` | `GET /api/users` no token | 401 `AUTH_UNAUTHENTICATED` | `@P01 @api` |
| E2E-01-08 | `login is rate limited after five failures` | 5 wrong logins for `designer1`, then a 6th | 6th returns 429 | `@P01 @api` |
| E2E-01-09 | `admin creates a user who can then log in` | login sm; Users → `users-create`; fill name, username `newop`, role PrintOperator, floor 2, password; save; logout; login `newop` | list shows `newop`; new user lands on `/dashboard` | `@P01` |
| E2E-01-10 | `deactivated user cannot log in` | sm deactivates `garmentop` via `user-deactivate`; login as `garmentop` | `login-error` invalid credentials | `@P01` |
| E2E-01-11 | `language switch changes interface to Amharic and persists` | login fm; tap `lang-switch` → አማ; reload | header title shows Amharic text from `am.json` key `app.title`; after reload still Amharic | `@P01` |
| E2E-01-12 | `dates show both calendars` | setClock 2026-11-28; login fm (calendar Ethiopian) | `dashboard-today` shows `ኅዳር 19, 2019` (am) or `Hidar 19, 2019` (en) as primary and `28 Nov 2026` secondary | `@P01` |
| E2E-01-13 | `users list becomes cards on small screens` | login sm; open users | on `mobile`/`small`: `user-card` items visible, no `table`; on desktop: table rows | `@P01` |

**data-testid:** `login-username`, `login-password`, `login-remember`, `login-submit`, `login-error`, `user-menu`, `logout`, `lang-switch`, `nav-item-<resource>`, `users-create`, `user-card`, `user-deactivate`, `user-reset-password`, `dashboard-today`.

## Exit checklist

- [x] All UT-01, VT-01, E2E-01 pass (E2E on 4 viewports) + full regression
- [x] Permission matrix reviewed against SRS §3 line by line
- [x] No hard-coded user-facing strings (ESLint rule `i18next/no-literal-string` on)

## Open questions

_(none yet)_
