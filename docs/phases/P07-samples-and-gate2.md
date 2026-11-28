# P07 – Samples and Client Sample Approval (Gate 2)

**Goal:** design approval automatically opens a sample ticket on the right floor; floor staff work it on their phones; managers present the sample and log the client's decision; the gate blocks mass production until a decision exists.

**SRS refs:** FR-PRD-01..05, FR-PRD-07, FR-APR-02..05, FR-MAT-09, §4.2 sample rows, AT-03, AT-05. **Depends on:** P04, P06. **Out of scope:** mass tickets (P08).

## Tasks

| ID | Task | Detail |
|---|---|---|
| T07-01 | Auto start sample | On `DesignApproved` with SampleRequired → system applies `auto-start-sample` in the same transaction: SampleInProduction + `ProductionTicket(Type=Sample, Floor=2 for Printing / 6 for Garment, TargetQty=1)` |
| T07-02 | Skip sample | `skip-sample` (SM, reason) when SampleRequired=false; order form toggle editable until DesignApproved |
| T07-03 | Tickets API | `GET /api/tickets?floor=mine&status=` (floor roles see own floor only); `POST /api/tickets/{id}/assign {userIds}` (lead); `POST /api/tickets/{id}/status {inProgress|paused(reason)|queued}` |
| T07-04 | Sample ready | `mark-sample-ready` with ≥1 photo; issues Sample-stage Taza materials (quantities as entered at that moment) |
| T07-05 | Present + decision | `mark-sample-presented`; `log-sample-decision` approved / changesRequested(scope sample|design) / rejected(outcome) per state table |
| T07-06 | Ticket redaction | Ticket DTO: order number, client name, specs, approved proof thumbnail, sample photos, quantity, deadline, materials; never money |
| T07-07 | Seed | `order-design-approved-printing`, `order-design-approved-garment` |
| T07-08 | Floor UI | `/floor` page: my-floor queue as cards (one per ticket), ticket detail with big buttons Start / Pause (reason sheet) / Mark sample ready (camera), assign workers (lead) |
| T07-09 | Manager UI | Order page sample panel: photos, present button, decision dialog incl. scope choice |

## Backend unit tests (`[Trait("Phase","P07")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-07-01 | `OrderStateMachineTests` | `DesignApproved_SampleRequired_AutoStartsSampleOnFloor2ForPrinting` | → SampleInProduction, event `SampleTicketCreated(floor 2)` |
| UT-07-02 | `OrderStateMachineTests` | `DesignApproved_Garment_TicketOnFloor6` | → floor 6 |
| UT-07-03 | `OrderStateMachineTests` | `SkipSample_SampleNotRequired_BySecondManager_MovesToSampleApproved` | reason given → SampleApproved, event `SampleWaived` |
| UT-07-04 | `OrderStateMachineTests` | `SkipSample_WhenSampleRequired_ReturnsInvalidTransition` | → `ORDER_INVALID_TRANSITION` |
| UT-07-05 | `OrderStateMachineTests` | `MarkSampleReady_WithoutPhoto_ReturnsPhotoRequired` | → `ORDER_SAMPLE_PHOTO_REQUIRED` |
| UT-07-06 | `OrderStateMachineTests` | `MarkSampleReady_ByPrintLeadOnGarmentOrder_ReturnsForbidden` | floor mismatch → `AUTH_FORBIDDEN` |
| UT-07-07 | `OrderStateMachineTests` | `MarkSampleReady_ByAssignedOperator_Allowed` | printop assigned → SampleReady |
| UT-07-08 | `OrderStateMachineTests` | `MarkSampleReady_ByUnassignedOperator_ReturnsForbidden` | → `AUTH_FORBIDDEN` |
| UT-07-09 | `OrderStateMachineTests` | `SampleDecisionApproved_MovesToSampleApproved` | → SampleApproved |
| UT-07-10 | `OrderStateMachineTests` | `SampleChangesSampleScope_ReturnsToSampleInProductionWithNewTicket` | → SampleInProduction, SampleRevisions 1, new ticket event |
| UT-07-11 | `OrderStateMachineTests` | `SampleChangesDesignScope_ReturnsToDesignAndResetsApproval` | → DesignInProgress, DesignRevisions +1, no approved proof |
| UT-07-12 | `OrderStateMachineTests` | `AuthorizeMassProduction_FromAwaitingSampleApproval_ReturnsInvalidTransition` | AT-03 gate → `ORDER_INVALID_TRANSITION` |
| UT-07-13 | `OrderStateMachineTests` | `StartSampleActions_FromAwaitingDesignApproval_ReturnInvalidTransition` | AT-03: mark-sample-ready on AwaitingDesignApproval → `ORDER_INVALID_TRANSITION` |
| UT-07-14 | `TicketQueryTests` | `FloorRole_SeesOnlyOwnFloorTickets` | printop → only floor 2 |
| UT-07-15 | `TicketStatusTests` | `Pause_WithoutReason_Fails` | → `ORDER_REASON_REQUIRED` |
| UT-07-16 | `TicketDtoMapperTests` | `Map_ContainsNoMoneyFields` | JSON has no money keys |
| UT-07-17 | `SampleMaterialIssueTests` | `MarkSampleReady_IssuesSampleStageTazaLinesOnly` | sample line 10 sheets Taza, production line 1000 → one Issue −10 |

