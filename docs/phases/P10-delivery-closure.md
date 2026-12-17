# P10 – Delivery and Closure

**Goal:** record deliveries (including partial), close orders, lock closed orders, and make cancellation side effects complete.

**SRS refs:** FR-DLV-01, FR-DLV-02, FR-DLV-04, FR-MAT-10, §4.2 record-delivery/cancel, AT-13. **Depends on:** P09. **Out of scope:** delivery note PDF (P12).

## Tasks

| ID | Task | Detail |
|---|---|---|
| T10-01 | Delivery | `record-delivery {lines: [{orderLineId, qty}], receiverName, receiverPhone, deliveredAt, photoId?, notes}` (FM, SM) from ReadyForDelivery; writes `Delivery` + `DeliveryLine` rows; guard `ORDER_DELIVERY_DETAILS_REQUIRED`; each qty ≤ that line's undelivered qty and only production lines (`VALIDATION_FAILED`) |
| T10-02 | Partial delivery | Order closes (DeliveredAndClosed) when every production line's Σ delivered ≥ its ordered quantity; otherwise stays ReadyForDelivery with per-line progress; SM `close-order {reason}` closes early |
| T10-03 | Delivery guard | Delivery when payment status not Paid/CreditAuthorized → `ORDER_DELIVERY_NOT_ALLOWED` (defence in depth; normally unreachable because of auto-ready rule) |
| T10-04 | Lock | Any write on a DeliveredAndClosed or Cancelled order → `ORDER_LOCKED`, except payments against an open credit balance (FR-DLV-04) |
| T10-05 | Cancellation completeness | Cancel from any non-terminal status: release reservations, pause/close open tickets, set RefundDue if money received; issued stock untouched (lead records returns) |
| T10-06 | UI | Delivery dialog with one quantity field per undelivered production line, pre-filled with the remaining quantity (camera for signed delivery note on mobile), per-line delivery progress, close-early (SM), read-only banner on closed orders |

## Backend unit tests (`[Trait("Phase","P10")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-10-01 | `OrderStateMachineTests` | `RecordDelivery_FullQuantity_ClosesOrder` | qty 1000, deliver 1000 → DeliveredAndClosed |
| UT-10-02 | `OrderStateMachineTests` | `RecordDelivery_Partial_StaysReadyForDelivery` | deliver 600 → ReadyForDelivery, delivered 600 |
| UT-10-03 | `OrderStateMachineTests` | `RecordDelivery_SecondPartialCompletes_Closes` | 600 + 400 → DeliveredAndClosed |
| UT-10-04 | `OrderStateMachineTests` | `RecordDelivery_WithoutReceiver_ReturnsDetailsRequired` | → `ORDER_DELIVERY_DETAILS_REQUIRED` |
| UT-10-05 | `OrderStateMachineTests` | `RecordDelivery_UnpaidNoCredit_ReturnsDeliveryNotAllowed` | forced state → `ORDER_DELIVERY_NOT_ALLOWED` |
| UT-10-06 | `OrderStateMachineTests` | `CloseEarly_BySecondManagerWithReason_Closes` | → DeliveredAndClosed |
| UT-10-07 | `OrderLockTests` | `EditClosedOrder_ReturnsLocked` | PATCH title → `ORDER_LOCKED` |
| UT-10-08 | `OrderLockTests` | `PaymentOnClosedCreditOrder_Allowed` | open credit balance → payment accepted, balance reduced |
| UT-10-09 | `CancellationTests` | `CancelDuringMassProduction_ClosesTicketsAndKeepsIssuedStock` | ticket Closed; no Return movements |
| UT-10-10 | `CancellationTests` | `CancelWithReservations_ReleasesAll` | AT-13 → reserved 0 |
| UT-10-11 | `CancellationTests` | `CancelDelivered_ReturnsInvalidTransition` | → `ORDER_INVALID_TRANSITION` |
| UT-10-12 | `OrderStateMachineTests` | `RecordDelivery_MixedOrder_ClosesOnlyWhenEveryLineDelivered` | Banner 2 + T-shirt 100; deliver Banner 2 → ReadyForDelivery; then T-shirt 100 → DeliveredAndClosed |
| UT-10-13 | `OrderStateMachineTests` | `RecordDelivery_QtyAboveUndelivered_Fails` | line 1000, delivered 600, deliver 500 → `VALIDATION_FAILED` |
| UT-10-14 | `OrderStateMachineTests` | `RecordDelivery_ServiceLine_Fails` | → `VALIDATION_FAILED` |

## E2E tests (`e2e/tests/p10-delivery.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-10-01 | `manager delivers full quantity and order closes` | seed order-ready-for-delivery; fm `action-record-delivery` qty 1000, receiver "Ato Kebede", phone | badge Delivered and closed; read-only banner; no action buttons | `@P10` |
| E2E-10-02 | `partial deliveries close on the last one` | deliver 600 then 400 | after first: progress 600/1000, still Ready for delivery; after second: closed | `@P10` |
| E2E-10-03 | `missing receiver blocks delivery` | submit without receiver | field error | `@P10` |
| E2E-10-04 | `second manager closes early with reason` | after 600 delivered: sm `action-close-order` reason "Client accepted 600" | closed | `@P10` |
| E2E-10-05 | `closed order rejects edits but accepts credit payment` | closed credit order (API); `apiAs(fm)` PATCH order → 409 `ORDER_LOCKED`; accountant records payment | payment accepted; balance reduced | `@P10 @api` |
| E2E-10-06 | `AT-13 cancel releases reservations` | order with 1000 reserved (P06 path); sm cancels | stock available back to 1200; reserved 0 | `@P10` |
| E2E-10-07 | `cancel during production closes floor ticket` | order MassProductionActive; sm cancels | printlead `/floor` no longer lists the ticket as active; issued stock unchanged | `@P10 @floor` |
| E2E-10-08 | `delivery dialog with photo on phone` | mobile + small: fm records delivery with photo capture | bottom drawer, photo input `capture`, no horizontal scroll | `@P10` |
| E2E-10-10 | `mixed order delivers line by line` | mixed order ReadyForDelivery (API); fm delivers Banner 2 only | progress Banner 2/2, T-shirt 0/100, still Ready for delivery; deliver T-shirt 100 → Delivered and closed | `@P10` |

**data-testid:** `action-record-delivery`, `delivery-qty-<lineNo>`, `delivery-receiver`, `delivery-phone`, `delivery-photo`, `delivery-progress`, `action-close-order`, `order-readonly-banner`.

## Exit checklist

- [ ] All UT-10, E2E-10 pass on 4 viewports + full regression
- [ ] Full happy path (create → delivered) runs green as one E2E smoke test `E2E-10-09 full order lifecycle printing @P10` (add it; uses only UI)

## Open questions

_(none yet)_
