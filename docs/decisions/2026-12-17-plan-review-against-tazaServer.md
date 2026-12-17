# Plan changes from reviewing the TazaPrintingWorks/tazaServer prototype

**Date:** 2026-12-17
**Status:** Accepted

## Context

A separate prototype of the same system exists in `TazaPrintingWorks/tazaServer` (Node.js, Express, Prisma, MySQL) and `TazaPrintingWorks/tazaClient` (React). We kept our stack and phase plan, and reviewed the prototype's order workflow and billing model for rules our plan was missing. None of the affected phases (P03–P10) had been built, so the changes are documentation only.

## Decisions

1. **Mixed orders.** An order has one or more lines of kind `Print`, `Garment` or `Service`. Category is derived (Printing, Garment or Mixed). Each Print or Garment line gets its own sample and mass ticket on its floor, and is delivered separately through `DeliveryLine` rows. The order moves to SampleReady, ProductionCompleted and DeliveredAndClosed only when every production line has. Affects P03, P07, P08, P10.
2. **Blocked actions with reasons.** The order DTO returns `blockedActions: {action, code}[]` next to `allowedActions`, for actions the user's role may perform but a state guard blocks. The UI shows them disabled with the translated reason. Affects P03, P04, P08.
3. **Client credit limit.** Credit authorization must not exceed the order balance, and the client's credit exposure across credit orders must stay within the client's credit limit. Affects P09.
4. **Overpayment guards.** New codes `PAYMENT_EXCEEDS_BALANCE`, `PAYMENT_INVOICE_TOTAL_EXCEEDED`, `PAYMENT_FINAL_INVOICE_EXISTS`. Affects P09.
5. **Pending cheques hold their amount.** `Collectable = Balance − Pending`, so the same balance cannot be collected twice while a cheque is in transit. Affects P09.
6. **Cheque history.** Cheque status changes are append-only `ChequeEvent` rows; a bounce requires a reason (`PAYMENT_REASON_REQUIRED`). Bounce is allowed only from Deposited. Affects P09.
7. **Assigned designer only.** Only the assigned designer, or the Second Manager on their behalf, can upload proofs (`ORDER_NOT_ASSIGNED`). Affects P04.

## Rejected from the prototype

- `Quoted` and `DepositPending` as order statuses. Payment stays a separate status.
- Issuing the final invoice to complete production. The floor lead reports completion.
- A deposit defined by the deposit invoice amount instead of the order's deposit percentage.
- Credit that expires instead of becoming Overdue.

## Open question

- OI-05: should a client with no credit limit be allowed credit (current plan: yes, no limit check) or be cash-only until a limit is set?

The SRS (v0.1, local .docx) has not been updated for these changes yet.
