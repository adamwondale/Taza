---
phase: 12-p11-notifications
plan: 03
subsystem: notifications-frontend
tags:
  - notifications
  - frontend
  - signalr
  - telegram
  - qrcode
  - playwright
  - e2e
status: complete
requires:
  - 12-02
provides:
  - Pinned @microsoft/signalr 10.0.0 and qrcode.react 4.2.0 recorded in docs/decisions/versions.md
  - API client extensions (markAllNotificationsRead, createTelegramLink, deleteTelegramLink, updateNotificationSettings) and Me contract updates
  - EN/AM locale parity for notifications, mark-all-read, Telegram linking, and mute preferences
  - SignalR real-time hook (useNotificationsHub) using strictly in-memory access token, Refine invalidation, and AntD toast
  - AppHeader bell/badge/drawer updates with all P11 data-testids plus legacy notifications-button/notifications-list compatibility
  - Profile page Telegram link card (desktop-only QR) and critical-safe notification mute toggles
  - 4-viewport Playwright E2E suite frontend/e2e/tests/p11-notifications.spec.ts (E2E-11-01..10)
  - Root-cause fix wiring NotificationDispatcher/INotificationPusher into AssignTicketHandler for ticket_assigned alerts
affects:
  - full P11 verification gate (./scripts/verify-phase.ps1 -Phase P11 left to orchestrator)
tech-stack:
  added:
    - "@microsoft/signalr 10.0.0"
    - "qrcode.react 4.2.0"
  patterns:
    - In-memory SignalR accessTokenFactory via getAccessToken() (never localStorage)
    - Desktop-only QR rendering (>= 768px) and rel="noopener noreferrer" + https://t.me/ URL validation
    - Legacy data-testid preservation (notifications-button, notifications-list) alongside P11 testids
key-files:
  created:
    - frontend/src/hooks/useNotificationsHub.ts
    - frontend/e2e/tests/p11-notifications.spec.ts
  modified:
    - docs/decisions/versions.md
    - frontend/package.json
    - frontend/package-lock.json
    - frontend/src/api/session.ts
    - frontend/src/api/contracts.ts
    - frontend/src/api/notifications.ts
    - frontend/src/api/profile.ts
    - frontend/src/providers/locales/en.json
    - frontend/src/providers/locales/am.json
    - frontend/src/components/AppHeader.tsx
    - frontend/src/pages/profile/index.tsx
    - frontend/src/index.css
    - backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs
    - .planning/phases/12-p11-notifications/12-VALIDATION.md
decisions:
  - "Exposed getAccessToken() from frontend/src/api/session.ts so useNotificationsHub reads the strictly in-memory JWT without touching localStorage."
  - "Kept legacy data-testid='notifications-button' (wrapper span) and data-testid='notifications-list' (drawer inner div) alongside P11 testids (notif-bell, notif-count, notif-drawer, notif-item, notif-mark-all) to preserve P05/P06 selector compatibility."
  - "Locale files live at frontend/src/providers/locales/en.json and am.json (existing repo location)."
  - "Wired AssignTicketHandler with optional NotificationDispatcher?/INotificationPusher? so assigning floor workers emits ticket_assigned with zero amounts (caught by E2E-11-03)."
metrics:
  tasks: 2
  completed: "2026-12-23"
---

# Phase 12 Plan 03: Notifications Frontend & E2E Summary

Implemented the P11 Notifications frontend (`T11-03`, `T11-08`), pinned `@microsoft/signalr` `10.0.0` & `qrcode.react` `4.2.0`, authored the 4-viewport Playwright E2E suite (`E2E-11-01..10`), and verified all 34 `@P11` test runs green against `docker-compose.test.yml`. Left full `P00`–`P11` regression (`./scripts/verify-phase.ps1 -Phase P11`) and git commit to the orchestrator (`12-03-03` remains pending in `12-VALIDATION.md`).

## What Was Built

### Task 12-03-01: Packages, API Clients, EN/AM Parity & E2E Spec
- **Packages pinned & recorded in `docs/decisions/versions.md`:** `@microsoft/signalr` `10.0.0`, `qrcode.react` `4.2.0` (`0` vulnerabilities).
- **API & session:** Exported `getAccessToken()` from `frontend/src/api/session.ts`, extended `Me` + added `TelegramLinkResponse` in `contracts.ts`, added `markAllNotificationsRead()` in `notifications.ts`, and added `createTelegramLink()`, `deleteTelegramLink()`, and `updateNotificationSettings()` in `profile.ts`.
- **Locales (`frontend/src/providers/locales/en.json` & `am.json`):** Added `notifications.markAllRead`, `profile.telegram.*`, and `profile.notificationSettings.*` (all 22 notification type labels) with exact key parity (`i18n.test.ts` green).
- **E2E spec (`frontend/e2e/tests/p11-notifications.spec.ts`):** Covers `E2E-11-01..10` with exact tags (`@P11`, `@floor`, `@api`) and all 8 required P11 `data-testid`s.

