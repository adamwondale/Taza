# P03 – Order Intake and State Machine Core

**Goal:** managers create orders with specifications, one or more order lines (print, garment or service) and payment terms; orders appear in a list and a board; the state machine engine exists with create, hold, resume and cancel.

**SRS refs:** FR-ORD-01..07, FR-ORD-09, §4.1, §4.2 (create/hold/resume/cancel rows), §4.4 fields. **Depends on:** P02. **Out of scope:** start-design and later transitions (P04+), quotation PDF (P12), linked orders (FR-ORD-08, P12).

## Tasks

| ID | Task | Detail |
|---|---|---|
| T03-01 | Order aggregate | Entity + enums per [02-backend-guide §2](../02-backend-guide.md#2-domain-model). Category derived from the lines (Printing, Garment or Mixed). Defaults: Status PendingReview, MaterialStatus NotDefined, PaymentStatus Unpaid, SampleRequired true, DepositPercent 50, DepositGate BeforeProduction |
| T03-02 | State machine engine | `OrderStateMachine` table + `order.Apply(action, ctx)` + `Actions(order, user)` returning `allowedActions` and `blockedActions` (`{action, code}` for state-guard failures, see [backend guide §5](../02-backend-guide.md#5-order-state-machine)). Rows in this phase: hold, resume, cancel. Unknown pair → `ORDER_INVALID_TRANSITION` |
| T03-03 | Order number | `IOrderNumberGenerator` → `TZ-{yyyy}-{00001}` per Gregorian year, from a PostgreSQL sequence per year |
| T03-04 | Order lines | Each line: Kind (Print/Garment/Service), Description, Quantity, Unit, UnitPrice, LineNo. Garment lines carry a SizeBreakdown that must sum to the line quantity. At least one Print or Garment line (`VALIDATION_FAILED`). LineTotal = Quantity × UnitPrice (2 dp, banker's rounding off: `MidpointRounding.AwayFromZero`); Subtotal = Σ LineTotal; Total = Subtotal − Discount; Discount ≤ Subtotal |
| T03-05 | Orders API | `POST /api/orders`, `GET /api/orders` (filters: status, category, clientId, overdue, q), `GET /api/orders/{id}` (includes lines, allowedActions, blockedActions, history), `PATCH /api/orders/{id}` (only in PendingReview), `POST /api/orders/{id}/actions/hold|resume|cancel`, `POST /api/orders/{id}/duplicate` |
| T03-06 | Price redaction | Order DTO omits `lines[].unitPrice`, `lines[].lineTotal`, `subtotal`, `discount`, `totalAmount` for roles without `prices.view` |
| T03-07 | Overdue flag | `isOverdue = deadline < today (TimeProvider) && status not in {DeliveredAndClosed, Cancelled}` |
| T03-08 | Seed scenario | `order-pending-printing` |
| T03-09 | UI: create | Orders → create form: client (search select), title, description, deadline (dual-date picker), priority, sample required, order lines editor (kind, description, quantity, unit, unit price; size breakdown grid on Garment lines; add/remove line), category shown read-only from the lines, discount, payment terms, deposit %, deposit gate, attachments (stub upload, real in P04). Single column on < md |
| T03-10 | UI: list + board | `ResponsiveList` with status/category/overdue filters; Board view (`orders-board`) grouped by status, horizontally scrollable *inside* its container on ≥ md, and as a status `Segmented` filter + cards on < md |
| T03-11 | UI: show | Order header (number, client, `StatusBadge`, deadline `DualDate`, overdue tag), specs, lines with totals (`Money`), timeline (history), `AllowedActions` buttons with reason dialog for hold/cancel; `blockedActions` rendered as disabled buttons with the reason underneath (`action-blocked-reason`) |

## Backend unit tests (`[Trait("Phase","P03")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-03-01 | `OrderTests` | `Create_ValidInput_StartsPendingReviewWithDefaults` | Then Status PendingReview, MaterialStatus NotDefined, PaymentStatus Unpaid, SampleRequired true, DepositGate BeforeProduction, DepositPercent 50 |
| UT-03-02 | `OrderTests` | `Create_WritesInitialHistoryRow` | Then one history row (null → PendingReview, action `create`) |
| UT-03-03 | `QuotationTests` | `LineTotal_IsQuantityTimesUnitPrice` | qty 1000 × 12.50 → 12,500.00 |
| UT-03-04 | `QuotationTests` | `LineTotal_RoundsHalfAwayFromZero` | qty 3 × 0.005 → 0.02 |
| UT-03-05 | `QuotationTests` | `Total_IsSubtotalMinusDiscount` | lines 12,500 + 2,500, discount 1,000 → 14,000 |
| UT-03-06 | `QuotationTests` | `Discount_GreaterThanSubtotal_Fails` | → `VALIDATION_FAILED` |
| UT-03-07 | `CreateOrderValidatorTests` | `Deadline_InPast_Fails` | FakeTime 2026-11-28; deadline 2026-11-27 → fails |
| UT-03-08 | `CreateOrderValidatorTests` | `LineQuantity_Zero_Fails` | → fails |
| UT-03-09 | `CreateOrderValidatorTests` | `DepositPercent_Outside1To100_FailsWhenTermsDeposit` | terms Deposit, 0 → fails; 101 → fails |
| UT-03-10 | `CreateOrderValidatorTests` | `GarmentLineSizeBreakdown_MustSumToLineQuantity` | Garment line qty 100, sizes S40/M40/L10 → fails |
| UT-03-11 | `OrderStateMachineTests` | `Hold_FromPendingReview_StoresPreviousStatus` | Then Status OnHold, PreviousStatus PendingReview |
| UT-03-12 | `OrderStateMachineTests` | `Hold_WithoutReason_ReturnsReasonRequired` | → `ORDER_REASON_REQUIRED` |
| UT-03-13 | `OrderStateMachineTests` | `Resume_FromOnHold_ReturnsToPreviousStatus` | Then Status PendingReview, PreviousStatus null |
| UT-03-14 | `OrderStateMachineTests` | `Resume_WhenNotOnHold_ReturnsInvalidTransition` | → `ORDER_INVALID_TRANSITION` |
| UT-03-15 | `OrderStateMachineTests` | `Cancel_BySecondManager_MovesToCancelled` | with reason → Cancelled |
| UT-03-16 | `OrderStateMachineTests` | `Cancel_ByFirstManager_ReturnsForbidden` | → `AUTH_FORBIDDEN` |
| UT-03-17 | `OrderStateMachineTests` | `AnyAction_OnCancelledOrder_ReturnsInvalidTransition` | hold/resume/cancel on Cancelled → `ORDER_INVALID_TRANSITION` |
| UT-03-18 | `OrderStateMachineTests` | `AllowedActions_ForFirstManagerOnPendingReview_IsHoldOnly` | Then exactly [`hold`] |
| UT-03-19 | `OrderStateMachineTests` | `AllowedActions_ForPrintOperator_IsEmpty` | Then [] |
| UT-03-20 | `OrderNumberGeneratorTests` | `Next_FormatsYearAndFiveDigitSequence` | fake sequence 7, year 2026 → `TZ-2026-00007` |
| UT-03-21 | `OrderDtoMapperTests` | `Map_ForDesigner_OmitsAllMoneyFields` | serialized JSON contains none of `unitPrice`, `lineTotal`, `subtotal`, `discount`, `totalAmount` |
| UT-03-22 | `OrderDtoMapperTests` | `Map_ForAccountant_IncludesMoneyFields` | all present |
| UT-03-23 | `OverdueTests` | `IsOverdue_DeadlinePassedAndOpen_True` | deadline 2026-11-27, today 2026-11-28, PendingReview → true |
| UT-03-24 | `OverdueTests` | `IsOverdue_Cancelled_False` | → false |
| UT-03-25 | `OrderTests` | `Category_DerivedFromLines` | Print only → Printing; Garment only → Garment; Print + Garment (+ Service) → Mixed |
| UT-03-26 | `CreateOrderValidatorTests` | `ServiceLinesOnly_Fails` | one Service line "Design fee" → `VALIDATION_FAILED` |
| UT-03-27 | `OrderStateMachineTests` | `Actions_ReturnsAllowedAndBlockedLists` | fm on PendingReview → allowed [`hold`], blocked [] (hold/resume/cancel have input guards only) |

## E2E tests (`e2e/tests/p03-orders.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-03-01 | `manager creates a printing order with quotation` | seed client-basic; fm → `orders-create`; client, title "Flyers", deadline +7 days, Print line "A4 flyer" 1000 sheet × 12.50, terms OnDelivery; `order-save` | show page: number matches `TZ-\d{4}-\d{5}`; `order-category` = Printing; `order-status-badge` = Pending review; `order-total` = 12,500.00 ETB | `@P03` |
| E2E-03-02 | `garment line requires size breakdown summing to its quantity` | fm creates order with Garment line qty 100, sizes S40 M40 L10 | error on sizes; fix L20 → saves | `@P03` |
| E2E-03-03 | `order list filters by category and status` | seed 2 orders (printing, garment) via API; filter Garment | 1 result | `@P03` |
| E2E-03-04 | `overdue orders are highlighted` | setClock now; create order deadline +1 day via API; setClock +3 days; open list | row/card has `order-overdue-tag` | `@P03` |
| E2E-03-05 | `board view groups orders by status` | seed 1 order; open `orders-board` | card in column/segment "Pending review"; small: segmented filter shown, no horizontal page scroll | `@P03` |
| E2E-03-06 | `manager puts order on hold and resumes` | seed order-pending-printing; fm opens it; `action-hold` → reason "Client travelling" → confirm; then `action-resume` | badge On hold then Pending review; timeline has both entries with reason | `@P03` |
| E2E-03-07 | `hold without reason is blocked` | open hold dialog, submit empty | field error; status unchanged | `@P03` |
| E2E-03-08 | `first manager has no cancel button; second manager cancels` | fm opens order: `action-cancel` absent. sm opens: cancel with reason | badge Cancelled; no action buttons remain | `@P03` |
| E2E-03-09 | `api rejects resume on non-held order` | `apiAs(fm)` POST resume on PendingReview order | 409 `ORDER_INVALID_TRANSITION` | `@P03 @api` |
| E2E-03-10 | `designer sees order without prices` | seed order; `apiAs(designer1)` GET order | JSON has no `totalAmount`, no `unitPrice` keys; and in UI as designer `order-total` absent | `@P03` |
| E2E-03-11 | `re-order duplicates specifications` | seed order; fm `order-duplicate` | new order number; same title/lines; status Pending review | `@P03` |
| E2E-03-12 | `order form is single column and save bar sticky on small screens` | small project; open create | `mobile-action-bar` visible with `order-save` ≥44px; no horizontal scroll | `@P03 @floor` |
| E2E-03-13 | `mixed order with print, garment and service lines` | fm creates order: Print "Banner" 2 pcs × 1,500; Garment "T-shirt" 100 pcs × 350 (S50 M50); Service "Design fee" 1 × 2,000 | `order-category` = Mixed; three lines shown; `order-total` = 40,000.00 ETB; filter Mixed lists it | `@P03` |
| E2E-03-14 | `order lines editor works on small phones` | small: add a Garment line with sizes | lines stack as cards, size grid wraps, no horizontal scroll | `@P03 @floor` |

**data-testid:** `orders-create`, `order-save`, `order-status-badge`, `order-total`, `order-overdue-tag`, `orders-board`, `order-card`, `action-<action>`, `reason-input`, `reason-confirm`, `order-timeline`, `order-duplicate`, `mobile-action-bar`, `order-category`, `order-line-add`, `order-line-kind`, `order-line-sizes`, `action-blocked-reason`.

## Exit checklist

- [ ] All UT-03, E2E-03 pass on 4 viewports + full regression
- [ ] Error codes used here are listed in backend guide §7

## Open questions

_(none yet)_
