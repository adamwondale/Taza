# P09 – Billing and Payments

**Goal:** invoices, payments by cash, bank transfer and cheque, deposit gates, credit authorization, receivables and refunds, with payment status driving delivery readiness.

**SRS refs:** FR-PAY-01..09, FR-CLI-03 (balances), §4.4, AT-09, AT-10, AT-11, AT-12. **Depends on:** P08. **Out of scope:** overdue reminders' delivery (P11 sends them; the Overdue status itself is computed here), receivables report export (P12).

## Tasks

| ID | Task | Detail |
|---|---|---|
| T09-01 | Invoices | `POST /api/orders/{id}/invoices {type: deposit|final, amount, vatAmount, withholdingAmount, fiscalReceiptNo}`; Deposit any time; Final only from ProductionCompleted onward (`PAYMENT_FINAL_INVOICE_LOCKED`) |
| T09-02 | Payments | `POST /api/orders/{id}/payments {amount, method, reference, bankName?, chequeNo?, receivedAt, attachmentId?}`; Cheque starts `Received`. No PUT/PATCH/DELETE; `POST /api/payments/{id}/reverse {reason}` creates a negative row |
| T09-03 | Cheque lifecycle | `PATCH /api/payments/{id}/cheque-status` Received→Deposited→Cleared or →Bounced; any other change `PAYMENT_CHEQUE_INVALID_STATUS`; bounced alerts Accountant and SM |
| T09-04 | PaymentRules | Pure domain: `Paid = Σ counted payments` (cash, transfer, cleared cheques, minus reversals); status Unpaid/Partial/Paid; CreditAuthorized when credit exists and not paid; Overdue when credit due date passed and balance > 0; RefundDue on cancelled with money received and no decision |
| T09-05 | Deposit policy (real) | `IDepositPolicy`: FullUpfront needs 100%, Deposit needs `DepositPercent` of total, counted payments only |
| T09-06 | Credit | `POST /api/orders/{id}/credit {amount, dueDate, note}` (SM) |
| T09-07 | Ready for delivery | After any payment/credit change, if order is ProductionCompleted and status Paid or CreditAuthorized → system `auto-ready-for-delivery` |
| T09-08 | Cancel money decision | `POST /api/orders/{id}/refund-decision {refund|retain, reason, refundPaymentId?}` (Accountant) |
| T09-09 | Client balances | Client show: total billed, total paid, outstanding |
| T09-10 | Seed | `order-production-completed-unpaid` |
| T09-11 | UI | Billing tab (Accountant, SM, FM read-only): invoices, payments, balance, cheque status actions, reverse; Credit dialog (SM); Receivables page (credit orders, due date, Overdue tag); hidden entirely for other roles |

## Backend unit tests (`[Trait("Phase","P09")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-09-01 | `PaymentRulesTests` | `NoPayments_IsUnpaid` | → Unpaid |
| UT-09-02 | `PaymentRulesTests` | `PartialCash_IsPartial` | total 50,000, cash 20,000 → Partial, balance 30,000 |
| UT-09-03 | `PaymentRulesTests` | `FullBankTransfer_IsPaid` | → Paid, balance 0 |
| UT-09-04 | `PaymentRulesTests` | `ReceivedCheque_NotCounted` | AT-11: cheque 50,000 Received → Unpaid |
| UT-09-05 | `PaymentRulesTests` | `ClearedCheque_Counted` | → Paid |
| UT-09-06 | `PaymentRulesTests` | `BouncedCheque_ReopensBalance` | was Cleared then Bounced → Unpaid |
| UT-09-07 | `PaymentRulesTests` | `Reversal_SubtractsAmount` | 50,000 then reversal −10,000 → Partial 40,000 |
| UT-09-08 | `PaymentRulesTests` | `CreditAuthorized_NotPaid_IsCreditAuthorized` | → CreditAuthorized |
| UT-09-09 | `PaymentRulesTests` | `CreditPastDueWithBalance_IsOverdue` | FakeTime after due date → Overdue |
| UT-09-10 | `PaymentRulesTests` | `CancelledWithMoneyNoDecision_IsRefundDue` | → RefundDue |
| UT-09-11 | `DepositPolicyTests` | `Deposit50_With25000Of50000_Satisfied` | → true |
| UT-09-12 | `DepositPolicyTests` | `Deposit50_With24999_NotSatisfied` | → false |
| UT-09-13 | `DepositPolicyTests` | `FullUpfront_Needs100Percent` | 49,999 of 50,000 → false |
| UT-09-14 | `DepositPolicyTests` | `OnDelivery_AlwaysSatisfied` | → true |
| UT-09-15 | `ChequeStatusTests` | `ClearedToReceived_ReturnsInvalidStatus` | → `PAYMENT_CHEQUE_INVALID_STATUS` |
| UT-09-16 | `InvoiceTests` | `FinalInvoice_BeforeProductionCompleted_ReturnsLocked` | → `PAYMENT_FINAL_INVOICE_LOCKED` |
| UT-09-17 | `InvoiceTests` | `DepositInvoice_AnyStatus_Allowed` | PendingReview → ok |
| UT-09-18 | `ReadyForDeliveryTests` | `ProductionCompleted_PaidInFull_AutoMovesToReadyForDelivery` | → ReadyForDelivery |
| UT-09-19 | `ReadyForDeliveryTests` | `ProductionCompleted_CreditAuthorized_AutoMovesToReadyForDelivery` | AT-10 → ReadyForDelivery |
| UT-09-20 | `ReadyForDeliveryTests` | `ProductionCompleted_Partial_StaysCompleted` | → ProductionCompleted |
| UT-09-21 | `CreditTests` | `AuthorizeCredit_ByAccountant_ReturnsForbidden` | → `AUTH_FORBIDDEN` |

