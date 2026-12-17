# P08 – Mass Production

**Goal:** the Second Manager authorizes mass production only when materials are ready (and the deposit, if required before production, is received); reserved Taza stock is deducted; floors log output; completion alerts the supervisor; actual usage and returns are recorded.

**SRS refs:** FR-PRD-06, FR-PRD-08..10, FR-MAT-07, FR-MAT-08, §4.2 authorize/complete rows, AT-06, AT-07, AT-08. **Depends on:** P06, P07. **Out of scope:** the deposit fact becomes real in P09 (until then an order with Deposit + BeforeProduction is correctly blocked).

## Tasks

| ID | Task | Detail |
|---|---|---|
| T08-01 | Authorize | `authorize-mass-production` (SM): guards MaterialStatus ∈ {Ready, External} and deposit gate; in one transaction convert every Production-stage reservation into Issue movements and create one `ProductionTicket(Type=Mass, OrderLineId, TargetQty=line quantity)` per production line on that line's floor |
| T08-02 | Preview | `GET /api/orders/{id}/authorization-preview` → stock that will be deducted per line + guard results (for the confirm dialog) |
| T08-03 | Output logging | `POST /api/tickets/{id}/outputs {date, goodQty, wasteQty, size?, notes}`; cumulative progress per ticket; per-size progress for Garment lines with a breakdown |
| T08-04 | Complete | `report-production-complete {ticketId}` (lead of the ticket's floor, SM): ticket good ≥ target, else SM-only override with reason; the order moves to ProductionCompleted when every mass ticket is complete; records `extraIssued[]` and `returned[]` material entries (Issue / Return movements) |
| T08-05 | Planned vs actual | `GET /api/orders/{id}/materials/usage` → planned, issued, returned, net used per line |
| T08-06 | Completion alert | Event `ProductionCompleted` → notifications for SM, FM, Accountant |
| T08-07 | Seed | `order-sample-approved-ready`, `order-sample-approved-mixed` |
| T08-08 | UI | "Ready to authorize" list (SM dashboard placeholder widget); authorize confirm dialog with stock preview; floor output entry (numeric keypad, per-size grid on Garment); progress bar; complete dialog with extra used / returned lines |

## Backend unit tests (`[Trait("Phase","P08")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-08-01 | `OrderStateMachineTests` | `Authorize_MaterialsReady_MovesToMassProductionActive` | SampleApproved, Ready → MassProductionActive, event `MassProductionAuthorized` |
| UT-08-02 | `OrderStateMachineTests` | `Authorize_MaterialsShortage_ReturnsMaterialsNotReady` | → `ORDER_MATERIALS_NOT_READY` |
| UT-08-03 | `OrderStateMachineTests` | `Authorize_MaterialsNotDefined_ReturnsMaterialsNotReady` | → same |
| UT-08-04 | `OrderStateMachineTests` | `Authorize_External_Allowed` | → MassProductionActive |
| UT-08-05 | `OrderStateMachineTests` | `Authorize_DepositBeforeProductionNotPaid_ReturnsDepositNotReceived` | terms Deposit, gate BeforeProduction, policy false → `ORDER_DEPOSIT_NOT_RECEIVED` |
| UT-08-06 | `OrderStateMachineTests` | `Authorize_ByFirstManager_ReturnsForbidden` | → `AUTH_FORBIDDEN` |
| UT-08-07 | `MassProductionIssueTests` | `Authorize_ConvertsReservationsToIssue` | AT-06: OnHand 1200, Reserved 1000 → after: OnHand 200, Reserved 0, one Issue −1000 linked to order |
| UT-08-08 | `MassProductionIssueTests` | `Authorize_ClientMaterialOrder_PostsNoMovements` | AT-07 → zero movements |
| UT-08-09 | `ProductionOutputTests` | `Outputs_AccumulateGoodQuantity` | 300 + 200 → progress 500 |
| UT-08-10 | `ProductionOutputTests` | `Output_NegativeQuantity_Fails` | → `VALIDATION_FAILED` |
| UT-08-11 | `ProductionOutputTests` | `GarmentOutput_PerSizeProgress` | sizes S40 M60; outputs S40, M30 → S complete, M 30/60 |
| UT-08-12 | `OrderStateMachineTests` | `Complete_GoodReachesTarget_ByLead_MovesToProductionCompleted` | AT-08: 500/500 → ProductionCompleted |
| UT-08-13 | `OrderStateMachineTests` | `Complete_BelowTarget_ByLead_ReturnsTargetNotReached` | 480/500 → `ORDER_TARGET_NOT_REACHED` |
| UT-08-14 | `OrderStateMachineTests` | `Complete_BelowTarget_BySecondManagerWithReason_Allowed` | → ProductionCompleted, history note contains reason |
| UT-08-15 | `CompletionMaterialTests` | `Complete_WithExtraAndReturn_PostsIssueAndReturn` | extra 20, returned 50 → Issue −20, Return +50 |
| UT-08-16 | `CompletionMaterialTests` | `Usage_NetUsedIsIssuedMinusReturned` | issued 1020, returned 50 → net 970 |
| UT-08-17 | `CompletionNotificationTests` | `Complete_NotifiesSecondManagerFirstManagerAccountant` | fake notifier received 3 recipients by role |
| UT-08-19 | `OrderStateMachineTests` | `Authorize_MixedOrder_CreatesMassTicketPerLine` | Print 2 pcs + Garment 100 pcs → floor 2 ticket target 2, floor 6 ticket target 100 |
| UT-08-20 | `OrderStateMachineTests` | `CompleteFirstOfTwoTickets_OrderStaysMassProductionActive` | → order MassProductionActive, ticket Completed |
| UT-08-21 | `OrderStateMachineTests` | `CompleteLastTicket_MovesOrderToProductionCompleted` | → ProductionCompleted, one `ProductionCompleted` event |
| UT-08-22 | `OrderStateMachineTests` | `Actions_MaterialsShortage_ReportsAuthorizeBlocked` | sm, Shortage → blocked contains `{authorize-mass-production, ORDER_MATERIALS_NOT_READY}` |

## E2E tests (`e2e/tests/p08-mass-production.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-08-01 | `AT-06 authorization deducts reserved stock` | seed order-sample-approved-ready; sm `action-authorize-mass-production`; dialog shows "PAPER-A4-80 −1000"; confirm | badge Mass production active; stock on hand 200, reserved 0; movement Issue −1000 with order number | `@P08` |
| E2E-08-02 | `shortage blocks authorization with message` | order SampleApproved with Shortage (seed + API) | `action-authorize-mass-production` disabled with `action-blocked-reason` = `errors.ORDER_MATERIALS_NOT_READY`; API returns 409 same code; status unchanged | `@P08` |
| E2E-08-03 | `AT-07 client material order leaves stock untouched` | Garment order External at SampleApproved (API); sm authorizes | badge Mass production active; all stock balances unchanged | `@P08` |
| E2E-08-04 | `AT-08 floor logs output and completes` | after 08-01 (qty 1000): printop logs 600 then 400 good; printlead `ticket-complete` | progress 1000/1000; badge Production completed; sm, fm, accountant each have "Production completed" notification | `@P08 @floor` |
| E2E-08-05 | `completion below target needs supervisor override` | log 980; printlead completes | `errors.ORDER_TARGET_NOT_REACHED`; sm completes with reason "20 spoiled, client agreed" → completed | `@P08 @floor` |
| E2E-08-06 | `extra usage and returns update stock and usage report` | complete with extra 20, return 50 | stock on hand 200 − 20 + 50 = 230; usage panel planned 1000, issued 1020, returned 50, net 970 | `@P08` |
| E2E-08-07 | `garment output tracked per size` | Garment order sizes S40 M60 authorized (API); garmentop logs S40, M60 | per-size grid complete; complete allowed | `@P08 @floor` |
| E2E-08-08 | `first manager cannot authorize` | `apiAs(fm)` authorize | 403 | `@P08 @api` |
| E2E-08-09 | `output entry usable on small phones` | small: printop output form | numeric keypad (`inputmode=numeric`), submit ≥44px, no horizontal scroll | `@P08 @floor` |
| E2E-08-10 | `mixed order completes only when both floors finish` | seed order-sample-approved-mixed; sm authorizes; printlead completes Banner ticket | badge still Mass production active; garmentlead completes T-shirt ticket → Production completed | `@P08 @floor` |

**data-testid:** `ready-to-authorize`, `authorize-preview`, `authorize-confirm`, `output-good`, `output-waste`, `output-size-<size>`, `output-submit`, `ticket-progress`, `ticket-complete`, `complete-extra`, `complete-return`, `override-reason`, `usage-panel`.

## Exit checklist

- [ ] All UT-08, E2E-08 pass on 4 viewports + full regression
- [ ] Authorization is atomic (forced failure in issue rolls back status — covered by UT using a failing fake unit of work: add `UT-08-18 Authorize_IssueFails_StatusUnchanged`)
- [ ] Ticket-level order completion is atomic: two leads completing the last two tickets at the same time produce exactly one `ProductionCompleted` (order row locked with `SELECT … FOR UPDATE`)

## Open questions

_(none yet)_
