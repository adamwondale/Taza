# Phase 12: P11 - Notifications - Pattern Map

**Mapped:** 2026-12-23
**Files analyzed:** 24 (existing analogs & modification targets)
**Analogs found:** 21 / 24 (3 net-new external/background integrations noted under No Analog Found)

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|---|---|---|---|---|
| `backend/src/Taza.Domain/Notifications/Notification.cs` | model | CRUD | Self (existing) | exact |
| `backend/src/Taza.Domain/Notifications/NotificationOutbox.cs` | model | event-driven | `backend/src/Taza.Domain/Notifications/Notification.cs` | role-match |
| `backend/src/Taza.Domain/Notifications/NotificationTypes.cs` | config/enum | transform | `backend/src/Taza.Domain/Orders/OrderEnums.cs` | role-match |
| `backend/src/Taza.Domain/Notifications/TelegramLinkToken.cs` | model | CRUD | `backend/src/Taza.Domain/Notifications/Notification.cs` | role-match |
| `backend/src/Taza.Infrastructure/Auth/TazaUser.cs` | model | CRUD | Self (already has `TelegramChatId`) | exact |
| `backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs` | repository interface | CRUD | Self (existing) | exact |
| `backend/src/Taza.Application/Features/Notifications/NotificationHandlers.cs` | service/handler | request-response | Self (existing) | exact |
| `backend/src/Taza.Application/Features/Notifications/NotificationRecipientResolver.cs` | service | transform | `backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs` lines 38–78 | exact |
| `backend/src/Taza.Application/Features/Notifications/NotificationTemplates.cs` | utility | transform | Existing message builders in `StockHandlers.cs`, `BillingHandlers.cs`, `TicketHandlers.cs`, `MaterialAllocator.cs` | role-match |
| `backend/src/Taza.Application/Features/Profile/ProfileDtos.cs` | DTO | request-response | Self (existing) | exact |
| `backend/src/Taza.Application/Features/Billing/BillingHandlers.cs` | handler (modify) | CRUD + event | Self lines 459–478 (`cheque_bounced`) | exact |
| `backend/src/Taza.Application/Features/Materials/MaterialAllocator.cs` | service (modify) | CRUD + event | Self lines 683–714 (`material_shortage`) | exact |
| `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` | handler (modify) | CRUD + event | Self lines 35–69 (`stock.low`/`stock.out`/`stock.recovered`) | exact |
| `backend/src/Taza.Application/Features/Tickets/TicketHandlers.cs` | handler (modify) | CRUD + event | Self lines 621–636 (`sample_ready`) & 825–843 (`production_completed`) | exact |
| `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` | handler (modify) | CRUD + event | Same pattern as `TicketHandlers.cs` (`AddRangeAsync` in same tx; no separate `DesignHandlers.cs` exists) | role-match |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs` | repository | CRUD | Self (existing) | exact |
| `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | config/ORM | CRUD | Self lines 40, 91–102, 444–452 | exact |
| `backend/src/Taza.Infrastructure/Persistence/Migrations/<ts>_P11_Notifications.cs` | migration | CRUD | `backend/src/Taza.Infrastructure/Persistence/Migrations/20261223015253_P10_DeliveryClosure.cs` | exact |
| `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | seed/reset (modify) | batch | Self lines 51–81 (`TRUNCATE TABLE ... RESTART IDENTITY`) | exact |
| `backend/src/Taza.Api/Endpoints/NotificationsEndpoints.cs` | endpoint | request-response | Self (existing) | exact |
| `backend/src/Taza.Api/Endpoints/ProfileEndpoints.cs` | endpoint | request-response | Self (existing) | exact |
| `backend/src/Taza.Api/Endpoints/TestSupportEndpoints.cs` | endpoint (modify) | request-response | Self (Testing-only `/api/test` group) | exact |
| `backend/src/Taza.Api/Auth/AuthServiceCollectionExtensions.cs` | middleware/auth | request-response | Self lines 42–52 (`JwtBearerEvents`) | exact |
| `backend/src/Taza.Api/Program.cs` | host/config | startup | Self lines 159–180 | exact |
| `frontend/src/components/AppHeader.tsx` | component | event-driven + request-response | Self (bell, badge, drawer, list, mark read) | exact |
| `frontend/src/components/AppLayout.tsx` | component | layout | Self (renders `<AppHeader />`) | exact |
| `frontend/src/pages/profile/index.tsx` | component | CRUD | Self (AntD `Card` + `Form` + `MobileActionBar`) | exact |
| `frontend/src/api/notifications.ts` | API client | request-response | Self (existing) | exact |
| `frontend/src/api/profile.ts` | API client | request-response | Self (existing) | exact |
| `frontend/nginx.conf` | proxy config | streaming/WS | Self lines 21–29 (already proxies `/hubs/` with WebSocket upgrade headers) | exact |
| `frontend/e2e/tests/p11-notifications.spec.ts` | test | E2E | `frontend/e2e/tests/p10-delivery.spec.ts` | exact |

> **Tracked-source check:** All existing analog paths above were verified git-tracked with `git ls-files`.

---

## Pattern Assignments

### 1. Domain Entities (`Notification.cs` & new outbox/token/enum types)

**Analog:** `backend/src/Taza.Domain/Notifications/Notification.cs` (lines 3–49)

- Private parameterless constructor for EF Core.
- `Id = Guid.CreateVersion7();` inside static `Create(...)` factory.
- `DateTimeOffset createdAt` passed in from injected `TimeProvider` (never `DateTimeOffset.UtcNow`).
- `Taza.Domain/Orders/OrderEnums.cs` (lines 3–118) shows plain PascalCase enums without custom attributes (serialized to camelCase via `JsonStringEnumConverter(JsonNamingPolicy.CamelCase)` in `Program.cs` line 76).
- **`TazaUser`** (`backend/src/Taza.Infrastructure/Auth/TazaUser.cs`, lines 6–28) **already has** `public long? TelegramChatId { get; set; }` — only add `NotificationMutedTypes` (e.g., `string[]` / `text[]`, matching `Client.Phones` pattern in `TazaDbContext.cs` line 120).

---

### 2. Existing Notification Creation Sites (P05–P09) — Route Through Outbox Safely

All 4 existing backend locations write `Notification` rows directly in the **same DB transaction** via `notifications.AddRangeAsync(...)`:

| File & Lines | Current `Type` | Current Recipients Method | Current Title / Body (MUST remain compatible with E2E!) | E2E Dependency |
|---|---|---|---|---|
| `StockHandlers.cs:35-69` | `stock.low`, `stock.out`, `stock.recovered` | `GetAlertRecipientIdsAsync(locationFloor)` | `"Low stock {ItemCode}"` / `"Out of stock {ItemCode}"` / `"Stock recovered {ItemCode}"` | **`E2E-05-07`** asserts exact text `'Low stock PAPER-A4-80'` and `'Out of stock PAPER-A4-80'` count = 1; **`E2E-11-04` (AT-14)** relies on `StockStateAlert` transition deduplication |
| `MaterialAllocator.cs:683-714` | `material_shortage` | `GetManagerRecipientIdsAsync()` | `"Shortage {itemCode}"` / `"Shortage on {order.OrderNo}: ..."` | **`E2E-06-02`** asserts `/Shortage/i` in `notifications-list` for `sm` and `fm` |
| `TicketHandlers.cs:621-636` | `sample_ready` | `GetManagerRecipientIdsAsync()` | `"Sample ready"` / `"Sample is ready for review on {order.OrderNo}."` | **`E2E-07-03`** asserts `GET /api/notifications` has `/Sample ready/i` for `fm` |
| `TicketHandlers.cs:825-843` | `production_completed` | `GetProductionCompletedRecipientIdsAsync()` | `"Production completed"` / `"Production completed for {order.OrderNo}."` | **`E2E-08-04`** asserts `GET /api/notifications` for `sm`, `fm`, `accountant` |
| `BillingHandlers.cs:459-478` | `cheque_bounced` | `GetChequeBouncedRecipientIdsAsync()` | `"Cheque bounced"` / `"Order {order.OrderNo}: cheque ... ({payment.Amount:0.00} ETB) bounced..."` | **`E2E-09-05`** asserts `GET /api/notifications` for `accountant` and `sm` |

> **Critical compatibility note:**
> 1. **No `DesignHandlers.cs` exists** — design/order handlers (`CreateOrderHandler`, `StartDesignHandler`, `UploadProofHandler`, `LogDesignDecisionHandler`, `SelfAssignOrderHandler`, etc.) all live in `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs`.
> 2. When routing existing P05–P09 sites through `NotificationOutbox`, preserve **both**:
>    - Exact English titles (`"Low stock {ItemCode}"`, `"Out of stock {ItemCode}"`, `"Shortage {itemCode}"`, `"Sample ready"`, `"Production completed"`, `"Cheque bounced"`).
>    - Synchronous in-app visibility for existing E2E tests (either write in-app `Notification` + enqueue `NotificationOutbox` in the same tx, OR trigger outbox dispatch synchronously inside Testing/background worker so `GET /api/notifications` immediately returns the row after the HTTP request finishes).
> 3. **AT-14 / `E2E-05-07`:** Keep `StockStateAlert` transition logic intact in `StockHandlers.cs` so crossing from `reorder+10` down by `15` emits **one** `stock.low`, and a second damage of `5` (while still low) emits **zero** additional `stock.low` alerts.

---

### 3. Application Handlers & DI Registration

**Analog:** `backend/src/Taza.Application/Features/Notifications/NotificationHandlers.cs` (lines 8–61)

- Primary-constructor classes injected directly into Minimal API endpoint delegates (no MediatR).
- Guard pattern:
  ```csharp
  if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
  {
      return Result.Failure<T>(new DomainError("AUTH_FORBIDDEN", "Authentication is required."));
  }
  ```
- Register every new handler/service in `backend/src/Taza.Application/DependencyInjection.cs` (`AddScoped<...>()`) and every new repository/sender/job in `backend/src/Taza.Infrastructure/DependencyInjection.cs`.
- **`NotificationDto`** currently lives in `backend/src/Taza.Application/Features/Stock/StockDtos.cs` (lines 101–120). Reuse it (or keep its namespace/contract stable) so existing OpenAPI & frontend callers don't break.
- **`MeDto`** lives in `backend/src/Taza.Application/Features/Profile/ProfileDtos.cs` (lines 7–21) — extend with Telegram link status (`TelegramLinked`) and `NotificationMutedTypes` (plus `CriticalNotificationTypes` if helpful for the disabled mute toggles).

---

### 4. Infrastructure: EF Core, Migrations & `IdentitySeedService`

**Analogs:**
- `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` lines 40 (`DbSet<Notification>`), 91–102 (`TazaUser` mapping), 444–452 (`Notification` table mapping).
  - Add `DbSet<NotificationOutbox>`, `DbSet<TelegramLinkToken>` (and reminder dedupe tracking if needed).
  - Use snake_case table/column names (`.UseSnakeCaseNamingConvention()` is already enabled in `DependencyInjection.cs` line 38).
- `backend/src/Taza.Infrastructure/Persistence/Migrations/20261223015253_P10_DeliveryClosure.cs` — clean EF Core migration pattern (`id` uuid PK, `fk_*` foreign keys, composite `ix_*` indexes).
- `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` lines 51–81 — **MUST add new P11 tables** (e.g., `notification_outbox`, `telegram_link_tokens`) to the `TRUNCATE TABLE ... RESTART IDENTITY` list in `ResetAsync` so E2E resets don't leave stale outbox messages or hit FK violations.

---

### 5. Api Endpoints, Auth, SignalR & Testing Support

**Analogs:**
- `backend/src/Taza.Api/Endpoints/NotificationsEndpoints.cs` (lines 7–44):
  - `MapGroup("/api/notifications").RequireAuthorization()`
  - Add `POST /api/notifications/read-all` (mark all read for current user) alongside existing `GET ""` and `POST "/{id:guid}/read"`.
- `backend/src/Taza.Api/Endpoints/ProfileEndpoints.cs` (lines 6–32):
  - `MapGroup("/api/me").RequireAuthorization()`
  - Add `POST /api/me/telegram-link`, `DELETE /api/me/telegram-link`, and `PATCH /api/me/notification-settings`.
- `backend/src/Taza.Api/Endpoints/TestSupportEndpoints.cs` (lines 12–78):
  - Guarded by `if (!environment.IsEnvironment("Testing")) return endpoints;`
  - Add `POST /api/test/jobs/{name}` (e.g., `reminders`, `outbox`) and `GET /api/test/outbox` per `docs/phases/P11-notifications.md`.
- `backend/src/Taza.Api/Auth/AuthServiceCollectionExtensions.cs` (lines 42–52):
  - Extend `JwtBearerEvents` with `OnMessageReceived` to read `?access_token=` when `context.HttpContext.Request.Path.StartsWithSegments("/hubs")` (standard SignalR WebSocket JWT auth).
- `backend/src/Taza.Api/Program.cs` (lines 159–180):
  - Already calls `UseAuthentication()` / `UseAuthorization()` and maps all endpoint groups.
  - Add `app.MapHub<NotificationHub>("/hubs/notifications")` and Hangfire server/recurring job registration (guard recurring jobs carefully in `Testing` or run synchronously via `/api/test/jobs/{name}`).

---

### 6. Frontend: `AppHeader`, `ProfilePage`, `api/`, `nginx.conf` & E2E

**Analogs:**
- `frontend/src/components/AppHeader.tsx` (lines 1–149) — rendered by `AppLayout.tsx` (line 96):
  - Already has bell icon, `<Badge count={unreadCount}>`, `<Drawer>`, `<List<AppNotification>>`, and `handleMarkRead`.
  - **CRITICAL `data-testid` compatibility:** Existing P05 & P06 E2E tests query `data-testid="notifications-button"` and `data-testid="notifications-list"`. P11 requires `notif-bell`, `notif-count`, `notif-drawer`, `notif-item`, `notif-mark-all`. Keep the legacy testids (e.g., on wrapper or inner elements) or update P05/P06 specs deliberately so nothing breaks.
  - Add `markAllNotificationsRead` button (`notif-mark-all`) and SignalR connection (`/hubs/notifications`) using access token from session to invalidate/refresh and show toast.
  - On mobile (`< 768px`), keep `width="100%"` full-width drawer with no horizontal scroll (`E2E-11-10`).
- `frontend/src/pages/profile/index.tsx` (lines 1–82):
  - Follow the exact `Card` + `Form` + `Alert` + `MobileActionBar` pattern.
  - Add Telegram Link Card (`data-testid="telegram-link"`, QR `data-testid="telegram-qr"` rendered **only on desktop** `>= 768px`) and Notification Mute Toggles (`data-testid="mute-<type>"`, critical types disabled with `<Tooltip>`).
- `frontend/src/api/notifications.ts` & `frontend/src/api/profile.ts`:
  - Follow the `apiBaseUrl` + `authenticatedFetch` + `readProblem` helper pattern.
- `frontend/nginx.conf` (lines 21–29):
  - **Already configured** for `/hubs/` with `Upgrade` and `Connection $connection_upgrade` headers — no nginx changes required.
- `frontend/e2e/tests/p11-notifications.spec.ts`:
  - Analog: `frontend/e2e/tests/p10-delivery.spec.ts` (uses `apiAs`, `loginAs`, `logout`, `expectNoHorizontalScroll`, `resetDb`, `seed`).

---

## Shared Patterns

### Error Mapping
**Source:** `backend/src/Taza.Api/Endpoints/NotificationsEndpoints.cs` line 33 & `ProfileEndpoints.cs` line 21
- Handlers return `Result<T>` / `DomainError`; endpoints map via `ProblemDetailsMapper.ToResult(result.Error!)`.

### Time & IDs
**Source:** `backend/src/Taza.Domain/Notifications/Notification.cs` line 37 & `backend/src/Taza.Api/Program.cs` lines 36–44
- Always inject `TimeProvider` (bound to `MutableTimeProvider` in `Testing` via `POST /api/test/clock`) and generate IDs with `Guid.CreateVersion7()`.

### Price Redaction
**Source:** `backend/src/Taza.Api/Program.cs` lines 46–52, 77–80
- API DTOs redact `[PriceField]` automatically, **but** formatted notification body strings (e.g., `PaymentReceived` vs `TicketAssigned`) are plain text — `NotificationTemplates` **must** explicitly omit amounts / `"ETB"` for floor roles and designers (`UT-11-05`, `UT-11-06`, `E2E-11-03`).

---

## No Analog Found

Files with no existing codebase analog (use `docs/phases/P11-notifications.md` and standard library docs):

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `backend/src/Taza.Infrastructure/Notifications/TelegramSender.cs` (`ITelegramSender`) | service | request-response (outbound HTTP) | First Telegram Bot integration in repo |
| `backend/src/Taza.Api/Hubs/NotificationHub.cs` | hub | streaming / pub-sub (SignalR) | First SignalR hub in repo (`nginx.conf` `/hubs/` is already prepared) |
| `backend/src/Taza.Infrastructure/Jobs/NotificationJobs.cs` | background job | batch / event-driven (Hangfire) | First Hangfire job/recurring scheduler in repo |

## Metadata

**Analog search scope:** `backend/src/Taza.{Domain,Application,Infrastructure,Api}`, `frontend/src/{api,components,pages}`, `frontend/nginx.conf`, `frontend/e2e/tests/`
**Files scanned:** 24
**Pattern extraction date:** 2026-12-23
