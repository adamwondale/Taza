---
phase: "1"
slug: "p00-walking-skeleton"
status: verified
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-10"
---

# Phase 1 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P00 - Walking Skeleton`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10), Vitest (frontend utils), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vite.config.ts` + `frontend/playwright.config.ts` (created in `01-01`..`01-03`) |
| **Quick run command** | `dotnet test backend/Taza.sln --filter "Phase=P00"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P00` |
| **Estimated runtime** | ~10 seconds (unit + Vitest) / ~90 seconds (Docker + 4-viewport Playwright) |

---

## Sampling Rate

- **After every task commit:** Run `dotnet test backend/Taza.sln --filter "Phase=P00"` (backend tasks) or `npm --prefix frontend run test:unit && npm --prefix frontend run lint` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln && dotnet format backend/Taza.sln --verify-no-changes` and `npm --prefix frontend run test:unit`
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P00` (UT-00, VT-00, E2E-00 on all 4 viewports) must be green
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|
| 01-01-01 | 01 | 1 | SKEL-01 | — | Clean Architecture solution builds cleanly with warnings as errors and pinned versions | unit/build | `dotnet build backend/Taza.sln` | ✅ yes | ✅ green |
| 01-01-02 | 01 | 1 | SKEL-02 | T-01-01 | `Result`/`DomainError` and `ProblemDetailsMapper` map domain/validation errors cleanly | unit | `dotnet test backend/Taza.sln --filter "FullyQualifiedName~ResultTests\|ProblemDetailsMapperTests"` | ✅ yes | ✅ green |
| 01-01-03 | 01 | 1 | SKEL-02 | T-01-02 | `/api/test/reset` registered in `Testing` only (zero `/api/test/*` routes in `Production`) | unit | `dotnet test backend/Taza.sln --filter "Phase=P00"` | ✅ yes | ✅ green |
| 01-02-01 | 02 | 2 | SKEL-04 | — | `en.json` and `am.json` maintain key parity and ESLint blocks literal UI strings | unit/lint | `npm --prefix frontend run test:unit && npm --prefix frontend run lint` | ✅ yes | ✅ green |
| 01-02-02 | 02 | 2 | SKEL-04 | — | Vite + Refine + AntD 5 shell compiles strictly and OpenAPI client generates cleanly | build | `npx --prefix frontend tsc --noEmit && npm --prefix frontend run build` | ✅ yes | ✅ green |
| 01-03-01 | 03 | 3 | SKEL-03 | T-01-03 | Docker Compose stack (`nginx`, `api`, `postgres`, `minio`) starts with `TZ=Africa/Addis_Ababa` | integration | `docker compose -f docker-compose.test.yml up -d --build --wait` | ✅ yes | ✅ green |
| 01-03-02 | 03 | 3 | SKEL-03, SKEL-04 | T-01-02 | Health/readiness, 404 ProblemDetails, `/login`, and `/_shell` pass across 4 viewports | e2e | `./scripts/verify-phase.ps1 -Phase P00` | ✅ yes | ✅ green |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [x] `backend/Taza.sln` + `Directory.Build.props` + `.editorconfig` + `docs/decisions/versions.md` (`T00-01`)
- [x] `backend/tests/Taza.Domain.Tests/Common/ResultTests.cs` (`UT-00-01..02`)
- [x] `backend/tests/Taza.Application.Tests/Endpoints/TestEndpointRegistrationTests.cs` (`UT-00-03..04`)
- [x] `backend/tests/Taza.Application.Tests/Errors/ProblemDetailsMapperTests.cs` (`UT-00-05..06`)
- [x] `frontend/src/providers/i18n.test.ts` (`VT-00-01`)
- [x] `frontend/e2e/tests/p00-skeleton.spec.ts` (`E2E-00-01..05`)

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Visual confirmation of CI green run on GitHub Actions | SKEL-04 | Requires remote GitHub runner push/PR trigger | Push `phase/P00-walking-skeleton` branch and verify workflow `.github/workflows/ci.yml` completes green |

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify or Wave 0 dependencies
- [x] Sampling continuity: no 3 consecutive tasks without automated verify
- [x] Wave 0 covers all MISSING references
- [x] No watch-mode flags
- [x] Feedback latency < 15s
- [x] `nyquist_compliant: true` set in frontmatter

**Automated verification:** [Phase gate and regression passed](https://github.com/adamwondale/Taza/actions/runs/48559720115).
