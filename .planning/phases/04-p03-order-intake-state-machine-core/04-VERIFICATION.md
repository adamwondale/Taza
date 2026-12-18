---
phase: 04-p03-order-intake-state-machine-core
status: passed
score: 3/3
verified: "2026-12-18T07:20:14Z"
head_commit: de16a80
covered_files:
  - ".planning/phases/04-p03-order-intake-state-machine-core/04-01-PLAN.md"
  - ".planning/phases/04-p03-order-intake-state-machine-core/04-01-SUMMARY.md"
  - ".planning/phases/04-p03-order-intake-state-machine-core/04-02-PLAN.md"
  - ".planning/phases/04-p03-order-intake-state-machine-core/04-02-SUMMARY.md"
  - ".planning/phases/04-p03-order-intake-state-machine-core/04-03-PLAN.md"
  - ".planning/phases/04-p03-order-intake-state-machine-core/04-03-SUMMARY.md"
  - "backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs"
  - "backend/src/Taza.Api/Program.cs"
  - "backend/src/Taza.Application/Common/Behaviors/ConcurrencyConflictException.cs"
  - "backend/src/Taza.Application/DependencyInjection.cs"
  - "backend/src/Taza.Application/Features/Orders/IOrderNumberGenerator.cs"
  - "backend/src/Taza.Application/Features/Orders/IOrderRepository.cs"
  - "backend/src/Taza.Application/Features/Orders/OrderCommands.cs"
  - "backend/src/Taza.Application/Features/Orders/OrderDtos.cs"
  - "backend/src/Taza.Application/Features/Orders/OrderHandlers.cs"
  - "backend/src/Taza.Application/Features/Orders/OrderValidators.cs"
  - "backend/src/Taza.Domain/Orders/Order.cs"
  - "backend/src/Taza.Domain/Orders/OrderEnums.cs"
  - "backend/src/Taza.Domain/Orders/OrderLine.cs"
  - "backend/src/Taza.Domain/Orders/OrderSpecifications.cs"
  - "backend/src/Taza.Domain/Orders/OrderStateMachine.cs"
  - "backend/src/Taza.Domain/Orders/OrderStatusHistory.cs"
  - "backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs"
  - "backend/src/Taza.Infrastructure/DependencyInjection.cs"
  - "backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Migrations/20261218060646_P03_OrdersIntake.Designer.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Migrations/20261218060646_P03_OrdersIntake.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Migrations/TazaDbContextModelSnapshot.cs"
  - "backend/src/Taza.Infrastructure/Persistence/OrderNumberGenerator.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs"
  - "backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs"
  - "backend/tests/Taza.Application.Tests/Features/Orders/CreateOrderValidatorTests.cs"
  - "backend/tests/Taza.Application.Tests/Features/Orders/OrderDtoMapperTests.cs"
  - "backend/tests/Taza.Application.Tests/Features/Orders/OrderNumberGeneratorTests.cs"
  - "backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs"
  - "backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineTests.cs"
  - "backend/tests/Taza.Domain.Tests/Orders/OrderTests.cs"
  - "backend/tests/Taza.Domain.Tests/Orders/OverdueTests.cs"
  - "backend/tests/Taza.Domain.Tests/Orders/QuotationTests.cs"
  - "frontend/e2e/tests/p03-orders.spec.ts"
  - "frontend/src/App.tsx"
  - "frontend/src/api/contracts.ts"
  - "frontend/src/api/orders.ts"
  - "frontend/src/api/schema.d.ts"
  - "frontend/src/components/AllowedActions.tsx"
  - "frontend/src/components/DualDatePicker.tsx"
  - "frontend/src/components/MobileActionBar.tsx"
  - "frontend/src/components/StatusBadge.tsx"
  - "frontend/src/index.css"
  - "frontend/src/pages/orders/OrderForm.tsx"
  - "frontend/src/pages/orders/create.tsx"
  - "frontend/src/pages/orders/edit.tsx"
  - "frontend/src/pages/orders/index.tsx"
  - "frontend/src/pages/orders/show.tsx"
  - "frontend/src/providers/dataProvider.ts"
  - "frontend/src/providers/locales/am.json"
  - "frontend/src/providers/locales/en.json"
