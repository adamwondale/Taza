# P09 – Billing and Payments

**Goal:** invoices, payments by cash, bank transfer and cheque, deposit gates, credit authorization, receivables and refunds, with payment status driving delivery readiness.

**SRS refs:** FR-PAY-01..09, FR-CLI-03 (balances), §4.4, AT-09, AT-10, AT-11, AT-12. **Depends on:** P08. **Out of scope:** overdue reminders' delivery (P11 sends them; the Overdue status itself is computed here), receivables report export (P12).

## Tasks

| ID | Task | Detail |
|---|---|---|
| T09-01 | Invoices | `POST /api/orders/{id}/invoices {type: deposit|final, amount, vatAmount, withholdingAmount, fiscalReceiptNo}`; Deposit any time; Final only from ProductionCompleted onward (`PAYMENT_FINAL_INVOICE_LOCKED`); at most one Final per order (`PAYMENT_FINAL_INVOICE_EXISTS`); Σ invoice amounts ≤ order total (`PAYMENT_INVOICE_TOTAL_EXCEEDED`) |
| T09-02 | Payments | `POST /api/orders/{id}/payments {amount, method, reference, bankName?, chequeNo?, receivedAt, attachmentId?}`; amount ≤ Collectable (`PAYMENT_EXCEEDS_BALANCE`). A cheque payment writes its first `ChequeEvent(Received)`. No PUT/PATCH/DELETE; `POST /api/payments/{id}/reverse {reason}` creates a negative row (reason required: `PAYMENT_REASON_REQUIRED`) |
| T09-03 | Cheque lifecycle | `POST /api/payments/{id}/cheque-events {status, reason?}` appends a `ChequeEvent`; never edited or deleted. Allowed sequence Received→Deposited→Cleared or Deposited→Bounced; anything else `PAYMENT_CHEQUE_INVALID_STATUS`. Bounced requires a reason (`PAYMENT_REASON_REQUIRED`) and alerts Accountant and SM. Current status = latest event |
| T09-04 | PaymentRules | Pure domain: `Paid = Σ counted payments` (cash, transfer, cleared cheques, minus reversals); `Pending = Σ cheques Received or Deposited`; `Balance = Total − Paid`; `Collectable = Balance − Pending` (a pending cheque holds its amount so it cannot be collected twice; a bounce releases it); status Unpaid/Partial/Paid; CreditAuthorized when credit exists and not paid; Overdue when credit due date passed and balance > 0; RefundDue on cancelled with money received and no decision |
| T09-05 | Deposit policy (real) | `IDepositPolicy`: FullUpfront needs 100%, Deposit needs `DepositPercent` of total, counted payments only |
| T09-06 | Credit | `POST /api/orders/{id}/credit {amount, dueDate, note}` (SM). Amount ≤ order Balance (`PAYMENT_CREDIT_EXCEEDS_BALANCE`). Client credit exposure = Σ Balance of the client's other orders that are CreditAuthorized or Overdue (open or closed); if the client has a CreditLimit, exposure + amount ≤ CreditLimit (`PAYMENT_CREDIT_LIMIT_EXCEEDED`). No CreditLimit set = no limit check (see open questions) |
| T09-07 | Ready for delivery | After any payment/credit change or production completion, if order is ProductionCompleted and status Paid or CreditAuthorized → system `auto-ready-for-delivery` |
| T09-08 | Cancel money decision | `POST /api/orders/{id}/refund-decision {refund|retain, reason, refundPaymentId?}` (Accountant) |
| T09-09 | Client balances | Client show: total billed, total paid, outstanding, credit exposure vs credit limit |
| T09-10 | Seed | `order-production-completed-unpaid` |
| T09-11 | UI | Billing tab (Accountant, SM, FM read-only): invoices, payments, balance, pending cheques, cheque history with next-status actions (bounce asks for a reason), reverse; Credit dialog (SM); Receivables page (credit orders, due date, Overdue tag); hidden entirely for other roles |

