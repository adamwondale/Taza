# P04 – Design and Client Design Approval (Gate 1)

**Goal:** the Second Manager routes an order to a designer; designers upload proof versions; managers log sharing and the client's decision; the gate blocks progress until a decision exists.

**SRS refs:** FR-DES-01..06, FR-APR-01..05, §4.2 rows start-design → log-design-decision. **Depends on:** P03. **Out of scope:** the automatic sample start after approval is implemented here only as "status becomes DesignApproved"; sample tickets come in P07. Reminder after 3 days (FR-APR-06) is P11.

## Tasks

| ID | Task | Detail |
|---|---|---|
| T04-01 | File store | `IFileStore` with MinIO implementation; `POST /api/files` (multipart) → `{id, name, mime, size}`; limits: JPG/PNG/PDF ≤ 50 MB, AI/PSD/CDR ≤ 200 MB, others rejected (`VALIDATION_FAILED`); `GET /api/files/{id}` authorized by owning record |
| T04-02 | Thumbnails | Image proofs get a 400 px thumbnail; PDFs get first-page thumbnail (or a PDF icon if rendering is unavailable, noted in versions.md) |
| T04-03 | Transitions | Add rows: `start-design`, `upload-proof`, `mark-proof-shared`, `log-design-decision` (approved / changesRequested / rejected+outcome). `upload-proof` only by the assigned designer (`ORDER_NOT_ASSIGNED` otherwise; an unassigned order must be self-assigned first) or SM on the designer's behalf |
| T04-04 | Deposit gate fact | `IDepositPolicy.IsSatisfied(order)`: true when terms are OnDelivery or Credit, or DepositGate ≠ BeforeDesign for start-design; otherwise compares cleared payments (none exist until P09, so false). A failing deposit guard puts `{start-design, ORDER_DEPOSIT_NOT_RECEIVED}` in `blockedActions` |
| T04-05 | Proofs | `Proof` versioning (v1, v2…); approved version flagged and undeletable; `ApprovalLog` rows for share and decision |
| T04-06 | Design queue API | `GET /api/design-queue?assignee=me|unassigned|all` sorted by deadline; `POST /api/orders/{id}/self-assign` (Designer, only if unassigned) |
| T04-07 | Seed scenario | `order-awaiting-design-approval` |
| T04-08 | UI | Design queue page; proof upload (drag-drop on desktop, camera/file picker on mobile); proof gallery with versions; "Share" panel with download button and channel select; decision dialog (decision, client contact, notes, evidence upload, outcome for rejected) |

## Backend unit tests (`[Trait("Phase","P04")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-04-01 | `OrderStateMachineTests` | `StartDesign_FromPendingReview_BySecondManager_MovesToDesignInProgress` | designerId set; Then DesignInProgress, AssignedDesignerId set |
| UT-04-02 | `OrderStateMachineTests` | `StartDesign_ByFirstManager_ReturnsForbidden` | → `AUTH_FORBIDDEN` |
| UT-04-03 | `OrderStateMachineTests` | `StartDesign_DepositBeforeDesignNotSatisfied_ReturnsDepositNotReceived` | terms Deposit, gate BeforeDesign, policy false → `ORDER_DEPOSIT_NOT_RECEIVED` |
| UT-04-04 | `OrderStateMachineTests` | `StartDesign_DepositGateBeforeProduction_Allowed` | terms Deposit, gate BeforeProduction → DesignInProgress |
| UT-04-05 | `OrderStateMachineTests` | `UploadProof_WithNoFiles_ReturnsProofFileRequired` | → `ORDER_PROOF_FILE_REQUIRED` |
| UT-04-06 | `OrderStateMachineTests` | `UploadProof_ByAssignedDesigner_MovesToProofUploaded` | → ProofUploaded |
| UT-04-07 | `OrderStateMachineTests` | `MarkProofShared_MovesToAwaitingDesignApproval` | channel Telegram → AwaitingDesignApproval |
| UT-04-08 | `OrderStateMachineTests` | `DesignDecisionApproved_MovesToDesignApproved` | → DesignApproved |
| UT-04-09 | `OrderStateMachineTests` | `DesignDecisionChangesRequested_ReturnsToDesignAndIncrementsRevision` | Then DesignInProgress, DesignRevisions 1 |
| UT-04-10 | `OrderStateMachineTests` | `DesignDecisionChangesRequested_WithoutNotes_ReturnsNotesRequired` | → `ORDER_NOTES_REQUIRED` |
| UT-04-11 | `OrderStateMachineTests` | `DesignDecisionRejected_WithHoldOutcome_MovesToOnHold` | reason given → OnHold, PreviousStatus AwaitingDesignApproval |
| UT-04-12 | `OrderStateMachineTests` | `DesignDecisionRejected_WithCancelOutcome_BySecondManager_MovesToCancelled` | → Cancelled |
| UT-04-13 | `OrderStateMachineTests` | `DesignDecisionRejected_WithCancelOutcome_ByFirstManager_ReturnsForbidden` | → `AUTH_FORBIDDEN` (cancel is SM only) |
| UT-04-14 | `OrderStateMachineTests` | `NonDecisionActions_InAwaitingDesignApproval_ReturnInvalidTransition` | upload-proof, mark-proof-shared → `ORDER_INVALID_TRANSITION` (gate) |
| UT-04-15 | `ProofTests` | `Upload_SecondTime_CreatesVersion2` | Then versions [1,2] |
| UT-04-16 | `ProofTests` | `Approve_FlagsLatestSharedVersionOnly` | v1, v2 shared, approved → only v2 IsApproved |
| UT-04-17 | `ProofTests` | `Delete_ApprovedProof_Fails` | → `ORDER_LOCKED` |
| UT-04-18 | `FileValidationTests` | `Validate_Jpg60Mb_Fails` | → `VALIDATION_FAILED` |
| UT-04-19 | `FileValidationTests` | `Validate_Psd150Mb_Passes` | passes |
| UT-04-20 | `FileValidationTests` | `Validate_ExeFile_Fails` | → fails |
| UT-04-21 | `DesignQueueQueryTests` | `Unassigned_ReturnsOnlyDesignInProgressWithoutDesigner_SortedByDeadline` | 3 orders → correct subset and order |
| UT-04-22 | `OrderStateMachineTests` | `UploadProof_ByOtherDesigner_ReturnsNotAssigned` | assigned designer1, designer2 uploads → `ORDER_NOT_ASSIGNED` |
| UT-04-23 | `OrderStateMachineTests` | `UploadProof_OnUnassignedOrder_ByDesigner_ReturnsNotAssigned` | no designer → `ORDER_NOT_ASSIGNED` |
| UT-04-24 | `OrderStateMachineTests` | `UploadProof_BySecondManagerOnBehalf_Allowed` | → ProofUploaded |
| UT-04-25 | `OrderStateMachineTests` | `Actions_DepositBeforeDesignNotSatisfied_ReportsStartDesignBlocked` | sm → allowed lacks `start-design`; blocked contains `{start-design, ORDER_DEPOSIT_NOT_RECEIVED}` |

