# Phase 6: P05 - Inventory - Pattern Map

**Mapped:** 2026-12-19
**Files analyzed:** 34 new/modified files (Backend Domain, Application, Infrastructure, API, Unit Tests, Frontend, E2E)
**Analogs found:** 31 / 34 (3 new pattern types noted under No Analog Found)

---

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|---|---|---|---|---|
| `backend/src/Taza.Domain/Inventory/ItemLocation.cs` | model (modify) | CRUD + ledger balance | `backend/src/Taza.Domain/Inventory/ItemLocation.cs` | exact |
| `backend/src/Taza.Domain/Inventory/StockEnums.cs` | model (enums) | — | `backend/src/Taza.Domain/Orders/OrderEnums.cs` | exact |
| `backend/src/Taza.Domain/Inventory/StockMovement.cs` | model (append-only entity) | append-only | `backend/src/Taza.Domain/Orders/ApprovalLog.cs` | exact |
| `backend/src/Taza.Domain/Inventory/StockLedger.cs` | domain service | transform + event-driven | `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` | role-match |
| `backend/src/Taza.Domain/Inventory/StockAlert.cs` | domain event | event-driven | `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` (`OrderDomainEvent`, `OrderStatusChangedEvent`) | exact |
| `backend/src/Taza.Domain/Inventory/DamageRequest.cs` | model (workflow entity) | CRUD + state-machine | `backend/src/Taza.Domain/Orders/Proof.cs`, `backend/src/Taza.Domain/Orders/ApprovalLog.cs` | role-match |
| `backend/src/Taza.Domain/Inventory/StockTransfer.cs` | model (workflow entity) | CRUD + state-machine | `backend/src/Taza.Domain/Orders/Proof.cs`, `backend/src/Taza.Domain/Orders/ApprovalLog.cs` | role-match |
| `backend/src/Taza.Domain/Inventory/StockCount.cs` | model (aggregate root) | CRUD + batch | `backend/src/Taza.Domain/Orders/Order.cs` | role-match |
| `backend/src/Taza.Domain/Inventory/StockCountLine.cs` | model (child entity) | append-only | `backend/src/Taza.Domain/Orders/OrderLine.cs` | exact |
| `backend/src/Taza.Domain/Notifications/Notification.cs` | model (entity) | append-only / CRUD | `backend/src/Taza.Domain/Orders/ApprovalLog.cs` | role-match |
| `backend/src/Taza.Application/Features/Stock/StockCommands.cs` | command/query DTOs | request-response | `backend/src/Taza.Application/Features/Orders/OrderCommands.cs` | exact |
| `backend/src/Taza.Application/Features/Stock/StockDtos.cs` | output DTOs | request-response | `backend/src/Taza.Application/Features/Items/ItemDtos.cs` | exact |
| `backend/src/Taza.Application/Features/Stock/StockValidators.cs` | validator | transform | `backend/src/Taza.Application/Features/Orders/OrderValidators.cs` | exact |
| `backend/src/Taza.Application/Features/Stock/StockHandlers.cs` | service/handler | CRUD + ledger | `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs`, `backend/src/Taza.Application/Features/Items/ItemHandlers.cs` | exact |
| `backend/src/Taza.Application/Features/Stock/IStockRepository.cs` | repository interface | CRUD + locking | `backend/src/Taza.Application/Features/Orders/IOrderRepository.cs` | exact |
| `backend/src/Taza.Application/Features/Notifications/INotificationRepository.cs` | repository interface | CRUD | `backend/src/Taza.Application/Files/IFileRepository.cs` | role-match |
| `backend/src/Taza.Application/Features/Notifications/NotificationHandlers.cs` | service/handler | request-response | `backend/src/Taza.Application/Features/Items/ItemHandlers.cs` | role-match |
| `backend/src/Taza.Application/Features/Files/FileHandlers.cs` | service/handler (modify) | file-I/O | `backend/src/Taza.Application/Features/Files/FileHandlers.cs` | exact |
| `backend/src/Taza.Application/DependencyInjection.cs` | config (modify) | — | `backend/src/Taza.Application/DependencyInjection.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | config/ORM (modify) | CRUD | `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/StockRepository.cs` | repository | CRUD + row-locking | `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs` | role-match |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/NotificationRepository.cs` | repository | CRUD | `backend/src/Taza.Infrastructure/Persistence/Repositories/FileRepository.cs` | role-match |
| `backend/src/Taza.Infrastructure/Persistence/Migrations/*_P05_Inventory.cs` | migration | — | `backend/src/Taza.Infrastructure/Persistence/Migrations/20261218110120_P04_DesignAndGate1.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | seed service (modify) | CRUD | `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | exact |
| `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | seed/reset (modify) | batch | `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | exact |
| `backend/src/Taza.Infrastructure/DependencyInjection.cs` | config (modify) | — | `backend/src/Taza.Infrastructure/DependencyInjection.cs` | exact |
| `backend/src/Taza.Api/Endpoints/StockEndpoints.cs` | endpoint | request-response | `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs`, `backend/src/Taza.Api/Endpoints/DesignQueueEndpoints.cs` | exact |
| `backend/src/Taza.Api/Endpoints/NotificationsEndpoints.cs` | endpoint | request-response | `backend/src/Taza.Api/Endpoints/DesignQueueEndpoints.cs` | exact |
| `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` | error mapper (verify) | transform | `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` | exact |
| `backend/src/Taza.Api/Program.cs` | config (modify) | — | `backend/src/Taza.Api/Program.cs` | exact |
| `frontend/src/api/stock.ts` & `frontend/src/api/notifications.ts` | API client | request-response | `frontend/src/api/orders.ts` | exact |
| `frontend/src/pages/stock/index.tsx` (+ drawers/modals) | component (page) | CRUD | `frontend/src/pages/design-queue/index.tsx`, `frontend/src/components/ProofUploadPanel.tsx`, `frontend/src/components/AllowedActions.tsx` | exact |
| `frontend/src/App.tsx`, `AppLayout.tsx`, `accessControl.ts` | route/nav/auth (modify) | — | `frontend/src/App.tsx`, `frontend/src/components/AppLayout.tsx`, `frontend/src/providers/accessControl.ts` | exact |
| `frontend/e2e/tests/p05-inventory.spec.ts` | E2E test | — | `frontend/e2e/tests/p04-design.spec.ts` | exact |

