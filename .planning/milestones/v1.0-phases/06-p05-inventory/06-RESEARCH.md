# Phase 6: P05 - Inventory - Research

**Researched:** 2026-12-19
**Domain:** Append-only stock ledger, PostgreSQL row-level locking, damage approvals, store transfers, physical stock counts, low/out-of-stock alerts, mobile-first inventory UI (.NET 10 + EF Core 10 + React/Refine/AntD v5)
**Confidence:** HIGH (all existing codebase seams read directly this session; zero new external packages required)

## Summary

Phase 6 (`P05 - Inventory`) builds the append-only stock ledger per item per store (`STORE_2F`, `STORE_6F`), supporting stock in, damage request + manager approval workflow, inter-store transfers with receiving confirmation, physical stock counts with variance reports, movement history, and low/out-of-stock alerts stored as in-app notifications.

All foundational dependencies from P02/P03/P04 are already in place: `Item`, `ItemLocation`, `Location`, `Supplier`, `PermissionMatrix` (including `stock.view`, `stock.manage-own`, `stock.request-damage`, `stock.approve-damage`, `stock.count`), `ProblemDetailsMapper` (already maps all `STOCK_*` codes to HTTP `409 Conflict`), `[PriceField]` JSON redaction, `StoredFile` + MinIO file upload pipeline, `ResponsiveList`, `DualDate`, and `AppLayout`. **No new NuGet or npm packages are needed.**

**Critical existing gap uncovered:** `FileAuthorization.CanUpload` in `backend/src/Taza.Application/Features/Files/FileHandlers.cs:21-25` only allows `OrdersCreate`, `OrdersUploadProof`, and `OrdersLogDecision`. `PrintLead` and `GarmentLead` do not hold those permissions — they hold `Permissions.StockRequestDamage`. `CanUpload` must be updated to include `Permissions.StockRequestDamage` so floor leads can upload damage photos.

**Primary recommendation:** Implement `StockLedger` as a pure domain service in `Taza.Domain.Inventory` with deterministic state transitions and `StockAlert` return values, enforce `SELECT ... FOR UPDATE` on `item_locations` inside `IUnitOfWork.WithTransactionAsync` in `Taza.Infrastructure`, expose zero `PUT`/`PATCH`/`DELETE` routes under `/api/stock/movements`, mark `UnitCost` with `[property: PriceField]` on DTOs, and reuse `uploadFile`, `ResponsiveList`, `DualDate`, and bottom full-width `Drawer` patterns on the frontend.

## Phase Requirements & Spec Scope

From `docs/phases/P05-inventory.md` (`FR-INV-02..09`, SRS §6 StockMovement rules):

| ID | Task | Scope |
|---|---|---|
| T05-01 | StockLedger | Domain service per `docs/02-backend-guide.md §6`; cached `OnHand`/`Reserved` on `ItemLocation`; row lock in Infrastructure |
| T05-02 | Stock in | `POST /api/stock/in {itemId, locationCode, quantity, unitCost, supplierId?, reference, date}`; SM or that store's lead (`PrintLead` → `STORE_2F`, `GarmentLead` → `STORE_6F`) |
| T05-03 | Balances | `GET /api/stock?location=&item=&state=low|out` → `onHand`, `reserved`, `available`, `state` |
| T05-04 | Damage | `POST /api/stock/damage-requests` (lead of that store; quantity, reason, photo required); `POST /api/stock/damage-requests/{id}/decision {approve|reject}` (SM). Only approval posts a `Damage` movement |
| T05-05 | Transfer | `POST /api/stock/transfers {itemId, from, to, quantity}` → `TransferOut` posted; receiving lead `POST /api/stock/transfers/{id}/receive` → `TransferIn` posted |
| T05-06 | Stock count | `POST /api/stock/counts {locationCode, lines:[{itemId, countedQty, reason}]}` (SM) → `Adjustment` per difference; `GET /api/stock/counts/{id}` variance report |
| T05-07 | Movement history | `GET /api/stock/movements?itemId=&location=&from=&to=` |
| T05-08 | Alerts | State change `Ok → Low → Out` (and back) raises `StockAlert` domain event; stored as in-app notification records for SM, FM, and the store lead; simple `GET /api/notifications` list |
| T05-09 | Seed | `stock-paper-1200` scenario in `MasterDataSeedService` |
| T05-10 | UI | Stock page (balances, filters, state tags), Stock in drawer, Damage request (camera photo on mobile), Damage approvals list (SM), Transfer + receive, Stock count entry (numeric inputs), Movement history |

