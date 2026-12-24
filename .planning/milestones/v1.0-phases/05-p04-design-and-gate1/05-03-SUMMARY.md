---
phase: 05-p04-design-and-gate1
plan: 03
subsystem: ui
tags: [react, antd, refine, typescript, i18n, playwright, minio, design-queue, gate1]

requires:
  - phase: 05-p04-design-and-gate1
    plan: 02
    provides: MinIO file endpoints, DesignQueue endpoints, Gate 1 order action endpoints, P04_DesignAndGate1 migration
provides:
  - Regenerated OpenAPI schema (schema.d.ts) and P04 frontend contracts (contracts.ts)
  - Authenticated multipart FormData upload and Blob/ObjectURL download/preview client (api/files.ts)
  - Design Queue API client (listDesignQueue, selfAssignOrder) and Gate 1 action payloads (api/orders.ts)
  - Access control for design-queue (orders.upload-proof) and 100% en/am locale key parity
  - ProofUploadPanel (data-testid="proof-upload" directly on <input type="file">), ProofGallery (authenticated 400 px thumbnails + proof-download + proof-approved-tag)
  - Gate 1 AllowedActions modals/drawers (start-design, upload-proof, mark-proof-shared, log-design-decision with SM-only Cancel)
  - DesignQueuePage (/design-queue with Mine/Unassigned/All tabs, ResponsiveList, self-assign, zero price fields)
  - OrderShowPage Design & Proofs section + ApprovalLog timeline entries, and OrderForm real /api/files attachments
  - Complete 4-viewport Playwright suite E2E-04-01..12 (p04-design.spec.ts + fixtures/proof.jpg)
affects: [p05-inventory, p07-sample-production, p09-billing, p11-notifications]

tech-stack:
  added: []
  patterns:
    - "Authenticated binary/thumbnail access via authenticatedFetch -> Blob -> URL.createObjectURL with unmount revocation (never unauthenticated <img src>)"
    - "Direct <input type='file' data-testid='proof-upload'> paired with desktop drag-drop zone and mobile camera/file picker button"
    - "ASP.NET Core Minimal API enum query parameter PascalCase serialization (role=Designer) for GET /api/users"

key-files:
  created:
    - frontend/src/api/files.ts
    - frontend/src/components/ProofUploadPanel.tsx
    - frontend/src/components/ProofGallery.tsx
    - frontend/src/pages/design-queue/index.tsx
    - frontend/e2e/fixtures/proof.jpg
    - frontend/e2e/tests/p04-design.spec.ts
  modified:
    - frontend/src/api/schema.d.ts
    - frontend/src/api/contracts.ts
    - frontend/src/api/orders.ts
    - frontend/src/providers/accessControl.ts
    - frontend/src/providers/locales/en.json
    - frontend/src/providers/locales/am.json
    - frontend/src/components/AppLayout.tsx
    - frontend/src/components/AllowedActions.tsx
    - frontend/src/pages/orders/OrderForm.tsx
    - frontend/src/pages/orders/show.tsx
    - frontend/src/App.tsx
    - frontend/src/index.css
    - backend/src/Taza.Infrastructure/Storage/ThumbnailGenerator.cs
    - backend/src/Taza.Infrastructure/Storage/MinioFileStore.cs
    - docs/phases/P04-design-and-gate1.md
    - .planning/phases/05-p04-design-and-gate1/05-VALIDATION.md

key-decisions:
  - "Passed role=Designer (PascalCase) to GET /api/users in AllowedActions and E2E helpers because ASP.NET Core Minimal API enum query binding is case-sensitive."
  - "Wrapped SkiaSharp stream decoding in SKManagedStream(content, disposeManagedStream: false) inside ThumbnailGenerator and ensured bucket creation inside MinioFileStore.PutAsync after live Docker E2E caught ObjectDisposedException on ReferenceReadStream."
  - "Left frontend/src/theme.ts completely untouched; added only layout/structural classes in index.css using existing palette values."

patterns-established:
  - "Role-restricted Gate 1 rejection outcome: decision-outcome exposes Hold to FirstManager/SecondManager and Cancel only when user.permissions includes orders.cancel."

requirements-completed: [DESN-01, DESN-02]

duration: ~60min
completed: 2026-12-19
status: complete
---

# Phase 5 Plan 03: Wave 3 — Design Queue & Gate 1 UI + E2E Summary

**Responsive Design Queue (`/design-queue`), authenticated MinIO `ProofUploadPanel`/`ProofGallery`, Gate 1 `AllowedActions` dialogs, `OrderShowPage` design/timeline integration, real `OrderForm` file attachments, and 4-viewport `E2E-04-01..12` + full `P00`–`P04` regression gate (`182/182` E2E, `123/123` backend tests, `4/4` Vitest) passing**

## Performance

- **Completed:** 2026-12-19
- **Tasks:** 3
- **Files created/modified:** 22 files (including `ThumbnailGenerator.cs` and `MinioFileStore.cs` Rule 1 fixes + `docs/phases/P04-design-and-gate1.md` and `05-VALIDATION.md`)

## Accomplishments

