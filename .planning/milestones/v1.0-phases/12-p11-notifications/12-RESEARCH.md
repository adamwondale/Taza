# Phase 12: P11 - Notifications (In-App Real Time, Telegram, Reminders) - Research

**Researched:** 2026-12-23
**Domain:** Transactional outbox, SignalR real-time notifications, Hangfire recurring jobs on PostgreSQL (`Africa/Addis_Ababa`), Telegram Bot deep-link webhook, price-redacted templates
**Confidence:** HIGH (existing codebase and phase spec inspected; new packages verified against NuGet/npm)

## Summary

Phase 12 (`P11`) upgrades Taza's existing synchronous, in-app-only `Notification` persistence into a full multi-channel notification pipeline: transactional `NotificationOutbox` rows written in the same database transaction as domain changes, delivered by a Hangfire background job to (1) in-app `notifications` records, (2) SignalR real-time pushes on `/hubs/notifications`, and (3) Telegram messages via `ITelegramSender` with retry and backoff so a Telegram failure never loses the in-app record. It also adds the full 14-row SRS §5.11 `NotificationRecipientResolver`, bilingual EN/AM `NotificationTemplates` with zero-ETB guarantees for designers/floor roles, user mute settings (blocking mutes for critical types), Telegram 15-minute one-time deep-link verification + webhook + unlink, a daily 08:00 EAT Hangfire reminder job, and the frontend bell/drawer/profile UI (`T11-08`).