## Backend unit tests (`[Trait("Phase","P09")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-09-01 | `PaymentRulesTests` | `NoPayments_IsUnpaid` | → Unpaid |
| UT-09-02 | `PaymentRulesTests` | `PartialCash_IsPartial` | total 50,000, cash 20,000 → Partial, balance 30,000 |
| UT-09-03 | `PaymentRulesTests` | `FullBankTransfer_IsPaid` | → Paid, balance 0 |
| UT-09-04 | `PaymentRulesTests` | `ReceivedCheque_NotCounted` | AT-11: cheque 50,000 Received → Unpaid |
| UT-09-05 | `PaymentRulesTests` | `ClearedCheque_Counted` | → Paid |
| UT-09-06 | `PaymentRulesTests` | `BouncedCheque_NeverCounts` | Received, Deposited, Bounced → Unpaid, Pending 0 |
| UT-09-07 | `PaymentRulesTests` | `Reversal_SubtractsAmount` | 50,000 then reversal −10,000 → Partial 40,000 |
| UT-09-08 | `PaymentRulesTests` | `CreditAuthorized_NotPaid_IsCreditAuthorized` | → CreditAuthorized |
| UT-09-09 | `PaymentRulesTests` | `CreditPastDueWithBalance_IsOverdue` | FakeTime after due date → Overdue |
| UT-09-10 | `PaymentRulesTests` | `CancelledWithMoneyNoDecision_IsRefundDue` | → RefundDue |
| UT-09-11 | `DepositPolicyTests` | `Deposit50_With25000Of50000_Satisfied` | → true |
| UT-09-12 | `DepositPolicyTests` | `Deposit50_With24999_NotSatisfied` | → false |
| UT-09-13 | `DepositPolicyTests` | `FullUpfront_Needs100Percent` | 49,999 of 50,000 → false |
| UT-09-14 | `DepositPolicyTests` | `OnDelivery_AlwaysSatisfied` | → true |
| UT-09-15 | `ChequeStatusTests` | `ClearedThenDeposited_ReturnsInvalidStatus` | → `PAYMENT_CHEQUE_INVALID_STATUS` |
| UT-09-16 | `InvoiceTests` | `FinalInvoice_BeforeProductionCompleted_ReturnsLocked` | → `PAYMENT_FINAL_INVOICE_LOCKED` |
| UT-09-17 | `InvoiceTests` | `DepositInvoice_AnyStatus_Allowed` | PendingReview → ok |
| UT-09-18 | `ReadyForDeliveryTests` | `ProductionCompleted_PaidInFull_AutoMovesToReadyForDelivery` | → ReadyForDelivery |
| UT-09-19 | `ReadyForDeliveryTests` | `ProductionCompleted_CreditAuthorized_AutoMovesToReadyForDelivery` | AT-10 → ReadyForDelivery |
| UT-09-20 | `ReadyForDeliveryTests` | `ProductionCompleted_Partial_StaysCompleted` | → ProductionCompleted |
| UT-09-21 | `CreditTests` | `AuthorizeCredit_ByAccountant_ReturnsForbidden` | → `AUTH_FORBIDDEN` |
| UT-09-22 | `PaymentRulesTests` | `PendingCheque_HoldsCollectable` | total 50,000, cheque 30,000 Received → Paid 0, Balance 50,000, Pending 30,000, Collectable 20,000 |
| UT-09-23 | `PaymentTests` | `Payment_AboveCollectable_ReturnsExceedsBalance` | with pending cheque 30,000, cash 25,000 → `PAYMENT_EXCEEDS_BALANCE` |
| UT-09-24 | `PaymentRulesTests` | `BouncedCheque_ReleasesPending` | cheque 30,000 Deposited then Bounced → Pending 0, Collectable 50,000 |
| UT-09-25 | `InvoiceTests` | `Invoices_AboveOrderTotal_ReturnTotalExceeded` | total 50,000; deposit 25,000 then final 30,000 → `PAYMENT_INVOICE_TOTAL_EXCEEDED` |
| UT-09-26 | `InvoiceTests` | `SecondFinalInvoice_ReturnsFinalInvoiceExists` | → `PAYMENT_FINAL_INVOICE_EXISTS` |
| UT-09-27 | `ChequeStatusTests` | `Bounced_WithoutReason_ReturnsReasonRequired` | → `PAYMENT_REASON_REQUIRED` |
| UT-09-28 | `ChequeStatusTests` | `Events_AreAppendOnly_CurrentStatusIsLatest` | Received, Deposited, Cleared → 3 events, status Cleared |
| UT-09-29 | `ReversalTests` | `Reverse_WithoutReason_ReturnsReasonRequired` | → `PAYMENT_REASON_REQUIRED` |
| UT-09-30 | `CreditTests` | `Credit_AboveBalance_ReturnsExceedsBalance` | balance 25,000, credit 30,000 → `PAYMENT_CREDIT_EXCEEDS_BALANCE` |
| UT-09-31 | `CreditTests` | `Credit_OverClientLimit_ReturnsLimitExceeded` | limit 100,000, other credit balances 80,000, new 30,000 → `PAYMENT_CREDIT_LIMIT_EXCEEDED`; new 20,000 → ok |
| UT-09-32 | `CreditTests` | `Credit_ClientWithoutLimit_NotLimitChecked` | CreditLimit null → ok |