---

## Pattern Assignments

### 1. Backend Domain (`backend/src/Taza.Domain/`)

#### Existing Inventory Foundation (`ItemLocation.cs`, `Location.cs`, `Item.cs`)
**Analogs:**
- `backend/src/Taza.Domain/Inventory/ItemLocation.cs` (lines 3–36)
- `backend/src/Taza.Domain/Inventory/Location.cs` (lines 3–30)
- `backend/src/Taza.Domain/Inventory/Item.cs` (lines 5–109)

Already present from P02 — do **not** recreate:
- `Location.Store2F = "STORE_2F"` and `Location.Store6F = "STORE_6F"` (`Location.cs` lines 5–6).
- `ItemLocation` already has `ReorderLevel`, `OnHand`, `Reserved`, and computed `Available => OnHand - Reserved` (`ItemLocation.cs` lines 17–23).
- Add controlled `internal void ApplyBalance(decimal onHand)` (or mutate via `internal` method called by `StockLedger`) keeping `private set` on `OnHand` and `Reserved`.

#### `Inventory/StockMovement.cs`, `Inventory/DamageRequest.cs`, `Inventory/StockTransfer.cs`, `Notifications/Notification.cs`
**Analogs:**
- `backend/src/Taza.Domain/Orders/ApprovalLog.cs` (lines 3–75) — append-only entity pattern
- `backend/src/Taza.Domain/Orders/Proof.cs` (lines 5–50) — entity with guarded state transition (`EnsureDeletable`, `MarkApproved`)