**Out of scope:** Order reservations (P06), issue to production (P08), valuation report (later), SignalR push & Telegram delivery (P11).

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|---|---|---|---|
| Ledger math, sign rules, state transitions (`Ok`/`Low`/`Out`), `StockAlert` detection | Domain (`Taza.Domain/Inventory`) | — | Pure business rules; zero I/O; directly unit-tested by `UT-05-01..21` |
| Store-scoped auth, handler orchestration, DTO mapping, `[PriceField]` tagging | Application (`Taza.Application/Features/Stock`) | API (`Taza.Api`) | Keeps permission checks & redaction server-side per `GEMINI.md` |
| PostgreSQL row lock (`SELECT ... FOR UPDATE`), append-only persistence, transactions | Infrastructure (`Taza.Infrastructure/Persistence`) | — | Prevents lost updates and negative stock under concurrent requests |
| File upload authorization for damage photos | Application (`Taza.Application/Features/Files`) | Infrastructure (`MinioFileStore`) | Reuses existing `StoredFile` + MinIO pipeline |
| Mobile-first UI (numeric keypad, camera capture, full-width drawers, notifications list) | Browser (`frontend/src/pages/stock`) | — | Presentation only; no stock math or permission decisions in UI |

## Existing Codebase Seams (Verified via Read)

### 1. Domain Entities (`backend/src/Taza.Domain/Inventory/`)
- `Location` (`Location.cs:5-6`):
  ```csharp
  public const string Store2F = "STORE_2F";
  public const string Store6F = "STORE_6F";
  ```
  Fields: `Id`, `Code`, `NameEn`, `NameAm`, `Floor` (`[VERIFIED: backend/src/Taza.Domain/Inventory/Location.cs:12-20]`).
- `Item` (`Item.cs:11-27`): `Id`, `Code`, `NameEn`, `NameAm`, `Category`, `Unit`, `StandardCost`, `Active`, `Locations` (`List<ItemLocation>`).
- `ItemLocation` (`ItemLocation.cs:9-23`):
  ```csharp
  public Guid Id { get; private set; }
  public Guid ItemId { get; private set; }
  public Guid LocationId { get; private set; }
  public Location? Location { get; private set; }
  public decimal ReorderLevel { get; private set; }
  public decimal OnHand { get; private set; }
  public decimal Reserved { get; private set; }
  public decimal Available => OnHand - Reserved;
  ```
  `[VERIFIED: backend/src/Taza.Domain/Inventory/ItemLocation.cs:9-23]`
  Currently has `internal static Create(...)` and `internal void SetReorderLevel(...)`. Add `internal void ApplyBalances(decimal onHand, decimal reserved)` so **only** `StockLedger` (same assembly) can mutate cached `OnHand`/`Reserved`.
- `Supplier` (`Supplier.cs:12-18`): `Id`, `Name`, `Phone`, `ItemsNote`.

### 2. Permissions & Store Scoping
- `Permissions.cs:28-32` (`[VERIFIED: backend/src/Taza.Application/Common/Auth/Permissions.cs:28-32]`):
  ```csharp
  public const string StockView = "stock.view";
  public const string StockManageOwn = "stock.manage-own";
  public const string StockRequestDamage = "stock.request-damage";
  public const string StockApproveDamage = "stock.approve-damage";
  public const string StockCount = "stock.count";
  ```
- `PermissionMatrix.cs` (`[VERIFIED: backend/src/Taza.Application/Common/Auth/PermissionMatrix.cs:12-81]`):
  - `FirstManager`: `StockView`, `ReportsStockOwn`, `PricesView`
  - `SecondManager`: all `Permissions.All` (includes all `stock.*` and `PricesView`)
  - `PrintLead`: `ItemsView`, `StockView`, `StockManageOwn`, `StockRequestDamage`, `ReportsStockOwn` (NO `PricesView`, NO `StockApproveDamage`, NO `StockCount`)
  - `GarmentLead`: `ItemsView`, `StockView`, `StockManageOwn`, `StockRequestDamage`, `ReportsStockOwn` (NO `PricesView`, NO `StockApproveDamage`, NO `StockCount`)
  - `Designer`, `Accountant`, `PrintOperator`, `GarmentOperator`, `SystemAdmin`: no `stock.*` permissions.
