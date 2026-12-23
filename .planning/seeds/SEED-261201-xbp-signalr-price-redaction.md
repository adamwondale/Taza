---
id: SEED-261201-xbp
status: resolved
planted: 2026-12-01
planted_during: pre-project-exploration
trigger_when: when starting P11 notifications and SignalR hubs
scope: small
---

# SEED-261201-xbp: SignalR price-redaction guard for real-time broadcasts

## Why This Matters

HTTP endpoints omit `[PriceField]` properties via the `System.Text.Json` contract modifier when the caller lacks `prices.view`. However, SignalR hubs push updates to connected clients outside a normal HTTP request/response cycle—if a hub broadcasts shared order or invoice DTOs, floor staff and designers could receive money fields over WebSockets unless SignalR payloads are explicitly stripped or non-priced.

## When to Surface

**Trigger:** when starting P11 notifications and SignalR hubs

This seed will surface during `/gsd-new-milestone` or P11 planning when SignalR notification hubs are designed.

## Scope Estimate

**Small** — Enforce non-priced notification DTOs for SignalR events or apply per-connection `[PriceField]` filtering/group separation by `prices.view` permission.

## Breadcrumbs

- `docs/02-backend-guide.md`
- `docs/phases/P11-notifications.md`
- `.planning/notes/backend-rbac-architecture.md`

## Notes

_Captured from backend RBAC exploration on 2026-12-01. Ensure SignalR hub serialization and notification payloads never bypass the `prices.view` redaction boundary._