Key conventions (copied from `ApprovalLog.cs` lines 5–75 and `Proof.cs` lines 5–50):
```csharp
public sealed class StockMovement
{
    private StockMovement()
    {
    }

    public Guid Id { get; private set; }
    // private set properties only; no update/delete methods on append-only records

    internal static StockMovement Create(...) => new()
    {
        Id = Guid.CreateVersion7(),
        // ...
    };
}
```
- Use `private` parameterless constructor for EF Core.
- Use `Guid.CreateVersion7()` for all primary keys (never `Guid.NewGuid()`).
- Always accept `DateTimeOffset at` (from injected `TimeProvider`), never `DateTimeOffset.UtcNow`.
- Return `Result` / `Result<T>` with `DomainError(code, message)` for rule violations:
  - `STOCK_NEGATIVE_NOT_ALLOWED` (409)
  - `STOCK_INSUFFICIENT` (409)
  - `STOCK_DAMAGE_NOT_PENDING` (409)
  - `VALIDATION_FAILED` (400 — e.g. damage request without photo `UT-05-18`)
  - `AUTH_FORBIDDEN` (403 — e.g. `PrintLead` acting on `STORE_6F` `UT-05-20`)

#### `Inventory/StockLedger.cs` & `Inventory/StockAlert.cs`
**Analog:** `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` (`OrderDomainEvent`, `OrderStatusChangedEvent` records, lines 27–29)

- Keep `StockLedger` pure and deterministic (no EF Core, no `TimeProvider` static calls) so all `UT-05-01..14` run directly in `Taza.Domain.Tests`.
- Return a typed result containing the created `StockMovement` plus optional `StockAlert?` domain event when crossing `StockState` boundaries (`Ok` ↔ `Low` ↔ `Out`).
- State rules from `docs/phases/P05-inventory.md` (`UT-05-08..10`):
  - `Available <= 0` → `Out`
  - `Available <= ReorderLevel` → `Low`
  - `Available > ReorderLevel` → `Ok`
- Alert rules (`UT-05-11..14`): raise `StockAlert` **only** when `newState != previousState` (no duplicate alert when staying `Low`).

#### `Inventory/StockCount.cs` & `Inventory/StockCountLine.cs`
**Analogs:** `backend/src/Taza.Domain/Orders/Order.cs` (child list `private set`), `backend/src/Taza.Domain/Orders/OrderLine.cs`

- `StockCount` owns `public List<StockCountLine> Lines { get; private set; } = [];`.
- Each line records `ItemId`, `SystemQty`, `CountedQty`, `Variance` (`CountedQty - SystemQty`), `Reason`, and optional `MovementId` (null when `Variance == 0`, per `UT-05-19`).

---

### 2. Backend Application (`backend/src/Taza.Application/`)

#### `Features/Stock/StockCommands.cs`, `StockDtos.cs`, `StockValidators.cs`, `StockHandlers.cs`, `IStockRepository.cs`
**Analogs:**
- `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` (lines 11–77: `OrderErrors`, `OrderHandlerSupport`)
- `backend/src/Taza.Application/Features/Items/ItemHandlers.cs` (lines 9–60: permission check → FluentValidation → repository → domain → `IUnitOfWork`)
- `backend/src/Taza.Application/Features/Items/ItemDtos.cs` (lines 42–67: `[property: PriceField]` redaction attribute)

**`[PriceField]` pattern** (`ItemDtos.cs` lines 42–51):
```csharp
public sealed record ItemDto(
    Guid Id,
    string Code,
    string NameEn,
    string NameAm,
    string Category,
    string Unit,
    [property: PriceField] decimal StandardCost,
    bool Active,
    IReadOnlyList<ItemLocationDto> Locations)
```
Apply `[property: PriceField]` to `UnitCost` on `StockMovementDto` so `PrintLead` and `GarmentLead` (who do **not** hold `Permissions.PricesView`) never receive cost data (`PriceFieldJsonTypeInfoModifier`).

