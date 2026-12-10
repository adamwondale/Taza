# P00 – Walking Skeleton

**Goal:** an empty but fully wired system: backend, frontend, database, file store, test harness on four viewports, and CI. No business features.

**SRS refs:** §9, NFR-01, NFR-10. **Depends on:** nothing. **Out of scope:** login (P01), any business screen.

## Tasks

| ID | Task | Detail |
|---|---|---|
| T00-01 | Backend solution | Create `backend/Taza.sln` with the 4 src and 2 test projects from [02-backend-guide §1](../02-backend-guide.md#1-solution-layout). Nullable + warnings-as-errors. Pin package versions in `docs/decisions/versions.md` |
| T00-02 | Health endpoint | `GET /api/health` → `200 { "status": "ok", "version": "<assembly version>" }`. `GET /api/health/ready` checks the DB connection |
| T00-03 | Persistence | EF Core DbContext with Npgsql, first empty migration, snake_case naming, `TimeProvider` registered |
| T00-04 | Error pipeline | ProblemDetails middleware with `code` extension; `DomainError` + `Result<T>` types in Domain |
| T00-05 | Testing-only endpoints | `/api/test/reset` (stub: returns 204) registered only in `Testing` environment |
| T00-06 | Frontend app | Vite + React + TypeScript + Refine + `@refinedev/antd`. Routes: `/login` (placeholder page with logo and title "Taza"), `/` redirects to `/login`. Responsive layout shell (Sider ≥ lg, Drawer < lg) |
| T00-07 | i18n scaffold | react-i18next with `en.json` and `am.json` containing `app.title`; Noto Sans Ethiopic loaded |
| T00-08 | Docker | `docker-compose.yml` (dev) and `docker-compose.test.yml` (api in Testing env, postgres, minio, nginx serving built frontend on `http://localhost:8080`, `/api` proxied) |
| T00-09 | Playwright harness | 4 projects from [04-test-strategy §2](../04-test-strategy.md#2-viewports-playwright-projects); helpers `expectNoHorizontalScroll`, `expectTouchTarget`, `resetDb`, `expectProblem`; `baseURL` from env, default `http://localhost:8080` |
| T00-10 | Gate script | `scripts/verify-phase.ps1 -Phase PNN`: runs `dotnet test --filter Phase=PNN`, Vitest, `playwright test --grep @PNN`, then the full suites. Non-zero exit on any failure |
| T00-11 | CI | GitHub Actions: build backend, run unit tests, build frontend, run Vitest, start `docker-compose.test.yml`, run Playwright all projects, upload report artifact |

## Backend unit tests

`Taza.Domain.Tests` and `Taza.Application.Tests`, `[Trait("Phase","P00")]`.

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-00-01 | `ResultTests` | `Failure_WithCode_ExposesCodeAndIsNotSuccess` | Given `Result.Failure(new DomainError("ORDER_INVALID_TRANSITION","x"))` / When inspected / Then `IsSuccess` false and `Error.Code == "ORDER_INVALID_TRANSITION"` |
| UT-00-02 | `ResultTests` | `Success_WithValue_ExposesValue` | Given `Result.Success(5)` / Then `IsSuccess` true and `Value == 5` |
| UT-00-03 | `TestEndpointRegistrationTests` | `MapTestEndpoints_InProductionEnvironment_RegistersNothing` | Given an endpoint builder with environment `Production` / When `MapTestSupportEndpoints` runs / Then no route starting with `/api/test` exists |
| UT-00-04 | `TestEndpointRegistrationTests` | `MapTestEndpoints_InTestingEnvironment_RegistersReset` | Given environment `Testing` / Then route `POST /api/test/reset` exists |
| UT-00-05 | `ProblemDetailsMapperTests` | `Map_DomainErrorWithConflictCode_Returns409WithCode` | Given error `ORDER_INVALID_TRANSITION` / When mapped / Then status 409 and extension `code` equals it |
| UT-00-06 | `ProblemDetailsMapperTests` | `Map_ValidationError_Returns400WithFieldErrors` | Given a validation failure on `Title` / Then status 400, code `VALIDATION_FAILED`, `errors["title"]` present |

## Frontend utility tests (Vitest)

| ID | File | Test | Assertion |
|---|---|---|---|
| VT-00-01 | `src/providers/i18n.test.ts` | `en and am have identical key sets` | Recursive key lists of both JSON files are equal |

## E2E tests

Spec `e2e/tests/p00-skeleton.spec.ts`.

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-00-01 | `health endpoint reports ok` | `GET /api/health` | 200, `status: "ok"` | `@P00 @api` |
| E2E-00-02 | `readiness reports database connected` | `GET /api/health/ready` | 200 | `@P00 @api` |
| E2E-00-03 | `root redirects to login page with logo` | Open `/` | URL ends `/login`; `login-logo` visible; heading "Taza"; no horizontal scroll | `@P00` |
| E2E-00-04 | `unknown api route returns problem details` | `GET /api/does-not-exist` | 404 with `application/problem+json` | `@P00 @api` |
| E2E-00-05 | `layout shell uses drawer navigation below large screens` | Open `/login` placeholder layout route `/_shell` (test-only page) | On `desktop`: `nav-sider` visible. On tablet/mobile/small: `nav-menu-button` visible and opens `nav-drawer` | `@P00` |

**data-testid:** `login-logo`, `nav-sider`, `nav-menu-button`, `nav-drawer`.

## Exit checklist

- [x] All UT-00, VT-00, E2E-00 tests pass; E2E on all 4 projects
- [x] `docker compose -f docker-compose.test.yml up` starts the full stack from a clean clone
- [x] `scripts/verify-phase.ps1 -Phase P00` exits 0 on Windows and in [CI](https://github.com/adamwondale/Taza/actions/runs/48559720115)
- [x] CI green on `phase/P00-walking-skeleton`
- [x] `docs/decisions/versions.md` lists every pinned package

## Open questions

_(none yet)_
