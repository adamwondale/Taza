---
phase: 05-p04-design-and-gate1
status: passed
score: 3/3
verified: "2026-12-19T13:37:00Z"
head_commit: ac87aed
behavior_unverified: 0
overrides_applied: 0
covered_files:
  - ".planning/phases/05-p04-design-and-gate1/05-01-PLAN.md"
  - ".planning/phases/05-p04-design-and-gate1/05-01-SUMMARY.md"
  - ".planning/phases/05-p04-design-and-gate1/05-02-PLAN.md"
  - ".planning/phases/05-p04-design-and-gate1/05-02-SUMMARY.md"
  - ".planning/phases/05-p04-design-and-gate1/05-03-PLAN.md"
  - ".planning/phases/05-p04-design-and-gate1/05-03-SUMMARY.md"
  - "backend/src/Taza.Api/Endpoints/DesignQueueEndpoints.cs"
  - "backend/src/Taza.Api/Endpoints/FilesEndpoints.cs"
  - "backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs"
  - "backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs"
  - "backend/src/Taza.Api/Program.cs"
  - "backend/src/Taza.Application/DependencyInjection.cs"
  - "backend/src/Taza.Application/Features/Files/FileContracts.cs"
  - "backend/src/Taza.Application/Features/Files/FileHandlers.cs"
  - "backend/src/Taza.Application/Features/Files/FileValidators.cs"
  - "backend/src/Taza.Application/Features/Orders/IOrderRepository.cs"
  - "backend/src/Taza.Application/Features/Orders/OrderCommands.cs"
  - "backend/src/Taza.Application/Features/Orders/OrderDtos.cs"
  - "backend/src/Taza.Application/Features/Orders/OrderHandlers.cs"
  - "backend/src/Taza.Application/Features/Orders/OrderValidators.cs"
  - "backend/src/Taza.Application/Files/IFileRepository.cs"
  - "backend/src/Taza.Application/Files/IFileStore.cs"
  - "backend/src/Taza.Application/Files/IThumbnailGenerator.cs"
  - "backend/src/Taza.Domain/Files/StoredFile.cs"
  - "backend/src/Taza.Domain/Orders/ApprovalLog.cs"
  - "backend/src/Taza.Domain/Orders/IDepositPolicy.cs"
  - "backend/src/Taza.Domain/Orders/Order.cs"
  - "backend/src/Taza.Domain/Orders/OrderEnums.cs"
  - "backend/src/Taza.Domain/Orders/OrderSpecifications.cs"
  - "backend/src/Taza.Domain/Orders/OrderStateMachine.cs"
  - "backend/src/Taza.Domain/Orders/Proof.cs"
  - "backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs"
  - "backend/src/Taza.Infrastructure/DependencyInjection.cs"
  - "backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Migrations/20261218110120_P04_DesignAndGate1.Designer.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Migrations/20261218110120_P04_DesignAndGate1.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Migrations/TazaDbContextModelSnapshot.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Repositories/FileRepository.cs"
  - "backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs"
  - "backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs"
  - "backend/src/Taza.Infrastructure/Storage/MinioFileStore.cs"
  - "backend/src/Taza.Infrastructure/Storage/StorageOptions.cs"
  - "backend/src/Taza.Infrastructure/Storage/ThumbnailGenerator.cs"
  - "backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj"
  - "backend/tests/Taza.Application.Tests/Features/Files/FileValidationTests.cs"
  - "backend/tests/Taza.Application.Tests/Features/Orders/DesignQueueQueryTests.cs"
  - "backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs"
  - "backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineDesignTests.cs"
  - "backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineTests.cs"
  - "backend/tests/Taza.Domain.Tests/Orders/ProofTests.cs"
  - "docker-compose.test.yml"
  - "docker-compose.yml"
  - "docs/decisions/versions.md"
  - "docs/phases/P04-design-and-gate1.md"
  - "frontend/e2e/fixtures/proof.jpg"
  - "frontend/e2e/tests/p04-design.spec.ts"
  - "frontend/src/App.tsx"
  - "frontend/src/api/contracts.ts"
  - "frontend/src/api/files.ts"
  - "frontend/src/api/orders.ts"
  - "frontend/src/api/schema.d.ts"
  - "frontend/src/components/AllowedActions.tsx"
  - "frontend/src/components/AppLayout.tsx"
  - "frontend/src/components/ProofGallery.tsx"
  - "frontend/src/components/ProofUploadPanel.tsx"
  - "frontend/src/index.css"
  - "frontend/src/pages/design-queue/index.tsx"
  - "frontend/src/pages/orders/OrderForm.tsx"
  - "frontend/src/pages/orders/show.tsx"
  - "frontend/src/providers/accessControl.ts"
  - "frontend/src/providers/locales/am.json"
  - "frontend/src/providers/locales/en.json"