Much of the foundational scaffolding already exists: `TazaUser.TelegramChatId` (`long?`), `Notification` entity, `INotificationRepository`, `NotificationRepository`, `NotificationsEndpoints` (`GET /api/notifications`, `POST /api/notifications/{id}/read`), `AppHeader.tsx` (basic bell + drawer, currently using `notifications-button`/`notifications-list` testids instead of P11's `notif-bell`/`notif-drawer` contract), `ProfilePage`, and `frontend/nginx.conf` (already configured with `/hubs/` WebSocket upgrade headers). However, `Hangfire.AspNetCore`, `Hangfire.PostgreSql`, `Telegram.Bot`, `@microsoft/signalr`, and `qrcode.react` are **not** yet installed.

**Primary recommendation:** Implement a transactional `NotificationOutbox` + `NotificationDispatcher` (via Hangfire PostgreSQL storage with `LegacyDateAndTimeResolverFactory` safeguard for Npgsql 10), enforce **SEED-261201-xbp** by pushing only non-priced `NotificationDto` summaries over SignalR user-scoped groups (`user:{userId}`), and keep all Telegram delivery behind `ITelegramSender` so unit and E2E tests run deterministically via `GET /api/test/outbox` and `POST /api/test/jobs/{name}` with no real bot token.

## User Constraints & Phase Requirements

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|---|---|---|
| T11-01 | Outbox: Domain events write `NotificationOutbox` rows in same transaction; Hangfire job delivers (in-app + SignalR + Telegram) with retry | Section 1: `NotificationOutbox` entity, `IUnitOfWork.WithTransactionAsync`, Hangfire worker, `UT-11-16` |
| T11-02 | Recipient rules: `NotificationRecipientResolver` mapping full §5.11 event matrix | Section 2: All 14 matrix rows, existing repo methods to reuse/extend, `UT-11-01..04` |
| T11-03 | SignalR hub `/hubs/notifications`, user-scoped groups; client invalidates Refine queries and shows toast | Section 5: `NotificationsHub`, `OnMessageReceived` JWT query-string auth, `SEED-261201-xbp`, nginx already ready |
| T11-04 | Telegram link: `POST /api/me/telegram-link` (15-min token), `/api/telegram/webhook`, `DELETE /api/me/telegram-link` | Section 6: `TelegramLinkToken`, `ITelegramSender`, webhook secret/env config, `UT-11-10/11`, `E2E-11-02/03/09` |
| T11-05 | Message templates: EN/AM, no amounts for floor/designers, ends with link to record | Section 3: `NotificationTemplates`, price-gating by `Role`, `UT-11-05..07`, `E2E-11-02/03` |
| T11-06 | Mute settings: `PATCH /api/me/notification-settings`; critical types cannot be muted | Section 4: `UserNotificationSettings` / `MutedTypes`, non-mutable set, `UT-11-08/09`, `E2E-11-07` |
| T11-07 | Reminders (Hangfire recurring, daily 08:00 EAT): deadline in 2 days/passed, 3-day client decision, overdue credit | Section 7: `ReminderJob`, `TimeProvider`, `POST /api/test/jobs/reminders`, `UT-11-12..15`, `E2E-11-05/06` |
| T11-08 | UI: `notif-bell`, `notif-count`, `notif-drawer`, `notif-item`, `notif-mark-all`, `telegram-link`, `telegram-qr` (desktop only), `mute-<type>` | Section 9: Update `AppHeader.tsx`, extend `ProfilePage`, SignalR hook |
</phase_requirements>

**Out of scope:** SMS, email (`docs/phases/P11-notifications.md:5`).

## Project Constraints (from GEMINI.md & Seeds)

- **TDD mandatory:** Write `UT-11-01..16` and `E2E-11-01..10` tests first so they fail before implementation (`docs/01-conventions-and-tdd.md`).
- **4-viewport mobile-first:** Every E2E test runs across `desktop` (`1366x768`), `tablet` (`768x1024`), `mobile` (`393x851`), and `small` (`360x640`) with zero horizontal scroll.
- **Time determinism:** Never use `DateTime.Now`/`DateTime.UtcNow`/`Guid.NewGuid()`. Use injected `TimeProvider` (`FakeTimeProvider` in unit tests, `MutableTimeProvider` in `Testing` env) and `Guid.CreateVersion7()`.
- **Npgsql 10 + Hangfire.PostgreSql:** Construct a dedicated `NpgsqlDataSource` for Hangfire and register `LegacyDateAndTimeResolverFactory` if Hangfire ADO.NET/Dapper queries throw `InvalidCastException` on `date`/`time` columns (`GEMINI.md` Stack Patterns §2).
- **SEED-261201-xbp (`SignalR price-redaction guard`):** HTTP endpoints strip `[PriceField]` properties via `PriceFieldJsonTypeInfoModifier`, but SignalR bypasses that pipeline. SignalR pushes MUST send non-priced `NotificationDto` summaries or role-filtered template text per user — never raw `Order` or `Invoice` DTOs (`[VERIFIED: .planning/seeds/SEED-261201-xbp-signalr-price-redaction.md:10-34]`).
- **Secrets:** Telegram bot token only from environment/secret store; never committed (`docs/phases/P11-notifications.md:82`).
- **UI:** Ant Design (`antd` v5) components only; keep `i18next` EN/AM parity (`eslint-plugin-i18next`).

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|---|---|---|---|
| Domain event emission & outbox row creation | API / Backend (`Taza.Application`) | Database (`PostgreSQL`) | Atomic with business transaction via `IUnitOfWork.WithTransactionAsync` |
| Outbox delivery, retry & backoff | API / Backend (`Hangfire` worker) | External (`Telegram Bot API`) | Reliable async delivery; keeps in-app record even if Telegram fails |
| Real-time push | API / Backend (`SignalR` hub) | Browser / Client (`@microsoft/signalr`) | User-scoped groups (`user:{userId}`), JWT query-string auth, non-priced DTOs |
| Recipient resolution, templates & mute rules | API / Backend (`Taza.Application`) | — | API-owned rules; prevents price leakage to designers/floor roles |
| Scheduled reminders (08:00 EAT) | API / Backend (`Hangfire` recurring) | Database (`PostgreSQL`) | Uses `TimeProvider` + `Africa/Addis_Ababa` timezone |
| WebSocket proxying | Reverse Proxy (`frontend/nginx.conf`) | — | Already configured for `/hubs/` with `Upgrade`/`Connection` headers |
| Bell, drawer, mark-read, Telegram card & mute UI | Browser / Client (`React` + `antd` v5) | — | Displays API-rendered notifications, invalidates Refine queries on SignalR event |

## Standard Stack & Package Inventory

### Already Installed (Verified from `.csproj` and `frontend/package.json`)

| Area | Package | Installed Version | Source |
|---|---|---|---|
| Backend (`Taza.Infrastructure`) | `Npgsql.EntityFrameworkCore.PostgreSQL` | `10.0.4` | `[VERIFIED: backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj:17]` |
| Backend (`Taza.Infrastructure`) | `EFCore.NamingConventions` | `10.0.1` | `[VERIFIED: backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj:9]` |
| Backend (`Taza.Infrastructure`) | `Microsoft.AspNetCore.Identity.EntityFrameworkCore` | `10.0.16` | `[VERIFIED: backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj:10]` |
| Backend (`Taza.Api`) | `Microsoft.AspNetCore.Authentication.JwtBearer` | `10.0.16` | `[VERIFIED: backend/src/Taza.Api/Taza.Api.csproj:9]` |
| Backend (`Taza.Api`) | `Microsoft.AspNetCore.OpenApi` | `10.0.16` | `[VERIFIED: backend/src/Taza.Api/Taza.Api.csproj:10]` |
| Backend (`Taza.Api`) | `Serilog.AspNetCore` | `10.0.0` | `[VERIFIED: backend/src/Taza.Api/Taza.Api.csproj:15]` |
| Backend (`Taza.Api`) | SignalR Server | Built into `Microsoft.AspNetCore.App` (`net10.0`) | `[VERIFIED: backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj:23]` |
| Frontend | `antd` | `~5.29.3` | `[VERIFIED: frontend/package.json:22]` |
| Frontend | `@refinedev/core` / `@refinedev/antd` | `^5.0.12` / `^6.0.3` | `[VERIFIED: frontend/package.json:18-19]` |
| Frontend | `react-i18next` / `i18next` | `^18.0.3` / `^27.2.11` | `[VERIFIED: frontend/package.json:23,27]` |

### Required New Packages for P11 (NOT Yet Installed)

> None of these appear in `docs/decisions/versions.md` yet — pin exact versions and update `docs/decisions/versions.md` in the same commit when installing.

| Area | Package | Recommended Pin | Registry Check | Notes |
|---|---|---|---|---|
| Backend (`Taza.Infrastructure` / `Taza.Api`) | `Hangfire.AspNetCore` | `1.8.25` (or latest `1.8.x`) | `[CITED: nuget.org]` via web search (`[ASSUMED]` until `dotnet restore`) | Hangfire ASP.NET Core host + dashboard |
| Backend (`Taza.Infrastructure`) | `Hangfire.PostgreSql` | `1.21.1` (or latest `1.20+/1.21.x`) | `[CITED: nuget.org]` via web search (`[ASSUMED]` until `dotnet restore`) | PostgreSQL job storage; verify `Npgsql` 10 date/time mapping |
| Backend (`Taza.Infrastructure`) | `Telegram.Bot` | `22.5.0` (or latest `22.x`) | `[CITED: nuget.org]` via web search (`[ASSUMED]` until `dotnet restore`) | Note v22 breaking API (`SendMessage`, `Message.Id`) |
| Frontend | `@microsoft/signalr` | `10.x` (latest on npm is `11.0.0`) | `[VERIFIED: npm view]` (`11.0.0`, no `postinstall`) | Pin `10.x` to align with ASP.NET Core 10 SignalR server, or verify v11 negotiation |
| Frontend | `qrcode.react` | `4.2.0` | `[VERIFIED: npm view]` (`4.2.0`, no `postinstall`) | Desktop-only QR code (`telegram-qr`) for `t.me/` deep link |

## Existing Codebase Baseline (Verbatim References)

### Existing `Notification` Entity
`[VERIFIED: backend/src/Taza.Domain/Notifications/Notification.cs:9-25]`:
- Properties: `Id` (`Guid`), `UserId` (`Guid`), `Type` (`string`), `Title` (`string`), `Body` (`string`), `EntityType` (`string?`), `EntityId` (`Guid?`), `IsRead` (`bool`), `CreatedAt` (`DateTimeOffset`).
- Factory: `Notification.Create(...)` uses `Guid.CreateVersion7()`.
- Method: `MarkRead()` sets `IsRead = true`.

### Existing `Role` Enum
`[VERIFIED: backend/src/Taza.Domain/Users/Role.cs:3-14]`:
> `FirstManager`, `SecondManager`, `Designer`, `Accountant`, `PrintLead`, `PrintOperator`, `GarmentLead`, `GarmentOperator`, `SystemAdmin`

### Existing `TazaUser` Field
`[VERIFIED: backend/src/Taza.Infrastructure/Auth/TazaUser.cs:27]`:
> `public long? TelegramChatId { get; set; }` — **already present on `TazaUser`!**

### Existing `INotificationRepository` Methods
`[VERIFIED: backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs:5-28]`:
- `AddRangeAsync(IEnumerable<Notification> notifications, ...)`
- `ListForUserAsync(Guid userId, bool unreadOnly, ...)`
- `FindByIdAsync(Guid id, ...)`
- `GetAlertRecipientIdsAsync(int locationFloor, ...)` (SM, FM, PrintLead if 2F, GarmentLead if 6F)
- `GetManagerRecipientIdsAsync(...)` (SM, FM)
- `GetProductionCompletedRecipientIdsAsync(...)` (SM, FM, Accountant)
- `GetChequeBouncedRecipientIdsAsync(...)` (Accountant, SM)

### Existing Notification Type Strings Emitted Today
- `BillingHandlers.cs:469`: `"cheque_bounced"`
- `MaterialAllocator.cs:704`: `"material_shortage"`
- `StockHandlers.cs:37,41,45`: `"stock.low"`, `"stock.out"`, `"stock.recovered"`
- `TicketHandlers.cs:628`: `"sample_ready"`
- `TicketHandlers.cs:834`: `"production_completed"`

> **Alignment note:** Normalize or alias existing type strings carefully so `UT-11-*`, `NotificationTemplates`, and `mute-<type>` data-testids share one canonical list (or map dot/underscore forms in a single helper). Keep `stock.low` / `stock.out` / `stock.recovered` compatible with existing P05/AT-14 tests (`E2E-11-04`).

### Existing Endpoints & Proxy
- `NotificationsEndpoints.cs`: `GET /api/notifications?unreadOnly=bool`, `POST /api/notifications/{id:guid}/read` (`[VERIFIED: backend/src/Taza.Api/Endpoints/NotificationsEndpoints.cs:11-22]`). Missing: `POST /api/notifications/read-all` (or `POST /api/notifications/mark-all-read` for `notif-mark-all`).
- `ProfileEndpoints.cs`: `GET /api/me`, `PATCH /api/me` (`[VERIFIED: backend/src/Taza.Api/Endpoints/ProfileEndpoints.cs:10-13]`). Missing: `POST /api/me/telegram-link`, `DELETE /api/me/telegram-link`, `PATCH /api/me/notification-settings`.
- `TestSupportEndpoints.cs`: `POST /api/test/reset`, `POST /api/test/seed/{scenario}`, `POST /api/test/clock` gated by `environment.IsEnvironment("Testing")` (`[VERIFIED: backend/src/Taza.Api/Endpoints/TestSupportEndpoints.cs:18-29]`). Missing: `POST /api/test/jobs/{name}` and `GET /api/test/outbox`.
- `frontend/nginx.conf`: **Already configured** for `/hubs/` with WebSocket upgrade headers (`[VERIFIED: frontend/nginx.conf:21-29]`):
  > `location /hubs/ { proxy_pass http://api:5000; ... proxy_set_header Upgrade $http_upgrade; proxy_set_header Connection $connection_upgrade; }`

## Detailed Technical Design

### 1. `NotificationOutbox` Entity & Delivery Worker (`T11-01`, `UT-11-16`)
- **Entity:** `NotificationOutbox` (in `Taza.Domain/Notifications/`):
  - `Id` (`Guid`, v7), `UserId` (`Guid`), `EventType` (`string`), `Channel` (`"in_app"` | `"telegram"` — or single row per `(UserId, EventType, Channel)` for independent retry tracking), `Title` (`string`), `Body` (`string`), `EntityType` (`string?`), `EntityId` (`Guid?`), `DedupeKey` (`string?`, unique partial index for AT-14 / reminder idempotency), `Status` (`Pending` | `Delivered` | `Failed`), `AttemptCount` (`int`), `NextAttemptAt` (`DateTimeOffset`), `LastError` (`string?`), `CreatedAt` (`DateTimeOffset`), `DeliveredAt` (`DateTimeOffset?`), `TelegramChatId` (`long?`).
- **Transactional write:** Handlers enqueue `NotificationOutbox` rows (and optionally `Notification` rows directly, or let the worker insert `Notification` idempotently) inside `IUnitOfWork.WithTransactionAsync`.
- **Delivery worker (`NotificationOutboxJob`):**
  1. Queries due `Pending` rows (`NextAttemptAt <= clock.GetUtcNow()`).
  2. For `in_app`: creates `Notification` (if not already persisted), marks `Delivered`, pushes `NotificationDto` via SignalR to `Clients.Group($"user:{row.UserId}")`.
  3. For `telegram`: skips if user has no `TelegramChatId` (marks delivered/skipped); calls `ITelegramSender.SendAsync(chatId, text, ct)`.
  4. **Retry with backoff:** On exception (e.g., fake sender throws in `UT-11-16`), increments `AttemptCount`, records `LastError`, sets `NextAttemptAt = now + TimeSpan.FromSeconds(Math.Pow(2, attempt) * 30)`, and leaves the row `Pending` (max attempts e.g. 5 → `Failed`). **In-app record MUST remain saved even when Telegram fails.**
- **AT-14 idempotency (`E2E-11-04`):** Stock transitions only emit `stock.low` on crossing into `Low` state; additionally, `DedupeKey` (e.g. `stock.low:{itemId}:{locationId}:{windowOrTransitionId}`) guarantees at most one alert per recipient even if damage is approved twice.

### 2. `NotificationRecipientResolver` — Full SRS §5.11 Event Matrix (`T11-02`, `UT-11-01..04`)

| # | Event | Recipients | Context Needed |
|---|---|---|---|
| 1 | Order created | SM | — |
| 2 | Designer assigned / design changes requested | Assigned designer | `AssignedDesignerId` |
| 3 | Proof uploaded | FM, SM | — |
| 4 | Client decision logged | SM; designer (design gate); floor lead (sample gate) | `GateType`, `AssignedDesignerId`, `OrderFloor` |
| 5 | Ticket created / assigned | Floor lead; assigned workers | `TicketFloor`, `AssignedWorkerIds` |
| 6 | Sample ready | FM, SM | — |
| 7 | Sample approved (ready to authorize) | SM | — |
| 8 | Production completed | SM, FM, Accountant | — |
| 9 | Ready for delivery | FM | — |
| 10 | Low stock / out of stock / order shortage | SM, FM, store's floor lead | `LocationFloor` (2F → `PrintLead`, 6F → `GarmentLead`) |
| 11 | Damage request pending | SM | — |
| 12 | Deadline in 2 days / passed | FM, SM, current assignee | `CurrentAssigneeId` |
| 13 | Payment received / cheque bounced | Accountant, SM | — |
| 14 | Credit overdue | Accountant (daily), SM (weekly Monday) | `DayOfWeek` (`Africa/Addis_Ababa`) |

- Filter strictly to `IsActive == true` users and deduplicate `UserId`s (`Distinct()`).
- Reuse existing `NotificationRepository` role queries where applicable (`GetAlertRecipientIdsAsync`, `GetManagerRecipientIdsAsync`, `GetProductionCompletedRecipientIdsAsync`, `GetChequeBouncedRecipientIdsAsync`).

### 3. `NotificationTemplates` — EN/AM & Zero Price Leakage (`T11-05`, `UT-11-05..07`, `E2E-11-02/03`)
- Input: `(EventType, Language, Role, TemplateContext)` → returns `(Title, Body)` (plus Telegram formatted text).
- **Language:** `"am"` uses Amharic strings; `"en"` (default) uses English strings (`UT-11-07`).
- **Price redaction rule:** Check `PermissionMatrix.Has(role, Permissions.PricesView)` (only `FirstManager`, `SecondManager`, `Accountant` have `prices.view` — Designers, PrintLead, PrintOperator, GarmentLead, GarmentOperator, SystemAdmin do **not**). When `!canViewPrices`, format templates without any currency/amount placeholders so `"ETB"` never appears (`UT-11-06`, `E2E-11-03`).
- **Formatting:** For `PaymentReceived` to Accountant/SM, format with `CultureInfo.InvariantCulture`: `$"{amount:N2} ETB"` → `"25,000.00 ETB"` (`UT-11-05`).
- **Deep link suffix:** Every message ends with a relative or configured-base URL to the record (e.g., `/orders/{orderId}`, `/stock`, `/floor/tickets/{ticketId}`).

### 4. Mute Settings (`T11-06`, `UT-11-08/09`, `E2E-11-07`)
- **Storage:** Store muted event types on `TazaUser` (e.g., `MutedNotificationTypes` as `text[]` or `jsonb` column via EF Core migration) or a small `UserNotificationSetting` table.
- **Endpoint:** `PATCH /api/me/notification-settings` accepting `{ mutedTypes: string[] }`.
- **Non-mutable critical types (enforced server-side in BOTH API validation and dispatcher):**
  1. Assignment (`designer_assigned`, `ticket_assigned` / `ticket_created`)
  2. Gate decision (`client_decision_logged`, `design_changes_requested`, `sample_approved`)
  3. Production completed (`production_completed`)
  4. Out of stock (`stock.out` / `out_of_stock`)
- Attempting to mute a critical type either gets stripped/ignored at dispatch time (`UT-11-09` verifies critical type is still delivered even if somehow present in muted list) and returns `VALIDATION_FAILED` on `PATCH` or shows disabled toggle + tooltip on UI (`E2E-11-07`).

### 5. SignalR Hub `/hubs/notifications` & `SEED-261201-xbp` (`T11-03`, `E2E-11-01`)
- **Hub:** `NotificationsHub : Hub` decorated with `[Authorize]`, mapped in `Program.cs` via `app.MapHub<NotificationsHub>("/hubs/notifications")`.
- **Groups:** In `OnConnectedAsync()`, extract validated `userId` from `sub` claim / `UserAuthSnapshot`, call `await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}")`. Never trust client-supplied group names.
- **JWT query-string auth:** In `AuthServiceCollectionExtensions.cs`, add `JwtBearerEvents.OnMessageReceived`:
  - Read `var accessToken = context.Request.Query["access_token"];`
  - Only assign `context.Token = accessToken;` when `context.HttpContext.Request.Path.StartsWithSegments("/hubs")`.
  - Keep existing `ValidateSnapshotAsync` active so deactivated users or rotated security stamps are rejected on connect.
- **SEED-261201-xbp Price-Redaction Guard:**
  - Define a strict, non-priced `NotificationPushDto` (same shape as `NotificationDto`: `Id`, `Type`, `Title`, `Body`, `EntityType`, `EntityId`, `IsRead`, `CreatedAt`) — zero decimal/money/price properties.
  - Because `Title` and `Body` are already rendered per-recipient through `NotificationTemplates` using that recipient's `Role`, pushing to `user:{userId}` guarantees no cross-role leakage and no `[PriceField]` bypass.
  - **Rule:** Never broadcast `OrderDto`, `InvoiceDto`, or any entity containing `[PriceField]` over SignalR.
- **Client handling:** Connect with `@microsoft/signalr` using the in-memory access token via `accessTokenFactory`. On `"notification"`, increment badge / update state, trigger Refine `useInvalidate()` for relevant resources, and show an AntD `notification` toast.

### 6. Telegram Link Flow (`T11-04`, `UT-11-10/11`, `E2E-11-02/03/09`)
- **Abstraction:** `ITelegramSender` with `SendAsync(long chatId, string text, CancellationToken ct)` registered in DI.
  - Production: `TelegramBotSender` wrapping `Telegram.Bot` (`22.x`, `SendMessage`).
  - Testing / unconfigured token: `NullOrOutboxTelegramSender` (records to outbox, no external HTTP call).
- **Token table / entity:** `TelegramLinkToken`: `Id` (`Guid`), `UserId` (`Guid`), `TokenHash` (`string`, SHA-256), `ExpiresAt` (`DateTimeOffset`, `now + 15 minutes`), `ConsumedAt` (`DateTimeOffset?`), `CreatedAt` (`DateTimeOffset`).
- **Endpoints:**
  - `POST /api/me/telegram-link` (authenticated): invalidates prior unconsumed tokens for user, creates cryptographically random URL-safe token, returns `{ deepLink: "https://t.me/{botUsername}?start={rawToken}", expiresAt }`.
  - `POST /api/telegram/webhook` (anonymous, optional `X-Telegram-Bot-Api-Secret-Token` check when configured): parses `/start <token>`, looks up valid unconsumed non-expired `TelegramLinkToken` using `TimeProvider`, sets `user.TelegramChatId = message.Chat.Id`, marks `ConsumedAt = now`. Rejects expired tokens (`UT-11-11`).
  - `DELETE /api/me/telegram-link` (authenticated): clears `user.TelegramChatId = null`.
- **Configuration:** Read `Telegram:BotToken`, `Telegram:BotUsername`, `Telegram:WebhookSecret` from env vars (`Telegram__BotToken`, etc.). Never commit real tokens.

### 7. Scheduled Reminders Job (`T11-07`, `UT-11-12..15`, `E2E-11-05/06`)
- **Schedule:** Hangfire `RecurringJob.AddOrUpdate<ReminderJob>("daily-reminders", j => j.RunAsync(CancellationToken.None), "0 8 * * *", new RecurringJobOptions { TimeZone = AddisAbabaTz })` where `AddisAbabaTz` resolves `"Africa/Addis_Ababa"` (supported in API Docker image per `docs/decisions/versions.md:57`).
- **Checks (all using injected `TimeProvider` → `today = clock.GetAddisAbabaToday()`):**
  1. **Deadline in 2 days / passed:** Open orders (`!Completed`/`!Delivered`/`!Cancelled`) where `DueDate == today.AddDays(2)` or `DueDate < today` → FM, SM, current assignee (`UT-11-12`, `E2E-11-05`).
  2. **Client design decision pending 3 days:** Proofs shared ≥ 3 days ago with no decision logged → FM (`UT-11-13`). 2 days → no reminder (`UT-11-14`, `E2E-11-06`).
  3. **Credit overdue:** Unpaid overdue credit invoices → Accountant daily; SM only when `today.DayOfWeek == DayOfWeek.Monday` (`UT-11-15`).
- **Idempotency:** Use `DedupeKey` per `(rule, entityId, today)` so triggering the job twice on the same day never duplicates notifications.
- **Testing endpoints (in `TestSupportEndpoints.cs`, `Testing` env ONLY):**
  - `POST /api/test/jobs/{name}`: runs `"reminders"` or `"outbox"` synchronously and returns summary count.
  - `GET /api/test/outbox`: returns queued/delivered outbox rows (filterable by `channel`, `userId`, `eventType`) for `E2E-11-02/03/04` assertions.

### 8. Hangfire + Npgsql 10 Setup Note
- In `Program.cs`, configure Hangfire with `UsePostgreSqlStorage(...)` only when not running pure unit tests (and guard against missing DB during OpenAPI gen if applicable).
- Per `GEMINI.md`: construct a dedicated `NpgsqlDataSource` for Hangfire and register `LegacyDateAndTimeResolverFactory` if `Npgsql` 10 throws `InvalidCastException` on `date`/`time` columns during startup smoke test.
- Keep Hangfire dashboard disabled or mounted behind `SecondManager` authorization (per P13 `T13-07`).

### 9. Frontend (`T11-08`, `E2E-11-01/07/08/09/10`)
- **`AppHeader.tsx` updates (align `data-testid`s with P11 contract):**
  - Bell button: `data-testid="notif-bell"` (replaces `notifications-button`).
  - Unread badge: wrap count with `data-testid="notif-count"` (hidden when `unreadCount === 0`, `E2E-11-08`).
  - Drawer: `data-testid="notif-drawer"`, full-width (`width="100%"`) on mobile/small viewports with wrapping text and zero horizontal scroll (`E2E-11-10`).
  - Notification item: `data-testid="notif-item"`.
  - Mark all read button: `data-testid="notif-mark-all"` calling `POST /api/notifications/read-all`.
- **SignalR hook (`useNotificationsHub`):** connects while authenticated, handles reconnect, appends/reloads notification list, invalidates Refine queries, triggers AntD toast.
- **`ProfilePage` (`frontend/src/pages/profile/index.tsx`):**
  - Add Telegram link card with `data-testid="telegram-link"` displaying `t.me/...` link, unlink button when linked, and `QRCodeSVG` (`qrcode.react`) wrapped in `data-testid="telegram-qr"` rendered **only on desktop** (`desktop` media query, hidden on `< md` / `small`, `E2E-11-09`).
  - Add notification mute toggles card with `data-testid="mute-<type>"` per type; critical types render `disabled` with an explanatory `Tooltip` (`E2E-11-07`).

## Security Domain

| ASVS Category | Applies | Standard Control |
|---|---|---|
| V2 Authentication | Yes | JWT Bearer on `/hubs/notifications` via `access_token` query string + `ValidateSnapshotAsync` |
| V4 Access Control | Yes | User-scoped SignalR groups (`user:{userId}`); `Notification.UserId == currentUser.UserId` check on mark-read |
| V5 Input Validation | Yes | Validate `mutedTypes` against known types; reject critical types on mute PATCH |
| V6 Cryptography | Yes | SHA-256 hash stored for 15-min `TelegramLinkToken`; `RandomNumberGenerator.GetBytes(32)` for raw token |
| Data Leakage (Price Redaction) | Yes | **SEED-261201-xbp**: Non-priced SignalR DTOs; `NotificationTemplates` checks `prices.view` |

## Validation Architecture

### Test Framework
- **Backend:** xUnit `2.9.3` + Shouldly `4.3.0` + `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing 10.11.1`) — `[Trait("Phase","P11")]`
- **Quick run:** `dotnet test backend/Taza.sln --filter "Phase=P11"`
- **E2E:** Playwright (`@playwright/test 1.65.2`) across `desktop`, `tablet`, `mobile`, `small` — `e2e/tests/p11-notifications.spec.ts`

