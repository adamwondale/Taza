---
phase: 12-p11-notifications
plan: 02
subsystem: notifications-backend
tags:
  - notifications
  - hangfire
  - signalr
  - telegram
  - ef-core
  - seed-261201-xbp
status: complete
requires:
  - 12-01
provides:
  - NotificationDispatcher, NotificationOutboxProcessor, and NotificationJobs (daily 08:00 EAT reminders)
  - TelegramBotSender (Telegram.Bot 22.5.0) reading token strictly from config/env with safe no-op fallback
  - SignalR NotificationHub at /hubs/notifications with user:{userId} groups, ?access_token= JWT auth, and strictly non-priced NotificationPushDto
  - EF Core migration P11_Notifications (notification_outbox, telegram_link_tokens, asp_net_users.notification_muted_types)
  - Endpoints for Telegram deep-link/webhook/unlink, mute settings, mark-all-read, and Testing-only job/outbox endpoints
  - Optional NotificationDispatcher/INotificationPusher bridge on existing P05-P09 emit sites preserving exact English titles and AT-14 deduplication
affects:
  - frontend (Wave 3 SignalR client, AppHeader, Profile Telegram link & mute toggles)
tech-stack:
  added:
    - Hangfire.AspNetCore 1.8.25
    - Hangfire.PostgreSql 1.21.1
    - Telegram.Bot 22.5.0
    - Newtonsoft.Json 13.0.4 (transitive security pin for GHSA-5crp-9r3c-p9vr)
  patterns:
    - Strictly non-priced NotificationPushDto over SignalR (SEED-261201-xbp)
    - Optional NotificationDispatcher?/INotificationPusher? constructor parameters keeping existing handler unit tests zero-change compatible
    - Independent SaveChanges per outbox item so Telegram failures never roll back delivered in-app Notification rows
key-files:
  created:
    - backend/src/Taza.Application/Features/Notifications/INotificationOutboxRepository.cs
    - backend/src/Taza.Application/Features/Notifications/ITelegramSender.cs
    - backend/src/Taza.Application/Features/Notifications/INotificationPusher.cs
    - backend/src/Taza.Application/Features/Notifications/NotificationDispatcher.cs
    - backend/src/Taza.Application/Features/Notifications/NotificationOutboxProcessor.cs
    - backend/src/Taza.Application/Features/Notifications/NotificationJobs.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationOutboxRepository.cs
    - backend/src/Taza.Infrastructure/Notifications/TelegramSender.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261223064856_P11_Notifications.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261223064856_P11_Notifications.Designer.cs
    - backend/src/Taza.Api/Hubs/NotificationHub.cs
    - backend/src/Taza.Api/Hubs/SignalRNotificationPusher.cs
    - backend/src/Taza.Api/Endpoints/TelegramWebhookEndpoints.cs
    - backend/tests/Taza.Application.Tests/Features/Notifications/OutboxTests.cs
    - backend/tests/Taza.Application.Tests/Features/Notifications/ReminderJobTests.cs
  modified:
    - docs/decisions/versions.md
    - backend/src/Taza.Application/DependencyInjection.cs
    - backend/src/Taza.Application/Common/Auth/IUserRepository.cs
    - backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs
    - backend/src/Taza.Application/Features/Notifications/NotificationHandlers.cs
    - backend/src/Taza.Application/Features/Profile/ProfileDtos.cs
    - backend/src/Taza.Application/Features/Stock/StockHandlers.cs
    - backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs
    - backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs
    - backend/src/Taza.Application/Features/Billing/BillingHandlers.cs
    - backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj
    - backend/src/Taza.Infrastructure/DependencyInjection.cs
    - backend/src/Taza.Infrastructure/Auth/TazaUser.cs
    - backend/src/Taza.Infrastructure/Auth/UserRepository.cs
    - backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs
    - backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs
    - backend/src/Taza.Api/Taza.Api.csproj
    - backend/src/Taza.Api/Program.cs
    - backend/src/Taza.Api/Auth/AuthServiceCollectionExtensions.cs
    - backend/src/Taza.Api/Endpoints/NotificationsEndpoints.cs
    - backend/src/Taza.Api/Endpoints/ProfileEndpoints.cs
    - backend/src/Taza.Api/Endpoints/TestSupportEndpoints.cs
    - backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs
    - .planning/phases/12-p11-notifications/12-VALIDATION.md