**Handler shape** (`ItemHandlers.cs` lines 21–60):
```csharp
public sealed class CreateItemHandler(
    ICurrentUser currentUser,
    IItemRepository items,
    IUnitOfWork unitOfWork)
{
    private static readonly CreateItemValidator Validator = new();

    public async Task<Result<ItemDto>> HandleAsync(
        CreateItemCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ItemsManage))
        {
            return Result.Failure<ItemDto>(ItemErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<ItemDto>(ValidationErrors.From(validation));
        }
        // ...
    }
}
```
Register every new handler in `backend/src/Taza.Application/DependencyInjection.cs` (`AddApplication`, lines 17–64) with `services.AddScoped<...Handler>()`.

#### `Features/Files/FileHandlers.cs` — **REQUIRED EDIT for damage photo upload**
**Analog:** `backend/src/Taza.Application/Features/Files/FileHandlers.cs` (lines 19–41)

```csharp
internal static class FileAuthorization
{
    public static bool CanUpload(ICurrentUser currentUser) =>
        currentUser.IsAuthenticated
        && (currentUser.HasPermission(Permissions.OrdersCreate)
            || currentUser.HasPermission(Permissions.OrdersUploadProof)
            || currentUser.HasPermission(Permissions.OrdersLogDecision));
```
- **Gap found:** `FileAuthorization.CanUpload` currently omits `Permissions.StockRequestDamage`! Without adding `|| currentUser.HasPermission(Permissions.StockRequestDamage)`, `PrintLead` and `GarmentLead` receive `403 AUTH_FORBIDDEN` on `POST /api/files` when uploading a damage photo.
- `FileAuthorization.CanAccess` (lines 27–40) already allows `file.UploadedBy == userId || currentUser.Role == Role.SecondManager` when `file.OrderId is null`, which covers the requesting lead and `SecondManager`. If `FirstManager` also needs to view damage photos, extend `CanAccess` or link damage photo authorization explicitly.

---

### 3. Backend Infrastructure (`backend/src/Taza.Infrastructure/`)

#### `Persistence/TazaDbContext.cs`
**Analog:** `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` (lines 21–58, 144–157, 295–323)

- Add `DbSet`s: `StockMovements`, `DamageRequests`, `StockTransfers`, `StockCounts`, `StockCountLines`, `Notifications`.
- Reuse `IUnitOfWork.WithTransactionAsync` (lines 46–58) so stock movement posting, `ItemLocation` update, and `Notification` creation commit atomically:
```csharp
public async Task<T> WithTransactionAsync<T>(
    Func<CancellationToken, Task<T>> action,
    CancellationToken cancellationToken = default)
{
    await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
    var result = await action(cancellationToken);
    if (result is not Result { IsSuccess: false })
    {
        await transaction.CommitAsync(CancellationToken.None);
    }

    return result;
}
```
- Match `ItemLocation` precision (`TazaDbContext.cs` lines 149–151): `.HasPrecision(14, 3)` for all quantity fields (`Quantity`, `SystemQty`, `CountedQty`, `Variance`); `.HasPrecision(14, 2)` for `UnitCost`.
- Match enum mapping (`TazaDbContext.cs` lines 317–319): `.HasConversion<string>().HasMaxLength(32)`.
- Use `.ValueGeneratedNever()` on all `Guid` PKs.
- Use `OnDelete(DeleteBehavior.Restrict)` for `Item`, `Location`, `Supplier` FKs (never cascade-delete ledger history).

#### `Persistence/Repositories/StockRepository.cs` & `NotificationRepository.cs`
**Analogs:**
- `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs` (lines 7–110) — filtering, pagination, `GetUserNamesAsync`
- `backend/src/Taza.Infrastructure/Persistence/Repositories/FileRepository.cs` (lines 7–29) — simple repository shape