covered_digest: "v4:sha256:447fc3facb67a65271417d53d89d4e04f8c40cd190198d1cc22ad58410ed1f2e"
---

# Phase 4 (`P03`) Goal-Backward Verification

**Phase Goal:** Enable managers to create Printing and Garment orders (`TZ-YYYY-NNNNN`) with server-computed quotations and payment terms, manage orders via list and board views, and enforce `OrderStateMachine` lifecycle transitions (`create`, `hold`, `resume`, `cancel`).

**Verdict:** `PASSED` — All 3 roadmap success criteria, all 16 plan must-have truths across `04-01`..`04-03`, both phase requirements (`ORDR-01`, `ORDR-02`), all 11 spec tasks (`T03-01`..`T03-11`), all 27 backend unit tests (`UT-03-01`..`27`), all 14 E2E tests (`E2E-03-01`..`14`) across all 4 viewports, all 18 `data-testid`s, all 7 threat mitigations (`T-04-01`..`T-04-07`), and all plan prohibitions are verified directly against on-disk code and live command runs on `HEAD de16a80` + uncommitted P03 working tree.

---

## 1. Roadmap Success Criteria Verification

| # | Success Criterion | Status | Evidence |
|---|---|---|---|
| 1 | `FirstManager` and `SecondManager` can create Printing and Garment orders (with garment size breakdown summing to quantity, server-computed half-away-from-zero quotation totals, duplicate-order support, and `isOverdue` evaluation) receiving sequential `TZ-YYYY-NNNNN` numbers. | PASS | `Order.Create` (`Order.cs`) initializes `PendingReview`/`NotDefined`/`Unpaid`/`SampleRequired=true`/`DepositGate=BeforeProduction`/`DepositPercent=50`, derives `OrderCategory` (`Printing`/`Garment`/`Mixed`, rejecting Service-only), computes `LineTotal` via `MidpointRounding.AwayFromZero` (`OrderLine.CalculateLineTotal`), validates `Discount <= Subtotal`, and evaluates `IsOverdue(today)` (`Deadline < today && Status not in {DeliveredAndClosed, Cancelled}`); `CreateOrderValidator`/`UpdateOrderValidator` enforce `TimeProvider.GetAddisAbabaToday()`, `DepositPercent` `1..100`, and Garment `SizeBreakdown` sum; `OrderNumberGenerator` + `PostgresOrderYearSequence` (`order_no_seq_{year:D4}`) issue `TZ-{yyyy}-{00001}`; `DuplicateOrderHandler` + `POST /api/orders/{id}/duplicate` clone specifications and lines (`UT-03-01..10`, `UT-03-20`, `UT-03-23..26`, `E2E-03-01..04`, `E2E-03-11`, `E2E-03-13`). |
| 2 | `OrderStateMachine` in `Taza.Domain` owns all 15 statuses, `OrderStatusHistory`, `RowVersion` concurrency, `allowedActions[]` and `blockedActions[]` (with reason codes); `hold` stores `PreviousStatus`, `resume` restores it, `cancel` is restricted to `SecondManager`, and invalid transitions return `409 ORDER_INVALID_TRANSITION`. | PASS | `OrderStatus.cs` declares all 15 statuses; `OrderStateMachine.cs` preserves all 18 `Transitions` entries untouched (`git diff` confirmed) while `BuildActiveRules()` activates runtime `Apply` and `Actions` strictly for `{"hold", "resume", "cancel"}` (checking `(status, action)` -> `ORDER_INVALID_TRANSITION`, role -> `AUTH_FORBIDDEN`, state guards -> `BlockedActions`, and input guard `ORDER_REASON_REQUIRED` only in `Apply`); `TazaDbContext` marks `RowVersion` `.IsConcurrencyToken()` and translates `DbUpdateConcurrencyException` to `ConcurrencyConflictException` (`409 CONCURRENCY_CONFLICT` in `OrderHandlers` + `ProblemDetailsMapper`); `OrdersEndpoints.cs` maps all 8 routes (`UT-03-11..19`, `UT-03-27`, `OrderStateMachineConsistencyTests`, `E2E-03-06..09`). |
| 3 | Order list, board (`orders-board` with desktop columns and mobile segmented cards), and single-column mobile intake form with sticky `mobile-action-bar` pass across all 4 viewports while omitting all `[PriceField]` values for `Designer` and floor roles. | PASS | `OrderDtos.cs` applies `[property: PriceField]` to all 5 money fields (`OrderLineDto.UnitPrice`, `OrderLineDto.LineTotal`, `OrderDto`/`OrderDetailDto` `Subtotal`, `Discount`, `TotalAmount`), verified optional (`?:`) in `schema.d.ts` and omitted for `Designer` in `UT-03-21` / `E2E-03-10`; `OrdersPage` (`index.tsx`) and `OrderShowPage` (`show.tsx`) gate `order-total` and price columns strictly on `order.totalAmount !== undefined` (and `/orders/create`, `/orders/:id/edit` require `orders.create` in `App.tsx`); `OrderForm.tsx`, `OrdersPage`, and `OrderShowPage` pass all 14 `@P03` Playwright tests across `desktop` (`1366x768`), `tablet` (`768x1024`), `mobile` (`393x851`), and `small` (`360x640`) with zero horizontal scroll and `>= 44x44` px touch targets (`E2E-03-01..14`). |