decisions:
  - "Pinned Newtonsoft.Json 13.0.4 in Taza.Api.csproj (and docs/decisions/versions.md) to fix NU1903 GHSA-5crp-9r3c-p9vr pulled in transitively by Hangfire.AspNetCore 1.8.25 without suppressing audit warnings."
  - "NotificationOutboxProcessor omits ILogger to keep Taza.Application free of extra NuGet packages; failures are persisted on entry.LastError."
  - "NotificationOutboxRepository reuses IBillingRepository.ListReceivablesAsync(today) for overdue credit reminders and queries ApprovalLogs.SharedAt for 3-day pending client decision checks."
  - "Existing P05-P09 emit sites (StockHandlers, MaterialAllocator, TicketHandlers, BillingHandlers) accept optional NotificationDispatcher? / INotificationPusher? parameters so DI wires outbox+SignalR delivery while existing unit test constructors remain unchanged."
metrics:
  tasks: 2
  completed: "2026-12-23"
---

# Phase 12 Plan 02: Notifications Application, Infrastructure, Hangfire, SignalR & API Summary

Implemented the complete backend delivery pipeline for P11 Notifications (`T11-01`..`T11-07`, `SEED-261201-xbp`) using strict TDD (`UT-11-12..16`), pinned Hangfire & Telegram.Bot packages, EF Core migration `P11_Notifications`, SignalR `/hubs/notifications`, and all required API and `Testing` endpoints.

## What Was Built

### Task 12-02-01: Outbox Processor, Reminder Jobs & Abstractions (`UT-11-12..16`)
- `OutboxTests.cs` (`UT-11-16`) and `ReminderJobTests.cs` (`UT-11-12..15`) written FIRST and confirmed RED (`CS0246` missing types).
- `INotificationOutboxRepository.cs`, `ITelegramSender.cs`, `INotificationPusher.cs` (strictly non-priced `NotificationPushDto`), `NotificationDispatcher.cs`, `NotificationOutboxProcessor.cs`, and `NotificationJobs.cs`.
- `NotificationOutboxProcessor` persists in-app `Notification` rows independently of `ITelegramSender` failures and retries Telegram with exponential backoff.
- `NotificationJobs` evaluates deadlines (`+2` days and passed), client decisions pending `>= 3` days (FM only, nothing at 2 days), and overdue credit (Accountant daily, SM Monday only) in `Africa/Addis_Ababa` timezone with per-day `DedupeKey`.

