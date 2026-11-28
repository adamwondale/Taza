# P12 – Dashboards, Reports, Documents and Audit Log

**Goal:** role dashboards, the SRS report set with Excel and PDF export, printable quotation and delivery note, linked orders, and a read-only audit log.

**SRS refs:** FR-RPT-01..05, FR-AUD-01..03, FR-ORD-08, FR-ORD-10, FR-DLV-03. **Depends on:** P11. **Out of scope:** stock valuation report (later release).

## Tasks

| ID | Task | Detail |
|---|---|---|
| T12-01 | Audit log | EF Core `SaveChanges` interceptor writes `AuditLog` (user, entity, id, action, old JSON, new JSON, at) for every insert/update; no update/delete API; `GET /api/audit?entity=&entityId=&userId=&from=&to=` (SM) |
| T12-02 | Dashboards API | `GET /api/dashboards/manager` (orders by status, overdue, awaiting client decision, ready to authorize, ready for delivery, stock alerts, receivables total — money only with `prices.view`); `/floor` (my floor open tickets, deadlines, paused, store alerts); `/designer` (my queue, revision requests) |
| T12-03 | Reports | `GET /api/reports/{name}?from=&to=&format=json|xlsx|pdf` for: `orders`, `sales-by-client`, `sales-by-category`, `payments-by-method`, `receivables-ageing` (0–30, 31–60, 61–90, 90+), `stock-balance`, `stock-movements`, `material-usage`, `damage`, `revisions`, `turnaround` (avg days per phase). Money reports need `prices.view`; floor leads get stock reports for own store only |
| T12-04 | Quotation PDF | `GET /api/orders/{id}/quotation.pdf?lang=am|en` with logo, both calendar dates, lines, totals |
| T12-05 | Delivery note PDF | `GET /api/orders/{id}/deliveries/{deliveryId}/note.pdf?lang=` with receiver signature box |
| T12-06 | Linked orders | `POST /api/orders/{id}/links {linkedOrderId}`; shown on both orders |
| T12-07 | UI | Dashboard per role (cards stack on < md); Reports page (filters + table/cards + export buttons); Audit log viewer (SM); quotation/delivery note buttons; linked orders panel |

## Backend unit tests (`[Trait("Phase","P12")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-12-01 | `AgeingTests` | `Bucket_Boundaries` | due ages 0, 30 → 0–30; 31, 60 → 31–60; 61, 90 → 61–90; 91 → 90+ |
| UT-12-02 | `TurnaroundTests` | `AverageDaysInDesign_FromStatusHistory` | 2 orders with 2 and 4 days in design → 3.0 |
| UT-12-03 | `SalesReportTests` | `SalesByCategory_ExcludesCancelledOrders` | cancelled excluded |
| UT-12-04 | `MaterialUsageReportTests` | `PlannedVsActual_PerOrder` | planned 1000, net 970 → variance −30 |
| UT-12-05 | `ReportAccessTests` | `PrintLead_StockBalance_OnlyStore2F` | → rows only STORE_2F |
| UT-12-06 | `ReportAccessTests` | `PrintLead_SalesReport_ReturnsForbidden` | → `AUTH_FORBIDDEN` |
| UT-12-07 | `ManagerDashboardTests` | `ForFirstManagerWithPricesView_IncludesReceivables` | present |
| UT-12-08 | `ManagerDashboardTests` | `CountsByStatus_MatchOrders` | 3 orders seeded → counts correct |
| UT-12-09 | `AuditInterceptorTests` | `UpdatingOrderTitle_WritesOldAndNewValues` | old "Flyers" new "Posters" |
| UT-12-10 | `QuotationPdfTests` | `Pdf_ContainsOrderNumberAndBothDates` | extracted text contains `TZ-2026-00001`, `ኅዳር 19, 2019`, `28 Nov 2026` (FakeTime) |
| UT-12-11 | `XlsxExportTests` | `OrdersReport_HeaderRowAndRowCount` | 2 orders → header + 2 rows |

## E2E tests (`e2e/tests/p12-reports.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-12-01 | `manager dashboard shows live counts` | seed 1 pending, 1 overdue, 1 ready-for-delivery; login sm | widgets show 1/1/1; receivables visible | `@P12` |
| E2E-12-02 | `floor dashboard shows only my floor` | printlead dashboard | only floor-2 tickets; no money | `@P12 @floor` |
| E2E-12-03 | `designer dashboard shows queue and revisions` | designer1 | queue count, revision request list | `@P12` |
| E2E-12-04 | `receivables ageing report on screen` | credit orders aged 10 and 45 days (setClock) | buckets 0–30: 1, 31–60: 1 | `@P12` |
| E2E-12-05 | `orders report exports to excel` | sm exports orders xlsx | download named `orders-*.xlsx`, size > 0, opens with ExcelJS check of header | `@P12 @desktop-only` (file download handling) |
| E2E-12-06 | `quotation pdf downloads in Amharic` | fm on order `order-quotation-pdf` lang am | PDF response 200 `application/pdf` | `@P12` |
| E2E-12-07 | `delivery note pdf available after delivery` | delivered order | `delivery-note-pdf` 200 | `@P12` |
| E2E-12-08 | `money reports hidden from floor and designers` | printlead opens Reports | money reports absent; `apiAs(printlead)` `/api/reports/sales-by-client` → 403 | `@P12` |
| E2E-12-09 | `audit log records order edit` | fm edits order title; sm opens audit for order | entry with old/new title and user fm | `@P12 @desktop-only` (dense viewer, SM office use) |
| E2E-12-10 | `link a garment order to a printing order` | fm links two orders | both show each other in `linked-orders` | `@P12` |
| E2E-12-11 | `dashboards and reports fit phones` | mobile + small: sm dashboard and reports page | cards stack; filters in drawer; no horizontal scroll | `@P12` |

**data-testid:** `dash-widget-<name>`, `report-select`, `report-filters`, `report-export-xlsx`, `report-export-pdf`, `order-quotation-pdf`, `delivery-note-pdf`, `audit-table`, `linked-orders`, `link-order`.

## Exit checklist

- [ ] All UT-12, E2E-12 pass on 4 viewports (2 tests desktop-only with stated reason) + full regression
- [ ] QuestPDF licence decision recorded in `docs/decisions/versions.md`

## Open questions

_(none yet)_