---

## 2. Independent Verification Commands (Executed Live on Working Tree)

| Check | Command | Result | Observed Output Summary |
|---|---|---|---|
| Backend build | `dotnet build backend/Taza.sln --no-restore --disable-build-servers -m:1` | PASS | Build succeeded: `0 Warning(s)`, `0 Error(s)` |
| Backend format | `dotnet format backend/Taza.sln --verify-no-changes --no-restore` | PASS | Exited `0` (clean) |
| Backend P03-filtered suite | `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P03" --verbosity normal` | PASS | **28/28 passed** (`Taza.Domain.Tests` `19/19`, `Taza.Application.Tests` `9/9` covering all 27 `UT-03-01`..`UT-03-27`, `0` skipped) |
| Backend full test suite | `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1` | PASS | **96/96 passed**: `Taza.Domain.Tests` `30/30`, `Taza.Application.Tests` `66/66` (`P00`–`P03`, including `OrderStateMachineConsistencyTests`, `0` skipped) |
| Frontend ESLint | `npm --prefix frontend run lint` | PASS | `eslint .` exited `0` (`i18next/no-literal-string: error` active) |
| Frontend TypeScript | `npm --prefix frontend run typecheck` | PASS | `tsc --noEmit` exited `0` |
| Frontend Vitest | `npm --prefix frontend run test:unit` | PASS | **4/4 passed**: `i18n.test.ts` (`2/2` key parity `en.json`/`am.json`), `ethiopianCalendar.test.ts` (`2/2`) |
| Frontend production build | `npm --prefix frontend run build` | PASS | `tsc -b && vite build` exited `0` (`dist/` built cleanly) |
| Live 4-viewport `@P03` E2E suite | `npm --prefix frontend run test:e2e -- --grep "@P03\b"` | PASS | **53/53 passed** in 4.8m against live `docker-compose.test.yml` (`desktop`: 14/14 including `@api`, `tablet`: 13/13, `mobile`: 13/13, `small`: 13/13; zero `test.fixme`/`test.skip`) |
| Full `P00`–`P03` gate (prior Wave 3 run) | `./scripts/verify-phase.ps1 -Phase P03` | PASS (recorded in `04-03-SUMMARY.md` & `04-VALIDATION.md`) | Exited `0`: `140/140` full `P00`–`P03` Playwright regression across 4 viewports |

---

## 3. Requirement, Task & Test Coverage Matrix