- `FloorRules.cs:5-14` (`[VERIFIED: backend/src/Taza.Domain/Users/FloorRules.cs:5-14]`):
  ```csharp
  public const int OfficeFloor = 1;
  public const int PrintingFloor = 2;
  public const int GarmentFloor = 6;
  ```
  Store-scope check helper (in `Taza.Application/Features/Stock/StockAccess.cs`):
  - `SecondManager` can act on any store (`STORE_2F`, `STORE_6F`).
  - `PrintLead` (floor 2) can act only on `location.Floor == FloorRules.PrintingFloor` (`STORE_2F`).
  - `GarmentLead` (floor 6) can act only on `location.Floor == FloorRules.GarmentFloor` (`STORE_6F`).
  - Any mismatch returns `AUTH_FORBIDDEN` (403) — covers `UT-05-20`, `UT-05-21`, `E2E-05-10`.

### 3. Error Codes & `ProblemDetailsMapper`
- `ProblemDetailsMapper.cs:74-76` (`[VERIFIED: backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs:74-76]`):
  ```csharp
  _ when code.StartsWith("ORDER_", StringComparison.Ordinal)
      || code.StartsWith("STOCK_", StringComparison.Ordinal)
      || code.StartsWith("PAYMENT_", StringComparison.Ordinal) => StatusCodes.Status409Conflict,
  ```
  All three P05 error codes automatically map to HTTP `409`:
  - `STOCK_INSUFFICIENT` (409)
  - `STOCK_NEGATIVE_NOT_ALLOWED` (409)
  - `STOCK_DAMAGE_NOT_PENDING` (409)
  - `STOCK_TRANSFER_NOT_PENDING` (409 — add to `docs/02-backend-guide.md §7` if introduced for duplicate receive protection)
  - `VALIDATION_FAILED` (400), `AUTH_FORBIDDEN` (403), `NOT_FOUND` (404) already mapped.

### 4. File Upload & Damage Photo Authorization Gap
- `StoredFile` (`backend/src/Taza.Domain/Files/StoredFile.cs:11-27`) stores `Id`, `OriginalName`, `MimeType`, `SizeBytes`, `ObjectKey`, `ThumbnailObjectKey`, `OrderId` (nullable), `UploadedBy`, `CreatedAt`.
- `FilesEndpoints` (`backend/src/Taza.Api/Endpoints/FilesEndpoints.cs:17-35`): `POST /api/files`, `GET /api/files/{id}`, `GET /api/files/{id}/thumbnail`.
- **Gap in `FileAuthorization.CanUpload`** (`backend/src/Taza.Application/Features/Files/FileHandlers.cs:21-25`):
  ```csharp
  public static bool CanUpload(ICurrentUser currentUser) =>
      currentUser.IsAuthenticated
      && (currentUser.HasPermission(Permissions.OrdersCreate)
          || currentUser.HasPermission(Permissions.OrdersUploadProof)
          || currentUser.HasPermission(Permissions.OrdersLogDecision));
  ```
  **Fix required in P05:** add `|| currentUser.HasPermission(Permissions.StockRequestDamage)` to `CanUpload`.
- **Access check in `FileAuthorization.CanAccess`** (`FileHandlers.cs:34-37`):
  ```csharp
  if (file.OrderId is null)
  {
      return file.UploadedBy == userId || currentUser.Role == Role.SecondManager;
  }
  ```
  This already permits the uploading lead (`UploadedBy == userId`) and `SecondManager` to view/download damage photos without any schema change to `StoredFile`. Keep `FirstManager` able to view stock photos too if needed by adding `|| currentUser.HasPermission(Permissions.StockApproveDamage)`.