### Task 12-02-02: Packages, Migration, Hangfire, SignalR, Endpoints & Emit Bridges
- **Packages pinned & recorded in `docs/decisions/versions.md`:** `Hangfire.AspNetCore` `1.8.25`, `Hangfire.PostgreSql` `1.21.1`, `Telegram.Bot` `22.5.0`, plus `Newtonsoft.Json` `13.0.4` (patching transitive `GHSA-5crp-9r3c-p9vr` `NU1903` error; matches EF Core Design's version).
- **EF Core migration `20261223064856_P11_Notifications.cs`:** adds `asp_net_users.notification_muted_types` (`text[]`), `notification_outbox` (composite index `(status, next_attempt_at)`, unique filtered index on `dedupe_key IS NOT NULL`), and `telegram_link_tokens` (unique `token_hash`). Formatted to LF / UTF-8 / file-scoped namespace.
- **FK-safe reset:** `IdentitySeedService.ResetAsync` updated to truncate `notification_outbox` and `telegram_link_tokens`.
- **Telegram sender:** `TelegramBotSender` reads `Telegram:BotToken`, `Telegram:BotUsername`, and `Telegram:WebhookSecret` strictly from config/env and skips outbound calls cleanly when `BotToken` is empty.
- **SignalR (`SEED-261201-xbp`):** `NotificationHub` at `/hubs/notifications` assigns authenticated connections strictly to `user:{userId}` groups; `AuthServiceCollectionExtensions` extracts `?access_token=` strictly for `/hubs` paths while keeping `ValidateSnapshotAsync`; `SignalRNotificationPusher` broadcasts strictly `NotificationPushDto`.
- **Hangfire:** Configured with PostgreSQL storage and recurring jobs `"daily-reminders"` (`"0 8 * * *"` EAT) and `"notification-outbox"` (`"* * * * *"`) when not in `Testing` and `Hangfire:Enabled` is true.
- **Endpoints:** `POST /api/notifications/read-all`, `POST /api/me/telegram-link`, `DELETE /api/me/telegram-link`, `PATCH /api/me/notification-settings`, `POST /api/telegram/webhook`, and `Testing`-only `POST /api/test/jobs/{name}` & `GET /api/test/outbox`.
- **Bridged P05–P09 emit sites:** `StockHandlers.cs`, `MaterialAllocator.cs`, `TicketHandlers.cs`, and `BillingHandlers.cs` now enqueue outbox rows with synchronous in-app persistence and post-commit SignalR push while preserving all exact English titles and AT-14 `StockStateAlert` deduplication.

## Verification Results

1. **TDD RED:** `dotnet test backend/tests/Taza.Application.Tests --disable-build-servers -m:1 --filter "Phase=P11"` → exited 1 (`CS0246` missing types).
2. **Build:** `dotnet build backend/Taza.sln --disable-build-servers -m:1` → **0 Warning(s), 0 Error(s)**.
3. **P11 Tests:** `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P11"` → **Domain: 17/17 passed, Application: 5/5 passed**.
4. **Full Backend Suite:** `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1` → **Domain: 179/179 passed, Application: 109/109 passed (0 failed, 0 skipped)**.
5. **Formatting:** `dotnet format backend/Taza.sln --verify-no-changes --no-restore` → **exit 0**.
6. **Time/GUID guard:** Zero `DateTime.Now`, `DateTime.UtcNow`, `DateTimeOffset.Now`, `DateTimeOffset.UtcNow`, or `Guid.NewGuid()` hits in new/modified P11 files.

## Deviations from Plan

- **[Rule 2 - Security] Transitive `Newtonsoft.Json` pin:** Added `Newtonsoft.Json` `13.0.4` to `Taza.Api.csproj` and `docs/decisions/versions.md` because `Hangfire.AspNetCore` `1.8.25` pulls in vulnerable `Newtonsoft.Json` `11.0.1` (`NU1903` / `GHSA-5crp-9r3c-p9vr`) and `Microsoft.EntityFrameworkCore.Design` `10.0.16` already requires `>= 13.0.4`.
- **No `ILogger` in `Taza.Application`:** Kept `NotificationOutboxProcessor` dependency-free without adding `Microsoft.Extensions.Logging.Abstractions`; delivery errors are recorded on `NotificationOutbox.LastError`.
- **OrderHandlers.cs not edited:** Kept Plan 02 focused on the 4 existing emit sites (`StockHandlers`, `MaterialAllocator`, `TicketHandlers`, `BillingHandlers`) and reminder jobs; no `OrderHandlers.cs` test regressions introduced.
- **No git commit:** Intentionally skipped per orchestrator instructions.

## Self-Check: PASSED

- All 15 created files exist and compile cleanly with 0 warnings / 0 errors.
- `12-VALIDATION.md` rows `12-02-01` and `12-02-02` updated to `✅ green`.
- No hardcoded Telegram bot tokens, `DateTime.Now`, `DateTime.UtcNow`, or `Guid.NewGuid()`.