### Requirements (`ORDR-01`, `ORDR-02`)

| Requirement | Plan(s) | Key Implementation Artifacts | Test Evidence | Status |
|---|---|---|---|---|
| `ORDR-01` | `04-01`, `04-02`, `04-03` | `OrderEnums.cs`, `OrderSpecifications.cs`, `OrderLine.cs`, `Order.cs`, `IOrderNumberGenerator.cs`, `OrderCommands.cs`, `OrderDtos.cs`, `OrderValidators.cs`, `OrderHandlers.cs`, `TazaDbContext.cs`, `OrderNumberGenerator.cs`, `OrderRepository.cs`, `20261218060646_P03_OrdersIntake.cs`, `MasterDataSeedService.cs`, `IdentitySeedService.cs`, `OrdersEndpoints.cs`, `orders.ts`, `contracts.ts`, `DualDatePicker.tsx`, `OrderForm.tsx`, `create.tsx`, `edit.tsx` | `UT-03-01`..`10`, `UT-03-20`..`26`, `VT-00-01`, `VT-01-03`, `E2E-03-01`..`04`, `E2E-03-10`..`14` | Verified |
| `ORDR-02` | `04-01`, `04-02`, `04-03` | `OrderStatus.cs`, `OrderStatusHistory.cs`, `OrderStateMachine.cs`, `ConcurrencyConflictException.cs`, `OrderHandlers.cs`, `OrdersEndpoints.cs`, `StatusBadge.tsx`, `AllowedActions.tsx`, `orders/index.tsx`, `orders/show.tsx`, `dataProvider.ts`, `App.tsx`, `index.css` | `UT-03-11`..`19`, `UT-03-27`, `OrderStateMachineConsistencyTests` (`3`), `E2E-03-05`..`09` | Verified |

### Spec Tasks (`T03-01`..`T03-11`), `data-testid`s & Exit Checklist (`docs/phases/P03-orders-intake.md`)

- **Tasks `T03-01`..`T03-11`:** All 11 tasks verified in live code (`Order` aggregate defaults/category, `OrderStateMachine` `Apply`/`Actions` for `hold`/`resume`/`cancel`, `PostgresOrderYearSequence` `TZ-{yyyy}-{00001}`, `OrderLine` `SizeBreakdown` + `MidpointRounding.AwayFromZero` totals + `Discount <= Subtotal`, all 8 `/api/orders` endpoints, `[property: PriceField]` redaction on all 5 money properties, `isOverdue`, `order-pending-printing` seed, `OrderForm`, `OrdersPage` list + `orders-board`, `OrderShowPage` + `AllowedActions`).
- **All 27 `UT-03-01`..`27`:** Verified exact class/method names and `[Trait("Phase", "P03")]` across `OrderTests.cs` (`UT-03-01`, `02`, `25`), `QuotationTests.cs` (`UT-03-03..06`), `OverdueTests.cs` (`UT-03-23`, `24`), `OrderStateMachineTests.cs` (`UT-03-11..19`, `27`), `CreateOrderValidatorTests.cs` (`UT-03-07..10`, `26`), `OrderNumberGeneratorTests.cs` (`UT-03-20`), and `OrderDtoMapperTests.cs` (`UT-03-21`, `22`) with zero `Skip` attributes.
- **All 14 `E2E-03-01`..`14`:** Verified exact test names and tags in `frontend/e2e/tests/p03-orders.spec.ts` with zero `test.fixme` or `test.skip`, all passing live (`53/53`).
- **All 18 `data-testid`s:** Verified verbatim on disk:
  - `orders-create` (`orders/index.tsx#L189`)
  - `order-save` (`orders/OrderForm.tsx#L344`)
  - `order-status-badge` (`orders/show.tsx#L160`)
  - `order-total` (`orders/show.tsx#L313`, `orders/index.tsx#L131`, `orders/index.tsx#L178`)
  - `order-overdue-tag` (`orders/show.tsx#L163`, `orders/index.tsx#L89`, `orders/index.tsx#L167`)
  - `orders-board` (`orders/index.tsx#L291`)
  - `order-card` (`orders/index.tsx#L274`, `L311`, `L339`)
  - `action-<action>` (`AllowedActions.tsx#L130`, `#L141`)
  - `reason-input` (`AllowedActions.tsx#L96`)
  - `reason-confirm` (`AllowedActions.tsx#L108`)
  - `order-timeline` (`orders/show.tsx#L322`)
  - `order-duplicate` (`orders/show.tsx#L179`)
  - `mobile-action-bar` (`MobileActionBar.tsx#L6`)
  - `order-category` (`orders/OrderForm.tsx#L372`, `orders/index.tsx#L112`, `L165`, `orders/show.tsx#L161`)
  - `order-line-add` (`orders/OrderForm.tsx#L638`)
  - `order-line-kind` (`orders/OrderForm.tsx#L477`)
  - `order-line-sizes` (`orders/OrderForm.tsx#L570`)
  - `action-blocked-reason` (`AllowedActions.tsx#L145`)
