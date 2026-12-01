---
created: 2026-12-01T18:52:11.652Z
title: "Bootstrap backend RBAC skeleton for P00 and P01"
date: "2026-12-01"
area: auth
priority: P1
severity: major
files:
  - docs/02-backend-guide.md
  - docs/phases/P01-auth-roles-i18n.md
  - .planning/notes/backend-rbac-architecture.md
---

## Problem

Before building P01 auth/user endpoints and subsequent domain phases, the Clean Architecture solution needs its RBAC core wired consistently across `Domain`, `Application`, `Infrastructure`, and `Api` so permission checks, instant deactivation, price redaction, and feature-slice boundaries are enforced from the start.

## Solution

- [ ] Initialize GSD project structure if desired (`/gsd-new-project --auto @docs/00-master-plan.md`) and scaffold `backend/Taza.sln` (`Domain`, `Application`, `Infrastructure`, `Api`, `Domain.Tests`, `Application.Tests`) with vertical `Features/` / `Endpoints/` slices.
- [ ] Implement `Taza.Application/Common/Auth/` (`ICurrentUser`, `Permissions` constants, `PermissionMatrix` matching SRS §3, `[PriceField]` attribute).
- [ ] Wire `Taza.Api/Auth/` policy registration from `PermissionMatrix` and `CurrentUserHttpAdapter` for belt-and-suspenders enforcement (route policies + handler-level `ICurrentUser` checks).
- [ ] Implement `UserAuthSnapshot` cache + `JwtBearerEvents.OnTokenValidated` check in `Taza.Infrastructure/Auth/`, and invalidate the snapshot from `Users` deactivate / role-change / password-reset handlers.
- [ ] Add `System.Text.Json` `DefaultJsonTypeInfoResolver` modifier in `Taza.Api/Serialization/` to omit `[PriceField]` properties completely when `!currentUser.HasPermission(Permissions.PricesView)`.
- [ ] Add `PermissionMatrix` tests (`UT-01-01..06`) plus a consistency test proving `OrderStateMachine` role rules align with `PermissionMatrix`.
