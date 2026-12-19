---
phase: "5"
slug: "p04-design-and-gate1"
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-18"
---

# Phase 5 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution of `P04 - Design and Client Design Approval (Gate 1)`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit + Shouldly (.NET 10, `FakeTimeProvider`), Vitest (frontend utils + i18n parity), Playwright (4 viewports) |
| **Config file** | `backend/Taza.sln` + `frontend/vitest.config.ts` + `frontend/playwright.config.ts` |
| **Quick run command** | `dotnet test backend/Taza.sln --filter "Phase=P04"` |
| **Full suite command** | `./scripts/verify-phase.ps1 -Phase P04` |
| **Estimated runtime** | ~10 seconds (unit + Vitest) / ~150 seconds (Docker + 4-viewport Playwright) |

---

## Sampling Rate

- **After every task commit:** Run `dotnet test backend/Taza.sln --filter "Phase=P04"` (backend tasks) or `npm --prefix frontend run test:unit && npm --prefix frontend run lint && npm --prefix frontend run typecheck` (frontend tasks)
- **After every plan wave:** Run `dotnet test backend/Taza.sln && dotnet format backend/Taza.sln --verify-no-changes` (Waves 1–2) and `npm --prefix frontend run build` (Wave 3)
- **Before `/gsd-verify-work`:** Full `./scripts/verify-phase.ps1 -Phase P04` (`UT-04-01..25`, Vitest, `E2E-04-01..12` on all 4 viewports + `P00`–`P03` regression) must exit `0`
- **Max feedback latency:** 15 seconds for unit/Vitest checks

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Test IDs Covered | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| `05-01-01` | 01 | 1 | `DESN-01`, `DESN-02` | `T-05-01` | `UT-04-15`, `UT-04-16`, `UT-04-17` | `Proof` versioning v1/v2, only latest shared version flagged approved, deleting approved proof returns `ORDER_LOCKED`, `ApprovalLog` and `StoredFile` entities | unit | `dotnet test backend/Taza.sln --filter "FullyQualifiedName~ProofTests"` | ✅ | ✅ green |
| `05-01-02` | 01 | 1 | `DESN-01`, `DESN-02` | `T-05-02` | `UT-04-01`..`14`, `UT-04-22`..`25` | `OrderStateMachine` Gate 1 transitions (`start-design`, `upload-proof`, `mark-proof-shared`, `log-design-decision`), `IDepositPolicy` blockedActions, `ORDER_NOT_ASSIGNED`, SM-only cancel | unit | `dotnet test backend/Taza.sln --filter "Phase=P04|Phase=P03|Phase=P02|Phase=P01|Phase=P00" && dotnet format backend/Taza.sln --verify-no-changes` | ✅ | ✅ green |
| `05-02-01` | 02 | 2 | `DESN-01` | `T-05-03` | `UT-04-18`..`20` | `FileValidator` size/type/extension/signature validation (`60 MB JPG` fails, `150 MB PSD` passes, `.exe` fails), `IFileStore`, `IThumbnailGenerator` | unit | `dotnet test backend/Taza.sln --filter "FullyQualifiedName~FileValidationTests"` | ✅ | ✅ green |
| `05-02-02` | 02 | 2 | `DESN-01`, `DESN-02` | `T-05-02` | `UT-04-21` | `DesignQueue` query filtering (`me`, `unassigned`, `all`) sorted by deadline, `SelfAssignOrderHandler`, `StartDesign`/`UploadProof`/`MarkProofShared`/`LogDesignDecision` handlers | unit | `dotnet test backend/Taza.sln --filter "FullyQualifiedName~DesignQueueQueryTests"` | ✅ | ✅ green |
| `05-02-03` | 02 | 2 | `DESN-01`, `DESN-02` | `T-05-03`, `T-05-04` | `UT-04-01`..`25`, `T04-01`, `T04-02`, `T04-06`, `T04-07` | `AWSSDK.S3` private `MinioFileStore`, `SkiaSharp` 400 px `ThumbnailGenerator`, `P04_DesignAndGate1` migration, `ORDER_NOT_ASSIGNED` -> `403`, 250 MB upload limits, `FilesEndpoints`/`DesignQueueEndpoints`, `order-awaiting-design-approval` seed, compose `minio` env | build + unit | `dotnet test backend/Taza.sln --filter "Phase=P04" && dotnet test backend/Taza.sln --no-build && dotnet format backend/Taza.sln --verify-no-changes` | ✅ | ✅ green |
| `05-03-01` | 03 | 3 | `DESN-01`, `DESN-02` | `T-05-05` | `VT-01-03` (parity), `E2E-04-01`..`12` (RED) | `gen:api`, `api/files.ts`, `api/orders.ts` P04 actions & design queue, `en.json`/`am.json` 100% parity, TDD E2E spec `p04-design.spec.ts` + `fixtures/proof.jpg` | unit + lint + typecheck | `npm --prefix frontend run test:unit && npm --prefix frontend run lint && npm --prefix frontend run typecheck` | ✅ | ✅ green |
| `05-03-02` | 03 | 3 | `DESN-01`, `DESN-02` | `T-05-05` | `T04-08` | `DesignQueuePage`, `ProofUploadPanel`, `ProofGallery` (authenticated Blob thumbnail & download), `AllowedActions` (`start-design`, `upload-proof`, `mark-proof-shared`, `log-design-decision`), `OrderShowPage` Design tab & timeline, `OrderForm` file upload, `theme.ts` untouched | lint + typecheck + build | `npm --prefix frontend run lint && npm --prefix frontend run typecheck && npm --prefix frontend run test:unit && npm --prefix frontend run build` | ✅ | ✅ green |
| `05-03-03` | 03 | 3 | `DESN-01`, `DESN-02` | `T-05-03`, `T-05-05` | `E2E-04-01`..`12` + `P00`..`P03` | 4-viewport Playwright pass, private MinIO bucket check, zero horizontal scroll, and full regression gate | full gate | `./scripts/verify-phase.ps1 -Phase P04` | ✅ | ✅ green |

