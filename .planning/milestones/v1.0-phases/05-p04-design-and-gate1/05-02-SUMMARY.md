---
phase: 05-p04-design-and-gate1
plan: 02
subsystem: api
tags: [csharp, dotnet10, minio, awssdk-s3, skiasharp, efcore, design-queue, gate1, files]

requires:
  - phase: 05-p04-design-and-gate1
    plan: 01
    provides: StoredFile, Proof, ApprovalLog, IDepositPolicy, OrderStateMachine Gate 1 rules
provides:
  - IFileStore, IThumbnailGenerator, IFileRepository, FileValidator, UploadFile/GetFile/GetFileThumbnail handlers
  - IOrderRepository.FindDesignQueueAsync, DesignQueueItemDto (zero money fields), Gate 1 action handlers
  - OrderDetailDto extended with AssignedDesignerName, Proofs, ApprovalLogs, IDepositPolicy-driven BlockedActions
  - MinioFileStore (AWSSDK.S3 ForcePathStyle=true, private bucket), ThumbnailGenerator (SkiaSharp 400 px PNG + PDF icon fallback)
  - EF Core migration P04_DesignAndGate1 (stored_files, proofs, approval_logs) and IdentitySeedService.ResetAsync truncation
  - MasterDataSeedService order-awaiting-design-approval scenario with MinIO JPEG + thumbnail + Proof v1 + Telegram ApprovalLog
  - FilesEndpoints, DesignQueueEndpoints, OrdersEndpoints Gate 1 routes, 250 MB upload limits, ORDER_NOT_ASSIGNED -> 403 mapping
affects: [05-03, openapi-codegen, frontend-design-queue, frontend-proofs, e2e-p04]

tech-stack:
  added:
    - AWSSDK.S3 4.1.100.1
    - SkiaSharp 4.159.0
    - SkiaSharp.NativeAssets.Linux.NoDependencies 4.159.0
  patterns:
    - "Private S3/MinIO bucket with ForcePathStyle=true and owning-record authorization on GET /api/files/{id}"
    - "250 MB Kestrel/FormOptions limits paired with FileValidator 50 MB / 200 MB rules and executable signature checks"
    - "Backward-compatible 5-arg OrderDtoMapper.ToDetailDto overload preserved for P03 tests alongside 8-arg P04 overload"

key-files:
  created:
    - backend/src/Taza.Application/Files/IFileStore.cs
    - backend/src/Taza.Application/Files/IThumbnailGenerator.cs
    - backend/src/Taza.Application/Files/IFileRepository.cs
    - backend/src/Taza.Application/Features/Files/FileContracts.cs
    - backend/src/Taza.Application/Features/Files/FileValidators.cs
    - backend/src/Taza.Application/Features/Files/FileHandlers.cs
    - backend/src/Taza.Infrastructure/Storage/StorageOptions.cs
    - backend/src/Taza.Infrastructure/Storage/MinioFileStore.cs
    - backend/src/Taza.Infrastructure/Storage/ThumbnailGenerator.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/FileRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261218110120_P04_DesignAndGate1.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/20261218110120_P04_DesignAndGate1.Designer.cs
    - backend/src/Taza.Api/Endpoints/FilesEndpoints.cs
    - backend/src/Taza.Api/Endpoints/DesignQueueEndpoints.cs
    - backend/tests/Taza.Application.Tests/Features/Files/FileValidationTests.cs
    - backend/tests/Taza.Application.Tests/Features/Orders/DesignQueueQueryTests.cs
  modified:
    - docs/decisions/versions.md
    - backend/src/Taza.Application/Features/Orders/IOrderRepository.cs
    - backend/src/Taza.Application/Features/Orders/OrderCommands.cs
    - backend/src/Taza.Application/Features/Orders/OrderDtos.cs
    - backend/src/Taza.Application/Features/Orders/OrderValidators.cs
    - backend/src/Taza.Application/Features/Orders/OrderHandlers.cs
    - backend/src/Taza.Application/DependencyInjection.cs
    - backend/src/Taza.Infrastructure/Taza.Infrastructure.csproj
    - backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs
    - backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs
    - backend/src/Taza.Infrastructure/Persistence/Migrations/TazaDbContextModelSnapshot.cs
    - backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs
    - backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs
    - backend/src/Taza.Infrastructure/DependencyInjection.cs
    - backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs
    - backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs
    - backend/src/Taza.Api/Program.cs
    - docker-compose.yml
    - docker-compose.test.yml
    - backend/tests/Taza.Application.Tests/TestSupport/Fakes.cs
    - .planning/phases/05-p04-design-and-gate1/05-VALIDATION.md

key-decisions:
  - "Pinned AWSSDK.S3 4.1.100.1, SkiaSharp 4.159.0, and SkiaSharp.NativeAssets.Linux.NoDependencies 4.159.0 (zero NuGet audit warnings under TreatWarningsAsErrors); PDF uploads receive a generated 400 px PNG PDF-icon fallback documented in docs/decisions/versions.md."
  - "Registered IDepositPolicy -> DefaultDepositPolicy in Taza.Application.DependencyInjection so Application DI and tests share the same policy resolution."
  - "Evaluated OrderStateMachine.Apply before file-ID existence checks in UploadProofHandler so unauthorized designers hit 403 ORDER_NOT_ASSIGNED cleanly."

patterns-established:
  - "All Gate 1 request records in OrdersEndpoints and DesignQueueEndpoints default fields to null so missing parameters trigger domain/FluentValidation errors rather than JSON deserialization 400s under RespectRequiredConstructorParameters."

requirements-completed: []

duration: 33min
completed: 2026-12-18
status: complete
---

# Phase 5 Plan 02: Wave 2 — MinIO Storage, Thumbnails, Design Queue & API Summary

