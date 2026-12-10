---
phase: 02-p01-auth-rbac-core-language-calendar
plan: "01"
subsystem: auth
tags: [rbac, stj, openapi, ethiopian-calendar, tdd]

requires:
  - phase: 01-p00-walking-skeleton
    provides: [backend-solution, problem-details, time-provider, test-projects]
provides:
  - 9-role enum and floor rules
  - 38-permission catalog and role matrix
  - order transition/role table for RBAC consistency
  - [PriceField] JSON omission and OpenAPI optionality
  - Ethiopian/Gregorian calendar conversion and Addis Ababa clock helper
affects: [02-02, 02-03, P02, P03, P04, P11, P12]

actuals:
  tokens: 10800
  tasks: 3
  commits: 4

tech-stack:
  added: []
  patterns:
    - "System.Text.Json type-info modifier that resolves ICurrentUser inside ShouldSerialize"
    - "Static SRS permission matrix proven consistent with the order state table by test"

key-files:
  created:
    - backend/src/Taza.Domain/Users/Role.cs
    - backend/src/Taza.Domain/Users/FloorRules.cs
    - backend/src/Taza.Domain/Orders/OrderStatus.cs
    - backend/src/Taza.Domain/Orders/OrderStateMachine.cs
    - backend/src/Taza.Domain/Common/EthiopianCalendar.cs
    - backend/src/Taza.Domain/Common/TimeProviderExtensions.cs
    - backend/src/Taza.Application/Common/Auth/Permissions.cs
    - backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs
    - backend/src/Taza.Application/Common/Auth/ICurrentUser.cs
    - backend/src/Taza.Application/Common/Auth/PriceFieldAttribute.cs
    - backend/src/Taza.Application/Common/Models/PagedResult.cs
    - backend/src/Taza.Api/Serialization/PriceFieldJsonTypeInfoModifier.cs
    - backend/src/Taza.Api/Serialization/PriceFieldOpenApiSchemaTransformer.cs
    - backend/tests/Taza.Application.Tests/Common/Auth/PermissionMatrixTests.cs
    - backend/tests/Taza.Application.Tests/Common/Auth/OrderStateMachineConsistencyTests.cs
    - backend/tests/Taza.Application.Tests/Common/Auth/PriceFieldSerializationTests.cs
    - backend/tests/Taza.Domain.Tests/Common/EthiopianCalendarTests.cs
  modified:
    - backend/src/Taza.Api/Program.cs

key-decisions:
  - "SecondManager is the only holder of all 38 permissions; SystemAdmin deliberately holds users.manage only."
  - "Price permission is resolved per serialization call, never cached in JsonTypeInfo, to avoid cross-request leakage."
  - "OrderStateMachine declares only transition metadata in P01; Order.Apply arrives with P03."

patterns-established:
  - "Belt-and-suspenders RBAC: endpoint permission checks and transition role tables must agree, enforced by OrderStateMachineConsistencyTests."
  - "Financial redaction is fail-closed: missing HttpContext or anonymous caller omits [PriceField] properties entirely."

requirements-completed: [AUTH-02, AUTH-04, I18N-01]

coverage:
  - id: D1
    description: "9-role enum, floor defaults, and 38-string permission matrix with role sets"
    requirement: AUTH-02
    verification:
      - kind: unit
        ref: "backend/tests/Taza.Application.Tests/Common/Auth/PermissionMatrixTests.cs#UT-01-01..06"
        status: pass
    human_judgment: false
  - id: D2
    description: "Order transition table whose allowed roles equal the permission matrix for every non-system action"
    requirement: AUTH-02
    verification:
      - kind: unit
        ref: "backend/tests/Taza.Application.Tests/Common/Auth/OrderStateMachineConsistencyTests.cs"
        status: pass
    human_judgment: false
  - id: D3
    description: "[PriceField] properties omitted from JSON without prices.view and marked optional in OpenAPI"
    requirement: AUTH-04
    verification:
      - kind: unit
        ref: "backend/tests/Taza.Application.Tests/Common/Auth/PriceFieldSerializationTests.cs#UT-01-17..20"
        status: pass
    human_judgment: false
  - id: D4
    description: "Ethiopian calendar conversion with Pagume leap-year validation and 2020-2030 round trip"
    requirement: I18N-01
    verification:
      - kind: unit
        ref: "backend/tests/Taza.Domain.Tests/Common/EthiopianCalendarTests.cs#UT-01-07..13"
        status: pass
    human_judgment: false

duration: 55min
completed: 2026-12-10
status: complete
---

# Plan 02-01 — RBAC core, price redaction, and Ethiopian calendar

The domain and application layers now carry the full SRS role model: nine roles, floor defaults, fifteen order statuses, eighteen transition actions, and a 38-permission catalog. `PermissionMatrix` is the single source of truth, and the order state table is proven to agree with it for every non-system action. `[PriceField]` financial properties are omitted entirely from JSON unless the caller holds `prices.view`; the decision is resolved inside `ShouldSerialize` on every call, so a shared `JsonTypeInfo` never caches another caller's permission. The OpenAPI transformer removes those properties from `Required`. `EthiopianCalendar` converts in both directions with the `1723856` JDN epoch, validates Pagume 5/6 leap years, and round-trips every day from 2020 through 2030.

## Performance

- **Duration:** 55 min
- **Tasks:** 3
- **Files modified:** 18

## Task Commits

1. **Task 1: RBAC core** — `b1bee2d` (feat)
2. **Task 2: Price-field serialization + OpenAPI** — `3f43251` (feat)
3. **Task 3: Ethiopian calendar + clock helpers** — `006a96b` (feat)

The failing-test commit for all three tasks is `20ac1dd` (test).

## Verification

- `dotnet build backend/Taza.sln --no-incremental` — 0 warnings, 0 errors.
- `dotnet format backend/Taza.sln --verify-no-changes` — clean.
- `dotnet test backend/Taza.sln --filter "Phase=P00|Phase=P01"` — Domain 10/10, Application 19/19.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Test scaffolding] .NET 10 `OpenApiSchemaTransformerContext` has required members**
- **Found during:** Task 2 (Price-field serialization)
- **Issue:** Constructing the context with only `JsonTypeInfo` failed compilation because `DocumentName`, `ParameterDescription`, `JsonPropertyInfo`, and `ApplicationServices` are `required`.
- **Fix:** Initialized the required members with placeholder values in the test; assertions were unchanged.
- **Verification:** Full P01 filter passed.

### Additions

- Added `UT-01-21` (`Format` rendering in Amharic/English) beyond the planned 13 calendar tests to pin the exact `ኅዳር` spelling required by the UI.
- Added `All_ContainsEveryPermissionStringExactlyOnce` to guard the 38-permission catalog against accidental duplicates.
