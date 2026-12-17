# Test Strategy

## 1. Layers

| Layer | Tool | Scope | Runs |
|---|---|---|---|
| Backend unit | xUnit + Shouldly (`Taza.Domain.Tests`, `Taza.Application.Tests`) | State machine, guards, stock ledger maths, payment status, permission matrix, handlers with fakes, calendar conversion | Every commit; seconds |
| Frontend utility | Vitest (`frontend/src/**/*.test.ts`) | Pure functions only: Ethiopian calendar, formatting, i18n key parity | Every commit; seconds |
| End-to-end | Playwright (`frontend/e2e`) | Real browser + running API + PostgreSQL + MinIO. User flows, permissions, API-level checks, mobile layout | Every phase gate and CI |

There are deliberately **no** component tests and no separate API integration tests. Anything that needs the database (transactions, locking, redaction, migrations) is proven by E2E, either through the UI or through Playwright's `request` API context.

## 2. Viewports (Playwright projects)

| Project | Size | Device setting |
|---|---|---|
| `desktop` | 1366 × 768 | Desktop Chrome |
| `tablet` | 768 × 1024 | iPad Mini, touch |
| `mobile` | 393 × 851 | Pixel 5, touch |
| `small` | 360 × 640 | Custom Android, touch, `isMobile: true` |

Every E2E test runs on all four projects by default.

- `@desktop-only`: allowed only for file downloads of reports and the audit log viewer. Must state why in the test.
- `@floor`: floor-staff screens. Must pass on `mobile` and `small`; a failure there blocks the phase even if desktop passes.
- `@api`: pure API checks through `request`; run once (desktop project only) since layout is irrelevant.

## 3. Shared helpers (`frontend/e2e/support/`)

| Helper | Does |
|---|---|
| `resetDb(request)` | `POST /api/test/reset` |
| `seed(request, scenario)` | `POST /api/test/seed/{scenario}`, returns ids |
| `loginAs(page, role)` | Logs in through the UI the first time, then reuses storage state per role |
| `apiAs(request, role)` | Returns an authenticated `APIRequestContext` for that role |
| `setClock(request, isoDate)` | `POST /api/test/clock` |
| `expectNoHorizontalScroll(page)` | Asserts `scrollWidth ≤ innerWidth` |
| `expectTouchTarget(locator)` | On touch projects asserts bounding box ≥ 44 × 44 |
| `openNav(page)` | Clicks `nav-menu-button` on < lg, no-op on desktop |
| `expectProblem(response, status, code)` | Asserts HTTP status and `ProblemDetails.code` |

Every UI test ends with `expectNoHorizontalScroll(page)`.

## 4. Seed data

`reset` always creates these users (password `Test@12345` in Testing only) and stores:

| Username | Role | Floor |
|---|---|---|
| `fm` | FirstManager | 1 |
| `sm` | SecondManager | 1 |
| `designer1` | Designer | 1 |
| `accountant` | Accountant | 1 |
| `printlead` | PrintLead | 2 |
| `printop` | PrintOperator | 2 |
| `garmentlead` | GarmentLead | 6 |
| `garmentop` | GarmentOperator | 6 |
| `admin` | SystemAdmin | 1 |

Stores: `STORE_2F`, `STORE_6F`.

Named scenarios (added in the phase that first needs them):

| Scenario | Creates | Phase |
|---|---|---|
| `client-basic` | Client "Abebe Printing Buyer", phone `0911000001` | P02 |
| `items-basic` | `PAPER-A4-80` (sheet, STORE_2F, reorder 200, on hand 0), `FABRIC-COTTON` (metre, STORE_6F, reorder 50, on hand 0) | P02 |
| `order-pending-printing` | client-basic + order with one Print line "A4 flyer" 1000 sheet × 12.50, terms OnDelivery | P03 |
| `order-awaiting-design-approval` | order with proof v1 shared via Telegram | P04 |
| `stock-paper-1200` | items-basic + StockIn 1200 PAPER-A4-80 at STORE_2F | P05 |
| `order-design-approved-printing` / `-garment` | order at SampleInProduction with ticket | P07 |
| `order-design-approved-mixed` | order with Print "Banner" 2 pcs + Garment "T-shirt" 100 pcs (S50 M50) at SampleInProduction, one ticket per floor | P07 |
| `order-sample-approved-ready` | Printing order SampleApproved, 1000 paper reserved, MaterialStatus Ready | P08 |
| `order-sample-approved-mixed` | the mixed order at SampleApproved, MaterialStatus External | P08 |
| `order-production-completed-unpaid` | order ProductionCompleted, total 50,000 ETB, terms Deposit 50% BeforeProduction, deposit paid | P09 |
| `order-ready-for-delivery` | order ReadyForDelivery, paid in full | P10 |

## 5. Running

```powershell
# backend unit
dotnet test backend/Taza.sln --filter "Phase=P03"
# frontend utilities
cd frontend; npm run test:unit
# e2e for one phase on all viewports (stack must be running: docker compose -f docker-compose.test.yml up -d)
cd frontend; npx playwright test --grep "@P03"
# full gate (phase tests then full regression)
./scripts/verify-phase.ps1 -Phase P03
```

## 6. Writing tests for a phase

1. Copy each test from the phase file into code with the exact ID, name and assertions.
2. Unit tests: one assertion focus per test; use builders (`OrderBuilder`, `ItemLocationBuilder`) in `tests/Common`.
3. E2E: arrange through `seed`/`apiAs`; act through the UI as the specified role; assert on UI and, where listed, on the API.
4. A test is "proved" only when it was seen failing first. Note the failure reason in the commit body for the first commit of each task.