Register in `backend/src/Taza.Infrastructure/DependencyInjection.cs` (`AddInfrastructure`, lines 60–75) with `services.AddScoped<IStockRepository, StockRepository>()` and `services.AddScoped<INotificationRepository, NotificationRepository>()`.

Note on **row locking (`T05-01`)**: See **No Analog Found** below for the PostgreSQL `SELECT ... FOR UPDATE` pattern to add in `StockRepository.GetOrCreateForUpdateAsync` (lock `item_locations` rows in deterministic `(item_id, location_id)` order inside `WithTransactionAsync` to prevent deadlocks on transfers).

#### `Persistence/Migrations/*_P05_Inventory.cs`
**Analog:** `backend/src/Taza.Infrastructure/Persistence/Migrations/20261218110120_P04_DesignAndGate1.cs`

Generate via `dotnet ef migrations add P05_Inventory` from `Taza.Infrastructure` targeting `Taza.Api` startup project, using snake_case table/column names (`UseSnakeCaseNamingConvention()` in `DependencyInjection.cs` line 33).

#### `Persistence/MasterDataSeedService.cs`
**Analog:** `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` (lines 46–58, 284–345)

Add `"stock-paper-1200" => await SeedStockPaper1200Async(cancellationToken)` to `SeedScenarioAsync` (line 50). Reuse `SeedItemsBasicAsync` / `EnsureItemAsync` (`PAPER-A4-80` in `STORE_2F`, `ReorderLevel = 200m`), make it idempotent (check if opening movement already exists), and post a real `StockIn` movement of `1200` at `STORE_2F` updating `ItemLocation.OnHand = 1200m` so ledger sum matches cached balance (`E2E-05-02`).

#### `Auth/IdentitySeedService.cs`
**Analog:** `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` (lines 51–78)

Update the `TRUNCATE TABLE` statement in `ResetAsync` (lines 55–59) to include all new Phase 6 tables **before** `item_locations, items, locations, suppliers` (to satisfy FK order):
```sql
TRUNCATE TABLE notifications, stock_count_lines, stock_counts, stock_transfers,
    damage_requests, stock_movements,
    approval_logs, proofs, stored_files, order_status_histories, order_lines, orders,
    clients, item_locations, items, locations, suppliers,
    refresh_tokens, asp_net_users, asp_net_roles, asp_net_user_claims,
    asp_net_user_logins, asp_net_user_tokens, asp_net_user_roles, asp_net_role_claims
    RESTART IDENTITY;
```

---

### 4. Backend API (`backend/src/Taza.Api/`)

#### `Endpoints/StockEndpoints.cs` & `Endpoints/NotificationsEndpoints.cs`
**Analogs:**
- `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` (lines 9–60) — route group + `.RequireAuthorization(Permissions.*)` + `.WithName(...)` + `.Produces<T>()` + `.ProducesProblem(...)`
- `backend/src/Taza.Api/Endpoints/DesignQueueEndpoints.cs` (lines 7–51) — concise read + action endpoint group

**Critical P05 invariant (`docs/phases/P05-inventory.md` exit checklist):**
- **NO** `PUT`, `PATCH`, or `DELETE` routes under `/api/stock/movements`.
- Register `app.MapStockEndpoints();` and `app.MapNotificationsEndpoints();` in `backend/src/Taza.Api/Program.cs` alongside lines 163–173.

#### `Errors/ProblemDetailsMapper.cs`
**Analog:** `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` (lines 59–79)

Already maps all `STOCK_*` codes to `409 Conflict` (`ProblemDetailsMapper.cs` lines 74–76):
```csharp
_ when code.StartsWith("ORDER_", StringComparison.Ordinal)
    || code.StartsWith("STOCK_", StringComparison.Ordinal)
    || code.StartsWith("PAYMENT_", StringComparison.Ordinal) => StatusCodes.Status409Conflict,
```
No changes required in `ProblemDetailsMapper.cs` for `STOCK_INSUFFICIENT`, `STOCK_NEGATIVE_NOT_ALLOWED`, or `STOCK_DAMAGE_NOT_PENDING`.