covered_digest: "v4:sha256:fa587e2879d792b1c27dfd13cd6ede3f2e858411496f3753ebf302df6cabe754"
---

# Phase 5 (`P04`) Goal-Backward Verification

**Phase Goal:** Implement MinIO `IFileStore` with RBAC-checked file access, designer queues, immutable proof versioning (`v1`, `v2`…), share logging, and the Gate 1 client design approval workflow.

**Verdict:** `PASSED` — All 3 roadmap success criteria, all 17 plan must-have truths across `05-01`..`05-03`, both phase requirements (`DESN-01`, `DESN-02`), all 8 spec tasks (`T04-01`..`T04-08`), all 25 backend unit tests (`UT-04-01`..`25` plus 2 additional `DesignQueueQueryTests` assertions = `27/27` `Phase=P04`), all 12 E2E tests (`E2E-04-01`..`12`, `42/42` `@P04` and `182/182` full suite across all 4 viewports), all 13 `data-testid`s, all 5 threat mitigations (`T-05-01`..`T-05-05`), MinIO private bucket isolation (`403`), and all plan prohibitions are verified directly against on-disk code and live command runs on `HEAD ac87aed` + uncommitted P04 working tree.

---

## 1. Roadmap Success Criteria Verification

| # | Success Criterion | Status | Evidence |
|---|---|---|---|
| 1 | `IFileStore` (MinIO) stores uploaded proofs and design source files (`JPG`/`PNG`/`PDF` <= 50 MB; `AI`/`PSD`/`CDR` <= 200 MB; invalid types/sizes rejected with `400 VALIDATION_FAILED`), generates 400 px thumbnails, and streams files exclusively via RBAC-checked `GET /api/files/{id}`. | ✓ VERIFIED | `FileValidator.Validate` (`FileValidators.cs#L34-L77`) enforces `.jpg`/`.jpeg`/`.png`/`.pdf` <= 50 MiB, `.ai`/`.psd`/`.cdr` <= 200 MiB, `sizeBytes > 0`, blocked MIME types, and `MZ`/`ELF`/`#!` executable signatures (`UT-04-18..20`, `E2E-04-10`); `Program.cs#L26-L28` & `FilesEndpoints.cs#L10,L19` set 250 MB upload limits; `MinioFileStore` (`MinioFileStore.cs`) uses `AmazonS3Client` (`ForcePathStyle = true`, `PutBucketAsync` private bucket, zero public policy, verified `403` on anonymous MinIO HTTP access); `ThumbnailGenerator` (`ThumbnailGenerator.cs`) produces 400 px SkiaSharp PNG thumbnails (`SKManagedStream` with `disposeManagedStream: false`) + PDF icon fallback documented in `docs/decisions/versions.md#L11-L13`; `FilesEndpoints.cs` + `FileHandlers.cs` enforce `.RequireAuthorization()`, `FileAuthorization.CanUpload`, and `FileAuthorization.CanAccess` (`OrderId == null` -> uploader or `SecondManager`; `OrderId != null` -> `orders.view`). |
| 2 | `SecondManager` can start design (`start-design`, enforcing `BeforeDesign` deposit gate via `IDepositPolicy`), and `Designer` users can view unassigned/assigned queues (`GET /api/design-queue`), self-assign, and upload immutable proof versions (`v1`, `v2`…) via desktop dropzone or mobile file picker. | ✓ VERIFIED | `OrderStateMachine.cs#L193-L240` enforces `start-design` (`SecondManager`, `PendingReview` -> `DesignInProgress`, `ORDER_DEPOSIT_NOT_RECEIVED` via `DefaultDepositPolicy` when `PaymentTerms` is not `OnDelivery`/`Credit` and `DepositGate == BeforeDesign`) and `upload-proof` (`Designer` assigned or `SecondManager`, else `ORDER_NOT_ASSIGNED` -> `403` in `ProblemDetailsMapper.cs#L69`; empty files -> `ORDER_PROOF_FILE_REQUIRED` -> `400`); `Order.AddProof` (`Order.cs#L194-L208`) creates sequential `Proof` versions (`1`, `2`, …); `DesignQueueEndpoints.cs` + `ListDesignQueueHandler` + `OrderRepository.FindDesignQueueAsync` return `DesignQueueItemDto` (zero money fields, sorted by `Deadline`, `OrderNo`) for `me\|unassigned\|all`, and `SelfAssignOrderHandler` + `Order.SelfAssign` assign unassigned `DesignInProgress` orders to the calling `Designer`; `DesignQueuePage` (`pages/design-queue/index.tsx`), `ProofUploadPanel.tsx` (`data-testid="proof-upload"` directly on `<input type="file">`), and `OrderShowPage` pass all 4 viewports (`UT-04-01..06`, `UT-04-15`, `UT-04-21..25`, `E2E-04-01..02`, `E2E-04-08..09`, `E2E-04-11..12`). |
| 3 | `FirstManager` and `SecondManager` can download proofs, log share channels (`mark-proof-shared`), and log Gate 1 client decisions (`approved` → `DesignApproved`, `changesRequested` → `DesignInProgress` incrementing `DesignRevisions`, `rejected` → `OnHold` or SM-only `Cancelled`), blocking non-decision actions while in `AwaitingDesignApproval`. | ✓ VERIFIED | `OrderStateMachine.cs#L242-L308,L347-L383` handles `mark-proof-shared` (`ProofUploaded` -> `AwaitingDesignApproval`, recording `ApprovalLog.CreateShare`) and `log-design-decision` (`AwaitingDesignApproval` -> `DesignApproved` flagging only latest shared `Proof.IsApproved`, `DesignInProgress` incrementing `DesignRevisions` requiring `Notes` -> `ORDER_NOTES_REQUIRED`, `OnHold` preserving `PreviousStatus`, or `SecondManager`-only `Cancelled` returning `AUTH_FORBIDDEN` for `FirstManager`), while `upload-proof`/`mark-proof-shared` in `AwaitingDesignApproval` fail with `409 ORDER_INVALID_TRANSITION`; `Proof.EnsureDeletable()` (`Proof.cs#L42-L45`) returns `ORDER_LOCKED` on approved proofs; `ProofGallery.tsx` accesses thumbnails and `proof-download` strictly via `authenticatedFetch` Blob/ObjectURL; `AllowedActions.tsx` gates `Cancel` outcome on `orders.cancel` and maps `Reason = notes` for `rejected` (`UT-04-07..17`, `E2E-04-03..07`). |

