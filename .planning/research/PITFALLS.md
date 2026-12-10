# Pitfalls Research

**Domain:** Printing & garment order, production, and inventory management (.NET 10 + PostgreSQL/EF Core + SignalR + React/Refine/Ant Design)
**Researched:** 2026-12-10
**Confidence:** HIGH (grounded in Taza planning docs, RBAC notes, seed `SEED-261201-xbp`, and established .NET/EF Core/STJ/Playwright behaviour)

## Critical Pitfalls

### Pitfall 1: Stale JWT Claims After User Deactivation or Role/Floor Change

**What goes wrong:**
An admin deactivates a user (`POST /api/users/{id}/deactivate`) or changes their `Role` or `Floor` (`PATCH /api/users/{id}`), yet the user continues executing API calls or receiving SignalR updates for up to 15 minutes using their still-valid JWT access token—or indefinitely via the 12-hour/30-day refresh cookie if `SecurityStamp` and refresh tokens are not revoked together.

**Why it happens:**
JWTs are stateless by default; `ASP.NET Core` `JwtBearerHandler` validates signature and `exp` without hitting the database. If the app reads `Role`, `Floor`, or `IsActive` directly from `ClaimsPrincipal` instead of the server-side `UserAuthSnapshot`, or if `UserAuthSnapshot` is cached in memory without immediate invalidation on `Users/` mutations (or without revoking active refresh tokens), deactivated or demoted staff retain stale permissions.

**How to avoid:**
1. Keep JWT claims minimal (`sub` / `UserId`, `SecurityStamp`, `jti`) and populate `ICurrentUser` (`IsActive`, `Role`, `Floor`, `Permissions`) inside `JwtBearerEvents.OnTokenValidated` from the per-request cached `UserAuthSnapshot` (`.planning/notes/backend-rbac-architecture.md`).
2. Reject the request (`401 AUTH_UNAUTHENTICATED`) immediately in `OnTokenValidated` if `!snapshot.IsActive` or `tokenSecurityStamp != snapshot.SecurityStamp`.
3. On every user mutation (`Deactivate`, `Update` role/floor, `ResetPassword`), update `SecurityStamp`, revoke all persisted refresh tokens for that user in the same `IUnitOfWork` transaction, and evict/update the `UserAuthSnapshot` cache immediately after commit.
4. For SignalR (P11), re-check `UserAuthSnapshot` or close active hub connections for a deactivated/role-changed user ID via `IHubContext` / user connection tracking.

**Warning signs:**
- Handlers or `CurrentUserHttpAdapter` reading `ClaimTypes.Role` directly from `HttpContext.User.Claims`.
- `POST /api/auth/refresh` issuing a new access token without checking `user.IsActive` and `SecurityStamp`.
- `E2E-01-10` passes only because it logs in fresh, while an already-logged-in browser tab keeps working after deactivation.

**Phase to address:**
P01 (Auth, Roles, Language & Calendar) for `UserAuthSnapshot` + refresh revocation; P11 (Notifications) for active SignalR connection eviction.

---

### Pitfall 2: JSON `null` vs Property Omission for `prices.view` Redaction

**What goes wrong:**
When a Designer or floor role fetches an order (`GET /api/orders/{id}`), money fields (`unitPrice`, `lineTotal`, `subtotal`, `discount`, `totalAmount`) appear in the JSON payload as `"totalAmount": null` or `"unitPrice": 0` instead of being completely absent. Worse, nested DTOs (`OrderLineDto`), list endpoints (`GET /api/orders`), or invoice/payment fields might leak prices if mapped inconsistently.

**Why it happens:**
Developers either rely on `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]` on `decimal?` properties—which still leaks if an authorized mapper sets `0` or doesn't null every nested line—or use separate DTOs that break the single OpenAPI schema, or forget to apply the `System.Text.Json` contract modifier (`DefaultJsonTypeInfoResolver` + `[PriceField]`) to *all* serializer paths (including nested records and `IAsyncEnumerable` / Minimal API vs MVC controllers).