### Task 12-03-02: SignalR Hook, AppHeader & Profile Cards
- **`frontend/src/hooks/useNotificationsHub.ts`:** Connects to `/hubs/notifications` using in-memory `accessTokenFactory` and `.withAutomaticReconnect()`, handles `"notification"` events by updating local state, invalidating Refine `orders`/`stock`/`notifications` queries, and showing an AntD toast. Stops cleanly on unmount/logout.
- **`frontend/src/components/AppHeader.tsx`:** Wired `useNotificationsHub`, added `notif-bell`, `notif-count` (hidden when `0`), `notif-drawer` (full-width on mobile/small with wrapping and zero horizontal scroll), `notif-item`, and `notif-mark-all`, while preserving legacy `notifications-button` and `notifications-list`.
- **`frontend/src/pages/profile/index.tsx`:** Added Telegram Link card (`telegram-link` with `https://t.me/` validation + `rel="noopener noreferrer"`, unlink action, and desktop-only `telegram-qr` rendered via `QRCodeSVG` only when `>= 768px`) and Notification Preferences card (`mute-<type>` switches with critical types disabled and wrapped in an AntD `Tooltip`).
- **`frontend/src/index.css`:** Added wrapping and badge/settings layout styles. `frontend/src/theme.ts` was NOT touched.

## Verification Results

1. **Frontend Lint:** `npm.cmd --prefix frontend run lint` → **exit 0** (0 errors, 0 warnings).
2. **Frontend Typecheck:** `npm.cmd --prefix frontend run typecheck` → **exit 0**.
3. **Frontend Unit Tests:** `npm.cmd --prefix frontend run test:unit` → **2/2 files, 4/4 tests passed** (`i18n.test.ts`, `ethiopianCalendar.test.ts`).
4. **Frontend Build:** `npm.cmd --prefix frontend run build` → **exit 0**.
5. **Theme Guard:** `git diff -- frontend/src/theme.ts` → **empty**.
6. **Backend Fix Build/Tests/Format:** `dotnet build backend/Taza.sln --disable-build-servers -m:1` → **0 warnings, 0 errors**; `dotnet test --filter "Phase=P08|Phase=P11"` → **Domain 38/38 passed, Application 11/11 passed**; `dotnet format --verify-no-changes --no-restore` → **exit 0**.
7. **Docker Test Stack:** `docker compose -f docker-compose.test.yml up -d --build --wait --wait-timeout 120` → all 4 containers (`postgres`, `minio`, `api`, `nginx`) healthy.
8. **Targeted `@P11` E2E:**
   - First full pass after fixing routes/clock/AssignTicket: **30/34 passed** (`E2E-11-01..07`, `E2E-11-09`, `E2E-11-10` all green across all 4 viewports).
   - Fixed `E2E-11-08` seed order conflict (`order-sample-approved-ready` after stock depleted to 0) by using `deadline_in_two_days` as the 3rd notification.
   - `npm.cmd --prefix frontend run test:e2e -- --grep "E2E-11-08"` → **4/4 passed** (desktop, tablet, mobile, small). Total: **34/34 `@P11` tests green**.

## Deviations from Plan

- **[Rule 1 - Bug] Wired `AssignTicketHandler` notifications:** `E2E-11-03` revealed `AssignTicketHandler` in `backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs` was not yet emitting `NotificationTypes.TicketAssigned`. Wired optional `NotificationDispatcher?` and `INotificationPusher?` parameters matching the Plan 02 bridge pattern, keeping existing unit test constructors compatible.
- **Locale file path:** Used existing `frontend/src/providers/locales/{en,am}.json` instead of non-existent `frontend/src/locales/`.
- **Deferred to orchestrator:** Full `P00`–`P11` regression (`./scripts/verify-phase.ps1 -Phase P11`, row `12-03-03`) and git commit were intentionally left to the orchestrator.

## Self-Check: PASSED

- All created/modified files exist and compile cleanly.
- `12-VALIDATION.md` rows `12-03-01` and `12-03-02` updated to `✅ green` (`12-03-03` kept pending for orchestrator).
- `frontend/src/theme.ts` is untouched and no Telegram bot tokens or `localStorage` tokens were introduced.
