---
phase: 02-p01-auth-rbac-core-language-calendar
plan: "02"
subsystem: auth
tags: [identity, jwt, rbac, snapshot, rate-limit, openapi, efcore, tdd]

requires:
  - phase: 02-p01-auth-rbac-core-language-calendar
    plan: "01"
    provides: [9-role-enum, 38-permission-matrix, price-redaction, ethiopian-calendar]
provides:
  - ASP.NET Core Identity persistence with P01_AuthAndUsers migration
  - 15-min HMAC-SHA256 JWT issuance + hashed httpOnly refresh cookie rotation
  - Per-request UserAuthSnapshot validation with instant revocation on user mutations
  - TimeProvider-backed LoginRateLimiter (5 failures per 15 min -> 429 AUTH_RATE_LIMITED)
  - Belt-and-suspenders PermissionMatrix policies + TazaAuthorizationMiddlewareResultHandler
  - Auth/, Users/, and Profile/ vertical slices and Minimal API endpoints
  - 9-user Testing seed, MutableTimeProvider /api/test/clock, and regenerated schema.d.ts
affects: [02-03, P02, P03, P04, P12]

tech-stack:
  added:
    - Microsoft.AspNetCore.Identity.EntityFrameworkCore (10.0.16)
    - Microsoft.AspNetCore.Authentication.JwtBearer (10.0.16)
    - Microsoft.IdentityModel.JsonWebTokens (8.19.2)
    - Microsoft.Bcl.Cryptography (10.0.16)
  patterns:
    - "Minimal JWT claims (sub, unique_name, jti, security_stamp) checked against cached UserAuthSnapshot in OnTokenValidated"
    - "Single UserAdminMutations helper rotates SecurityStamp, revokes RefreshTokens, commits UoW, and evicts snapshot cache"

key-files:
  created:
    - backend/src/Taza.Application/Common/Behaviors/IUnitOfWork.cs
    - backend/src/Taza.Application/Common/Auth/UserAuthSnapshot.cs
    - backend/src/Taza.Application/Common/Auth/IUserAuthSnapshotStore.cs
    - backend/src/Taza.Application/Common/Auth/ILoginRateLimiter.cs
    - backend/src/Taza.Application/Common/Auth/ITokenService.cs
    - backend/src/Taza.Application/Common/Auth/IUserRepository.cs
    - backend/src/Taza.Application/Common/Auth/IRefreshTokenRepository.cs
    - backend/src/Taza.Application/Features/Auth/LoginHandler.cs
    - backend/src/Taza.Application/Features/Users/CreateUserHandler.cs
    - backend/src/Taza.Application/Features/Profile/UpdateMeHandler.cs
    - backend/src/Taza.Infrastructure/Auth/TazaUser.cs
    - backend/src/Taza.Infrastructure/Auth/RefreshToken.cs
    - backend/src/Taza.Infrastructure/Auth/JwtTokenService.cs
    - backend/src/Taza.Infrastructure/Auth/UserAuthSnapshotStore.cs
    - backend/src/Taza.Infrastructure/Auth/LoginRateLimiter.cs
    - backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261211113710_P01_AuthAndUsers.cs
    - backend/src/Taza.Api/Auth/AuthServiceCollectionExtensions.cs
    - backend/src/Taza.Api/Auth/CurrentUserHttpAdapter.cs
    - backend/src/Taza.Api/Auth/TazaAuthorizationMiddlewareResultHandler.cs
    - backend/src/Taza.Api/Auth/CookieHelper.cs
    - backend/src/Taza.Api/Testing/MutableTimeProvider.cs
    - backend/src/Taza.Api/Endpoints/AuthEndpoints.cs
    - backend/src/Taza.Api/Endpoints/UsersEndpoints.cs
    - backend/src/Taza.Api/Endpoints/ProfileEndpoints.cs
    - backend/tests/Taza.Application.Tests/Features/Auth/LoginHandlerTests.cs
    - backend/tests/Taza.Application.Tests/Features/Auth/LoginRateLimiterTests.cs
    - backend/tests/Taza.Application.Tests/Features/Users/UsersHandlersTests.cs
    - backend/tests/Taza.Application.Tests/Features/Profile/ProfileHandlersTests.cs
    - backend/tests/Taza.Application.Tests/Auth/AuthPolicyRegistrationTests.cs
  modified:
    - backend/src/Taza.Api/Program.cs
    - backend/src/Taza.Api/Endpoints/TestSupportEndpoints.cs
    - backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs
    - backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs
    - docs/decisions/versions.md
    - docker-compose.yml
    - frontend/src/api/schema.d.ts