### Phase Requirements → Test Map (`UT-11-01..16`, `E2E-11-01..10`)

| Req / Task | Test IDs | Type | File |
|---|---|---|---|
| T11-01 Outbox | `UT-11-16` (`TelegramFailure_RetriesAndKeepsInAppRecord`) | Unit | `backend/tests/Taza.Application.Tests/Features/Notifications/OutboxTests.cs` |
| T11-02 Recipients | `UT-11-01..04` (`RecipientResolverTests`) | Unit | `backend/tests/Taza.Application.Tests/Features/Notifications/RecipientResolverTests.cs` |
| T11-03 SignalR | `E2E-11-01` (real-time alert without reload) | E2E | `e2e/tests/p11-notifications.spec.ts` |
| T11-04 Telegram link | `UT-11-10..11` (`TelegramLinkTests`), `E2E-11-02`, `E2E-11-03`, `E2E-11-09` | Unit + E2E | `TelegramLinkTests.cs`, `p11-notifications.spec.ts` |
| T11-05 Templates | `UT-11-05..07` (`TemplateTests`), `E2E-11-02`, `E2E-11-03` | Unit + E2E | `TemplateTests.cs`, `p11-notifications.spec.ts` |
| T11-06 Mute settings | `UT-11-08..09` (`MuteTests`), `E2E-11-07` | Unit + E2E | `MuteTests.cs`, `p11-notifications.spec.ts` |
| T11-07 Reminders | `UT-11-12..15` (`ReminderJobTests`), `E2E-11-04`, `E2E-11-05`, `E2E-11-06` | Unit + E2E | `ReminderJobTests.cs`, `p11-notifications.spec.ts` |
| T11-08 UI | `E2E-11-08` (`notif-mark-all`), `E2E-11-09` (`telegram-link`/`telegram-qr`), `E2E-11-10` (small drawer) | E2E | `e2e/tests/p11-notifications.spec.ts` |

