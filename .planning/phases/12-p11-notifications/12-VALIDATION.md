---
phase: "12"
slug: "p11-notifications"
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-23"
---

# Phase 12 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P11 - Notifications: In-App Real Time, Telegram, Reminders`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10, `FakeTimeProvider`), Vitest (frontend utils + i18n parity), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vitest.config.ts` + `frontend/playwright.config.ts` |
| **Quick run command** | `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P11"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P11` |
| **Estimated runtime** | ~10 seconds (unit + Vitest) / ~40 minutes (Docker + full 4-viewport Playwright `P00`–`P11`) |

---

## Sampling Rate

- **After every task:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1 --filter "Phase=P11"` (backend tasks) or `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` (Waves 1–2) and `npm --prefix frontend run build` (Wave 3)
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P11` must exit `0`
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Spec Tasks / Test IDs Covered | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| `12-01-01` | 01 | 1 | `NOTF-01`, `NOTF-02` | `T-12-01` | `T11-01`, `T11-02`, `T11-05`, `T11-06`, `UT-11-01`..`09` | `NotificationOutbox`, `TelegramLinkToken`, `NotificationRecipientResolver` (full §5.11 matrix), `NotificationTemplates` (EN/AM, ends with link, zero `"ETB"` for designers/floor), critical mute enforcement | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P11"` | ✅ | ✅ green |
| `12-01-02` | 01 | 1 | `NOTF-01`, `NOTF-02` | `T-12-02` | `T11-04`, `UT-11-10`, `UT-11-11` | `TelegramLinkToken` 15-min expiry (`TimeProvider`) and one-time consumption | unit | `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P11|Phase=P10|Phase=P09|Phase=P08|Phase=P07|Phase=P06|Phase=P05|Phase=P04|Phase=P03|Phase=P02|Phase=P01|Phase=P00"` | ✅ | ✅ green |
| `12-02-01` | 02 | 2 | `NOTF-01`, `NOTF-02` | `T-12-03`, `T-12-04` | `T11-01`, `T11-04`, `T11-07`, `UT-11-12`..`16` | Outbox delivery + Telegram retry keeping in-app record, scheduled reminders (`deadline+2`, `decision+3`, `overdue` daily Accountant / Monday SM), `ITelegramSender` abstraction, token only from env/config | unit | `dotnet test backend/tests/Taza.Application.Tests --disable-build-servers -m:1 --filter "Phase=P11"` | ✅ | ✅ green |
| `12-02-02` | 02 | 2 | `NOTF-01`, `NOTF-02` | `T-12-05`, `T-12-SC` | `T11-01`..`07`, `SEED-261201-xbp` | Pin Hangfire/Telegram.Bot in `docs/decisions/versions.md`, `P11_Notifications` migration, SignalR `/hubs/notifications` (`user:{userId}` group, `?access_token=` JWT, non-priced `NotificationPushDto`), `/api/me/telegram-link`, `/api/telegram/webhook`, `/api/me/notification-settings`, `/api/notifications/read-all`, `Testing`-only `POST /api/test/jobs/{name}` & `GET /api/test/outbox`, FK-safe `ResetAsync` | build + unit + format | `dotnet build backend/Taza.sln --disable-build-servers -m:1; dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1; dotnet format backend/Taza.sln --verify-no-changes --no-restore` | ✅ | ✅ green |
| `12-03-01` | 03 | 3 | `NOTF-01`, `NOTF-02` | `T-12-06`, `T-12-SC` | `VT-01-03` (parity), `E2E-11-01`..`10` (spec) | Pin `@microsoft/signalr` `10.x` & `qrcode.react` `4.2.0` in `docs/decisions/versions.md`, API client, `en.json`/`am.json` parity, TDD E2E spec `p11-notifications.spec.ts` | unit + lint + typecheck | `npm --prefix frontend run test:unit; npm --prefix frontend run lint; npm --prefix frontend run typecheck` | ✅ | ✅ green |
| `12-03-02` | 03 | 3 | `NOTF-01`, `NOTF-02` | `T-12-06`, `T-12-07` | `T11-03`, `T11-08` | SignalR client hook (toast + Refine invalidate), `AppHeader` (`notif-bell`, `notif-count`, `notif-drawer`, `notif-item`, `notif-mark-all` preserving legacy testids), Profile `telegram-link` + desktop-only `telegram-qr` + `mute-<type>` toggles, `theme.ts` untouched | lint + typecheck + build | `npm --prefix frontend run lint; npm --prefix frontend run typecheck; npm --prefix frontend run test:unit; npm --prefix frontend run build` | ✅ | ✅ green |
| `12-03-03` | 03 | 3 | `NOTF-01`, `NOTF-02` | `T-12-05`, `T-12-06` | `E2E-11-01`..`10` + `P00`..`P10` | 4-viewport Playwright pass, zero horizontal scroll, real-time bell update `<5s`, full regression gate | full gate | `./scripts/verify-phase.ps1 -Phase P11` | ✅ | ✅ green |

---

## Complete Traceability Matrix

### Spec Tasks (`T11-01..08`) — 8 / 8 Mapped

- `T11-01` → `12-01-01`, `12-02-01`, `12-02-02`
- `T11-02` → `12-01-01`
- `T11-03` → `12-02-02`, `12-03-02`
- `T11-04` → `12-01-02`, `12-02-01`, `12-02-02`
- `T11-05` → `12-01-01`
- `T11-06` → `12-01-01`, `12-02-02`, `12-03-02`
- `T11-07` → `12-02-01`, `12-02-02`
- `T11-08` → `12-03-01`, `12-03-02`

### Backend Unit Tests (`[Trait("Phase", "P11")]`) — 16 / 16 Mapped

- `UT-11-01..11` → `12-01` (`Taza.Domain.Tests`)
- `UT-11-12..16` → `12-02` (`Taza.Application.Tests`)

### E2E Tests (`frontend/e2e/tests/p11-notifications.spec.ts`) — 10 / 10 Mapped

`E2E-11-01..10` → `12-03`

### Required `data-testid`s — 8 / 8 Mapped

`notif-bell`, `notif-count`, `notif-drawer`, `notif-item`, `notif-mark-all`, `telegram-link`, `telegram-qr`, `mute-<type>`.

---

## Exit Checklist

- [x] All `UT-11-01..16`, `E2E-11-01..10` pass on 4 viewports + full `P00`–`P10` regression
- [x] Telegram bot token only from environment/secret store; never committed
- [x] SignalR payloads strictly non-priced / user-scoped (`SEED-261201-xbp`)
- [x] `frontend/src/theme.ts` untouched