---

### 5. Frontend & E2E (`frontend/`)

#### `src/api/stock.ts` & `src/api/notifications.ts`
**Analog:** `frontend/src/api/orders.ts` (lines 1–75)

Use the same `request(path, method, body)` wrapper around `authenticatedFetch` + `readProblem` (`orders.ts` lines 14–23):
```ts
async function request(path: string, method = 'GET', body?: unknown) {
  const response = await authenticatedFetch(new Request(new URL(apiBaseUrl + path, window.location.origin), {
    method,
    ...(body !== undefined ? { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) } : {}),
  }));
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response;
}
```
After adding backend endpoints, regenerate `frontend/src/api/schema.d.ts` via `npm run gen:api`.

#### `src/pages/stock/index.tsx` & Drawers/Modals
**Analogs:**
- `frontend/src/pages/design-queue/index.tsx` (lines 13–120) — `ResponsiveList`, request-sequence guard (`requestSeqRef`) to prevent stale filter responses, inline error `Alert`, `AntApp.useApp()` toast messages
- `frontend/src/components/ProofUploadPanel.tsx` (lines 28–100) — file upload component calling `uploadFile(file)` from `src/api/files.ts`; accept `inputTestId`, reuse or parameterize `accept`/`capture` for mobile damage photo
- `frontend/src/components/AllowedActions.tsx` (lines 43–65) — responsive modal (desktop) / full-width drawer (`useMediaQuery('(min-width: 768px)')` mobile) pattern for action forms

Required `data-testid` values from `docs/phases/P05-inventory.md`:
`stock-in`, `stock-balance-row`/`stock-balance-card`, `stock-state-tag`, `damage-request`, `damage-approvals`, `damage-approve`, `damage-reject`, `stock-transfer`, `transfer-receive`, `stock-count`, `movement-history`, `notifications-list`.

#### `src/providers/accessControl.ts`, `src/components/AppLayout.tsx`, `src/App.tsx`
**Analogs:**
- `frontend/src/providers/accessControl.ts` (lines 5–15): add `stock: 'stock.view'` (and `notifications: null` if separate route).
- `frontend/src/components/AppLayout.tsx` (lines 13–23): add `{ resource: 'stock', icon: ... }` to `navigation`.
- `frontend/src/App.tsx` (lines 32–42, 101–128): add `{ name: 'stock', list: '/stock' }` to `resources` and `<Route element={<RequireResource resource="stock" />}><Route path="/stock" element={<StockPage />} /></Route>`.

#### `e2e/tests/p05-inventory.spec.ts`
**Analog:** `frontend/e2e/tests/p04-design.spec.ts` (lines 1–60)

Reuse existing helpers:
- `apiAs`, `loginAs`, `logout` from `../support/auth`
- `expectNoHorizontalScroll`, `expectProblem`, `expectTouchTarget`, `openNav`, `resetDb`, `seed` from `../support/helpers`
- `test.beforeEach(async ({ request }) => { await resetDb(request); });`
- Reuse `frontend/e2e/fixtures/proof.jpg` for damage photo upload tests (`E2E-05-03`, `E2E-05-04`, `E2E-05-11`).
- Tag tests with `@P05`, `@floor`, `@api` per `docs/phases/P05-inventory.md`.

---

## Shared Patterns

### Floor / Store Authorization (`PrintLead` → `STORE_2F`, `GarmentLead` → `STORE_6F`)
**Source:** `backend/src/Taza.Domain/Users/FloorRules.cs` (lines 3–17) & `backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs` (lines 12–82)
**Apply to:** Stock In (`T05-02`), Damage Request (`T05-04`), Transfer Receive (`T05-05`)