---

## Complete Test ID Coverage Matrix

### Backend Unit Tests (`[Trait("Phase", "P04")]`) — 25 / 25 Mapped

| Test ID | Class | Method | Plan / Task | Automated Filter |
|---|---|---|---|---|
| `UT-04-01` | `OrderStateMachineTests` | `StartDesign_FromPendingReview_BySecondManager_MovesToDesignInProgress` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-02` | `OrderStateMachineTests` | `StartDesign_ByFirstManager_ReturnsForbidden` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-03` | `OrderStateMachineTests` | `StartDesign_DepositBeforeDesignNotSatisfied_ReturnsDepositNotReceived` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-04` | `OrderStateMachineTests` | `StartDesign_DepositGateBeforeProduction_Allowed` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-05` | `OrderStateMachineTests` | `UploadProof_WithNoFiles_ReturnsProofFileRequired` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-06` | `OrderStateMachineTests` | `UploadProof_ByAssignedDesigner_MovesToProofUploaded` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-07` | `OrderStateMachineTests` | `MarkProofShared_MovesToAwaitingDesignApproval` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-08` | `OrderStateMachineTests` | `DesignDecisionApproved_MovesToDesignApproved` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-09` | `OrderStateMachineTests` | `DesignDecisionChangesRequested_ReturnsToDesignAndIncrementsRevision` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-10` | `OrderStateMachineTests` | `DesignDecisionChangesRequested_WithoutNotes_ReturnsNotesRequired` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-11` | `OrderStateMachineTests` | `DesignDecisionRejected_WithHoldOutcome_MovesToOnHold` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-12` | `OrderStateMachineTests` | `DesignDecisionRejected_WithCancelOutcome_BySecondManager_MovesToCancelled` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-13` | `OrderStateMachineTests` | `DesignDecisionRejected_WithCancelOutcome_ByFirstManager_ReturnsForbidden` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-14` | `OrderStateMachineTests` | `NonDecisionActions_InAwaitingDesignApproval_ReturnInvalidTransition` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-15` | `ProofTests` | `Upload_SecondTime_CreatesVersion2` | `05-01` / `05-01-01` | `FullyQualifiedName~ProofTests` |
| `UT-04-16` | `ProofTests` | `Approve_FlagsLatestSharedVersionOnly` | `05-01` / `05-01-01` | `FullyQualifiedName~ProofTests` |
| `UT-04-17` | `ProofTests` | `Delete_ApprovedProof_Fails` | `05-01` / `05-01-01` | `FullyQualifiedName~ProofTests` |
| `UT-04-18` | `FileValidationTests` | `Validate_Jpg60Mb_Fails` | `05-02` / `05-02-01` | `FullyQualifiedName~FileValidationTests` |
| `UT-04-19` | `FileValidationTests` | `Validate_Psd150Mb_Passes` | `05-02` / `05-02-01` | `FullyQualifiedName~FileValidationTests` |
| `UT-04-20` | `FileValidationTests` | `Validate_ExeFile_Fails` | `05-02` / `05-02-01` | `FullyQualifiedName~FileValidationTests` |
| `UT-04-21` | `DesignQueueQueryTests` | `Unassigned_ReturnsOnlyDesignInProgressWithoutDesigner_SortedByDeadline` | `05-02` / `05-02-02` | `FullyQualifiedName~DesignQueueQueryTests` |
| `UT-04-22` | `OrderStateMachineTests` | `UploadProof_ByOtherDesigner_ReturnsNotAssigned` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-23` | `OrderStateMachineTests` | `UploadProof_OnUnassignedOrder_ByDesigner_ReturnsNotAssigned` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-24` | `OrderStateMachineTests` | `UploadProof_BySecondManagerOnBehalf_Allowed` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |
| `UT-04-25` | `OrderStateMachineTests` | `Actions_DepositBeforeDesignNotSatisfied_ReportsStartDesignBlocked` | `05-01` / `05-01-02` | `FullyQualifiedName~OrderStateMachineTests` |