- **Exit checklist (`docs/phases/P03-orders-intake.md#L78-L79`):** Both checkboxes ticked `[x]`; all 7 P03 error codes (`VALIDATION_FAILED`, `ORDER_REASON_REQUIRED`, `AUTH_FORBIDDEN`, `NOT_FOUND`, `ORDER_INVALID_TRANSITION`, `ORDER_LOCKED`, `CONCURRENCY_CONFLICT`) are documented in `docs/02-backend-guide.md` §7.

---

## 4. Threat Mitigation Verification (`T-04-01`..`T-04-07`, `T-04-SC`)

| Threat ID | Mitigation Verified in Code | Verification Evidence |
|---|---|---|
| `T-04-01` | `Order` and `OrderLine` compute `LineTotal` (`MidpointRounding.AwayFromZero`), `Subtotal`, `TotalAmount`, and `OrderCategory` server-side, reject `Discount < 0` or `> Subtotal` (`VALIDATION_FAILED`), reject Service-only lines, and block edits outside `PendingReview` (`ORDER_LOCKED`). | `Order.cs`, `OrderLine.cs`, `UT-03-03..06`, `UT-03-25`. |
| `T-04-02` | `OrderStateMachine.Apply` evaluates `(FromStatus, Action)` -> `ORDER_INVALID_TRANSITION`, `AllowedRoles` -> `AUTH_FORBIDDEN`, state guards -> `BlockedActions`, and input guards -> `ORDER_REASON_REQUIRED` in strict order; active runtime actions are scoped strictly to `{hold, resume, cancel}`. | `OrderStateMachine.cs`, `UT-03-11..19`, `UT-03-27`. |
| `T-04-03` | `[property: PriceField]` applied to all 5 money properties (`OrderLineDto.UnitPrice`, `OrderLineDto.LineTotal`, `OrderDto`/`OrderDetailDto` `Subtotal`, `Discount`, `TotalAmount`); `PriceFieldJsonTypeInfoModifier` omits keys completely without `prices.view`, and `schema.d.ts` marks all 5 optional (`?:`). | `OrderDtos.cs`, `schema.d.ts`, `UT-03-21..22`, `E2E-03-10`. |
| `T-04-04` | `PostgresOrderYearSequence` validates integer `2000 <= year <= 9999` for `order_no_seq_{year:D4}` DDL and parameterizes `nextval({sequenceName}::regclass)`; `OrderRepository.ListAsync` uses parameterized EF Core queries and escapes `\`, `%`, `_` before `EF.Functions.ILike`. | `OrderNumberGenerator.cs`, `OrderRepository.cs`. |
| `T-04-05` | `OrdersEndpoints` enforces `PermissionMatrix` route policies (`orders.view`, `orders.create`, `orders.hold`, `orders.cancel`), `OrderHandlers` re-check `ICurrentUser`, and `TazaDbContext.SaveChangesAsync` translates `DbUpdateConcurrencyException` into `ConcurrencyConflictException` -> `409 CONCURRENCY_CONFLICT`. | `OrdersEndpoints.cs`, `OrderHandlers.cs`, `TazaDbContext.cs`, `ProblemDetailsMapper.cs`. |
| `T-04-06` | `OrdersPage` and `OrderShowPage` render `order-total` and price columns strictly when `order.totalAmount !== undefined`, `<Money>` returns `null` when undefined/null, and `/orders/create` & `/orders/:id/edit` are gated by `<RequirePermission permission="orders.create" />`. | `orders/index.tsx`, `orders/show.tsx`, `Money.tsx`, `App.tsx`, `E2E-03-10`. |
| `T-04-07` | `AllowedActions.tsx` derives buttons exclusively from API `allowedActions`/`blockedActions`, validates non-whitespace `reason-input` for `hold`/`cancel`, and `OrderForm.tsx` maps server `ApiError.errors` directly onto form fields. | `AllowedActions.tsx`, `OrderForm.tsx`, `E2E-03-07..09`. |
| `T-04-SC` | Zero new NuGet or npm packages added in P03. | `Taza.Application.csproj`, `04-01/02/03-SUMMARY.md`. |

---

## 5. Prohibitions & Anti-Pattern Scan

- **`frontend/src/theme.ts` untouched:** Verified `git diff -- frontend/src/theme.ts` returns empty output; recursive scan of P03 `.tsx` files shows zero hex color literals (`StatusBadge.tsx` imports `palette` from `../theme`).
- **`OrderStateMachine.Transitions` intact & P03-only runtime scope:** Verified via `git diff -- backend/src/Taza.Domain/Orders/OrderStateMachine.cs` that all 18 P01 transitions and `AllowedRoles` in `BuildTransitions()` are unmodified, `ActiveRules` exposes only `{ "hold", "resume", "cancel" }`, and `EvaluateStateGuard` is `null` (so `ORDER_REASON_REQUIRED` never enters `BlockedActions`).
- **`[property: PriceField]` & zero manual `prices.view` branching in DTOs:** Verified all 5 money DTO fields (`UnitPrice`, `LineTotal`, `Subtotal`, `Discount`, `TotalAmount`) carry `[property: PriceField]` in `OrderDtos.cs` with zero manual `prices.view` branching in `OrderDtoMapper`, and UI gates `order-total` on `order.totalAmount !== undefined`.
- **Zero `EnableDynamicJson()` & zero EF Core refs in `Taza.Application`:** Verified `TazaDbContext.cs` uses explicit STJ `HasConversion` + `ValueComparer` for `Specifications` and `SizeBreakdown`, `Taza.Application.csproj` has zero EF Core references, and `Taza.Application` has zero `DbUpdateConcurrencyException` references.
- **Time/ID & debt-marker hygiene:** Verified zero `DateTime.Now`, `DateTime.UtcNow`, `Guid.NewGuid()`, `TBD`, `FIXME`, `XXX`, `TODO`, `HACK`, or `PLACEHOLDER` markers across all P03 backend and frontend files (`Guid.CreateVersion7()` and `TimeProvider` used throughout).
- **Zero skipped or weakened tests:** Verified zero `test.fixme`, `test.skip`, or `Skip =` in `p03-orders.spec.ts` and all P03 backend test files; all `expectNoHorizontalScroll` and `expectTouchTarget` assertions remain intact.
- **Locales & ESLint:** `npm --prefix frontend run lint` (`i18next/no-literal-string`) and `npm --prefix frontend run test:unit` (`i18n.test.ts` key parity between `en.json` and `am.json`) both exited `0`.

---

## 6. Human Verification Note

Per `04-VALIDATION.md` (Manual-Only Verifications), automated tests verify Amharic/English DOM strings, `>= 44x44` px touch targets, and zero horizontal overflow across all 4 viewports, while visual typography balance and tactile ergonomics of `DualDatePicker`, `StatusBadge`, and `orders-board` segmented pills on a physical `360x640` mobile screen remain an optional visual spot-check.