```csharp
public static int DefaultFloorFor(Role role) => role switch
{
    Role.PrintLead or Role.PrintOperator => PrintingFloor,
    Role.GarmentLead or Role.GarmentOperator => GarmentFloor,
    _ => OfficeFloor,
};
```
`SecondManager` has all permissions (`Permissions.All`) and can act on both `STORE_2F` and `STORE_6F`. `PrintLead` (`Floor == 2`) may only act on `Location.Store2F`; `GarmentLead` (`Floor == 6`) may only act on `Location.Store6F`. Violation returns `403 AUTH_FORBIDDEN` (`UT-05-20`, `E2E-05-10`).

### Existing Stock Permissions (already seeded in `Permissions.cs` & `PermissionMatrix.cs`)
**Source:** `backend/src/Taza.Application/Common/Auth/Permissions.cs` (lines 28–32)
- `stock.view` → `FirstManager`, `SecondManager`, `PrintLead`, `GarmentLead`
- `stock.manage-own` → `SecondManager`, `PrintLead`, `GarmentLead`
- `stock.request-damage` → `SecondManager`, `PrintLead`, `GarmentLead`
- `stock.approve-damage` → `SecondManager`
- `stock.count` → `SecondManager`
- `prices.view` → `FirstManager`, `SecondManager`, `Accountant` (**not** `PrintLead`/`GarmentLead`)

### Append-Only Ledger & `[PriceField]` Zero-Leak Redaction
- Never expose `PUT`/`PATCH`/`DELETE` for `StockMovement`.
- Always mark `UnitCost` with `[property: PriceField]` on DTOs returned to roles without `prices.view`.

### i18n & Mobile-First UI
- Add matching keys to both `frontend/src/providers/locales/en.json` and `frontend/src/providers/locales/am.json` (checked by Vitest `i18n.test.ts` key-parity test and `eslint-plugin-i18next`).
- Numeric inputs on mobile must include `inputMode="numeric"`. Submit buttons must be `>= 44px` height (`expectTouchTarget`). Drawers full-width on `< md` / `small` (`360x640`).

---

## No Analog Found

Items with no existing analog in the codebase (planner should follow `docs/02-backend-guide.md` and `docs/phases/P05-inventory.md`):

| File / Feature | Role | Data Flow | Reason |
|---|---|---|---|
| `StockRepository` `SELECT ... FOR UPDATE` row locking | repository | locking + CRUD | No existing repository uses raw SQL row-level locking; use EF Core `FromSqlInterpolated($"SELECT * FROM item_locations WHERE id = {id} FOR UPDATE")` inside `IUnitOfWork.WithTransactionAsync` (lock rows in sorted `(item_id, location_id)` order on transfers). |
| `Notifications` entity, repository, and `GET /api/notifications` | model / slice / endpoint | event-driven / CRUD | No notification system exists yet (full SignalR/Hangfire/Telegram delivery is P11; P05 only stores in-app notification rows for `SM`, `FM`, and store lead and serves `GET /api/notifications`). |
| Mobile camera photo input (`capture="environment"`) | component | file-I/O | `ProofUploadPanel.tsx` uses `<input type="file" accept="...">` without `capture="environment"`; parameterize `ProofUploadPanel` or create a small damage-photo upload wrapper accepting images with `capture="environment"` for `E2E-05-11`. |

---

## Metadata

**Analog search scope:** `backend/src/Taza.Domain/`, `backend/src/Taza.Application/`, `backend/src/Taza.Infrastructure/`, `backend/src/Taza.Api/`, `frontend/src/`, `frontend/e2e/tests/`, `docs/phases/P05-inventory.md`, `docs/02-backend-guide.md`
**Files scanned:** 26 source/spec files (via `graphify query` + targeted `read_file`)
**Tracked-source check:** All 19 primary analog paths verified via `git ls-files`
**Pattern extraction date:** 2026-12-19
