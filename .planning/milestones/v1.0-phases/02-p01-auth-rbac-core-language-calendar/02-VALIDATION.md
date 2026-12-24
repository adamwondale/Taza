---
phase: "2"
slug: "p01-auth-rbac-core-language-calendar"
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-10"
validated: "2026-12-14"
---

# Phase 2 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P01 - Auth, RBAC Core, Language & Calendar`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10), Vitest (frontend utils), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vitest.config.ts` + `frontend/playwright.config.ts` (scaffolded in Phase 1 `P00`) |
| **Quick run command** | `dotnet test backend/Taza.sln --filter "Phase=P01"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P01` |
| **Estimated runtime** | ~10 seconds (unit + Vitest) / ~90 seconds (Docker + 4-viewport Playwright) |

---

## Sampling Rate

- **After every task commit:** Run `dotnet test backend/Taza.sln --filter "Phase=P01"` (backend tasks) or `npm --prefix frontend run test:unit && npm --prefix frontend run lint` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln && dotnet format backend/Taza.sln --verify-no-changes` and `npm --prefix frontend run test:unit`
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P01` (UT-01, VT-01, E2E-01 on all 4 viewports + P00 regression) must be green
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|
| 02-01-01 | 01 | 1 | AUTH-02 | T-02-01 | 9-role `PermissionMatrix` matches SRS §3 and aligns with `OrderStateMachine` | unit | `dotnet test backend/Taza.sln --filter "FullyQualifiedName~PermissionMatrixTests\|OrderStateMachineConsistencyTests"` | ✅ | ✅ green |
| 02-01-02 | 01 | 1 | AUTH-04 | T-02-02 | `[PriceField]` properties omitted completely from JSON when `!prices.view` and fail closed when `ICurrentUser` is null | unit | `dotnet test backend/Taza.sln --filter "FullyQualifiedName~PriceFieldSerializationTests"` | ✅ | ✅ green |
| 02-01-03 | 01 | 1 | I18N-01 | — | Gregorian ↔ Ethiopian conversion handles `Pagume 5/6` leap years across 2020–2030 | unit | `dotnet test backend/Taza.sln --filter "FullyQualifiedName~EthiopianCalendarTests"` | ✅ | ✅ green |
| 02-02-01 | 02 | 2 | AUTH-01, AUTH-03 | T-02-03, T-02-04 | Rate-limited login, JWT + `httpOnly` refresh cookie, `UserAuthSnapshot` blocks deactivated/reassigned users immediately | unit | `dotnet test backend/Taza.sln --filter "FullyQualifiedName~LoginHandlerTests\|LoginRateLimiterTests"` | ✅ | ✅ green |
| 02-02-02 | 02 | 2 | AUTH-02, AUTH-05 | T-02-01, T-02-05 | `/api/users` gated by `users.manage`, `PATCH /api/me` updates profile, `/api/test/reset` seeds 9 test users | e2e/api | `npx --prefix frontend playwright test --grep "@P01.*@api\|E2E-01-09\|E2E-01-10"` | ✅ | ✅ green |
| 02-03-01 | 03 | 3 | I18N-01 | — | Frontend `ethiopianCalendar.ts` parity with backend vectors, Amharic formatting, and `en`/`am` JSON key parity | unit | `npm --prefix frontend run test:unit && npm --prefix frontend run lint` | ✅ | ✅ green |
| 02-03-02 | 03 | 3 | AUTH-01, AUTH-02, AUTH-05, I18N-01 | T-02-05 | Login/logout, role-filtered menus, users admin drawer/cards, language switch, and dual calendar across 4 viewports | e2e | `npx --prefix frontend playwright test --grep "@P01"` | ✅ | ✅ green |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [x] `Phase 1 (P00)` execution artifacts (`backend/Taza.sln`, `frontend/`, `docker-compose.test.yml`, `scripts/verify-phase.ps1`) must exist before Phase 2 tasks run
- [x] `backend/tests/Taza.Domain.Tests/Common/EthiopianCalendarTests.cs` (`UT-01-07..13`)
- [x] `backend/tests/Taza.Application.Tests/Common/Auth/PermissionMatrixTests.cs` (`UT-01-01..06`) + `OrderStateMachineConsistencyTests.cs`
- [x] `backend/tests/Taza.Application.Tests/Common/Auth/PriceFieldSerializationTests.cs`
- [x] `backend/tests/Taza.Application.Tests/Features/Auth/LoginHandlerTests.cs` (`UT-01-14..16`) + `LoginRateLimiterTests.cs`
- [x] `frontend/src/lib/ethiopianCalendar.test.ts` (`VT-01-01..02`) + `frontend/src/providers/i18n.test.ts` (`VT-01-03`)
- [x] `frontend/e2e/tests/p01-auth.spec.ts` (`E2E-01-01..13`)

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Visual review of Amharic Ge'ez glyph rendering (`Noto Sans Ethiopic`) on mobile phones | I18N-01 | Automated tests verify DOM strings and zero scroll, not visual glyph legibility | Open `/dashboard` and `/users` on `360x640` with `am` active and confirm Ethiopic characters render crisply without fallback boxes |

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify or Wave 0 dependencies
- [x] Sampling continuity: no 3 consecutive tasks without automated verify
- [x] Wave 0 covers all MISSING references
- [x] No watch-mode flags
- [x] Feedback latency < 15s
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** validated (via `./scripts/verify-phase.ps1 -Phase P01`: 47 backend unit tests + 4 Vitest + 43 P01 + 54 full-regression Playwright tests passing)
