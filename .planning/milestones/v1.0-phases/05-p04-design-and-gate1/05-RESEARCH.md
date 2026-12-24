# Phase 5 (`P04`): Design and Client Design Approval (Gate 1) — Research

**Researched:** 2026-12-18
**Phase Spec:** [docs/phases/P04-design-and-gate1.md](../../../docs/phases/P04-design-and-gate1.md)
**Requirement IDs:** `DESN-01`, `DESN-02`
**Prerequisite Phase:** `P03 - Order Intake & State Machine Core` (complete, commit `ac87aed`)

---

## 1. Executive Summary: What You Need to Know to Plan `P04` Well

`P04` adds private MinIO file storage with image thumbnails, activates the Gate 1 design lifecycle on `OrderStateMachine` (`start-design` → `upload-proof` → `mark-proof-shared` → `log-design-decision`), introduces `IDepositPolicy`, versioned `Proof` + `ApprovalLog` records, and delivers the Designer Queue (`/design-queue`) + Proof Gallery / Share / Decision UI.

Five critical technical details shape the plans:

1. **Package Selection & NuGet Audit Compliance (`TreatWarningsAsErrors`):**
   - **Object Storage (`IFileStore`):** Use `AWSSDK.S3` (`4.x`, pinned in `docs/decisions/versions.md`) with `ForcePathStyle = true` and `RequestChecksumCalculation.WHEN_REQUIRED` / `ResponseChecksumValidation.WHEN_REQUIRED` for MinIO S3 compatibility over HTTP (`http://minio:9000`). Both `docker-compose.yml` and `docker-compose.test.yml` already run `minio` on port `9000`; wire `Storage__Endpoint`, `Storage__AccessKey`, `Storage__SecretKey`, and `Storage__Bucket` on `api` (`depends_on: minio: condition: service_healthy`) and auto-ensure the private bucket exists on startup (with no public bucket policy).
   - **Thumbnails (`IThumbnailGenerator`):** Avoid `SixLabors.ImageSharp` `3.1.x` (flagged by `NU1902`/`NU1903` NuGet advisories under `TreatWarningsAsErrors`) and `4.x` (build-time license key). Use MIT-licensed `SkiaSharp` + `SkiaSharp.NativeAssets.Linux.NoDependencies` (exact version pinned in `docs/decisions/versions.md`) for 400 px max-dimension PNG/JPEG thumbnail resizing in pure Linux/Windows compatibility without native X11/fontconfig errors. For PDFs (`T04-02`), generate a clean fallback PDF badge PNG (or vector/bitmap icon) and document PDF rendering deferral in `docs/decisions/versions.md` as permitted by `P04-design-and-gate1.md` (`"or a PDF icon if rendering is unavailable, noted in versions.md"`).
2. **200 MB Multipart Uploads & 60 MB Rejection (`E2E-04-10`):**
   - `frontend/nginx.conf` already sets `client_max_body_size 250m;`, but ASP.NET Core defaults Kestrel `MaxRequestBodySize` (~28.6 MB) and `FormOptions.MultipartBodyLengthLimit` (128 MB). Both must be raised to `250 * 1024 * 1024` in `Program.cs` (plus `.DisableAntiforgery()` on `POST /api/files`) so `200 MB` AI/PSD/CDR uploads succeed and `60 MB` JPG uploads reach `FileValidators` to return `400 VALIDATION_FAILED` instead of `413 Payload Too Large`.
3. **`ProblemDetailsMapper` `403` Mapping for `ORDER_NOT_ASSIGNED` (`UT-04-22`, `E2E-04-12`):**
   - `ProblemDetailsMapper.cs` currently maps any code starting with `ORDER_` to `409 Conflict`. `ORDER_NOT_ASSIGNED` must be explicitly mapped to `403 Forbidden` before the `ORDER_*` wildcard, matching `docs/02-backend-guide.md` §7 (`403 | ORDER_NOT_ASSIGNED`) and `E2E-04-12`.
