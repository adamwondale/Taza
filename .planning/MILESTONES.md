# Milestones

## v1.0 MVP (Shipped: 2026-12-24)

**Phases completed:** 15 phases, 40 plans, 43 tasks

**Key accomplishments:**
- Pure `Taza.Domain.Orders` aggregate (`Order`, `OrderLine`, `OrderStatusHistory`, `OrderSpecifications`, `OrderEnums`), `MidpointRounding.AwayFromZero` quotation math, `IsOverdue`, and P03-scoped `OrderStateMachine` runtime `Apply` / `Actions` engine verified by 19 TDD unit tests
- End-to-end P03 backend vertical slice: `OrderValidators`, `TZ-YYYY-NNNNN` `OrderNumberGenerator` + PostgreSQL sequence, `[property: PriceField]` `OrderDtos`, EF Core `P03_OrdersIntake` migration with `jsonb` `ValueComparer`s, `ConcurrencyConflictException` translation, `OrderHandlers`, `OrdersEndpoints`, and `"order-pending-printing"` seed
- Bilingual Amharic/English order intake, 4-viewport list & Kanban board, dual Ethiopian/Gregorian date picker, state-machine action controls, and 14-spec Playwright verification (`E2E-03-01`..`14`) passing full `P00`–`P03` regression
- Pure `Taza.Domain` Gate 1 entities (`StoredFile`, `Proof`, `ApprovalLog`, `IDepositPolicy`/`DefaultDepositPolicy`), `Order` proof/self-assign methods, and `OrderStateMachine` design lifecycle transitions (`start-design`, `upload-proof`, `mark-proof-shared`, `log-design-decision`) verified by 21 TDD domain unit tests
- Private `AWSSDK.S3` MinIO storage, `SkiaSharp` 400 px PNG thumbnailing (with PDF icon fallback), `FileValidator`, `DesignQueue` + Gate 1 handlers/endpoints, `P04_DesignAndGate1` EF Core migration, `ORDER_NOT_ASSIGNED -> 403`, 250 MB upload limits, and `order-awaiting-design-approval` seed verified across 123 backend tests
- Responsive Design Queue (`/design-queue`), authenticated MinIO `ProofUploadPanel`/`ProofGallery`, Gate 1 `AllowedActions` dialogs, `OrderShowPage` design/timeline integration, real `OrderForm` file attachments, and 4-viewport `E2E-04-01..12` + full `P00`–`P04` regression gate (`182/182` E2E, `123/123` backend tests, `4/4` Vitest) passing
- Pure domain layer for P06 materials and stock allocation with MaterialRequirement, ClientMaterialReceipt, exact SRS §4.3 MaterialStatusCalculator, and Order material edit-lock guard.
- Application, Infrastructure, and API layers for P06 material requirements, row-locked atomic reservations, SM/FM shortage alerts, StockIn oldest-deadline-first auto-allocation, and cancel release.
- Responsive Materials tab on Order Show page with editable lines, status chip, progress bars, client receipt modal, read-only First Manager mode, regenerated OpenAPI types, and full 4-viewport E2E + concurrency verification.
- Implemented pure domain entities, terminal ticket guards, and `OrderStateMachine` rules for `authorize-mass-production` and `report-production-complete` using strict TDD (21/21 P08 domain tests passing, 117/117 total domain tests passing, 0 warnings/errors, clean format).
- Implemented the full backend vertical slice for P08 mass production using strict TDD: atomic `AuthorizeMassProductionHandler` (replacing P07 stub with rollback on issue failure), `IOrderRepository.LockByIdAsync` (`SELECT ... FOR UPDATE`), output logging & concurrent-safe completion handlers, `extraIssued[]`/`returned[]` adjustments, usage reporting, SM/FM/Accountant notifications, `P08_MassProduction` migration, seed scenarios, FK-safe truncation, and 6 Minimal API endpoints (27/27 P08 tests passing, 210/210 total backend tests passing, 0 warnings/errors, clean format).
- Implemented the complete P08 mass production frontend UI (API types, `en`/`am` parity, `ready-to-authorize` widget, `authorize-preview` Modal, floor numeric/per-size output entry, `ticket-progress`, `ticket-complete` Modal with extra/return/override, responsive `usage-panel`, all 13 `data-testid`s) and verified all 10 E2E tests (`E2E-08-01..10`) pass across all 4 viewports (37/37 green) against the rebuilt `docker-compose.test.yml` stack.

---
