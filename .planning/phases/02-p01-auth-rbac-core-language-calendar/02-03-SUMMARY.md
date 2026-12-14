---
phase: 02-p01-auth-rbac-core-language-calendar
plan: "03"
subsystem: ui
tags: [react, refine, antd, i18n, ethiopian-calendar, playwright, responsive, tdd]

requires:
  - phase: 02-p01-auth-rbac-core-language-calendar
    plan: "02"
    provides: [auth-api, users-api, profile-api, testing-clock-and-seed]
provides:
  - Frontend ethiopianCalendar utility with 1723856 JDN parity and Amharic formatting
  - Complete en.json and am.json translations guarded by eslint-plugin-i18next
  - Memory-only access token + httpOnly cookie refresh session management
  - Refine authProvider, accessControlProvider, and dataProvider with silent 401 refresh
  - DualDate, Money, AppHeader (lang-switch, user-menu, logout), and role-filtered AppLayout
  - Login, Dashboard (serverToday DualDate), Profile, Floor, and responsive Users admin UI
  - 4-viewport Playwright suite (E2E-01-01..13) passing via verify-phase.ps1 -Phase P01
affects: [P02, P03, P04, P05, P06, P07, P08, P09, P10, P11, P12, P13]

tech-stack:
  added: []
  patterns:
    - "Module-scoped memory accessToken paired with httpOnly /api/auth refresh cookie and generation counter in session.ts"
    - "ResponsiveList switches between AntD Table (>= 768px) and Card List (< 768px) with zero table DOM nodes on mobile/small"

key-files:
  created:
    - frontend/src/lib/ethiopianCalendar.ts
    - frontend/src/lib/ethiopianCalendar.test.ts
    - frontend/src/api/contracts.ts
    - frontend/src/api/errors.ts
    - frontend/src/api/profile.ts
    - frontend/src/api/session.ts
    - frontend/src/api/users.ts
    - frontend/src/providers/accessControl.ts
    - frontend/src/providers/authProvider.ts
    - frontend/src/components/AppHeader.tsx
    - frontend/src/components/DualDate.tsx
    - frontend/src/components/LanguageSwitch.tsx
    - frontend/src/components/Money.tsx
    - frontend/src/pages/dashboard/index.tsx
    - frontend/src/pages/floor/index.tsx
    - frontend/src/pages/profile/index.tsx
    - frontend/src/pages/users/index.tsx
    - frontend/src/pages/users/UserDrawer.tsx
    - frontend/e2e/support/auth.ts
    - frontend/e2e/support/clock.ts
    - frontend/e2e/tests/p01-auth.spec.ts
  modified:
    - frontend/src/App.tsx
    - frontend/src/index.css
    - frontend/src/components/AppLayout.tsx
    - frontend/src/components/ResponsiveList.tsx
    - frontend/src/pages/login/index.tsx
    - frontend/src/providers/dataProvider.ts
    - frontend/src/providers/i18n.ts
    - frontend/src/providers/i18n.test.ts
    - frontend/src/providers/locales/en.json
    - frontend/src/providers/locales/am.json
    - frontend/e2e/support/helpers.ts
    - docs/phases/P01-auth-roles-i18n.md
    - README.md

key-decisions:
  - "signOut awaits POST /api/auth/logout before publishing anonymous state so navigating immediately after logout never cancels refresh cookie deletion in flight."
  - "openNav waits for nav-sider or nav-menu-button before branching on mobile drawer toggle to prevent race conditions right after login navigation."

requirements-completed: [AUTH-01, AUTH-02, AUTH-03, AUTH-05, I18N-01]

coverage:
  - id: D1
    description: "Frontend Ethiopian calendar conversion and Amharic/English i18n parity"
    requirement: I18N-01
    verification:
      - kind: unit
        ref: "frontend/src/lib/ethiopianCalendar.test.ts#VT-01-01..02"
        status: pass
      - kind: unit
        ref: "frontend/src/providers/i18n.test.ts#VT-01-03"
        status: pass
    human_judgment: false
  - id: D2
    description: "Login, logout, RBAC nav filtering, 401/403/429 handling, user CRUD/deactivation, Amharic toggle, dual calendar, and mobile card layout"
    requirement: AUTH-01
    verification:
      - kind: e2e
        ref: "frontend/e2e/tests/p01-auth.spec.ts#E2E-01-01..13"
        status: pass
    human_judgment: false

completed: 2026-12-14
status: complete
---

# Plan 02-03 — Frontend Auth, RBAC Shell, Users Admin UI, Language & Calendar

Implemented the complete `P01` frontend (`ethiopianCalendar.ts`, `en.json`/`am.json` locales, memory-token `session.ts`, `authProvider`, `accessControl`, `dataProvider`, `<DualDate>`, `<Money>`, `<AppHeader>`, `<AppLayout>`, `/login`, `/dashboard`, `/profile`, `/floor`, `/users`) and verified all 13 `E2E-01` specs plus full `P00` regression across `desktop`, `tablet`, `mobile`, and `small` viewports.

## Verification

- `./scripts/verify-phase.ps1 -Phase P01` — exited 0:
  - Backend: build 0 warnings/errors, `dotnet format --verify-no-changes` clean, 47/47 unit tests passed (`Taza.Domain.Tests` 10 + `Taza.Application.Tests` 37).
  - Frontend: `npm run lint`, `npm run typecheck`, `npm run test:unit` (4/4 Vitest) passed.
  - Docker + Playwright: 43/43 `@P01` tests passed, 54/54 full regression (`@P00` + `@P01`) passed across all 4 viewports.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Logout navigation aborted `POST /api/auth/logout` in flight (`E2E-01-03`)**
- **Issue:** `signOut()` published `anonymous` synchronously before `POST /api/auth/logout` finished, causing Playwright's subsequent `page.goto('/dashboard')` to cancel cookie clearing on desktop.
- **Fix:** Bumped session generation and cleared `accessToken` immediately in `frontend/src/api/session.ts`, awaited `/api/auth/logout`, and published `anonymous` in `finally`.

**2. [Rule 1 - Timing] `openNav()` checked `trigger.isVisible()` before `<AppHeader>` mounted on narrow viewports**
- **Issue:** Immediately after `/dashboard` URL change, `openNav()` could skip clicking `nav-menu-button` before React committed `<AppHeader>`.
- **Fix:** Waited for `user-menu` in `loginAs` (`frontend/e2e/support/auth.ts`) and waited for `nav-sider` or `nav-menu-button` in `openNav` (`frontend/e2e/support/helpers.ts`).

## Self-Check: PASSED