**How to avoid:**
1. Use a single `[PriceField]` attribute on every money property across all DTOs (`OrderDto`, `OrderLineDto`, `OrderListItemDto`, `InvoiceDto`, `StockMovementDto.UnitCost`).
2. Configure a `System.Text.Json` `DefaultJsonTypeInfoResolver` modifier that sets `prop.ShouldSerialize = (_, _) => false` when `!currentUser.HasPermission("prices.view")`. Because `ShouldSerialize` runs per-property during serialization, the key is **omitted completely** from JSON (never `null` or `0`) without mutating DTO instances.
3. Ensure the `ShouldSerialize` delegate resolves `ICurrentUser` dynamically per serialization call (via `IHttpContextAccessor` or scoped service), **not** captured once at startup when `JsonTypeInfo` is cached! (`JsonSerializerOptions` caches `JsonTypeInfo` per type for the lifetime of the app—capturing a single `bool` at type-info build time is a classic STJ bug that locks in the first user's permissions for everyone.)
4. Never use `JsonSerializerOptions` with `[PriceField]` static-cached `ShouldSerialize` without passing the current `ICurrentUser` cleanly, and write unit tests (`UT-03-21`) asserting the serialized raw JSON string contains neither the property names nor `"null"` placeholders, tested both as Designer first and Accountant first in the same process.

**Warning signs:**
- `JsonTypeInfo` modifier checks `ICurrentUser` outside the `ShouldSerialize = (obj, val) => ...` lambda (freezing the first request's permission into the cached metadata).
- `"totalAmount": null` appears in Playwright network tab for `designer1` (failing `E2E-03-10` or breaking `<Money>`).
- Stock movement `UnitCost` (P05) or quotation `Discount` (P03) lacks `[PriceField]`.

**Phase to address:**
P01 (register the `DefaultJsonTypeInfoResolver` + `[PriceField]` infrastructure), P03 (enforce on `OrderDto` & `OrderLineDto`, verified by `UT-03-21` / `E2E-03-10`), P05/P09/P12 (audit every new DTO containing money/cost).

---

### Pitfall 3: OpenAPI TypeScript Mismatch on Conditionally Redacted Fields

**What goes wrong:**
Because the OpenAPI schema (`GET /openapi/v1.json`) describes a single unified `OrderDto` where `decimal totalAmount` is non-nullable, `npm run gen:api` generates `totalAmount: number` in TypeScript. At runtime, for Designers/Operators, `totalAmount` is `undefined` (omitted from JSON). TypeScript thinks `order.totalAmount.toFixed(2)` is type-safe and compiles cleanly (`strict: true`), causing a `TypeError: Cannot read properties of undefined` crash in the browser when a Designer views an order.

**Why it happens:**
OpenAPI schemas are static and cannot express per-permission runtime property omission via `System.Text.Json` `ShouldSerialize`. If `[PriceField]` properties are declared as non-nullable `decimal` in C# and no OpenAPI schema transformer marks them optional/nullable, generated TS types lie to the frontend.

**How to avoid:**
1. Add an OpenAPI schema transformer (`.NET 10` `Microsoft.AspNetCore.OpenApi` `IOpenApiSchemaTransformer`) that inspects properties decorated with `[PriceField]` and removes them from the schema's `required` array (so TypeScript generators emit `totalAmount?: number` instead of `totalAmount: number`).
2. Enforce `docs/03-frontend-guide.md` rule #3 strictly: **money is rendered only through `<Money value={order.totalAmount} />`**, whose prop type is `number | undefined` and renders `null` (nothing) when `value === undefined`.
3. Never perform arithmetic or `.toFixed()` on `[PriceField]` properties outside `<Money>` or explicit `prices.view`-gated components.

**Warning signs:**
- Generated `frontend/src/api/` types show `totalAmount: number` (required) instead of `totalAmount?: number`.
- Any component renders `{order.totalAmount}` or `{line.unitPrice}` directly instead of `<Money />`.
- Designer/floor E2E tests pass list views only and crash when opening order detail pages.

**Phase to address:**
P00 / P01 (OpenAPI schema transformer for `[PriceField]` + `<Money>` component contract), P03 (first priced DTOs).

---

### Pitfall 4: SignalR Price Leakage Outside the HTTP Serialization Cycle

**What goes wrong:**
HTTP API responses omit `[PriceField]` properties via `IHttpContextAccessor` + `ICurrentUser`, so `GET /api/orders/{id}` is safe. However, in P11, a SignalR hub broadcasts an order update, payment alert, or notification payload to connected clients—and either `IHttpContextAccessor.HttpContext` is null inside a Hangfire background job pushing via `IHubContext<NotificationHub>`, or a shared order/invoice DTO is broadcast to a group containing both managers and designers/floor staff—leaking ETB amounts over WebSockets (`SEED-261201-xbp`).

**Why it happens:**
1. SignalR uses its own `System.Text.Json` serializer configuration (`AddJsonProtocol`), independent of ASP.NET Core HTTP MVC/Minimal API JSON options.
2. When Hangfire triggers `IHubContext.Clients.Group(...).SendAsync(...)`, there is **no `HttpContext`**, so an `HttpContextAccessor`-based `[PriceField]` modifier silently defaults or throws `NullReferenceException` or fails open if not carefully written.
3. Broadcasting a single serialized payload to an order-level or role-mixed group cannot vary by recipient's `prices.view` permission.

**How to avoid:**
1. **Never broadcast priced domain DTOs over SignalR.** Design SignalR notification events as lean, non-priced event summaries (`{ notificationId, type, orderId, orderNo, title, message, targetUrl, createdAt }`) whose `message` is already rendered per-recipient by `NotificationTemplateRenderer` (with amounts included only when the recipient's role has `prices.view`, matching `UT-11-05` and `UT-11-06`).
2. Use **user-scoped SignalR groups** (`user:{userId}`) rather than order-level or broadcast groups (`docs/phases/P11-notifications.md` T11-03), so each recipient only ever receives their own localized, permission-filtered payload.
3. Have the frontend SignalR listener call Refine `invalidate` on the relevant resource (`orders`, `notifications`)—so any full data refresh goes back through the normal HTTP API with full RBAC + `[PriceField]` enforcement.
4. Add a fail-closed guard on the SignalR `JsonSerializerOptions` (or a test in P11) verifying no `[PriceField]` property is ever serialized in SignalR hub payloads.

**Warning signs:**
- SignalR hub methods or `IHubContext` calls passing `OrderDto`, `InvoiceDto`, or `PaymentDto` directly.
- `HttpContextAccessor.HttpContext` accessed inside a Hangfire job or `[PriceField]` modifier assuming non-null `HttpContext` (always fail closed if `ICurrentUser` is unavailable: omit `[PriceField]` by default!).
- Shared SignalR groups like `order:{orderId}` used to push state-change payloads to all subscribers.

**Phase to address:**
P01 (fail-closed `[PriceField]` modifier when `HttpContext` is absent), P11 (Notifications & SignalR hub per `SEED-261201-xbp`).

---

### Pitfall 5: `OrderStateMachine` vs `PermissionMatrix` Drift (and Missing Floor Scoping)

**What goes wrong:**
An action is permitted by `OrderStateMachine` (in `Taza.Domain`) for a role that lacks the corresponding route policy in `PermissionMatrix` (in `Taza.Application`), or vice versa. Or the UI's `allowedActions` shows a button (`Authorize` or `Mark Sample Ready`) that returns `403 AUTH_FORBIDDEN` when clicked because the HTTP endpoint policy or `ICurrentUser` floor check disagrees with the state machine's role list.

**Why it happens:**
Taza maintains authorization rules in multiple places:
1. `PermissionMatrix` (`Taza.Application`) → ASP.NET Core route policies + `permissions[]` sent to Refine `accessControlProvider`.
2. `OrderStateMachine` (`Taza.Domain`) → per-transition `AllowedRoles` table used to compute `order.allowedActions` and guard `order.Apply()`.
3. Handler-level floor/ownership checks (`ticket.Floor == currentUser.Floor`, `order.AssignedDesignerId == currentUser.UserId`).
As phases P03–P10 add transitions incrementally, a developer updates one table and forgets the other—or forgets to pass `currentUser.Floor` / `order.Category` into `AllowedActions(order, user)`, causing `PrintLead` to see `mark-sample-ready` on a `Garment` (6th-floor) order.

**How to avoid:**
1. Implement the guardrail from `.planning/notes/backend-rbac-architecture.md` in P03 (and expand it each phase): a unit test in `Taza.Application.Tests` that iterates every row of `OrderStateMachine` and asserts:
   - Every role listed in the transition's `Roles` possesses the matching `orders.<action>` (or `production.*` / `delivery.*`) permission in `PermissionMatrix`.
   - Every role *excluded* from a role-restricted transition does not get misleading `allowedActions`.
2. Have `OrderStateMachine.AllowedActions(order, actorContext)` accept both `Role` and floor/assignment context (`actorFloor`, `actorUserId`), or filter `allowedActions` in the Application mapper using the exact same handler authorization predicate—so `allowedActions` never advertises a button that the handler's floor/assignment check will reject.
3. Keep `Taza.Api` endpoint policies aligned 1:1 with `PermissionMatrix` constants via code registration (`T01-03`), never magic strings.

**Warning signs:**
- Magic permission strings like `"orders.cancel"` typed inline in `[Authorize(Policy = ...)]` instead of `Permissions.Orders.Cancel`.
- `OrderStateMachine` takes only `Role` while `Taza.Application` handlers also check `Floor` or `AssignedDesignerId` without reflecting it in `allowedActions`.
- An E2E test sees a visible `action-*` button that returns 403 when clicked.

**Phase to address:**
P01 (`PermissionMatrix` constants + policy registration), P03 (StateMachine–PermissionMatrix consistency unit test), P04/P07/P08/P10 (extend consistency test + floor/ownership context in `allowedActions`).

---

### Pitfall 6: EF Core `SELECT ... FOR UPDATE` Stock Concurrency & Deadlock Traps

**What goes wrong:**
Two concurrent requests reserve or issue the same `ItemLocation` stock simultaneously (`E2E-06-08` fires two `PUT /api/orders/{id}/materials` for 900 sheets each against 1000 available). Without true database row locking, both read `Available = 1000`, both pass the domain check, and total `Reserved` becomes `1800` (oversold!). Alternatively, naive `SELECT ... FOR UPDATE` across multi-line orders causes PostgreSQL deadlocks when Order A locks `(Item1, Item2)` while Order B locks `(Item2, Item1)`, OR EF Core serves a **stale tracked entity** from its change tracker instead of the freshly locked row!

**Why it happens:**
1. EF Core / Npgsql has no built-in `.ForUpdate()` LINQ operator; developers mistakenly rely solely on `RowVersion` (`xmin` / concurrency token), which throws `409 CONCURRENCY_CONFLICT` instead of serializing and partially reserving `min(needed, available)` as required by `E2E-06-08` ("one Ready, other Shortage").
2. Even with `FromSqlInterpolated($"SELECT * FROM item_locations WHERE ... FOR UPDATE")`, if the `ItemLocation` entity was *already* loaded earlier in the same `DbContext` scope (e.g., by validation or an earlier query), **EF Core identity resolution ignores the fresh database column values and returns the already-tracked stale C# instance** unless `AsNoTracking` or a fresh/detached reload is used, or the locked read happens first!
3. Locking multiple `ItemLocation` rows in arbitrary UI line order risks circular wait deadlocks in PostgreSQL.

**How to avoid:**
1. Always acquire the PostgreSQL row lock **at the very start of an explicit `IDbContextTransaction`** (`BeginTransactionAsync`) *before* any read of `ItemLocation` in that `DbContext` instance, using `FromSqlInterpolated` with `FOR UPDATE`:
   ```sql
   SELECT * FROM item_locations
   WHERE (item_id, location_id) IN (...)
   ORDER BY item_id, location_id
   FOR UPDATE
   ```
2. **Sort target `(ItemId, LocationId)` pairs deterministically** (`OrderBy(x => x.ItemId).ThenBy(x => x.LocationId)`) before issuing `FOR UPDATE` (and during `StockIn` auto-allocation of shortage orders in `T06-06` and transfer operations in `T05-05`) so two concurrent transactions never acquire locks in opposite orders.
3. Also add a PostgreSQL `CHECK` constraint (`on_hand >= 0`, `reserved >= 0`) on `item_locations` as a last-resort database safety net (Note: `reserved <= on_hand` must be verified against business rules—in Taza, `Reserve` only reserves up to `Available = OnHand - Reserved`, so `reserved <= on_hand` should hold at all times; double-check during P05/P06).
4. Verify with `E2E-06-08` repeated 10 times (`--repeat-each=10` per `P06` exit checklist).

**Warning signs:**
- `ItemLocation` queried via normal `.FirstOrDefaultAsync()` earlier in the handler (e.g., in FluentValidation or a pre-check) before the transaction's `FOR UPDATE` query runs.
- `FromSqlInterpolated(... FOR UPDATE)` run outside an explicit `BeginTransactionAsync` (in PostgreSQL auto-commit mode, `FOR UPDATE` releases the lock immediately after the single `SELECT` statement!).
- `E2E-06-08` flakes intermittently or returns `500` deadlock/serialization errors.

**Phase to address:**
P05 (Inventory `StockLedger` + `ItemLocation` locking helper), P06 (multi-line `MaterialAllocator` deterministic lock ordering + `--repeat-each=10` verification), P08 (mass production stock issue).

---

### Pitfall 7: Ethiopian `Pagume 6` Leap-Year, Boundary, and Dual-Calendar Drift

**What goes wrong:**
Backend (`Taza.Domain.EthiopianCalendar`) and frontend (`frontend/src/lib/ethiopianCalendar.ts`) disagree on dates around Ethiopian New Year (`Meskerem 1`, Sep 11 vs Sep 12) or leap-year `Pagume 6`. Or a user/API submits `(2017, 13, 6)` and gets an unhandled exception instead of `VALIDATION_FAILED`. Or `isOverdue` and `"today"` (`dashboard-today`) show yesterday/tomorrow between 21:00–23:59 UTC because `TimeProvider.GetUtcNow()` was converted to `DateOnly` in UTC instead of Addis Ababa time (`EAT = UTC+3`).

**Why it happens:**
1. **Leap-year rule confusion:** An Ethiopian leap year (366 days, `Pagume` has 6 days) occurs when `ethYear % 4 == 3` (e.g., `2015`, `2019`, `2023`), which precedes a Gregorian leap year (`2024`, `2028`). Specifically:
   - `2023-09-11` = `(2015, 13, 6)` (`UT-01-09`), followed by `2023-09-12` = `Meskerem 1, 2016` (`UT-01-08`).
   - `2025-09-10` = `(2017, 13, 5)` (`UT-01-10`), followed by `2025-09-11` = `Meskerem 1, 2018` (`UT-01-07`).
   Developers who apply `year % 4 == 0` or forget the 4-year cycle offset shift every date in the year after a Gregorian leap year by 1 day.
2. **Backend vs Frontend algorithm drift:** Two separate implementations (`C#` and `TypeScript`) can diverge on edge cases unless tested with the exact same vectors and a multi-year round-trip loop.
3. **UTC vs EAT (`Africa/Addis_Ababa`, UTC+3) mismatch:** `docs/02-backend-guide.md` §8 specifies ISO 8601 UTC timestamps, while `docs/phases/P11-notifications.md` T11-07 runs reminders at `08:00 EAT`, and `E2E-01-12` tests `dashboard-today` against `setClock`. Using `.Date` in UTC instead of `Africa/Addis_Ababa` (`TimeZoneInfo`) causes date shifts during late-night UTC / early-morning EAT hours.

**How to avoid:**
1. Implement Ethiopian ↔ Gregorian conversion using a proven astronomical/JDN (Julian Day Number) epoch formula (Ethiopian epoch `JDN = 1724221` / `1724220` depending on floor convention—verify against all 5 vectors in `UT-01-07..11`), and run the full 11-year round-trip test `UT-01-12` (`2020-01-01`..`2030-12-31`, which covers two Ethiopian leap years: 2015 and 2019, and two Gregorian leap years: 2020, 2024, 2028) on **both** C# (`UT-01-12`) and TypeScript (`VT-01-01` + extend Vitest with the same 2020–2030 round-trip!).
2. Validate `month ∈ 1..13`, `day ∈ 1..30` for months `1..12`, `day ∈ 1..5` for month 13 when `ethYear % 4 != 3`, and `day ∈ 1..6` when `ethYear % 4 == 3`, returning `DomainError("VALIDATION_FAILED", ...)` rather than throwing `ArgumentOutOfRangeException`.
3. Centralize `"today in EAT"` via a helper on `TimeProvider` using `TimeZoneInfo.FindSystemTimeZoneById("Africa/Addis_Ababa")` (note: Docker Linux containers use IANA `"Africa/Addis_Ababa"`, Windows uses `"E. Africa Standard Time"` — in .NET 6+, `TimeZoneInfo.FindSystemTimeZoneById("Africa/Addis_Ababa")` works cross-platform via ICU, verify in P00 Docker image!).
4. Store all dates in PostgreSQL and API JSON in Gregorian (`YYYY-MM-DD` / UTC ISO 8601) and convert to/from Ethiopian **only at the presentation / PDF boundary**.

**Warning signs:**
- Hard-coding `Sep 11` as Meskerem 1 in `FromGregorian` without checking `(gregYear + 1) % 4 == 0` / JDN math.
- Using `DateOnly.FromDateTime(DateTime.UtcNow)` instead of converting via `Africa/Addis_Ababa` timezone for `isOverdue` and reminders.
- `Noto Sans Ethiopic` font missing in Docker/QuestPDF container, rendering Amharic month names (`ኅዳር`) as tofu boxes (`□□□`) in P12 PDFs or Linux Playwright runners!

**Phase to address:**
P00 (verify `Africa/Addis_Ababa` timezone & `Noto Sans Ethiopic` font in Docker/Playwright), P01 (exact JDN math + `UT-01-07..13` + `VT-01-01..02`), P03 (`isOverdue`), P11 (`08:00 EAT` reminders), P12 (QuestPDF Amharic font embedding).

---

### Pitfall 8: 4-Viewport Mobile E2E Regressions & Ant Design Overflow at `360×640`

**What goes wrong:**
Features look clean on desktop (`1366×768`) and even `mobile` (`393×851`), then fail the phase gate on `small` (`360×640`) due to `scrollWidth > innerWidth`, clipped buttons, `<MobileActionBar>` overlapping the last form input/submit target, or Ant Design `Table` / `Segmented` / `Modal` overflowing 360px.

**Why it happens:**
1. **Ant Design defaults are desktop-first:** `Table` renders wide columns with `white-space: nowrap`; `Modal` has fixed min-width/padding issues on 360px; `Form` with horizontal labels squishes inputs; `Descriptions` or `Steps` overflows horizontally without `responsive` / vertical layout.
2. **Sticky bottom bars hide content:** `<MobileActionBar>` (`position: fixed; bottom: 0`) covers the bottom of the page unless the scroll container reserves matching `padding-bottom` (e.g., `pb-20` / `80px`), causing Playwright clicks on covered elements or obscured validation messages to fail.
3. **Amharic text expansion & long unbroken tokens:** Amharic labels or order numbers (`TZ-2026-00001`), phone numbers, or `Segmented` tabs in `orders-board` can push a flex container wider than 360px if `min-width: 0` / `overflow-wrap: anywhere` is missing.
4. **Touch targets < 44×44 px:** Ant Design `Button` defaults (`middle` = 32px height) and icon-only links fail `expectTouchTarget` (`≥ 44×44`) on `tablet`, `mobile`, and `small`.

**How to avoid:**
1. Build and lock `<ResponsiveList>`, `<MobileActionBar>`, and the responsive `Drawer`-based layout in **P00** before any feature page is written (`docs/03-frontend-guide.md` §3).
2. Enforce `min-width: 0` on flex/grid children, `overflow-x: clip` only *after* fixing real overflows (never mask real overflow on `body` with `overflow-x: hidden`, because `expectNoHorizontalScroll` checks `documentElement.scrollWidth <= window.innerWidth`—if a child overflows inside a non-clipped container, `scrollWidth` still catches it, and hiding it hides broken UI from users!).
3. Use `size="large"` (or explicit `min-h-[44px] min-w-[44px]`) on all primary, destructive, and floor action buttons on `< md`.
4. Use bottom `Drawer` instead of centered `Modal` on `< md`, single-column `Form layout="vertical"`, and horizontally scrollable containers *inside* the board on `>= md` vs `Segmented` / `Select` + stacked cards on `< md`.
5. Run Playwright on all 4 viewports from P00 onward on every phase gate (`npx playwright test --grep "@PNN"`), never leaving mobile checks for P13.

**Warning signs:**
- Adding a raw `<Table>` on any page instead of `<ResponsiveList>`.
- Testing only on `desktop` during development and planning to "fix mobile at the end of the phase".
- Ant Design `Modal` used for create/edit/reason dialogs without switching to `Drawer` on `< md`.
- `Segmented` with 5+ status labels overflowing 360px horizontally (use scrollable horizontal wrapper on the `Segmented` bar or a `Select` dropdown on `xs`).

**Phase to address:**
P00 (shared layout, `<ResponsiveList>`, `<MobileActionBar>`, 4-viewport harness), enforced in every UI phase P01–P13.

---

## Technical Debt Patterns

| Shortcut | Immediate Benefit | Long-term Cost | When Acceptable |
|----------|-------------------|----------------|-----------------|
| Putting business/role conditionals directly in React (`if (role === 'SecondManager')`) | Faster UI button wiring | Drifts from `OrderStateMachine` / `PermissionMatrix`; violates `docs/01-conventions-and-tdd.md` §1 | **Never** — always drive buttons from `order.allowedActions` and Refine `accessControlProvider` |
| Updating `ItemLocation.OnHand` directly instead of calling `StockLedger.Post` | Saves creating a movement row for edge cases | Breaks audit trail, balance reconciliation, and alert state transitions | **Never** — all stock changes go through `StockLedger.Post` |
| Skipping `TimeProvider` and calling `DateTime.UtcNow` directly | Fewer constructor dependencies | Breaks `POST /api/test/clock`, deterministic `UT-03-07`/`UT-11-12` tests, and E2E deadline tests | **Never** — always inject `TimeProvider` |
| Suppressing ESLint `i18next/no-literal-string` or adding strings only to `en.json` | Faster UI prototyping | Breaks `VT-01-03` key parity and leaves untranslated English text for Amharic floor staff | **Never** — add both `en.json` and `am.json` keys in the same commit |
| Hardcoding MinIO/Telegram credentials or test endpoints outside `ASPNETCORE_ENVIRONMENT=Testing` | Quick local setup | Exposes `/api/test/reset` (table truncation!) in staging/production | **Never** — gate test endpoints strictly (`UT-00-03`) and read secrets from env |

---

## Integration Gotchas

| Integration | Common Mistake | Correct Approach |
|-------------|----------------|------------------|
| **PostgreSQL + EF Core (`Npgsql`)** | Calling `.FromSqlInterpolated(... FOR UPDATE)` outside an explicit transaction, or after EF Core already tracked the entity | Start `BeginTransactionAsync()`, acquire `FOR UPDATE` sorted by `(ItemId, LocationId)` before loading `ItemLocation` into the tracker |
| **PostgreSQL `TimeZoneInfo` in Docker** | Assuming `TimeZoneInfo.FindSystemTimeZoneById("E. Africa Standard Time")` works on Linux Alpine/Debian containers | Use IANA `"Africa/Addis_Ababa"` (ensure `tzdata` / ICU is installed in Dockerfile; verify in P00) |
| **MinIO / S3 Presigned URLs** | Generating presigned URLs using internal Docker hostname (`http://minio:9000/...`) that the user's browser or mobile phone on LAN cannot resolve | Proxy file downloads through authenticated API endpoints (`/api/files/{id}`) or configure public endpoint URL separately from internal S3 endpoint; streaming through API also preserves RBAC on proof/sample/receipt files |
| **Hangfire + PostgreSQL** | Enqueueing Hangfire jobs *before* `SaveChangesAsync()` / `CommitTransactionAsync()`, causing the worker to wake up before the DB row is visible | Write `NotificationOutbox` rows in the **same DB transaction** as the domain change; trigger/poll outbox processing only *after* commit |
| **Telegram Bot API** | Sending live Telegram API calls during E2E tests or failing the business transaction when Telegram is unreachable | Use `ITelegramSender` test double / outbox inspection (`GET /api/test/outbox`) in Testing; in Production, deliver asynchronously from `NotificationOutbox` with Hangfire retry (`UT-11-16`) so Telegram downtime never blocks order operations |
| **QuestPDF + Amharic** | Using default QuestPDF fonts (`Lato`), which lack Ethiopic glyphs and render Amharic client names/dates as blank boxes | Bundle `Noto Sans Ethiopic` TTF inside `Taza.Infrastructure` resources and register it explicitly in QuestPDF (`FontManager.RegisterFont`), plus check QuestPDF Community license eligibility for Taza's revenue/company size (noted in `docs/00-master-plan.md` §5) |

---

## Performance Traps

| Trap | Symptoms | Prevention | When It Breaks |
|------|----------|------------|----------------|
| **Recomputing stock balance by `SUM(StockMovements)` on every list/allocation call** | `GET /api/stock` and allocation queries slow down as movements accumulate | Maintain cached `ItemLocation.OnHand` and `ItemLocation.Reserved` updated atomically inside `StockLedger.Post` under row lock (`docs/02-backend-guide.md` §6) | Noticeable at ~10k+ movements or during multi-line allocations |
| **N+1 queries in `GET /api/orders` computing `allowedActions` and `isOverdue`** | Order list endpoint fires 1 + N queries for lines/materials/approvals to compute `allowedActions` | Project list DTOs cleanly with eager `.Include()` / `.Select()` or lightweight list-state projection; `AllowedActions` for list items only needs `Order.Status`, `Order.Category`, `Order.MaterialStatus`, `Order.PaymentStatus` | ~100+ orders on the board/list view |
| **Unbounded `Notification` / `AuditLog` table scans** | Notification drawer or audit log viewer times out | Always enforce server-side pagination (`page`, `pageSize`) and composite indexes `(UserId, IsRead, CreatedAt DESC)` on `Notifications` and `(EntityType, EntityId, At DESC)` on `AuditLogs` | ~5k+ audit/notification rows |
| **Unresized mobile camera photo uploads** | Floor staff uploading 8–12 MB phone camera JPEGs over slow shop Wi-Fi/mobile data times out sample-ready (`T07`) or damage-request (`T05`) | Enforce sensible max file size + client-side image compression/resize before upload (or explicit upload progress + generous timeout) while validating MIME/magic bytes server-side | Immediately on real mobile phones in the shop |

---

## Security Mistakes

| Mistake | Risk | Prevention |
|---------|------|------------|
| **Serving MinIO files directly via unauthenticated or guessable URLs** | Designers/floor staff or external users access quotation/invoice/client files bypassing RBAC (`prices.view`) | Proxy file access through authorized API routes (checking user permissions) or short-lived presigned URLs issued only after permission check; never expose raw MinIO bucket publicly |
| **Caching API responses in `vite-plugin-pwa` Service Worker** | Shared shop tablet or phone caches `/api/orders` with prices from a manager session and serves stale/priced JSON to a subsequent user or offline (`docs/03-frontend-guide.md` §5) | Configure Workbox `navigateFallbackDenylist: [/^\/api/, /^\/hubs/, /^\/openapi/]` and **never** cache `/api/*` responses in the service worker; clear client cache/query state on logout |
| **Test-support endpoints (`/api/test/*`) accidentally enabled in Staging/Production** | Anyone can call `POST /api/test/reset` to wipe the production database or `POST /api/test/clock` to manipulate overdue/reminders | Register `TestEndpoints` **only** when `app.Environment.IsEnvironment("Testing")`, verified by `UT-00-03`, and assert `ASPNETCORE_ENVIRONMENT=Production` in `docker-compose.yml` |
| **Trusting `rowVersion` or `UnitPrice` / `TotalAmount` from client on update/invoice** | Client tampers with quotation `LineTotal` or skips `CONCURRENCY_CONFLICT` | Always recompute `LineTotal`, `Subtotal`, `TotalAmount` server-side from validated `Quantity` and `UnitPrice`; enforce EF Core `RowVersion` (`xmin` or `byte[]`) on `Order` |
| **Telegram deep-link `/start <token>` brute-force or replay** | Attacker links their Telegram account to a manager's Taza user and receives sensitive price/payment alerts | Use cryptographically random 256-bit tokens (`RandomNumberGenerator`), 15-minute expiry (`UT-11-11`), single-use consumption (`UT-11-10`), and verify Telegram webhook secret token header (`X-Telegram-Bot-Api-Secret-Token`) |

---

## UX Pitfalls

| Pitfall | User Impact | Better Approach |
|---------|-------------|-----------------|
| **Showing disabled/forbidden buttons or explaining rules in tooltips only** | Floor operators or First Manager get confused seeing "Authorize Production" or "Cancel" buttons that error on click | Render action buttons **exclusively** from `order.allowedActions`; hide non-permitted resources via `accessControlProvider` |
| **Forcing mobile floor staff to type into desktop-sized tables or non-numeric keyboards** | Print/garment operators on 360px phones mis-tap tiny buttons or struggle with full QWERTY keyboard when entering output quantities | Use `<ResponsiveList>` cards, `inputMode="numeric"` on quantity/count fields, `>= 44x44` touch targets, and one-ticket-per-card floor UI (`docs/03-frontend-guide.md` §3) |
| **Showing only Ethiopian OR only Gregorian dates** | Office staff/accountants coordinate with suppliers/banks in Gregorian while floor staff/clients speak in Ethiopian dates | Always use `<DualDate>` showing primary calendar per user `calendarPref` and secondary calendar in smaller muted text (`E2E-01-12`) |
| **Silent failure or raw error codes (`ORDER_MATERIALS_NOT_READY`) in toast** | Staff cannot tell why "Authorize Mass Production" failed | Map every `ProblemDetails.code` in `docs/02-backend-guide.md` §7 to clear translated `errors.<CODE>` messages in both `en.json` and `am.json` |
| **Showing `"0.00 ETB"` or `"— ETB"` to Designers/Floor roles** | Confuses staff or implies hidden/zero pricing | `<Money>` returns `null` (renders nothing at all) when the API omitted the field |

---

## "Looks Done But Isn't" Checklist

- [ ] **Price redaction (`[PriceField]`):** Tested in the same process with an Accountant request *followed by* a Designer request (proving `JsonTypeInfo` didn't cache `ShouldSerialize = true`), on both single-item `GET`, list `GET`, and `SignalR` payloads.
- [ ] **OpenAPI client generation:** `npm run gen:api` generates optional (`?:`) TypeScript fields for all `[PriceField]` properties so strict TS forces null/undefined checks.
- [ ] **Deactivation lockout:** Tested not just via fresh login (`E2E-01-10`), but also using an *already-issued* JWT access token and refresh cookie immediately after `POST /api/users/{id}/deactivate`.
- [ ] **Stock concurrency:** `E2E-06-08` passes `--repeat-each=10` with real parallel requests against PostgreSQL (`SELECT ... FOR UPDATE` inside explicit transaction, sorted lock order).
- [ ] **Ethiopian calendar parity:** Both `UT-01-12` (C#) and Vitest (TS) pass the 2020–2030 round-trip loop including `Pagume 6` in `2015` (`2023-09-11`) and `2019` (`2027-09-11`).
- [ ] **Amharic font & i18n parity:** `VT-01-03` (`i18next/no-literal-string` + key parity) passes, and `Noto Sans Ethiopic` renders Amharic text properly in both headless Playwright Linux containers and QuestPDF exports.
- [ ] **4-viewport zero horizontal scroll:** Every UI phase passes `expectNoHorizontalScroll(page)` on `desktop`, `tablet`, `mobile`, and `small` (`360×640`), with `expectTouchTarget` >= 44×44 on touch devices and no `<MobileActionBar>` overlap.
- [ ] **Testing endpoints stripped in Production:** `UT-00-03` proves `/api/test/*` returns 404 when `ASPNETCORE_ENVIRONMENT=Production`.

---

## Recovery Strategies

| Pitfall | Recovery Cost | Recovery Steps |
|---------|---------------|----------------|
| **Stock balance / `Reserved` drift due to missed lock** | MEDIUM | Freeze stock mutations briefly; reconcile `ItemLocation.OnHand` and `Reserved` by replaying append-only `StockMovements` + open `MaterialRequirements`; deploy `FOR UPDATE` fix + DB `CHECK` constraint |
| **Price leakage in a deployed DTO or SignalR event** | LOW | Add `[PriceField]` (or strip from SignalR template); redeploy API; invalidate browser/PWA cache if any cached data existed |
| **`OrderStateMachine` vs `PermissionMatrix` mismatch** | LOW | Align `PermissionMatrix` and `OrderStateMachine` table; add the missing pair to the consistency unit test; regenerate OpenAPI client if DTO changed |
| **Ethiopian date off-by-one bug in stored records** | HIGH (if stored as Ethiopian) / LOW (if stored as Gregorian) | Because Taza stores all dates in Gregorian (`YYYY-MM-DD` / UTC) and converts only at display/PDF time, fixing the conversion helper heals all historical UI/PDF views immediately with zero data migration |
| **Mobile viewport regression discovered late** | MEDIUM | Replace offending `Table`/`Modal`/fixed-width element with `<ResponsiveList>` / `<Drawer>` / responsive flex wrapping; re-run full Playwright 4-viewport suite |

---

## Pitfall-to-Phase Mapping

| Pitfall | Prevention Phase | Verification |
|---------|------------------|--------------|
| Stale JWT claims after deactivation/role change | P01 (UserAuthSnapshot + refresh revocation), P11 (SignalR disconnect) | `UT-01-15`, `E2E-01-10` + E2E check using active token after deactivation |
| JSON `null` vs property omission (`[PriceField]`) | P01 (STJ resolver setup), P03+ (DTO tagging) | `UT-03-21`, `E2E-03-10` (and Accountant→Designer same-process STJ test) |
| OpenAPI TypeScript mismatch on redacted fields | P00 / P01 (OpenAPI schema transformer + `<Money>`) | `npm run gen:api` + `tsc --noEmit` strict check |
| SignalR price leakage (`SEED-261201-xbp`) | P01 (fail-closed modifier) + P11 (non-priced user-scoped SignalR payloads) | `UT-11-06`, `E2E-11-03` + hub payload audit |
| `OrderStateMachine` vs `PermissionMatrix` drift | P01 (constants/policies), P03+ (consistency unit test + floor-aware `allowedActions`) | `PermissionMatrixTests` + `OrderStateMachineConsistencyTests` |
| EF Core `SELECT FOR UPDATE` stock concurrency | P05 (`StockLedger` row lock), P06 (sorted multi-line locks) | `E2E-06-08` with `--repeat-each=10` |
| Ethiopian `Pagume 6` leap-year & EAT timezone drift | P00 (Docker tzdata/font), P01 (JDN math + round-trip), P03/P11/P12 | `UT-01-07..13`, `VT-01-01..02` (+ 2020–2030 TS round-trip) |
| 4-viewport mobile E2E regressions (`360×640`) | P00 (shared responsive shell + Playwright 4-viewport harness), enforced P01–P13 | `expectNoHorizontalScroll` + `expectTouchTarget` on all 4 Playwright projects |
| PWA caching priced API responses | P00 (reserved config), P13 (`vite-plugin-pwa` workbox rules) | Verify Service Worker never caches `/api/*` and clears cache on logout |

---

## Sources

- [PROJECT.md](file:///D:/project/Taza%20Printing/.planning/PROJECT.md) — Active requirements, constraints, and key architectural decisions.
- [01-conventions-and-tdd.md](file:///D:/project/Taza%20Printing/docs/01-conventions-and-tdd.md) — Mandatory TDD rules, 4-viewport phase gate, API-owned business rules.
- [02-backend-guide.md](file:///D:/project/Taza%20Printing/docs/02-backend-guide.md) — Clean Architecture, `OrderStateMachine`, `StockLedger` `SELECT ... FOR UPDATE`, error codes, test seams.
- [03-frontend-guide.md](file:///D:/project/Taza%20Printing/docs/03-frontend-guide.md) — `<ResponsiveList>`, `<MobileActionBar>`, `<Money>`, `<DualDate>`, PWA price-caching prohibition.
- [04-test-strategy.md](file:///D:/project/Taza%20Printing/docs/04-test-strategy.md) — 4 Playwright viewports, shared E2E helpers, seed scenarios.
- [P01-auth-roles-i18n.md](file:///D:/project/Taza%20Printing/docs/phases/P01-auth-roles-i18n.md), [P03-orders-intake.md](file:///D:/project/Taza%20Printing/docs/phases/P03-orders-intake.md), [P05-inventory.md](file:///D:/project/Taza%20Printing/docs/phases/P05-inventory.md), [P06-materials-allocation.md](file:///D:/project/Taza%20Printing/docs/phases/P06-materials-allocation.md), [P11-notifications.md](file:///D:/project/Taza%20Printing/docs/phases/P11-notifications.md) — Phase task lists and exact test specifications.
- [backend-rbac-architecture.md](file:///D:/project/Taza%20Printing/.planning/notes/backend-rbac-architecture.md) — `UserAuthSnapshot`, `[PriceField]`, and StateMachine–PermissionMatrix consistency guardrail.
- [SEED-261201-xbp-signalr-price-redaction.md](file:///D:/project/Taza%20Printing/.planning/seeds/SEED-261201-xbp-signalr-price-redaction.md) — SignalR price-redaction risk outside HTTP request scope.

---
*Pitfalls research for: Taza Printing & Advertising*
*Researched: 2026-12-10*