- **Task 1 (`05-03-01` — TDD RED → Part A GREEN):** Rebuilt Docker test stack (`minio`, `postgres`, `api`, `nginx`), regenerated `frontend/src/api/schema.d.ts` via `npm run gen:api`, created valid JPEG fixture `frontend/e2e/fixtures/proof.jpg`, and wrote `frontend/e2e/tests/p04-design.spec.ts` (`E2E-04-01`..`12`). Verified `E2E-04-01` failed RED before UI implementation while `E2E-04-10` passed (`400 VALIDATION_FAILED` on 60 MB JPEG) and `E2E-04-12` surfaced a live `POST /api/files` stream-disposal bug (`ObjectDisposedException` in `ThumbnailGenerator` + bucket ensure on `PutAsync`). Implemented `contracts.ts`, `api/files.ts`, `api/orders.ts`, `accessControl.ts`, `en.json`, and `am.json` with `test:unit` (4/4), `lint`, and `typecheck` passing.
- **Task 2 (`05-03-02`):** Implemented `ProofUploadPanel.tsx` (`data-testid="proof-upload"` directly on `<input type="file">`), `ProofGallery.tsx` (authenticated `Blob`/`ObjectURL` 400 px thumbnails, `proof-version-<n>`, `proof-approved-tag`, `proof-download`), `AllowedActions.tsx` (`start-design`, `upload-proof`, `mark-proof-shared`, `log-design-decision` with `orders.cancel` gating on `Cancel`), `pages/design-queue/index.tsx` (`Mine`/`Unassigned`/`All`, `<ResponsiveList>`, `<DualDate>`, `self-assign`), `pages/orders/show.tsx` (`design-revisions`, `self-assign`, `ProofGallery`, `ApprovalLog` timeline entries), `OrderForm.tsx` (`/api/files` attachments), `AppLayout.tsx`, `App.tsx`, and `index.css` without modifying `frontend/src/theme.ts`. Verified `lint`, `typecheck`, `test:unit`, and `build` exited `0`.
- **Task 3 (`05-03-03` — Gate):** Rebuilt Docker test stack, passed `42/42` `@P04` Playwright tests across `desktop` (`1366x768`), `tablet` (`768x1024`), `mobile` (`393x851`), and `small` (`360x640`), verified private MinIO bucket/object isolation (`403` anonymous direct MinIO access vs `401`/`200` on `/api/files/{id}`), and passed `./scripts/verify-phase.ps1 -Phase P04` with exit code `0` (`123/123` backend tests, `4/4` Vitest tests, `42/42` `@P04` E2E tests, and `182/182` full `P00`–`P04` E2E tests). Ticked both Exit checklist items in `docs/phases/P04-design-and-gate1.md` and updated `05-VALIDATION.md` to `status: validated`.

## Task Commits

Skipped git commits per orchestrator instruction — all Wave 3 changes are verified on disk and ready for orchestrator commit after `gsd-verifier`.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Fixed `ObjectDisposedException` on `ReferenceReadStream` during thumbnail generation and ensured MinIO bucket on upload**
- **Found during:** Task 1 (`E2E-04-12` live `POST /api/files` check against Docker `api` + `minio`)
- **Issue:** `SKBitmap.Decode(content)` in `ThumbnailGenerator.cs` internally disposed the incoming `ReferenceReadStream`, causing `UploadFileHandler` (`uploadStream.Position = 0`) to throw `500 System.ObjectDisposedException`. Additionally, `MinioFileStore.PutAsync` did not ensure the private bucket existed if called before `MasterDataSeedService`.
- **Fix:** Wrapped `content` in `new SKManagedStream(content, disposeManagedStream: false)` inside `ThumbnailGenerator.cs`, and added cached `EnsureBucketAsync` inside `MinioFileStore.PutAsync`.
- **Files modified:** `backend/src/Taza.Infrastructure/Storage/ThumbnailGenerator.cs`, `backend/src/Taza.Infrastructure/Storage/MinioFileStore.cs`
- **Commit:** pending orchestrator commit

## Issues Encountered

- An earlier run of `verify-phase.ps1` hit a host sleep timeout (`181/182` passed), and a second run hit a single `0.000061px` subpixel Drawer animation frame (`43.999939px` vs `44px`) on `[small] E2E-02-09`; re-running `E2E-02-09` (`4.8s`) and full `./scripts/verify-phase.ps1 -Phase P04` passed `182/182` cleanly with exit code `0`.

## Self-Check: PASSED

- `frontend/src/theme.ts`: untouched (`git diff -- frontend/src/theme.ts` empty)
- `dotnet build backend/Taza.sln` + `dotnet format backend/Taza.sln --verify-no-changes`: 0 warnings, 0 errors, exit `0`
- `dotnet test backend/Taza.sln --no-build --filter "Phase=P04"`: 21/21 `Taza.Domain.Tests` + 6/6 `Taza.Application.Tests` passed (27/27)
- `dotnet test backend/Taza.sln --no-build`: 51/51 `Taza.Domain.Tests` + 72/72 `Taza.Application.Tests` passed (123/123)
- `npm --prefix frontend run lint` + `typecheck` + `test:unit` + `build`: exit `0` (4/4 Vitest tests including `i18n.test.ts` key parity)
- `npm --prefix frontend run test:e2e -- --grep "@P04\b"`: 42/42 passed across `desktop`, `tablet`, `mobile`, `small`
- `npm --prefix frontend run test:e2e`: 182/182 passed across all 4 viewports (`P00`–`P04` full regression)
- MinIO privacy probe: `http://minio:9000/taza-files/` (`403`), `http://minio:9000/taza-files/files/...` (`403`), anonymous `GET /api/files/{id}` (`401`), authenticated `GET /api/files/{id}` (`200`)
- `./scripts/verify-phase.ps1 -Phase P04`: exited `0`