### Playwright E2E Tests (`frontend/e2e/tests/p04-design.spec.ts`) — 12 / 12 Mapped

| Test ID | Spec Title & Tags | Viewports | Automated Command |
|---|---|---|---|
| `E2E-04-01` | `E2E-04-01 second manager routes order to designer @P04` | all 4 | `npx --prefix frontend playwright test --grep "E2E-04-01"` |
| `E2E-04-02` | `E2E-04-02 designer uploads proof from queue @P04` | all 4 | `npx --prefix frontend playwright test --grep "E2E-04-02"` |
| `E2E-04-03` | `E2E-04-03 manager shares proof and logs approval @P04` | all 4 | `npx --prefix frontend playwright test --grep "E2E-04-03"` |
| `E2E-04-04` | `E2E-04-04 changes requested loops back and counts revision @P04` | all 4 | `npx --prefix frontend playwright test --grep "E2E-04-04"` |
| `E2E-04-05` | `E2E-04-05 second proof becomes version 2 @P04` | all 4 | `npx --prefix frontend playwright test --grep "E2E-04-05"` |
| `E2E-04-06` | `E2E-04-06 rejected design puts order on hold @P04` | all 4 | `npx --prefix frontend playwright test --grep "E2E-04-06"` |
| `E2E-04-07` | `E2E-04-07 gate blocks skipping the decision @P04` | all 4 | `npx --prefix frontend playwright test --grep "E2E-04-07"` |
| `E2E-04-08` | `E2E-04-08 deposit before design blocks start @P04` | all 4 | `npx --prefix frontend playwright test --grep "E2E-04-08"` |
| `E2E-04-09` | `E2E-04-09 designer self-assigns unassigned order @P04` | all 4 | `npx --prefix frontend playwright test --grep "E2E-04-09"` |
| `E2E-04-10` | `E2E-04-10 oversized jpg is rejected @P04 @api` | desktop | `npx --prefix frontend playwright test --grep "E2E-04-10"` |
| `E2E-04-11` | `E2E-04-11 designer uploads proof using phone file picker @P04` | all 4 | `npx --prefix frontend playwright test --grep "E2E-04-11"` |
| `E2E-04-12` | `E2E-04-12 designer cannot upload to another designer's order @P04 @api` | desktop | `npx --prefix frontend playwright test --grep "E2E-04-12"` |

---

## Wave 0 Requirements

- [x] `backend/tests/Taza.Domain.Tests/Orders/ProofTests.cs` (`UT-04-15`..`UT-04-17`)
- [x] `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineTests.cs` (`UT-04-01`..`UT-04-14`, `UT-04-22`..`UT-04-25`)
- [x] `backend/tests/Taza.Application.Tests/Features/Files/FileValidationTests.cs` (`UT-04-18`..`UT-04-20`)
- [x] `backend/tests/Taza.Application.Tests/Features/Orders/DesignQueueQueryTests.cs` (`UT-04-21`)
- [x] `frontend/e2e/fixtures/proof.jpg` + `frontend/e2e/tests/p04-design.spec.ts` (`E2E-04-01`..`E2E-04-12`)

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify and TDD Wave 0 test files defined
- [x] Sampling continuity: every task ends with an automated verify command
- [x] All 25 backend unit tests (`UT-04-01`..`25`) and 12 E2E tests (`E2E-04-01`..`12`) mapped explicitly
- [x] No watch-mode flags
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** validated (`./scripts/verify-phase.ps1 -Phase P04` exited `0`: 123/123 backend tests, 4/4 Vitest tests, 42/42 `@P04` E2E tests, 182/182 full `P00`–`P04` E2E tests across all 4 viewports)