### 5. Price Redaction
- `PriceFieldJsonTypeInfoModifier` (`backend/src/Taza.Api/Serialization/PriceFieldJsonTypeInfoModifier.cs:11-34`) omits any property marked `[PriceField]` unless the caller holds `Permissions.PricesView`.
- Apply `[property: PriceField]` to `UnitCost` on `StockMovementDto` (and any cost/value fields on stock DTOs), matching `ItemDto` (`backend/src/Taza.Application/Features/Items/ItemDtos.cs:49`).
- On the frontend, render `unitCost` only via `<Money>` so floor leads (`PrintLead`/`GarmentLead`) see zero price leakage.

### 6. Database Context, Seed & Reset
- `TazaDbContext` (`backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs:16-33`): uses `.UseSnakeCaseNamingConvention()`, `ValueGeneratedNever()` for UUID v7 PKs, `HasPrecision(14, 3)` for quantities, `HasPrecision(14, 2)` for money, `HasConversion<string>()` for enums.
- `IdentitySeedService.ResetAsync` (`backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs:54-59`) truncates an explicit table list. **Must add:** `stock_movements`, `damage_requests`, `stock_transfers`, `stock_count_lines`, `stock_counts`, `notifications`.
- `MasterDataSeedService` (`backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs:50-57`) currently handles `client-basic`, `items-basic`, `order-pending-printing`, `order-awaiting-design-approval`.
  - **Add scenario `"stock-paper-1200"`:** calls `SeedItemsBasicAsync` first, then ensures `PAPER-A4-80` at `STORE_2F` has a `StockIn` movement of `1200` (unitCost `2.50m`, ref `"SEED-001"`) **only if** no movements exist for that item+location (idempotent). Returns `{ paperId, fabricId, locationCode: "STORE_2F", onHand: 1200 }`.

### 7. Frontend Conventions & Existing Components
- `frontend/src/api/files.ts:6-18`: `uploadFile(file: File): Promise<StoredFile>` posts `multipart/form-data` to `/api/files` with auth header.
- `frontend/src/components/ResponsiveList.tsx:16-43`: AntD `Table` at `>= 768px`, stacked `List` + `Card` (`data-testid={cardTestId}`) below `768px`.
- `frontend/src/components/DualDate.tsx:14-32`: Ethiopian + Gregorian date renderer.
- `frontend/src/providers/accessControl.ts:5-15`: `resources` map. **Add:** `stock: 'stock.view'` and `notifications: null` (or show notifications in `AppHeader` drawer/bell for any authenticated user).
- `frontend/src/components/AppLayout.tsx:13-23`: `navigation` array. **Add:** `{ resource: 'stock', icon: DatabaseOutlined }`.
- `frontend/src/components/AppHeader.tsx:15-51`: currently has `LanguageSwitch` and user dropdown. **Add:** notification bell button with unread badge opening a responsive `Drawer` containing `data-testid="notifications-list"`.
- `frontend/src/providers/locales/en.json` & `am.json`: all strings under `stock.*`, `notifications.*`, `nav.stock`, `errors.STOCK_*` must exist in **both** files (enforced by Vitest key-parity test `VT-01-03`).
- E2E helpers live at **`frontend/e2e/support/helpers.ts`** and **`frontend/e2e/support/auth.ts`** (not `e2e/tests/helpers.ts`):
  - `expectNoHorizontalScroll(page: Page)`
  - `expectTouchTarget(locator: Locator)` (checks `>= 44x44px` when `hasTouch` is true)
  - `resetDb(request: APIRequestContext)`
  - `seed(request: APIRequestContext, scenario: string)`
  - `expectProblem(response: APIResponse, status: number, code: string)`
  - `openNav(page: Page)`
  - `loginAs(page: Page, userName: string, password?)`
  - `apiAs(request: APIRequestContext, userName: string, password?)`
  - Existing fixture: `frontend/e2e/fixtures/proof.jpg` (can be reused for damage photo upload in `E2E-05-03`/`E2E-05-04`).

## Domain & Persistence Design

### Exact Enums (`Taza.Domain/Inventory/`)
Per `docs/02-backend-guide.md:64`:
```csharp
public enum StockMovementType
{
    StockIn,
    Reserve,
    Release,
    Issue,
    Return,
    Damage,
    TransferOut,
    TransferIn,
    Adjustment
}

public enum StockState { Ok, Low, Out }
public enum DamageRequestStatus { Pending, Approved, Rejected }
public enum StockTransferStatus { InTransit, Received }
```

