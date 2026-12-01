---
title: "Backend & RBAC Architecture Decisions"
date: "2026-12-01"
context: "Exploration of backend structure starting with role-based access control (building on docs/02-backend-guide.md and docs/phases/P01-auth-roles-i18n.md)"
promoted: false
---

# Backend & RBAC Architecture Decisions

## Context

Starting implementation from the blueprint in `docs/02-backend-guide.md` and `docs/phases/P01-auth-roles-i18n.md` (ASP.NET Core .NET 10 Clean Architecture, static `PermissionMatrix`, 9 roles, floor-scoped checks, and price redaction).

## Key Decisions

1. **Belt-and-suspenders authorization boundary (`Api` + `Application`)**
   - `Taza.Api` enforces coarse ASP.NET Core authorization policies on every endpoint (one policy per permission in `PermissionMatrix`, e.g., `orders.create`, `users.manage`).
   - `Taza.Application` handlers inject `ICurrentUser` (`UserId`, `Role`, `Floor`, `Permissions`) and enforce permission checks, floor matching (`ticket.Floor == currentUser.Floor`), and assignment/ownership rules directly inside use cases.
   - `Taza.Application.Tests` can inject a fake `ICurrentUser` and prove all RBAC, floor, and ownership rules without HTTP or database I/O.

2. **Lightweight JWT + per-request cached `UserAuthSnapshot` validation**
   - Access tokens stay lightweight (15 min lifetime; refresh tokens 12h or 30d on remembered devices).
   - On each authenticated request (`JwtBearerEvents.OnTokenValidated`), the API checks a cached `UserAuthSnapshot` (`IsActive`, `Role`, `Floor`, `SecurityStamp`).
   - User mutations in `Features/Users/` (deactivate, role/floor change, password reset) immediately invalidate/update the cached snapshot so revoked or reassigned users lose access right away instead of waiting out the 15-minute JWT window.

3. **Zero-leak price redaction (`[PriceField]` + `System.Text.Json` contract modifier)**
   - Money fields on shared DTOs are tagged with `[PriceField]`.
   - A `System.Text.Json` `DefaultJsonTypeInfoResolver` modifier inspects `ICurrentUser.HasPermission("prices.view")` and sets `ShouldSerialize = (_, _) => false` on `[PriceField]` properties when the caller lacks `prices.view`.
   - Properties are omitted completely from JSON (never `null`, matching `docs/02-backend-guide.md` §4) while preserving a single OpenAPI schema for `npm run gen:api`.

4. **Vertical feature slices inside Clean Architecture layers**
   - Inside `Taza.Application` and `Taza.Api`, code is organized by vertical capability (`Auth/`, `Users/`, `Profile/`, later `Orders/`, `Inventory/`, `Billing/`) rather than horizontal technical folders.

## Target Skeleton (Starting with P01)

```text
backend/src/
├── Taza.Domain/
│   ├── Users/                # Role enum, Floor, User domain rules
│   └── Orders/               # OrderStateMachine (Role + state transitions)
├── Taza.Application/
│   ├── Common/
│   │   ├── Auth/             # ICurrentUser, Permissions constants, PermissionMatrix, [PriceField]
│   │   └── Behaviors/        # Result<T>, DomainError, IUnitOfWork
│   └── Features/
│       ├── Auth/             # Login, Refresh, Logout handlers + validators
│       ├── Users/            # List, Create, Update, Deactivate, ResetPassword + snapshot invalidation
│       └── Profile/          # UpdateMe (language, calendarPref)
├── Taza.Infrastructure/
│   ├── Auth/                 # Identity, JWT + RefreshToken store, cached UserAuthSnapshot validator
│   └── Persistence/          # EF Core DbContext, migrations
└── Taza.Api/
    ├── Auth/                 # Policy registration from PermissionMatrix, CurrentUserHttpAdapter
    ├── Serialization/        # System.Text.Json modifier omitting [PriceField] when !prices.view
    └── Endpoints/            # Feature endpoint groups: Auth/, Users/, Profile/
```

## Consistency Guardrail to Maintain

- Add a unit test verifying that role allowances in `Taza.Domain.Orders.OrderStateMachine` never contradict `Taza.Application.Common.Auth.PermissionMatrix`.