4. **`OrderStateMachine`, `IDepositPolicy`, `Proof`, and `ApprovalLog`:**
   - Keep all 18 declarations in `OrderStateMachine.Transitions` untouched so P01 `OrderStateMachineConsistencyTests` stays green.
   - Extend runtime `ActiveRules` with `start-design`, `upload-proof`, `mark-proof-shared`, and `log-design-decision` (keeping `Actions(Order, Role)` overload for P03 test compatibility while adding `Actions(Order, Role, Guid? userId, IDepositPolicy depositPolicy)` / `bool depositSatisfied`).
   - State guards (`ORDER_DEPOSIT_NOT_RECEIVED`, `ORDER_NOT_ASSIGNED`) appear in `BlockedActions`; input guards (`ORDER_PROOF_FILE_REQUIRED`, `ORDER_NOTES_REQUIRED`, `ORDER_REASON_REQUIRED`, `VALIDATION_FAILED`) run only in `Apply()` and never appear in `BlockedActions`.
   - `Proof` versions increment `1, 2, ...`, only the latest shared version becomes `IsApproved = true` on `Approved` (`UT-04-16`), and deleting an approved proof returns `409 ORDER_LOCKED` (`UT-04-17`).
5. **Authenticated Binary Downloads, Thumbnails & Playwright `<input type="file">`:**
   - Because JWT access tokens live in memory (not cookies for API requests), `<img src="/api/files/...">` and `<a href="/api/files/...">` fail with `401`. Fetch thumbnails and downloads via `authenticatedFetch` → `Blob` / `URL.createObjectURL` (revoking on unmount).
   - For `E2E-04-02` and `E2E-04-11`, place `data-testid="proof-upload"` directly on the `<input type="file">` element so Playwright's `page.getByTestId('proof-upload').setInputFiles(...)` targets the file input directly across all 4 viewports.

---

## 2. Exact Error Code & HTTP Status Verification

| Code | HTTP | Source in `P04` |
|---|---|---|
| `VALIDATION_FAILED` | `400` | File > 50 MB (JPG/PNG/PDF) or > 200 MB (AI/PSD/CDR), invalid extension/MIME (`.exe`), missing `ShareChannel` or `Decision` |
| `ORDER_PROOF_FILE_REQUIRED` | `400` | `upload-proof` with empty `FileIds` (`UT-04-05`) |
| `ORDER_NOTES_REQUIRED` | `400` | `log-design-decision` = `ChangesRequested` without notes (`UT-04-10`) |
| `ORDER_REASON_REQUIRED` | `400` | `log-design-decision` = `Rejected` without reason |
| `AUTH_FORBIDDEN` | `403` | Wrong role (`FirstManager` calling `start-design` or `Rejected`+`Cancel`), or unauthorized `GET /api/files/{id}` |
| `ORDER_NOT_ASSIGNED` | `403` | Designer calling `upload-proof` when `AssignedDesignerId != userId` or `null` (`UT-04-22`, `UT-04-23`, `E2E-04-12`) |
| `NOT_FOUND` | `404` | Unknown file, order, or designer ID |
| `ORDER_INVALID_TRANSITION` | `409` | `upload-proof`/`mark-proof-shared` while `AwaitingDesignApproval` (`UT-04-14`, `E2E-04-07`), `self-assign` on non-`DesignInProgress` or already-assigned order |
| `ORDER_DEPOSIT_NOT_RECEIVED` | `409` | `start-design` when `DepositGate == BeforeDesign` and `IDepositPolicy.IsSatisfied(order) == false` (`UT-04-03`, `UT-04-25`, `E2E-04-08`) |
| `ORDER_LOCKED` | `409` | Attempting to delete an approved proof (`UT-04-17`) |

---

## 3. Risks & Mitigations

- **Private MinIO bucket leaks:** Ensure `MinioFileStore` never sets a public-read ACL or anonymous bucket policy; verify via `GET /api/files/{id}` returning `401` unauthenticated and `403` for unauthorized roles (`SystemAdmin`, floor operators).
- **Designer price leaks:** `DesignQueueItemDto` contains zero money fields; `OrderDetailDto` keeps all 5 monetary properties under `[property: PriceField]`; UI never renders `order-total` or prices for `Designer`.
- **Test isolation across E2E:** `IdentitySeedService.ResetAsync` truncates `approval_logs`, `proofs`, and `stored_files` alongside order tables; `"order-awaiting-design-approval"` seeds both the DB rows and a valid JPEG object + thumbnail in MinIO so `proof-download` and gallery previews succeed immediately.