## E2E tests (`e2e/tests/p09-billing.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-09-01 | `AT-09 unpaid deposit blocks mass production` | order Deposit 50%, gate BeforeProduction, SampleApproved, materials Ready, no payment (API); sm authorize | `errors.ORDER_DEPOSIT_NOT_RECEIVED`; accountant records 50% cash; sm authorize → succeeds | `@P09` |
| E2E-09-02 | `deposit before design now works end to end` | order gate BeforeDesign; accountant records deposit; sm start-design | succeeds | `@P09` |
| E2E-09-03 | `full payment makes order ready for delivery` | seed order-production-completed-unpaid (25,000 deposit paid); accountant final invoice; records 25,000 bank transfer ref "FT123" | badge Ready for delivery; balance 0.00 | `@P09` |
| E2E-09-04 | `AT-11 cheque counts only when cleared` | record cheque 25,000 | status stays Production completed, balance 25,000, `order-pending-cheques` 25,000; add Deposited → still; add Cleared → Ready for delivery; `cheque-history` lists Received, Deposited, Cleared with user and time | `@P09` |
| E2E-09-05 | `bounced cheque reopens balance and alerts` | cheque Deposited (before clearing): submit Bounced with empty reason → field error; then reason "Insufficient funds" | balance 25,000 again; accountant and sm notified "Cheque bounced" | `@P09` |
| E2E-09-06 | `AT-10 credit allows delivery and lists receivable` | unpaid completed order; sm `action-authorize-credit` due +30 days | badge Ready for delivery; Receivables page lists it; setClock +31 days → Overdue tag | `@P09` |
| E2E-09-07 | `payments cannot be edited, only reversed` | `apiAs(accountant)` PATCH/DELETE `/api/payments/{id}` | 405 or 409 `PAYMENT_IMMUTABLE`; reverse with reason → balance increases | `@P09 @api` |
| E2E-09-08 | `final invoice locked before completion` | order MassProductionActive; accountant creates final invoice | `errors.PAYMENT_FINAL_INVOICE_LOCKED` | `@P09` |
| E2E-09-09 | `AT-12 floor operator never sees money` | printop and designer1 visit order/ticket pages; `apiAs(printop)` GET order, ticket, `/api/orders/{id}/payments` | no ETB amounts rendered; JSON has no money keys; payments endpoint 403 | `@P09 @floor` |
| E2E-09-10 | `cancelled order with deposit needs refund decision` | order with deposit, sm cancels | payment status Refund due; accountant decides Refund with refund payment → status cleared | `@P09` |
| E2E-09-11 | `client page shows balances` | after 09-03: open client | billed 50,000, paid 50,000, outstanding 0 | `@P09` |
| E2E-09-12 | `billing tab usable on phones for accountant` | mobile + small: accountant records payment | form in bottom drawer; no horizontal scroll | `@P09` |
| E2E-09-13 | `pending cheque blocks double collection` | completed order balance 25,000; accountant records cheque 25,000; then cash 25,000 | `errors.PAYMENT_EXCEEDS_BALANCE`; `order-pending-cheques` 25,000 | `@P09` |
| E2E-09-14 | `credit over client limit is refused` | client CreditLimit 30,000 (API); unpaid completed order balance 50,000; sm credit 40,000 | `errors.PAYMENT_CREDIT_LIMIT_EXCEEDED`; credit 25,000 → succeeds; client page `client-credit-exposure` 25,000 / 30,000 | `@P09` |
| E2E-09-15 | `invoices cannot exceed order total or repeat final` | `apiAs(accountant)`: final invoice twice; invoice above remaining total | 409 `PAYMENT_FINAL_INVOICE_EXISTS`; 409 `PAYMENT_INVOICE_TOTAL_EXCEEDED` | `@P09 @api` |

**data-testid:** `tab-billing`, `invoice-create`, `payment-create`, `payment-method`, `payment-amount`, `payment-reference`, `cheque-status`, `cheque-history`, `cheque-bounce-reason`, `order-pending-cheques`, `client-credit-exposure`, `payment-reverse`, `order-balance`, `payment-status-badge`, `action-authorize-credit`, `credit-due-date`, `receivables-list`, `refund-decision`, `client-billed`, `client-paid`, `client-outstanding`.

## Exit checklist

- [x] All UT-09, E2E-09 pass on 4 viewports + full regression
- [x] Deposit guard from P04/P08 now driven by real payments (re-run E2E-04-08 and E2E-08-02: still pass)

## Open questions

- OI-04 (SRS): First Manager can view but not record payments. Confirm with client.
- OI-05 (new): a client with no credit limit set — no limit check (current plan), or credit not allowed until a limit is set? Confirm with client.