---

## 2. Verification Commands & Live Evidence

### Independent Verification Commands Executed Directly During This Verification

| Check | Command | Result | Observed Output Summary |
|---|---|---|---|
| Backend format | `dotnet format backend/Taza.sln --verify-no-changes --no-restore` | PASS | Exited `0` (clean) |
| Backend build | `dotnet build backend/Taza.sln --no-restore --disable-build-servers -m:1` | PASS | Build succeeded: `0 Warning(s)`, `0 Error(s)` |
| Backend P04-filtered suite | `dotnet test backend/Taza.sln --no-build --filter "Phase=P04" --verbosity normal` | PASS | **27/27 passed** (`Taza.Domain.Tests` `21/21`, `Taza.Application.Tests` `6/6` covering all 25 `UT-04-01..25` + 2 `DesignQueueQueryTests`, `0` skipped) |
| Backend full test suite | `dotnet test backend/Taza.sln --no-build` | PASS | **123/123 passed**: `Taza.Domain.Tests` `51/51`, `Taza.Application.Tests` `72/72` (`P00`–`P04`, including `OrderStateMachineConsistencyTests`, `0` skipped) |
| Frontend Vitest | `npm.cmd --prefix frontend run test:unit` | PASS | **4/4 passed**: `i18n.test.ts` (`2/2` key parity `en.json`/`am.json`), `ethiopianCalendar.test.ts` (`2/2`) |
| Frontend ESLint | `npm.cmd --prefix frontend run lint` | PASS | `eslint .` exited `0` (`i18next/no-literal-string: error` active) |
| Frontend TypeScript | `npm.cmd --prefix frontend run typecheck` | PASS | `tsc --noEmit` exited `0` |
| Frontend production build | `npm.cmd --prefix frontend run build` | PASS | `tsc -b && vite build` exited `0` (`dist/` built cleanly) |
| `theme.ts` untouched check | `git diff -- frontend/src/theme.ts` | PASS | Empty diff (untouched) |
| `gsd-tools` artifact & link checks | `node .../gsd-tools.cjs query verify.artifacts` / `verify.key-links` on `05-01`, `05-02`, `05-03` | PASS | `5/5` artifacts passed per plan (`15/15` total); `2/2` key links verified per plan (`6/6` total) |