### Exact Entity Schemas

1. **`StockMovement`** (append-only; **never** updated or deleted):
   - `Guid Id` (UUID v7)
   - `Guid ItemId` (FK → `items`, Restrict)
   - `Guid LocationId` (FK → `locations`, Restrict)
   - `StockMovementType Type` (string enum, max 32)
   - `decimal Quantity` (`decimal(14,3)`, **signed**: positive for `StockIn`, `Return`, `TransferIn`, positive `Adjustment`; negative for `Damage`, `Issue`, `TransferOut`, negative `Adjustment`; `0` for `Reserve`/`Release`? Note: store signed magnitude on `OnHand`/`Reserved` cleanly — see ledger table below)
   - `decimal? UnitCost` (`decimal(14,2)`)
   - `Guid? OrderId` (nullable, reserved for P06/P08)
   - `string? Reference` (max 128)
   - `string? Reason` (max 500)
   - `Guid? SupplierId` (FK → `suppliers`, Restrict, nullable)
   - `Guid ApprovedBy` (actor user id)
   - `DateOnly? MovementDate` (optional business date from stock-in form)
   - `DateTimeOffset At` (UTC timestamp from `TimeProvider`)
   - Index: `(ItemId, LocationId, At)` and `(At)`

2. **`DamageRequest`**:
   - `Guid Id` (UUID v7)
   - `Guid ItemId` (FK → `items`)
   - `Guid LocationId` (FK → `locations`)
   - `decimal Quantity` (`decimal(14,3)`, > 0)
   - `string Reason` (max 500, required)
   - `Guid PhotoFileId` (FK → `stored_files`, required — `VALIDATION_FAILED` if empty)
   - `DamageRequestStatus Status` (`Pending`, `Approved`, `Rejected`)
   - `Guid RequestedBy`, `DateTimeOffset RequestedAt`
   - `Guid? DecidedBy`, `DateTimeOffset? DecidedAt`, `string? DecisionNote`
   - `Guid? MovementId` (set when approved)

3. **`StockTransfer`**:
   - `Guid Id` (UUID v7)
   - `Guid ItemId` (FK → `items`)
   - `Guid FromLocationId` (FK → `locations`)
   - `Guid ToLocationId` (FK → `locations`)
   - `decimal Quantity` (`decimal(14,3)`, > 0)
   - `StockTransferStatus Status` (`InTransit`, `Received`)
   - `Guid OutMovementId`, `Guid? InMovementId`
   - `Guid CreatedBy`, `DateTimeOffset CreatedAt`
   - `Guid? ReceivedBy`, `DateTimeOffset? ReceivedAt`

4. **`StockCount` & `StockCountLine`**:
   - `StockCount`: `Guid Id`, `Guid LocationId`, `Guid CountedBy`, `DateTimeOffset At`
   - `StockCountLine`: `Guid Id`, `Guid StockCountId`, `Guid ItemId`, `decimal SystemQty`, `decimal CountedQty`, `decimal Variance` (`CountedQty - SystemQty`), `string? Reason`, `Guid? AdjustmentMovementId`

5. **`Notification`** (in `Taza.Domain/Notifications/` so P11 can extend cleanly without moving it):
   - `Guid Id` (UUID v7)
   - `Guid UserId` (recipient)
   - `string Type` (max 64, e.g. `"stock.low"`, `"stock.out"`, `"stock.recovered"`)
   - `string Title` (max 256, e.g. `"Low stock PAPER-A4-80"`, `"Out of stock PAPER-A4-80"`)
   - `string Body` (max 1000)
   - `string? EntityType` (max 64, e.g. `"item"`)
   - `Guid? EntityId` (item id)
   - `bool IsRead`
   - `DateTimeOffset CreatedAt`
   - Index: `(UserId, IsRead, CreatedAt)`

### `StockLedger` Rules & Edge Cases

Per `docs/02-backend-guide.md:135-143`:

| Movement Type | Effect on `OnHand` | Effect on `Reserved` | Validation |
|---|---|---|---|
| `StockIn` | `+qty` | `0` | `qty > 0` |
| `Reserve` | `0` | `+qty` | `qty > 0` and `qty <= Available` (`STOCK_INSUFFICIENT`) |
| `Release` | `0` | `-qty` | `qty > 0` and `qty <= Reserved` (`STOCK_NEGATIVE_NOT_ALLOWED`) |
| `Issue` | `-qty` | `-reservedUsed` | `qty > 0` and `OnHand - qty >= 0` (`STOCK_NEGATIVE_NOT_ALLOWED`) |
| `Return` | `+qty` | `0` | `qty > 0` |
| `Damage` | `-qty` | `0` | `qty > 0` and `OnHand - qty >= 0` (`STOCK_NEGATIVE_NOT_ALLOWED`) |
| `TransferOut` | `-qty` | `0` | `qty > 0` and `qty <= Available` (`STOCK_INSUFFICIENT`) and `OnHand - qty >= 0` (`STOCK_NEGATIVE_NOT_ALLOWED`) |
| `TransferIn` | `+qty` | `0` | `qty > 0` |
| `Adjustment` | `+signedQty` | `0` | `OnHand + signedQty >= 0` (`STOCK_NEGATIVE_NOT_ALLOWED`) |

- **Stock State Calculation (`StockStateCalculator`):**
  ```csharp
  public static StockState Compute(decimal available, decimal reorderLevel)
  {
      if (available <= 0m) return StockState.Out;
      if (available <= reorderLevel) return StockState.Low;
      return StockState.Ok;
  }
  ```
  Verify against `UT-05-08..10`:
  - `reorder 200, available 200` → `Low` (`<=`)
  - `available 0` → `Out` (`<= 0` checked first)
  - `reorder 200, available 201` → `Ok`
- **`StockAlert` Transition Rules (`UT-05-11..14`):**
  - Compare `previousState` with `newState` **only after** a successful post:
  - If `previousState == newState`: emit **no** alert (`UT-05-12`: 190 → 180 stays `Low`, no alert).
  - If `previousState != newState`: emit `StockAlert(ItemId, ItemCode, LocationId, LocationCode, PreviousState, NewState, Available, ReorderLevel)`.
    - `Low`: title `"Low stock {itemCode}"` (matches `E2E-05-07` exact text `"Low stock PAPER-A4-80"`!)
    - `Out`: title `"Out of stock {itemCode}"` (matches `E2E-05-08`!)
    - `Ok`: title `"Stock recovered {itemCode}"` (`UT-05-14`)
- **Recipients for `StockAlert`:**
  - All active `SecondManager` users
  - All active `FirstManager` users
  - All active leads matching `location.Floor` (`PrintLead` for `STORE_2F`, `GarmentLead` for `STORE_6F`)
- **Note on `E2E-05-05`:** Stock count line with `countedQty: -5` must return `409 STOCK_NEGATIVE_NOT_ALLOWED` (not `400 VALIDATION_FAILED`)! Check FluentValidation rules carefully so negative `countedQty` passes shape validation and hits `StockLedger.Post` to return `STOCK_NEGATIVE_NOT_ALLOWED` (matching `UT-05-04` and `E2E-05-05`).

### Row Locking in PostgreSQL (Infrastructure)

Inside `IUnitOfWork.WithTransactionAsync`:
```csharp
public async Task<ItemLocation> LockOrCreateItemLocationAsync(
    Guid itemId,
    Guid locationId,
    CancellationToken cancellationToken)
{
    var row = await db.ItemLocations
        .FromSqlInterpolated($"""
            SELECT * FROM item_locations
            WHERE item_id = {itemId} AND location_id = {locationId}
            FOR UPDATE
            """)
        .SingleOrDefaultAsync(cancellationToken);

    if (row is not null)
    {
        return row;
    }

    // Ensure row exists even if item wasn't pre-configured with a reorder level at this store (e.g. E2E-05-06 transfer to STORE_2F)
    await db.Database.ExecuteSqlInterpolatedAsync($"""
        INSERT INTO item_locations (id, item_id, location_id, reorder_level, on_hand, reserved)
        VALUES ({Guid.CreateVersion7()}, {itemId}, {locationId}, 0, 0, 0)
        ON CONFLICT (item_id, location_id) DO NOTHING
        """, cancellationToken);

    return await db.ItemLocations
        .FromSqlInterpolated($"""
            SELECT * FROM item_locations
            WHERE item_id = {itemId} AND location_id = {locationId}
            FOR UPDATE
            """)
        .SingleAsync(cancellationToken);
}
```
Notice how `ON CONFLICT DO NOTHING` + re-`SELECT ... FOR UPDATE` handles two subtle cases cleanly:
1. Race-free lazy creation of `ItemLocation` when transferring `FABRIC-COTTON` (initially only configured at `STORE_6F`) to `STORE_2F` (`E2E-05-06`).
2. Strict serialization of concurrent stock posts for the same `(item_id, location_id)`.