## E2E tests (`e2e/tests/p07-samples.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-07-01 | `AT-05 garment design approval opens a 6th-floor ticket only` | seed order-awaiting-design-approval (Garment); fm approves design | badge Sample in production; garmentlead `/floor` shows ticket; printlead `/floor` empty | `@P07 @floor` |
| E2E-07-02 | `printing sample routed to 2nd floor` | same with Printing | ticket for printlead only | `@P07 @floor` |
| E2E-07-03 | `lead assigns operator who completes sample with photo` | seed order-design-approved-printing; printlead assigns printop; printop Start, then `ticket-mark-ready` with photo | order badge Sample ready; fm notification "Sample ready" listed | `@P07 @floor` |
| E2E-07-04 | `sample ready without photo is blocked` | printop taps mark ready without photo | `errors.ORDER_SAMPLE_PHOTO_REQUIRED` shown | `@P07 @floor` |
| E2E-07-05 | `pause requires reason` | printop `ticket-pause` → choose "Machine breakdown" | ticket status Paused with reason | `@P07 @floor` |
| E2E-07-06 | `manager presents sample and client approves` | order at SampleReady; fm `action-mark-sample-presented` then decision Approved | badge Sample approved | `@P07` |
| E2E-07-07 | `sample changes reopen a sample ticket` | at AwaitingSampleApproval; fm ChangesRequested scope Sample notes "Darker ink" | badge Sample in production; `sample-revisions` 1; new ticket on floor shows notes | `@P07` |
| E2E-07-08 | `design-scope changes return to design` | ChangesRequested scope Design | badge Design in progress; designer1 queue lists it | `@P07` |
| E2E-07-09 | `AT-03 gate blocks mass production` | at AwaitingSampleApproval; `apiAs(sm)` authorize-mass-production | 409 `ORDER_INVALID_TRANSITION`; UI shows no authorize button | `@P07 @api` |
| E2E-07-10 | `second manager skips sample for repeat order` | create order via API with `sampleRequired=false` and take it to DesignApproved via API; sm opens it, `action-skip-sample` with reason "Repeat order" | badge Sample approved; timeline "Sample waived: Repeat order" | `@P07` |
| E2E-07-11 | `floor ticket shows no prices` | printop opens ticket; `apiAs(printop)` GET ticket | no money text in page; JSON has no money keys | `@P07 @floor` |
| E2E-07-12 | `floor screens fit small phones` | small + mobile: queue and ticket detail | one card per row, buttons ≥44px, photo input uses `capture="environment"`, no horizontal scroll | `@P07 @floor` |

**data-testid:** `floor-queue`, `ticket-card`, `ticket-assign`, `ticket-start`, `ticket-pause`, `pause-reason`, `ticket-mark-ready`, `sample-photo-input`, `sample-photos`, `sample-revisions`, `decision-scope`.

## Exit checklist

- [ ] All UT-07, E2E-07 pass on 4 viewports (`@floor` tests mandatory on mobile and small) + full regression

## Open questions

- OI-02 (SRS): confirm the client wants sample skipping for repeat orders. Implemented as SM-only with reason.