### Full Stack & 4-Viewport Docker E2E Evidence (Coordinator Run Post-Final Edit)

| Check | Command | Result | Observed Output Summary |
|---|---|---|---|
| Full phase verification gate | `./scripts/verify-phase.ps1 -Phase P04` | PASS | Exited `0`: `dotnet build` (`0` warnings/errors), `dotnet format --verify-no-changes` (`0`), `Phase=P04` (`27/27`), full backend (`123/123`), Vitest (`4/4`), `lint` + `typecheck` (`0`), `@P04` E2E (`42/42` across `desktop` `1366x768`, `tablet` `768x1024`, `mobile` `393x851`, `small` `360x640`), full `P00`–`P04` E2E regression (`182/182` across all 4 viewports) |
| MinIO private bucket probe | `docker compose -f docker-compose.test.yml exec -T api curl -s -o /dev/null -w '%{http_code}' http://minio:9000/taza-files/` | PASS | Returned HTTP `403` (bucket private, no anonymous read) |

---

## 3. Artifacts, Wiring & Data-Flow Verification (Levels 1–4)

| Artifact | Level 1 (Exists) | Level 2 (Substantive) | Level 3 (Wired) | Level 4 (Data Flow) | Status |
|---|---|---|---|---|---|
| `backend/src/Taza.Domain/Files/StoredFile.cs` | ✓ | `Create(...)` validation + `AttachToOrder(Guid)` | Referenced by `IFileRepository`, `FileHandlers`, `TazaDbContext` | Persisted in `stored_files`, linked to `Order` | ✓ VERIFIED |
| `backend/src/Taza.Domain/Orders/Proof.cs` | ✓ | `Version`, `FileIds`, `IsApproved`, `EnsureDeletable()` (`ORDER_LOCKED`) | Referenced by `Order`, `TazaDbContext` | Persisted in `proofs` (`jsonb` `file_ids`) | ✓ VERIFIED |
| `backend/src/Taza.Domain/Orders/ApprovalLog.cs` | ✓ | `CreateShare(...)` & `CreateDecision(...)` | Referenced by `Order`, `TazaDbContext` | Persisted in `approval_logs` | ✓ VERIFIED |
| `backend/src/Taza.Domain/Orders/IDepositPolicy.cs` | ✓ | `DefaultDepositPolicy.IsSatisfied` | Registered in `Taza.Application/DependencyInjection.cs`, injected into `OrderHandlers` & `OrderStateMachine.Actions` | Drives `start-design` guard & `BlockedActions` | ✓ VERIFIED |
| `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` | ✓ | Gate 1 `ActiveRules` + `ValidateDesignDecisionInput` | Called by `Order.Apply` and `OrderDtoMapper.ToDetailDto` | Emits status transitions, `Proofs`, `ApprovalLogs`, `AllowedActions`, `BlockedActions` | ✓ VERIFIED |
| `backend/src/Taza.Application/Features/Files/FileValidators.cs` | ✓ | 50 MB / 200 MB limits + blocked MIME + `MZ`/`ELF`/`#!` header check | Called by `UploadFileHandler` | Returns `VALIDATION_FAILED` on invalid input | ✓ VERIFIED |
| `backend/src/Taza.Application/Features/Files/FileHandlers.cs` | ✓ | `UploadFileHandler`, `GetFileHandler`, `GetFileThumbnailHandler` + `FileAuthorization` | Mapped by `FilesEndpoints` & registered in DI | Streams real files/thumbnails to/from `IFileStore` + `IFileRepository` | ✓ VERIFIED |
| `backend/src/Taza.Infrastructure/Storage/MinioFileStore.cs` | ✓ | `EnsureBucketAsync`, `PutAsync`, `GetAsync`, `DeleteAsync` (`AWSSDK.S3`) | Registered as `IFileStore` singleton in `Taza.Infrastructure/DependencyInjection.cs` | Reads/writes objects in private `taza-files` MinIO bucket | ✓ VERIFIED |
| `backend/src/Taza.Infrastructure/Storage/ThumbnailGenerator.cs` | ✓ | 400 px SkiaSharp PNG resize + PDF icon fallback | Registered as `IThumbnailGenerator` singleton | Generates PNG bytes stored under `thumbnails/...` | ✓ VERIFIED |
| `backend/src/Taza.Api/Endpoints/FilesEndpoints.cs` | ✓ | `POST /api/files` (250 MB limit), `GET /api/files/{id}`, `GET /api/files/{id}/thumbnail` | Mapped in `Program.cs` | Streams `FileDto` / binary content with RBAC | ✓ VERIFIED |
| `backend/src/Taza.Api/Endpoints/DesignQueueEndpoints.cs` | ✓ | `GET /api/design-queue` (`orders.upload-proof`), `POST /api/orders/{id}/self-assign` | Mapped in `Program.cs` | Queries `OrderRepository.FindDesignQueueAsync`, mutates via `Order.SelfAssign` | ✓ VERIFIED |
| `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | ✓ | `start-design`, `upload-proof`, `mark-proof-shared`, `log-design-decision` routes | Mapped in `Program.cs` | Delegates to Gate 1 handlers, returns `OrderDetailDto` | ✓ VERIFIED |
| `frontend/src/api/files.ts` | ✓ | `uploadFile`, `fetchFileBlob`, `downloadFile` via `authenticatedFetch` | Imported by `ProofUploadPanel.tsx`, `ProofGallery.tsx`, `AllowedActions.tsx`, `orders/show.tsx` | Multipart upload + Blob ObjectURL download/preview | ✓ VERIFIED |
| `frontend/src/components/ProofUploadPanel.tsx` | ✓ | Desktop drag-drop + mobile picker + `<input type="file" data-testid={inputTestId}>` | Used in `AllowedActions.tsx` (`proof-upload`, `decision-evidence`) and `OrderForm.tsx` | Uploads to `/api/files`, emits `StoredFile[]` | ✓ VERIFIED |
| `frontend/src/components/ProofGallery.tsx` | ✓ | Authenticated 400 px thumbnails (`URL.createObjectURL`), full preview modal, `proof-download`, `proof-approved-tag` | Rendered in `orders/show.tsx` | Fetches live Blobs from `/api/files/{id}/thumbnail` and `/api/files/{id}` | ✓ VERIFIED |
| `frontend/src/components/AllowedActions.tsx` | ✓ | Gate 1 modals/drawers (`start-design`, `upload-proof`, `mark-proof-shared`, `log-design-decision`) + `BlockedActions` | Rendered in `orders/show.tsx` | Calls `listUsers(role=Designer)`, `downloadFile`, `runOrderAction` | ✓ VERIFIED |
| `frontend/src/pages/design-queue/index.tsx` | ✓ | `Mine`/`Unassigned`/`All` tabs, `<ResponsiveList>`, `<DualDate>`, `self-assign`, zero money fields | Registered at `/design-queue` in `App.tsx` & `AppLayout.tsx` | Calls `listDesignQueue` and `selfAssignOrder` | ✓ VERIFIED |
| `frontend/src/pages/orders/show.tsx` | ✓ | Design section (`design-revisions`, `self-assign`, `ProofGallery`) + `ApprovalLog` timeline | Registered at `/orders/:id` in `App.tsx` | Consumes live `OrderDetail` from `GET /api/orders/{id}` | ✓ VERIFIED |
| `frontend/src/pages/orders/OrderForm.tsx` | ✓ | Real `/api/files` reference attachment upload (`specifications.attachmentIds`) | Registered at `/orders/create` & `/orders/:id/edit` | Uploads attachments via `ProofUploadPanel` -> submits `attachmentIds` | ✓ VERIFIED |

---

## 4. Requirement, Task, Test ID & `data-testid` Coverage Matrix

### Requirements (`DESN-01`, `DESN-02`)

| Requirement | Plan(s) | Key Implementation Artifacts | Test Evidence | Status |
|---|---|---|---|---|
| `DESN-01` | `05-01`, `05-02`, `05-03` | `StoredFile.cs`, `IFileStore.cs`, `IThumbnailGenerator.cs`, `IFileRepository.cs`, `FileContracts.cs`, `FileValidators.cs`, `FileHandlers.cs`, `StorageOptions.cs`, `MinioFileStore.cs`, `ThumbnailGenerator.cs`, `FileRepository.cs`, `FilesEndpoints.cs`, `TazaDbContext.cs`, `20261218110120_P04_DesignAndGate1.cs`, `Program.cs`, `docker-compose*.yml`, `files.ts`, `ProofUploadPanel.tsx`, `ProofGallery.tsx`, `OrderForm.tsx` | `UT-04-18..20`, `E2E-04-02..03`, `E2E-04-10..11`, MinIO `403` probe | ✓ SATISFIED |
| `DESN-02` | `05-01`, `05-02`, `05-03` | `Proof.cs`, `ApprovalLog.cs`, `IDepositPolicy.cs`, `OrderEnums.cs`, `Order.cs`, `OrderStateMachine.cs`, `OrderCommands.cs`, `OrderDtos.cs`, `OrderValidators.cs`, `OrderHandlers.cs`, `OrderRepository.cs`, `ProblemDetailsMapper.cs`, `DesignQueueEndpoints.cs`, `OrdersEndpoints.cs`, `MasterDataSeedService.cs`, `IdentitySeedService.cs`, `orders.ts`, `contracts.ts`, `accessControl.ts`, `AppLayout.tsx`, `AllowedActions.tsx`, `pages/design-queue/index.tsx`, `pages/orders/show.tsx`, `App.tsx` | `UT-04-01..17`, `UT-04-21..25`, `DesignQueueQueryTests`, `OrderStateMachineConsistencyTests`, `E2E-04-01..09`, `E2E-04-12` | ✓ SATISFIED |

### Spec Tasks (`T04-01`..`T04-08`), Test IDs & Exit Checklist (`docs/phases/P04-design-and-gate1.md`)

- **Tasks `T04-01`..`T04-08`:** All 8 tasks verified in live code (`IFileStore` + `MinioFileStore` + `POST/GET /api/files`, 400 px `ThumbnailGenerator` + PDF icon fallback in `docs/decisions/versions.md`, Gate 1 `OrderStateMachine` rows + `ORDER_NOT_ASSIGNED`, `IDepositPolicy` + `DefaultDepositPolicy`, `Proof` v1/v2 + `ORDER_LOCKED` delete guard + `ApprovalLog`, `GET /api/design-queue` + `POST /api/orders/{id}/self-assign`, `order-awaiting-design-approval` seed, and full responsive UI).
- **All 25 `UT-04-01`..`25`:** Verified exact class/method names and `[Trait("Phase", "P04")]` across `OrderStateMachineDesignTests.cs` (`partial class OrderStateMachineTests`: `UT-04-01..14`, `UT-04-22..25`), `ProofTests.cs` (`UT-04-15..17`), `FileValidationTests.cs` (`UT-04-18..20`), and `DesignQueueQueryTests.cs` (`UT-04-21` + `DesignQueueItemDto_HasZeroMonetaryFields` + `Mine_ReturnsOnlyAssignedToCurrentUser_AndExcludesNonDesignOrders`), all 27 passing with zero `Skip` attributes.
- **All 12 `E2E-04-01`..`12`:** Verified exact test names and `@P04` tags in `frontend/e2e/tests/p04-design.spec.ts` with zero `test.fixme` or `test.skip`, all passing (`42/42` `@P04` / `182/182` full suite across all 4 viewports).
- **All 13 required `data-testid`s:** Verified verbatim on disk:
  - `design-queue` (`frontend/src/pages/design-queue/index.tsx#L197`)
  - `proof-upload` (`frontend/src/components/ProofUploadPanel.tsx#L32,#L94`, `frontend/src/components/AllowedActions.tsx#L267`)
  - `proof-version-<n>` (`frontend/src/components/ProofGallery.tsx#L150`)
  - `proof-download` (`frontend/src/components/ProofGallery.tsx#L186`)
  - `proof-approved-tag` (`frontend/src/components/ProofGallery.tsx#L160`)
  - `share-channel` (`frontend/src/components/AllowedActions.tsx#L328`)
  - `decision-select` (`frontend/src/components/AllowedActions.tsx#L376`)
  - `decision-contact` (`frontend/src/components/AllowedActions.tsx#L385`)
  - `decision-notes` (`frontend/src/components/AllowedActions.tsx#L418`)
  - `decision-outcome` (`frontend/src/components/AllowedActions.tsx#L400`)
  - `decision-evidence` (`frontend/src/components/AllowedActions.tsx#L428` -> `ProofUploadPanel.tsx#L94`)
  - `design-revisions` (`frontend/src/pages/orders/show.tsx#L278`)
  - `self-assign` (`frontend/src/pages/design-queue/index.tsx#L130,#L185`, `frontend/src/pages/orders/show.tsx#L264`)