**Note for `StockCount`:** When processing multiple count lines in a single transaction, sort line `itemId`s ascending before acquiring `FOR UPDATE` locks to prevent PostgreSQL deadlocks.

## API Contract Summary

All endpoints under `/api/stock` require authentication. **NO `PUT`, `PATCH`, or `DELETE` routes exist under `/api/stock/movements`.**

| Method | Route | Policy / Auth | Purpose |
|---|---|---|---|
| `GET` | `/api/stock?location=&item=&state=` | `stock.view` | Balances list (`onHand`, `reserved`, `available`, `reorderLevel`, `state`, `itemCode`, `locationCode`) |
| `POST` | `/api/stock/in` | `stock.manage-own` + store scope | Record stock in |
| `GET` | `/api/stock/movements?itemId=&location=&from=&to=` | `stock.view` | Append-only movement ledger |
| `GET` | `/api/stock/damage-requests?status=&location=` | `stock.view` | List damage requests (SM sees all; leads see own store) |
| `POST` | `/api/stock/damage-requests` | `stock.request-damage` + store scope | Submit damage request (requires `photoFileId`) |
| `POST` | `/api/stock/damage-requests/{id}/decision` | `stock.approve-damage` | `{ decision: "approve" \| "reject", note? }`; approve posts `Damage` |
| `GET` | `/api/stock/transfers?status=&location=` | `stock.view` | List transfers (pending/received) |
| `POST` | `/api/stock/transfers` | `stock.manage-own` + source store scope | Initiate transfer (`TransferOut` posted immediately) |
| `POST` | `/api/stock/transfers/{id}/receive` | `stock.manage-own` + target store scope | Confirm receipt (`TransferIn` posted at target) |
| `POST` | `/api/stock/counts` | `stock.count` | Submit count lines; posts `Adjustment` for non-zero variance only |
| `GET` | `/api/stock/counts/{id}` | `stock.count` | Fetch count variance report |
| `GET` | `/api/notifications?unreadOnly=` | Authenticated | Current user's in-app notifications list |
| `POST` | `/api/notifications/{id}/read` | Authenticated (owner only) | Mark notification read |

## Frontend UI & `data-testid` Contract

### Required `data-testid`s (`docs/phases/P05-inventory.md:64`)
- `stock-in` — Stock in trigger / drawer button
- `stock-balance-row` — Desktop table row (`onRow` on AntD `Table`)
- `stock-balance-card` — Mobile card (`cardTestId` on `ResponsiveList`)
- `stock-state-tag` — Status tag (`Ok` success, `Low` warning, `Out` danger)
- `damage-request` — Damage request trigger / drawer
- `damage-approvals` — Damage approvals section/tab (SM)
- `damage-approve` / `damage-reject` — Decision buttons on each pending damage request
- `stock-transfer` — Transfer form trigger / drawer
- `transfer-receive` — Incoming transfers / confirm receipt button
- `stock-count` — Stock count trigger / section (SM)
- `movement-history` — Movement ledger tab / list
- `notifications-list` — Notifications list container (in `AppHeader` drawer or `/notifications` route)