## E2E tests (`e2e/tests/p09-billing.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-09-01 | `AT-09 unpaid deposit blocks mass production` | order Deposit 50%, gate BeforeProduction, SampleApproved, materials Ready, no payment (API); sm authorize | `errors.ORDER_DEPOSIT_NOT_RECEIVED`; accountant records 50% cash; sm authorize → succeeds | `@P09` |
| E2E-09-02 | `deposit before design now works end to end` | order gate BeforeDesign; accountant records deposit; sm start-design | succeeds | `@P09` |
| E2E-09-03 | `full payment makes order ready for delivery` | seed order-production-completed-unpaid (25,000 deposit paid); accountant final invoice; records 25,000 bank transfer ref "FT123" | badge Ready for delivery; balance 0.00 | `@P09` |
| E2E-09-04 | `AT-11 cheque counts only when cleared` | record cheque 25,000 | status stays Production completed, balance 25,000; set Deposited → still; Cleared → Ready for delivery | `@P09` |
| E2E-09-05 | `bounced cheque reopens balance and alerts` | after clearing (before delivery) set Bounced | balance 25,000 again; accountant and sm notified "Cheque bounced" | `@P09` |
| E2E-09-06 | `AT-10 credit allows delivery and lists receivable` | unpaid completed order; sm `action-authorize-credit` due +30 days | badge Ready for delivery; Receivables page lists it; setClock +31 days → Overdue tag | `@P09` |
| E2E-09-07 | `payments cannot be edited, only reversed` | `apiAs(accountant)` PATCH/DELETE `/api/payments/{id}` | 405 or 409 `PAYMENT_IMMUTABLE`; reverse with reason → balance increases | `@P09 @api` |
| E2E-09-08 | `final invoice locked before completion` | order MassProductionActive; accountant creates final invoice | `errors.PAYMENT_FINAL_INVOICE_LOCKED` | `@P09` |
| E2E-09-09 | `AT-12 floor operator never sees money` | printop and designer1 visit order/ticket pages; `apiAs(printop)` GET order, ticket, `/api/orders/{id}/payments` | no ETB amounts rendered; JSON has no money keys; payments endpoint 403 | `@P09 @floor` |
| E2E-09-10 | `cancelled order with deposit needs refund decision` | order with deposit, sm cancels | payment status Refund due; accountant decides Refund with refund payment → status cleared | `@P09` |
| E2E-09-11 | `client page shows balances` | after 09-03: open client | billed 50,000, paid 50,000, outstanding 0 | `@P09` |
| E2E-09-12 | `billing tab usable on phones for accountant` | mobile + small: accountant records payment | form in bottom drawer; no horizontal scroll | `@P09` |

**data-testid:** `tab-billing`, `invoice-create`, `payment-create`, `payment-method`, `payment-amount`, `payment-reference`, `cheque-status`, `payment-reverse`, `order-balance`, `payment-status-badge`, `action-authorize-credit`, `credit-due-date`, `receivables-list`, `refund-decision`, `client-billed`, `client-paid`, `client-outstanding`.

## Exit checklist

- [ ] All UT-09, E2E-09 pass on 4 viewports + full regression
- [ ] Deposit guard from P04/P08 now driven by real payments (re-run E2E-04-08 and E2E-08-02: still pass)

## Open questions

- OI-04 (SRS): First Manager can view but not record payments. Confirm with client.