- **Exit checklist (`docs/phases/P04-design-and-gate1.md#L71-L72`):** Both checkboxes ticked `[x]`; P04 error codes (`ORDER_DEPOSIT_NOT_RECEIVED`, `ORDER_NOT_ASSIGNED`, `ORDER_PROOF_FILE_REQUIRED`, `ORDER_NOTES_REQUIRED`) documented in `docs/02-backend-guide.md`.

---

## 5. Threat Mitigation Verification (`T-05-01`..`T-05-05`)

| Threat ID | Mitigation Verified in Code | Verification Evidence |
|---|---|---|
| `T-05-01` | `Proof.EnsureDeletable()` blocks deletion of approved proofs with `ORDER_LOCKED`; `Order.ApproveLatestSharedProof()` clears prior approvals and flags only the latest shared proof (`IsApproved = true`). | `Proof.cs`, `Order.cs`, `ProofTests.cs` (`UT-04-15..17`). |
| `T-05-02` | `OrderStateMachine` enforces `start-design` (`SecondManager` + `BeforeDesign` deposit guard), `upload-proof` (`AssignedDesigner` or `SecondManager`, else `ORDER_NOT_ASSIGNED`), `Rejected+Cancel` (`SecondManager` only before `ORDER_REASON_REQUIRED`), and blocks non-decision actions in `AwaitingDesignApproval`. | `OrderStateMachine.cs`, `OrderStateMachineDesignTests.cs` (`UT-04-01..14`, `UT-04-22..25`). |
| `T-05-03` | `MinioFileStore` ensures a private bucket without public ACLs/policies (`403` anonymous probe); `FilesEndpoints` requires auth and `FileAuthorization.CanAccess` checks uploader/`SecondManager` (unattached) or `orders.view` (attached); `FileValidator` rejects >50 MB standard files, >200 MB design source files, disallowed extensions, blocked MIMEs, and `MZ`/`ELF`/`#!` signatures. | `MinioFileStore.cs`, `FilesEndpoints.cs`, `FileHandlers.cs`, `FileValidators.cs`, `UT-04-18..20`, `E2E-04-10`. |
| `T-05-04` | `ProblemDetailsMapper.MapStatusCode` maps `ORDER_NOT_ASSIGNED` to `403 Forbidden` before the `ORDER_* -> 409` catch-all; `DesignQueueItemDto` contains zero monetary fields (`schema.d.ts` verified). | `ProblemDetailsMapper.cs#L69`, `OrderDtos.cs#L55-L66`, `DesignQueueQueryTests.cs`, `E2E-04-12`. |
| `T-05-05` | `ProofGallery` fetches thumbnails and downloads exclusively via `authenticatedFetch` Blob/ObjectURL (never unauthenticated `<img src>`); `AllowedActions.tsx` hides `Cancel` from `decision-outcome` unless `user.permissions.includes('orders.cancel')`; `DesignQueuePage` exposes zero prices. | `ProofGallery.tsx`, `AllowedActions.tsx`, `pages/design-queue/index.tsx`. |