## E2E tests (`e2e/tests/p04-design.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-04-01 | `second manager routes order to designer` | seed order-pending-printing; sm opens order; `action-start-design` → choose `designer1` | badge Design in progress; designer1's queue lists it | `@P04` |
| E2E-04-02 | `designer uploads proof from queue` | continue: login designer1; `design-queue` → open order; `proof-upload` file `fixtures/proof.jpg`; submit | gallery shows `proof-version-1` with thumbnail; badge Proof uploaded | `@P04` |
| E2E-04-03 | `manager shares proof and logs approval` | seed order with proof uploaded (via API); fm `proof-download` works (200); `action-mark-proof-shared` channel Telegram; then `action-log-design-decision` Approved, client contact "Ato Abebe" | badge Design approved; `proof-version-1` shows approved tag; timeline shows channel and contact | `@P04` |
| E2E-04-04 | `changes requested loops back and counts revision` | seed order-awaiting-design-approval; fm logs ChangesRequested notes "Bigger logo" | badge Design in progress; `design-revisions` = 1; designer1 queue shows notes | `@P04` |
| E2E-04-05 | `second proof becomes version 2` | after 04-04: designer uploads again; fm shares and approves | `proof-version-2` approved; v1 not approved | `@P04` |
| E2E-04-06 | `rejected design puts order on hold` | seed awaiting; fm logs Rejected, outcome Hold, reason "Client undecided" | badge On hold | `@P04` |
| E2E-04-07 | `gate blocks skipping the decision` | seed awaiting; `apiAs(sm)` POST `upload-proof` | 409 `ORDER_INVALID_TRANSITION`; UI shows only decision action | `@P04` |
| E2E-04-08 | `deposit before design blocks start` | create order terms Deposit 50% gate BeforeDesign via API; sm opens it; then `apiAs(sm)` start-design | `action-start-design` disabled with `action-blocked-reason` = `errors.ORDER_DEPOSIT_NOT_RECEIVED`; API 409 same code; status unchanged | `@P04` |
| E2E-04-09 | `designer self-assigns unassigned order` | order in DesignInProgress unassigned (via API, SM start-design with no designer); designer1 `self-assign` | assigned to designer1 | `@P04` |
| E2E-04-10 | `oversized jpg is rejected` | upload 60 MB jpg fixture via API as designer1 | 400 `VALIDATION_FAILED` | `@P04 @api` |
| E2E-04-11 | `designer uploads proof using phone file picker` | mobile + small: designer1 uploads via `proof-upload` (setInputFiles) | upload succeeds; gallery fits width; no horizontal scroll | `@P04` |
| E2E-04-12 | `designer cannot upload to another designer's order` | admin creates designer2 (API); order assigned to designer1; `apiAs(designer2)` upload-proof | 403 `ORDER_NOT_ASSIGNED`; designer2's "mine" queue does not list the order | `@P04 @api` |

**data-testid:** `design-queue`, `proof-upload`, `proof-version-<n>`, `proof-download`, `proof-approved-tag`, `share-channel`, `decision-select`, `decision-contact`, `decision-notes`, `decision-outcome`, `decision-evidence`, `design-revisions`, `self-assign`.

## Exit checklist

- [ ] All UT-04, E2E-04 pass on 4 viewports + full regression
- [ ] MinIO bucket created by compose; files not publicly readable

## Open questions

_(none yet)_