key-decisions:
  - "Seeded 9 test users in IdentitySeedService use distinct display names (e.g. Garment Operator for garmentop) so user table cells show name and username without ambiguity."
  - "CookieOptions.Secure uses HttpContext.Request.IsHttps || !(Development || Testing) so Docker loopback HTTP works in test stacks while Production enforces HTTPS cookies."

requirements-completed: [AUTH-01, AUTH-02, AUTH-03, AUTH-04, AUTH-05, I18N-01]

coverage:
  - id: D1
    description: "Identity auth, refresh token rotation, and rate-limited login handlers"
    requirement: AUTH-01
    verification:
      - kind: unit
        ref: "backend/tests/Taza.Application.Tests/Features/Auth/LoginHandlerTests.cs#UT-01-14..16"
        status: pass
      - kind: unit
        ref: "backend/tests/Taza.Application.Tests/Features/Auth/LoginRateLimiterTests.cs#UT-01-22"
        status: pass
    human_judgment: false
  - id: D2
    description: "PermissionMatrix policies registered for all 38 permissions + RFC 7807 401/403 responses"
    requirement: AUTH-02
    verification:
      - kind: unit
        ref: "backend/tests/Taza.Application.Tests/Auth/AuthPolicyRegistrationTests.cs#UT-01-29"
        status: pass
    human_judgment: false
  - id: D3
    description: "Instant session invalidation on user deactivate, role/floor edit, and password reset via UserAuthSnapshot"
    requirement: AUTH-03
    verification:
      - kind: unit
        ref: "backend/tests/Taza.Application.Tests/Features/Users/UsersHandlersTests.cs#UT-01-23..26"
        status: pass
    human_judgment: false
  - id: D4
    description: "User profile preferences (am/en, ethiopian/gregorian) and Addis Ababa serverToday endpoint"
    requirement: AUTH-05
    verification:
      - kind: unit
        ref: "backend/tests/Taza.Application.Tests/Features/Profile/ProfileHandlersTests.cs#UT-01-27..28"
        status: pass
    human_judgment: false

completed: 2026-12-14
status: complete
---

# Plan 02-02 — Identity, JWT Auth, UserAuthSnapshot, Users & Profile API

Implemented the backend authentication and user administration slices in Clean Architecture (`Taza.Application`, `Taza.Infrastructure`, `Taza.Api`), wired ASP.NET Core Identity + PostgreSQL (`P01_AuthAndUsers` migration), added `UserAuthSnapshotStore` + `JwtBearerEvents.OnTokenValidated` for instant revocation, added the 9-user `IdentitySeedService` + `Testing`-only `/api/test/reset` and `/api/test/clock`, and regenerated `frontend/src/api/schema.d.ts` (663 lines) from `/openapi/v1.json`.

## Verification

- `dotnet build backend/Taza.sln` — 0 warnings, 0 errors.
- `dotnet format backend/Taza.sln --verify-no-changes` — clean.
- `dotnet test backend/Taza.sln --no-build` — Domain 10/10, Application 37/37.

## Deviations from Plan

- Added missing `using Microsoft.AspNetCore.Authorization;` in `AuthServiceCollectionExtensions.cs` so `IAuthorizationMiddlewareResultHandler` compiles under `.NET 10`.
- Updated `IdentitySeedService` seeded `Name` fields from raw usernames to human-readable display names (keeping exact `UserName`, roles, floors, and `Test@12345` password) so table rendering shows unique display names alongside usernames.

## Self-Check: PASSED