---

## 6. Prohibitions & Anti-Pattern Scan

- **`frontend/src/theme.ts` untouched:** Verified `git diff -- frontend/src/theme.ts` returns empty output; recursive scan of all P04 `.tsx` files shows zero hex color literals.
- **`OrderStateMachine.Transitions` intact & P04-only runtime scope:** Verified via `git diff HEAD -- backend/src/Taza.Domain/Orders/OrderStateMachine.cs` that `BuildTransitions()` (all 18 transitions and `AllowedRoles`) is unmodified, `ActiveRules` exposes only P03 (`hold`, `resume`, `cancel`) + P04 (`start-design`, `upload-proof`, `mark-proof-shared`, `log-design-decision`), and `EvaluateStateGuard` excludes input guards (`ORDER_PROOF_FILE_REQUIRED`, `ORDER_NOTES_REQUIRED`, `ORDER_REASON_REQUIRED`).
- **Private MinIO & zero CVE ImageSharp:** Verified `MinioFileStore.cs` sets no public policy/ACL, `Taza.Infrastructure.csproj` pins `AWSSDK.S3 4.1.100.1`, `SkiaSharp 4.159.0`, and `SkiaSharp.NativeAssets.Linux.NoDependencies 4.159.0` with zero NuGet audit warnings under `TreatWarningsAsErrors` and zero `SixLabors.ImageSharp` references.
- **Zero price leakage & zero `Taza.Application` EF Core refs:** Verified `DesignQueueItemDto` has zero money fields, `[property: PriceField]` remains on all 5 money properties in `OrderDtos.cs` / optional `?:` in `schema.d.ts`, and `Taza.Application.csproj` has zero EF Core references.
- **Time/ID & debt-marker hygiene:** Verified zero `DateTime.Now`, `DateTime.UtcNow`, `Guid.NewGuid()`, `EnableDynamicJson`, `TBD`, `FIXME`, `XXX`, `TODO`, `HACK`, or `PLACEHOLDER` markers across all P04 backend and frontend files (`Guid.CreateVersion7()` and `TimeProvider` used throughout).
- **Zero skipped or weakened tests:** Verified zero `test.fixme`, `test.skip`, or `Skip =` in `p04-design.spec.ts` and all P04 backend test files.
- **Locales & ESLint:** `npm.cmd --prefix frontend run lint` (`i18next/no-literal-string`) and `npm.cmd --prefix frontend run test:unit` (`i18n.test.ts` key parity between `en.json` and `am.json`) both exited `0`.

---

## 7. Optional Human Spot-Check Note

All functional, RBAC, i18n (`en`/`am`), MinIO privacy, touch-target (`>= 44x44` px), and zero-horizontal-scroll requirements across all 4 viewports are verified by automated tests (`123/123` backend, `4/4` Vitest, `182/182` Playwright). Physical mobile ergonomics of the bottom-sheet `AllowedActions` drawers and `ProofGallery` preview modal on a `360x640` device remain an optional visual spot-check only (non-blocking).