### Required `data-testid`s (all 8)
`notif-bell`, `notif-count`, `notif-drawer`, `notif-item`, `notif-mark-all`, `telegram-link`, `telegram-qr`, `mute-<type>`.

### Wave 0 Gaps
- New test files: `RecipientResolverTests.cs`, `TemplateTests.cs`, `MuteTests.cs`, `TelegramLinkTests.cs`, `ReminderJobTests.cs`, `OutboxTests.cs`, `e2e/tests/p11-notifications.spec.ts`.
- Package installs: `Hangfire.AspNetCore`, `Hangfire.PostgreSql`, `Telegram.Bot` (backend); `@microsoft/signalr`, `qrcode.react` (frontend). Update `docs/decisions/versions.md`.

## Environment Availability

| Dependency | Available | Version | Notes |
|---|---|---|---|
| .NET SDK | ✓ | `10.0.403` | Ready |
| Node.js / npm | ✓ | `v24.16.0` / `12.0.2` | Ready |
| PostgreSQL / MinIO / Nginx | Via Docker Compose | `17-alpine` / `1.27-alpine` | `frontend/nginx.conf` already proxies `/hubs/` |
| Telegram Bot API | Optional | Env-configured | Tests use `ITelegramSender` fake / outbox; no live token required |

## Open Questions

1. **Canonical notification type names:** Existing code emits `"stock.low"`, `"stock.out"`, `"stock.recovered"`, `"cheque_bounced"`, `"material_shortage"`, `"sample_ready"`, `"production_completed"`. Planner should lock the exact canonical type strings shared by `NotificationOutbox`, `NotificationTemplates`, `MutedTypes`, and `mute-<type>` testids.
2. **Existing P05/P08/P10 E2E selectors:** Updating `AppHeader.tsx` from `notifications-button`/`notifications-list` to `notif-bell`/`notif-drawer` may require updating any prior E2E tests referencing the old testids.

## Metadata

**Research date:** 2026-12-23
**Valid until:** 30 days for architecture/codebase facts; verify NuGet versions during `dotnet add package`.