**Private `AWSSDK.S3` MinIO storage, `SkiaSharp` 400 px PNG thumbnailing (with PDF icon fallback), `FileValidator`, `DesignQueue` + Gate 1 handlers/endpoints, `P04_DesignAndGate1` EF Core migration, `ORDER_NOT_ASSIGNED -> 403`, 250 MB upload limits, and `order-awaiting-design-approval` seed verified across 123 backend tests**

## Performance

- **Duration:** ~33 min
- **Started:** 2026-12-18T10:34:00Z
- **Completed:** 2026-12-18T11:07:00Z
- **Tasks:** 3
- **Files created/modified:** 37 files + `05-VALIDATION.md`

## Accomplishments

- **Task 1 (`05-02-01` — TDD):** Wrote `FileValidationTests` (`UT-04-18..20`) first, confirmed RED compile failure (`CS0234`), then implemented `IFileStore`, `IThumbnailGenerator`, `IFileRepository`, `FileContracts`, `FileValidator` (50 MB `.jpg`/`.jpeg`/`.png`/`.pdf`, 200 MB `.ai`/`.psd`/`.cdr`, MZ/ELF/shebang executable signature rejection), `UploadFileHandler`/`GetFileHandler`/`GetFileThumbnailHandler`, and `Fakes.cs` stubs.
- **Task 2 (`05-02-02` — TDD):** Wrote `DesignQueueQueryTests` (`UT-04-21` + zero-money-fields + `me`-filter checks) first, confirmed RED compile failure (`CS0246`), then implemented `IOrderRepository.FindDesignQueueAsync`, `DesignQueueItemDto` (zero monetary fields), `OrderDetailDto` extensions (`AssignedDesignerName`, `Proofs`, `ApprovalLogs`, `IDepositPolicy` `BlockedActions` preserving 5-arg `ToDetailDto`), Gate 1 handlers (`StartDesignHandler`, `UploadProofHandler`, `MarkProofSharedHandler`, `LogDesignDecisionHandler` with `Reason = command.Reason ?? command.Notes`, `SelfAssignOrderHandler`, `ListDesignQueueHandler`), `AttachmentIds` handling on create/update, and DI registrations.
- **Task 3 (`05-02-03`):** Added `AWSSDK.S3` `4.1.100.1`, `SkiaSharp` `4.159.0`, and `SkiaSharp.NativeAssets.Linux.NoDependencies` `4.159.0` with zero NuGet audit warnings; implemented `MinioFileStore` (private bucket, `ForcePathStyle = true`), `ThumbnailGenerator` (400 px PNG + PDF icon fallback), `TazaDbContext` (`stored_files`, `proofs`, `approval_logs`, updated `specificationsComparer` for `AttachmentIds`), `FileRepository`, `OrderRepository`, `P04_DesignAndGate1` migration (file-scoped namespace + LF endings), `IdentitySeedService.ResetAsync` table truncation, `MasterDataSeedService` `"order-awaiting-design-approval"` with real MinIO JPEG + thumbnail, `ProblemDetailsMapper` (`ORDER_NOT_ASSIGNED` -> `403`), `FilesEndpoints`, `DesignQueueEndpoints`, `OrdersEndpoints` Gate 1 routes, 250 MB Kestrel/FormOptions limits in `Program.cs`, and `Storage__*` env + `minio` dependency in `docker-compose*.yml`.

## Task Commits

Skipped git commits per orchestrator instruction — all Wave 2 files are verified on disk and ready for orchestrator commit:

1. **Task 1 (05-02-01): File Contracts, FileValidator & FileValidationTests** - pending orchestrator commit
2. **Task 2 (05-02-02): Design Queue, Self-Assign, Gate 1 Handlers & DesignQueueQueryTests** - pending orchestrator commit
3. **Task 3 (05-02-03): MinIO Storage, SkiaSharp Thumbnails, Migration, Endpoints & Seed** - pending orchestrator commit

## Decisions Made

- Pinned `AWSSDK.S3` `4.1.100.1`, `SkiaSharp` `4.159.0`, and `SkiaSharp.NativeAssets.Linux.NoDependencies` `4.159.0` in `Taza.Infrastructure.csproj` and `docs/decisions/versions.md`.
- Registered `IDepositPolicy -> DefaultDepositPolicy` in `Taza.Application/DependencyInjection.cs` so Application-layer tests and runtime DI share a single registration.
- Evaluated `OrderStateMachine.Apply` before file-ID existence checks in `UploadProofHandler` so non-assigned designers always receive `403 ORDER_NOT_ASSIGNED`.

## Deviations from Plan

None - plan executed cleanly following strict Red -> Green TDD.

## Issues Encountered

None.

## Self-Check: PASSED

- `dotnet build backend/Taza.sln --disable-build-servers -m:1`: succeeded with 0 warnings, 0 errors.
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1 --filter "Phase=P04"`: 21 `Taza.Domain.Tests` passed, 6 `Taza.Application.Tests` passed (all 25 `UT-04-01..25` + 2 additional `DesignQueueQueryTests` assertions).
- `dotnet test backend/Taza.sln --no-build --disable-build-servers -m:1`: 51/51 `Taza.Domain.Tests` passed, 72/72 `Taza.Application.Tests` passed (123/123 total).
- `dotnet format backend/Taza.sln --verify-no-changes --no-restore`: exited `0`.

## Next Phase Readiness

- Ready for Wave 3 (`05-03-PLAN.md`): OpenAPI `schema.d.ts` regeneration, frontend Design Queue / Proof Gallery / AllowedActions UI, i18n keys (`en.json`/`am.json`), and 4-viewport Playwright `E2E-04-01..12` suite against the running Compose stack.
