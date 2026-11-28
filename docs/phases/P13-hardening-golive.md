# P13 – Hardening and Go-Live

**Goal:** prove the whole system against the SRS acceptance scenarios on every viewport, import real data, secure and back up production, and make the app installable on phones.

**SRS refs:** §11 (AT-01..AT-14), NFR-03..NFR-11, OI-09. **Depends on:** P12. **Out of scope:** new features.

## Tasks

| ID | Task | Detail |
|---|---|---|
| T13-01 | Acceptance suite | `e2e/tests/acceptance.spec.ts`: one test per AT-01..AT-14, UI-driven, independent seeds, tagged `@P13 @acceptance` |
| T13-02 | Data import | `POST /api/import/clients` and `/api/import/opening-stock` (SM) from the provided Excel templates; dry-run mode returns row errors; opening stock posts StockIn with reference `OPENING` |
| T13-03 | PWA | `vite-plugin-pwa` manifest, icons from a transparent logo, offline shell page "No connection"; API responses never cached |
| T13-04 | Security | HTTPS only (HSTS), security headers (CSP, X-Content-Type-Options, frame-ancestors none), CORS locked to app origin, login rate limit verified, secrets via environment, dependency audit (`dotnet list package --vulnerable`, `npm audit --omit=dev`) clean of high/critical |
| T13-05 | Performance | Seed 50,000 orders (script); order list and dashboard p95 < 2 s on throttled 4G profile (NFR-03) |
| T13-06 | Backups | Nightly `pg_dump` + MinIO mirror to off-server storage, 30-day retention; documented restore runbook; restore rehearsal on a fresh VM |
| T13-07 | Production compose | `docker-compose.prod.yml`, Let's Encrypt, health checks, log rotation, Hangfire dashboard behind SM auth |
| T13-08 | Manuals | `docs/manuals/` per role in Amharic and English (screenshots from Playwright runs) |

## Backend unit tests (`[Trait("Phase","P13")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-13-01 | `ClientImportTests` | `DryRun_InvalidPhoneRow_ReportsRowNumberAndWritesNothing` | row 4 bad phone → error row 4; zero inserts |
| UT-13-02 | `ClientImportTests` | `Import_DuplicatePhoneInFile_ReportsBothRows` | rows 2 and 7 → error |
| UT-13-03 | `OpeningStockImportTests` | `Import_PostsStockInWithOpeningReference` | 3 rows → 3 StockIn, reference `OPENING` |
| UT-13-04 | `OpeningStockImportTests` | `Import_UnknownItemCode_Fails` | → row error |
| UT-13-05 | `SecurityHeadersTests` | `Middleware_AddsCspAndNosniff` | response headers present |

## E2E tests

Spec `e2e/tests/acceptance.spec.ts` (all `@P13 @acceptance`, all 4 viewports):

| ID | Title (SRS scenario) |
|---|---|
| E2E-13-01 | AT-01 enough stock is reserved and status Ready |
| E2E-13-02 | AT-02 shortage reserves partially, alerts, blocks authorization |
| E2E-13-03 | AT-03 sample cannot start before design approval |
| E2E-13-04 | AT-04 design changes loop back with revision count 1 |
| E2E-13-05 | AT-05 garment design approval routes sample to 6th floor only |
| E2E-13-06 | AT-06 authorization deducts reserved stock and opens mass ticket |
| E2E-13-07 | AT-07 client material order changes no stock |
| E2E-13-08 | AT-08 output totals reach target, completion alerts SM/FM/ACC, final invoice unlocked |
| E2E-13-09 | AT-09 deposit not received blocks authorization with message |
| E2E-13-10 | AT-10 credit authorization allows delivery; overdue after due date |
| E2E-13-11 | AT-11 cheque counts only when cleared |
| E2E-13-12 | AT-12 floor operator sees no prices anywhere |
| E2E-13-13 | AT-13 cancellation releases reservations |
| E2E-13-14 | AT-14 low stock alert sent once |

Spec `e2e/tests/p13-golive.spec.ts`:

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-13-15 | `client import dry run then import` | sm uploads `fixtures/clients.xlsx` with one bad row | dry run lists row error; fix file; import 20 clients | `@P13` |
| E2E-13-16 | `opening stock import` | sm imports `fixtures/opening-stock.xlsx` | balances match file | `@P13` |
| E2E-13-17 | `app is installable` | mobile: load app | manifest link present, service worker registered, manifest name "Taza" | `@P13` |
| E2E-13-18 | `security headers present` | GET `/` and `/api/health` | CSP, HSTS (prod profile), nosniff headers | `@P13 @api` |
| E2E-13-19 | `no page scrolls horizontally anywhere` | crawl every route in the menu for each role on `small` | `expectNoHorizontalScroll` passes on all | `@P13 @floor` |
| E2E-13-20 | `full regression` | run every `@P00..@P12` test | all pass on 4 viewports | `@P13` |

## Exit checklist

- [ ] Acceptance suite green on 4 viewports, 3 consecutive CI runs
- [ ] Restore rehearsal done and timed; runbook committed
- [ ] Performance target met (report attached in `docs/decisions/perf.md`)
- [ ] Manuals reviewed by First and Second Manager
- [ ] Sign-off by First Manager and Second Manager (SRS approval table)

## Open questions

_(none yet)_