### Mobile UX Requirements (`E2E-05-11`, `docs/03-frontend-guide.md §3`)
- Drawers on `< 768px` (`useMediaQuery('(min-width: 768px)')`): `placement="bottom"`, `width="100%"` (or `height="auto"`, `maxHeight: "90vh"`), never a narrow side panel on 360px.
- Numeric quantity inputs: **use native `<Input inputMode="numeric" ... />` or `<InputNumber inputMode="numeric" ... />`** and ensure the rendered `<input>` element itself carries `inputmode="numeric"` (Playwright checks this directly in `E2E-05-11`).
- Damage photo input: `<input type="file" accept="image/*" capture="environment" ... />` — uploads immediately via existing `uploadFile(file)` from `frontend/src/api/files.ts`, displays preview thumbnail, stores `photoFileId`.
- Submit buttons on mobile: `size="large"` with `minHeight: 44` to satisfy `expectTouchTarget` (`>= 44x44px`).
- Zero horizontal scroll across all 4 viewports (`1366x768`, `768x1024`, `393x851`, `360x640`).

## Common Pitfalls

1. **Damage photo upload 403 for floor leads:** `FileAuthorization.CanUpload` currently omits `Permissions.StockRequestDamage`. Must update `FileHandlers.cs` line 21-25.
2. **FluentValidation blocking `E2E-05-05`:** If `StockCountLineValidator` rejects `countedQty < 0` with `400 VALIDATION_FAILED`, `E2E-05-05` (which expects `409 STOCK_NEGATIVE_NOT_ALLOWED`) will fail. Validate `countedQty` inside the ledger call so negative resulting `OnHand` returns `409 STOCK_NEGATIVE_NOT_ALLOWED`.
3. **AntD `InputNumber` `inputMode` forwarding:** Verify in AntD v5 that `<InputNumber inputMode="numeric" />` passes `inputmode="numeric"` to the inner `<input>` DOM node (if not, pass via `className` or use `<Input type="text" inputMode="numeric" />` parsed cleanly).
4. **Reset truncation order/completeness:** `IdentitySeedService.ResetAsync` lists tables explicitly. Forgetting any new P05 table breaks test isolation across Playwright specs.
5. **E2E `hasPermission` / route guard:** Add `stock` to `frontend/src/providers/accessControl.ts` and `App.tsx` `<Routes>`, otherwise navigating to `/stock` redirects to `/`.
6. **Notification text assertions in `E2E-05-07` & `E2E-05-08`:** Use exact substring formats `"Low stock {itemCode}"` (e.g. `"Low stock PAPER-A4-80"`) and `"Out of stock {itemCode}"`.
7. **Transfer to an unconfigured store:** `E2E-05-06` transfers `FABRIC-COTTON` (only configured in `STORE_6F`) to `STORE_2F`. `LockOrCreateItemLocationAsync` must lazily insert `item_locations` with `reorder_level = 0, on_hand = 0, reserved = 0` before posting `TransferIn`.
8. **Duplicate `damage` / `transfer` decisions:** Check status inside the same transaction after locking/loading the entity; return `STOCK_DAMAGE_NOT_PENDING` or `STOCK_TRANSFER_NOT_PENDING` (both 409).

## Validation Architecture

- **Backend unit tests (`[Trait("Phase","P05")]`):**
  - Run: `dotnet test backend/Taza.sln --filter "Phase=P05"`
  - `Taza.Domain.Tests`: `StockLedgerTests` (`UT-05-01..07`), `StockStateTests` (`UT-05-08..10`), `StockAlertTests` (`UT-05-11..14`)
  - `Taza.Application.Tests`: `DamageRequestTests` (`UT-05-15..18`), `StockCountTests` (`UT-05-19`), `StockPermissionTests` (`UT-05-20..21`)
  - Follow TDD: write failing tests before implementing domain/application code.
- **Frontend unit tests:**
  - `npm test` (Vitest) — automatically verifies `en.json`/`am.json` key parity (`VT-01-03`).
- **E2E tests:**
  - `frontend/e2e/tests/p05-inventory.spec.ts` covering `E2E-05-01..11` across all 4 Playwright viewports (`desktop`, `tablet`, `mobile`, `small`).
- **Exit check (immutability):** Verify no `MapPut`, `MapPatch`, or `MapDelete` exists under `/api/stock/movements`.

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH (zero new packages; existing .NET 10 / EF Core 10 / Refine / AntD v5 stack)
- Architecture & seams: HIGH (all referenced files read directly this session)
- Pitfalls & edge cases: HIGH (verified directly against `FileHandlers.cs`, `ProblemDetailsMapper.cs`, `P05-inventory.md`)

**Research date:** 2026-12-19
**Valid until:** 2027-01-18
