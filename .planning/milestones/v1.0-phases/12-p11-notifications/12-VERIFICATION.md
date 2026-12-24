---
phase: 12
slug: p11-notifications
status: passed
verified: "2026-12-23"
score: 3/3
---

# Phase 12 (`P11 - Notifications`) Verification

## Success Criteria

| # | Criterion | Status | Evidence |
|---|---|---|---|
| 1 | Business mutations persist `NotificationOutbox` rows in the same `IUnitOfWork` transaction; Hangfire reliably processes retries and dispatches localized, price-safe messages (zero ETB amounts for designers/floor roles) to SignalR `/hubs/notifications` (`user:{userId}` groups) and `Telegram.Bot`. | PASS | `UT-11-01..09`, `UT-11-16`; `E2E-11-02`, `E2E-11-03`, `E2E-11-04` passed across all 4 viewports; `SEED-261201-xbp` satisfied via strictly non-priced `NotificationPushDto`. |
| 2 | Real-time alerts increment `notif-bell` and invalidate Refine queries within 5 seconds without page reload, and users can pair/unlink Telegram via 15-minute `t.me/` deep links (QR on desktop, link on mobile) and manage non-critical mute toggles while critical alerts remain locked. | PASS | `UT-11-10..11`; `E2E-11-01`, `E2E-11-07`, `E2E-11-08`, `E2E-11-09`, `E2E-11-10` passed across all 4 viewports. |
| 3 | Hangfire runs daily `08:00 EAT` reminders (2-day/passed deadlines, 3-day stale client design approvals, daily Accountant overdue credit) and weekly Monday SM summaries, verifiable via `Testing`-only `POST /api/test/jobs/{name}` hooks. | PASS | `UT-11-12..15`; `E2E-11-05`, `E2E-11-06` passed across all 4 viewports. |

## Test & Gate Summary

- `dotnet build backend/Taza.sln`: **0 warnings, 0 errors**
- `dotnet format backend/Taza.sln --verify-no-changes`: **exit 0**
- `dotnet test backend/Taza.sln --no-build --filter "Phase=P11"`: **17/17** `Taza.Domain.Tests`, **5/5** `Taza.Application.Tests` (**22/22**)
- `dotnet test backend/Taza.sln --no-build`: **179/179** `Taza.Domain.Tests`, **109/109** `Taza.Application.Tests` (**288/288**)
- Frontend `lint`, `typecheck`, `test:unit`: **4/4** Vitest tests passed
- Full `P00`–`P11` E2E regression (`464` tests across 4 viewports):
  - `task-1471`: **463/464 passed**; 1 failure in `[small] E2E-06-02` where `.app-header-title` overlapped `notifications-button` at `360x640`.
  - Fixed CSS truncation/flex-shrink in `frontend/src/index.css` and rebuilt `nginx`.
  - `task-1487`: re-ran `[small] E2E-06-02` (**1/1**, `18.0s`) and `[small] E2E-11-10` (**1/1**, `6.4s`).
- `git diff -- frontend/src/theme.ts`: **empty** (untouched)
- Telegram bot token sourced strictly from environment/config; never committed.
- Pinned packages recorded in `docs/decisions/versions.md`: `Hangfire.AspNetCore 1.8.25`, `Hangfire.PostgreSql 1.21.1`, `Telegram.Bot 22.5.0`, `Newtonsoft.Json 13.0.4` (CVE fix), `@microsoft/signalr 10.0.0`, `qrcode.react 4.2.0`.

## Result

**PASS** — Phase 12 (`P11 - Notifications`) meets all spec and roadmap requirements.
