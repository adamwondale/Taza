# Phase 5: P04 - Design and Client Design Approval (Gate 1) - Pattern Map

**Mapped:** 2026-12-18
**Files analyzed:** 34 new/modified files (Backend Domain, Application, Infrastructure, API, Unit Tests, Infra/Nginx, Frontend, E2E)
**Analogs found:** 26 / 34 (8 new pattern types noted under No Analog Found)

---

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|---|---|---|---|---|
| `backend/src/Taza.Domain/Orders/Order.cs` | model (aggregate root, modify) | CRUD + state-machine | `backend/src/Taza.Domain/Orders/Order.cs` | exact |
| `backend/src/Taza.Domain/Orders/OrderEnums.cs` | model (enums, modify) | — | `backend/src/Taza.Domain/Orders/OrderEnums.cs` | exact |
| `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` | engine (modify) | transform | `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` | exact |
| `backend/src/Taza.Domain/Orders/Proof.cs` | model (child entity) | append-only / versioned | `backend/src/Taza.Domain/Orders/OrderStatusHistory.cs` | exact |
| `backend/src/Taza.Domain/Orders/ApprovalLog.cs` | model (child entity) | append-only | `backend/src/Taza.Domain/Orders/OrderStatusHistory.cs` | exact |
| `backend/src/Taza.Domain/Orders/IDepositPolicy.cs` | domain policy interface | transform | _None_ | no-analog |
| `backend/src/Taza.Domain/Files/StoredFile.cs` | model (entity) | CRUD / file-I/O | `backend/src/Taza.Domain/Orders/OrderStatusHistory.cs` | role-match |
| `backend/src/Taza.Application/Files/IFileStore.cs` | service interface | file-I/O | _None_ | no-analog |
| `backend/src/Taza.Application/Files/IThumbnailGenerator.cs` | service interface | transform | _None_ | no-analog |
| `backend/src/Taza.Application/Features/Files/FileCommands.cs` / `FileDtos.cs` / `FileValidators.cs` / `FileHandlers.cs` | vertical slice (files) | file-I/O | `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` | role-match |
| `backend/src/Taza.Application/Features/Orders/OrderCommands.cs` | command/query DTOs (modify) | request-response | `backend/src/Taza.Application/Features/Orders/OrderCommands.cs` | exact |
| `backend/src/Taza.Application/Features/Orders/OrderDtos.cs` | output DTOs (modify) | request-response | `backend/src/Taza.Application/Features/Orders/OrderDtos.cs` | exact |
| `backend/src/Taza.Application/Features/Orders/OrderValidators.cs` | validator (modify) | transform | `backend/src/Taza.Application/Features/Orders/OrderValidators.cs` | exact |
| `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` | service/handler (modify) | CRUD + state-machine | `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` | exact |
| `backend/src/Taza.Application/Features/Orders/IOrderRepository.cs` | repository interface (modify) | CRUD | `backend/src/Taza.Application/Features/Orders/IOrderRepository.cs` | exact |
| `backend/src/Taza.Application/DependencyInjection.cs` | config (modify) | — | `backend/src/Taza.Application/DependencyInjection.cs` | exact |
| `backend/src/Taza.Infrastructure/Storage/MinioFileStore.cs` | service (S3/MinIO) | file-I/O | _None_ | no-analog |
| `backend/src/Taza.Infrastructure/Storage/ThumbnailGenerator.cs` | service (image/PDF) | transform | _None_ | no-analog |
| `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | config/ORM (modify) | CRUD | `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs` | repository (modify) | CRUD | `backend/src/Taza.Infrastructure/Persistence/Repositories/OrderRepository.cs` | exact |
| `backend/src/Taza.Infrastructure/Persistence/Migrations/*_P04_DesignAndGate1.cs` | migration | — | `backend/src/Taza.Infrastructure/Persistence/Migrations/` | exact |
| `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | seed service (modify) | CRUD | `backend/src/Taza.Infrastructure/Persistence/MasterDataSeedService.cs` | exact |
| `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | seed/reset (modify) | batch | `backend/src/Taza.Infrastructure/Auth/IdentitySeedService.cs` | exact |
| `backend/src/Taza.Infrastructure/DependencyInjection.cs` | config (modify) | — | `backend/src/Taza.Infrastructure/DependencyInjection.cs` | exact |
| `backend/src/Taza.Api/Endpoints/FilesEndpoints.cs` | endpoint | file-I/O | `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | role-match |
| `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | endpoint (modify) | request-response | `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | exact |
| `backend/src/Taza.Api/Endpoints/DesignQueueEndpoints.cs` | endpoint | request-response | `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` | exact |
| `backend/src/Taza.Api/Program.cs` | config (modify) | — | `backend/src/Taza.Api/Program.cs` | exact |
| `docker-compose.yml` & `docker-compose.test.yml` | infra config (modify) | — | `docker-compose.yml`, `docker-compose.test.yml` | exact |
| `backend/tests/Taza.Domain.Tests/Orders/*.cs` & `Taza.Application.Tests/...` | test | — | `backend/tests/Taza.Domain.Tests/Orders/OrderStateMachineTests.cs` | exact |
| `frontend/src/api/files.ts` & `frontend/src/api/orders.ts` | API client | file-I/O + request-response | `frontend/src/api/orders.ts`, `frontend/src/api/session.ts` | role-match |
| `frontend/src/components/AllowedActions.tsx` | component (modify) | event-driven | `frontend/src/components/AllowedActions.tsx` | exact |
| `frontend/src/components/ProofUploadPanel.tsx` / `ProofGallery.tsx` | component | file-I/O + UI | _None_ | no-analog |
| `frontend/src/pages/orders/show.tsx` | component (page, modify) | request-response | `frontend/src/pages/orders/show.tsx` | exact |
| `frontend/src/pages/design-queue/index.tsx` | component (page) | CRUD | `frontend/src/pages/orders/index.tsx`, `frontend/src/components/ResponsiveList.tsx` | exact |
| `frontend/src/App.tsx`, `AppLayout.tsx`, `accessControl.ts` | route/nav/auth (modify) | — | `frontend/src/App.tsx`, `AppLayout.tsx`, `accessControl.ts` | exact |
| `frontend/e2e/tests/p04-design.spec.ts` | E2E test | — | `frontend/e2e/tests/p03-orders.spec.ts` | exact |

---

## Pattern Assignments

### 1. Backend Domain (`backend/src/Taza.Domain/`)

#### `Orders/Order.cs` & `Orders/OrderEnums.cs`
**Analogs:** `backend/src/Taza.Domain/Orders/Order.cs` (lines 5–210), `backend/src/Taza.Domain/Orders/OrderEnums.cs` (lines 1–56)

- **Existing P04-ready properties on `Order.cs`** (lines 43, 47, 29, 55, 61):
  - `DesignRevisions` (`int`, initialized `0`), `AssignedDesignerId` (`Guid?`), `PreviousStatus` (`OrderStatus?`), `RowVersion` (`int`, incremented inside `TransitionTo` at line 200), `History` (`List<OrderStatusHistory>`).
  - Add child collections matching `Lines` and `History` (`Order.cs` lines 59–61):
    ```csharp
    public List<Proof> Proofs { get; private set; } = [];
    public List<ApprovalLog> ApprovalLogs { get; private set; } = [];
    ```
- **Mutation methods on `Order.cs`** (internal/public returning `Result` or called by `OrderStateMachine.Apply`):
  - Keep `private set` on `AssignedDesignerId`, `DesignRevisions`, etc., and mutate via controlled methods alongside `TransitionTo` (`Order.cs` lines 189–210).
- **`OrderEnums.cs`**: add exact names from `docs/02-backend-guide.md` lines 62–63 (camelCase JSON via `JsonStringEnumConverter(JsonNamingPolicy.CamelCase)` in `Program.cs` line 70):
  ```csharp
  public enum ClientDecision { Approved, ChangesRequested, Rejected }
  public enum ShareChannel { Telegram, WhatsApp, FlashDrive, InPerson, Email }
  public enum ApprovalGate { Design, Sample }
  public enum DesignRejectOutcome { Hold, Cancel }
  ```

#### `Orders/OrderStateMachine.cs`
**Analog:** `backend/src/Taza.Domain/Orders/OrderStateMachine.cs` (lines 6–319)

- **CRITICAL — Preserve `Transitions` metadata (`OrderStateMachine.cs` lines 57–58, 183–316):**
  `OrderStateMachineConsistencyTests` (`backend/tests/Taza.Application.Tests/Common/Auth/OrderStateMachineConsistencyTests.cs` lines 10–82) validates that every non-system key in `OrderStateMachine.Transitions` matches `PermissionMatrix.RolesWith(permission)` in `PermissionMatrix.cs`. The 4 P04 transitions (`start-design`, `upload-proof`, `mark-proof-shared`, `log-design-decision`) are **already declared** in `BuildTransitions()` (`OrderStateMachine.cs` lines 193–220):
  - `start-design`: `PendingReview -> DesignInProgress`, roles `SecondManager` (`Permissions.OrdersStartDesign`).
  - `upload-proof`: `DesignInProgress -> ProofUploaded`, roles `Designer, SecondManager` (`Permissions.OrdersUploadProof`).
  - `mark-proof-shared`: `ProofUploaded -> AwaitingDesignApproval`, roles `FirstManager, SecondManager` (`Permissions.OrdersLogDecision`).
  - `log-design-decision`: `AwaitingDesignApproval -> DesignApproved` (or `DesignInProgress` on `changesRequested`, `OnHold`/`Cancelled` on `rejected`), roles `FirstManager, SecondManager` (`Permissions.OrdersLogDecision`).
- **Extend `OrderActionContext` & `ActiveRule` without breaking P03 callers** (`OrderStateMachine.cs` lines 6–10, 35–41, 65–145):
  - P03 unit tests (`OrderStateMachineTests.cs` lines 35–203) call `OrderStateMachine.Actions(order, role)` and `new OrderActionContext(role, userId, at, reason)`. Keep optional parameters / overloads so all P03 tests compile unchanged:
    ```csharp
    public static OrderActionsResult Actions(Order order, Role role) =>
        Actions(order, role, userId: null, depositSatisfied: true);

    public static OrderActionsResult Actions(
        Order order,
        Role role,
        Guid? userId,
        bool depositSatisfied)
    ```
  - **State guards vs. input guards** (`docs/02-backend-guide.md` lines 100–103):
    - *State guards* depend on stored data and affect both `Apply()` and `Actions()` (`BlockedActions`):
      - `start-design`: if `!depositSatisfied` → `DomainError("ORDER_DEPOSIT_NOT_RECEIVED", ...)` (`UT-04-03`, `UT-04-25`, `E2E-04-08`).
      - `upload-proof`: if `role == Role.Designer && (userId is null || order.AssignedDesignerId != userId)` → `DomainError("ORDER_NOT_ASSIGNED", ...)` (`UT-04-22`, `UT-04-23`, `E2E-04-12`). `SecondManager` bypasses this guard (`UT-04-24`).
    - *Input guards* are checked only in `Apply()` (never in `BlockedActions`):
      - `upload-proof`: `FileIds` empty → `ORDER_PROOF_FILE_REQUIRED` (`UT-04-05`).
      - `mark-proof-shared`: missing `ShareChannel` → `VALIDATION_FAILED`.
      - `log-design-decision`:
        - `ChangesRequested` with blank notes → `ORDER_NOTES_REQUIRED` (`UT-04-10`). Increments `DesignRevisions`, moves to `DesignInProgress` (`UT-04-09`).
        - `Rejected` with blank reason → `ORDER_REASON_REQUIRED`. Outcome `Cancel` by `FirstManager` → `AUTH_FORBIDDEN` (`UT-04-13`, since `cancel` is `SecondManager` only); outcome `Cancel` by `SecondManager` → `Cancelled` (`UT-04-12`); outcome `Hold` → `OnHold` with `PreviousStatus = AwaitingDesignApproval` (`UT-04-11`).
        - `Approved` → `DesignApproved` (`UT-04-08`), flags latest shared `Proof` as `IsApproved = true` (`UT-04-16`).
- **Role-permission mapping check (`PermissionMatrix.cs` lines 12–33, 28):**
  - `orders.start-design`: `SecondManager` only.
  - `orders.upload-proof`: `Designer`, `SecondManager`.
  - `orders.log-decision`: `FirstManager`, `SecondManager`.
  - `orders.cancel`: `SecondManager` only.
  - `orders.view`: `FirstManager`, `SecondManager`, `Designer`, `Accountant`.
  - `prices.view`: `FirstManager`, `SecondManager`, `Accountant` (NOT `Designer`).

#### `Orders/Proof.cs` & `Orders/ApprovalLog.cs` & `Files/StoredFile.cs`
**Analog:** `backend/src/Taza.Domain/Orders/OrderStatusHistory.cs` (lines 3–44)

- Private parameterless constructor, `private set` properties, `Id = Guid.CreateVersion7()`, `internal static Create(...)` factory returning domain entity or `Result<T>`:
  ```csharp
  public sealed class OrderStatusHistory
  {
      private OrderStatusHistory() { }
      public Guid Id { get; private set; }
      public Guid OrderId { get; private set; }
      ...
      internal static OrderStatusHistory Create(...) => new() { Id = Guid.CreateVersion7(), ... };
  }
  ```
- For `Proof.cs`: track `Version` (`1, 2, ...`), `UploadedBy`, `FileIds` (`IReadOnlyList<Guid>`), `IsApproved`, `CreatedAt`. Trying to delete an approved proof returns `Result.Failure(new DomainError("ORDER_LOCKED", ...))` (`UT-04-17`).

---

### 2. Backend Application (`backend/src/Taza.Application/`)

#### `Features/Orders/OrderDtos.cs`
**Analog:** `backend/src/Taza.Application/Features/Orders/OrderDtos.cs` (lines 54–183)

- Extend `OrderDetailDto` (lines 54–84) with `AssignedDesignerName`, `Proofs` (`IReadOnlyList<ProofDto>`), and `ApprovalLogs` (`IReadOnlyList<ApprovalLogDto>`).
- **Preserve `[property: PriceField]` redaction** (`OrderDtos.cs` lines 15–16, 48–50, 76–78; `PriceFieldJsonTypeInfoModifier.cs` lines 11–34):
  - Never branch on `prices.view` in `OrderDtoMapper`; only tag monetary properties with `[property: PriceField]`.
- Pass `currentUser.UserId` and `depositPolicy.IsSatisfied(order)` into `OrderStateMachine.Actions(...)` inside `OrderDtoMapper.ToDetailDto` (lines 120–122) so `AllowedActions` and `BlockedActions` accurately reflect `ORDER_DEPOSIT_NOT_RECEIVED` and `ORDER_NOT_ASSIGNED`.

#### `Features/Orders/OrderHandlers.cs` & `Features/Files/FileHandlers.cs`
**Analogs:** `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` (lines 9–112, 330–394), `backend/src/Taza.Application/Features/Orders/IOrderRepository.cs` (lines 5–33)

- Keep `OrderErrors` static catalog (`OrderHandlers.cs` lines 9–25) and `OrderHandlerSupport.ExecuteActionAsync` pattern (`OrderHandlers.cs` lines 58–111):
  1. Check `currentUser.HasPermission(...)`, `currentUser.UserId`, `currentUser.Role` → `OrderErrors.Forbidden` (`AUTH_FORBIDDEN`).
  2. Run inside `unitOfWork.WithTransactionAsync(...)`.
  3. Load aggregate via `orders.FindByIdAsync(orderId, ct)` → `OrderErrors.NotFound`.
  4. Check `rowVersion` if provided → `OrderErrors.ConcurrencyConflict`.
  5. Validate referenced IDs (e.g., `AssignedDesignerId` is an active `Role.Designer` user; `FileIds` exist and belong to order or unattached upload by actor) and run domain `order.Apply(...)` / `order.SelfAssign(...)`.
  6. `await unitOfWork.SaveChangesAsync(ct)` catching `ConcurrencyConflictException` → `OrderErrors.ConcurrencyConflict`.
  7. Return `await OrderHandlerSupport.BuildDetailDtoAsync(...)`.
- For `OrderRepository` (`IOrderRepository.cs`), add `FindDesignQueueAsync(string assigneeFilter, Guid currentUserId, CancellationToken ct)` returning `OrderStatus.DesignInProgress` orders filtered by `me` (`AssignedDesignerId == currentUserId`), `unassigned` (`AssignedDesignerId == null`), or `all`, ordered by `Deadline` then `OrderNo` (`UT-04-21`).
- Register all new handlers (`StartDesignHandler`, `UploadProofHandler`, `MarkProofSharedHandler`, `LogDesignDecisionHandler`, `SelfAssignOrderHandler`, `ListDesignQueueHandler`, `UploadFileHandler`, `GetFileHandler`, `GetFileThumbnailHandler`) in `backend/src/Taza.Application/DependencyInjection.cs` (lines 15–52).

#### `Features/Files/FileValidators.cs`
**Analog:** `backend/src/Taza.Application/Features/Orders/OrderValidators.cs` (lines 7–83)

- Pure validation class (testable directly in `FileValidationTests` for `UT-04-18..20` without HTTP/MinIO):
  - Allowed extensions & max byte limits (`docs/phases/P04-design-and-gate1.md` T04-01):
    - `.jpg`, `.jpeg`, `.png`, `.pdf` → `<= 50 * 1024 * 1024` (50 MB)
    - `.ai`, `.psd`, `.cdr` → `<= 200 * 1024 * 1024` (200 MB)
    - All other extensions (e.g., `.exe`) or oversized files → `VALIDATION_FAILED` (`400`).
  - Also validate declared MIME / magic bytes where applicable so `.exe` renamed or non-allowed types fail reliably (`UT-04-20`).

---

### 3. Backend Infrastructure (`backend/src/Taza.Infrastructure/`)

#### `Persistence/TazaDbContext.cs` & `Repositories/OrderRepository.cs`
**Analogs:** `backend/src/Taza.Infrastructure/Persistence/TazaDbContext.cs` (lines 15–256), `OrderRepository.cs` (lines 9–125)

- Add `DbSet<StoredFile> Files => Set<StoredFile>();`, `DbSet<Proof> Proofs => Set<Proof>();`, `DbSet<ApprovalLog> ApprovalLogs => Set<ApprovalLog>();`.
- Follow exact EF Core conventions (`TazaDbContext.cs` lines 176–255):
  - `.ToTable("stored_files")` (or `"files"`), `.ToTable("proofs")`, `.ToTable("approval_logs")`
  - `HasKey(x => x.Id); Property(x => x.Id).ValueGeneratedNever();`
  - Enum conversions: `.HasConversion<string>().HasMaxLength(32)`
  - `Proof.FileIds`: `Guid[]` or `jsonb` with `ValueComparer` (matching `OrderLine.SizeBreakdown` at `TazaDbContext.cs` lines 171–174, 232–239) or normalized `proof_files` join.
  - `OrderRepository.FindByIdAsync` (`OrderRepository.cs` lines 9–14): include `.Include(x => x.Proofs.OrderBy(p => p.Version))` and `.Include(x => x.ApprovalLogs.OrderBy(a => a.CreatedAt))` with `.AsSplitQuery()`.
- **Startup migrations (`Program.cs` lines 111–141):** `db.Database.MigrateAsync()` already runs automatically on startup when `Database:MigrateOnStartup` is `true` (both Development and Testing).

#### `Persistence/MasterDataSeedService.cs` & `Auth/IdentitySeedService.cs`
**Analogs:** `MasterDataSeedService.cs` (lines 40–129), `IdentitySeedService.cs` (lines 51–78)

- **`MasterDataSeedService.SeedScenarioAsync`** (lines 40–51): add `"order-awaiting-design-approval"` case creating an order in `AwaitingDesignApproval` with `AssignedDesignerId = designer1.Id`, an uploaded `Proof` (v1), and a share `ApprovalLog` row (Telegram), returning `{ clientId, orderId, orderNo, proofId }`.
- **CRITICAL — `IdentitySeedService.ResetAsync`** (lines 54–71): update the `TRUNCATE TABLE ... RESTART IDENTITY;` SQL statement to include the new P04 tables (`approval_logs, proofs, stored_files`) alongside `order_status_histories, order_lines, orders, ...` so `/api/test/reset` cleanly wipes all P04 data between E2E tests.

#### `DependencyInjection.cs`
**Analog:** `backend/src/Taza.Infrastructure/DependencyInjection.cs` (lines 21–72)

- Bind `MinioOptions` / `StorageOptions` (endpoint, accessKey, secretKey, bucket) from `IConfiguration` and register `IFileStore` (`MinioFileStore`), `IThumbnailGenerator` (`ThumbnailGenerator`), `IFileRepository`, and `IDepositPolicy` (`DefaultDepositPolicy`).

---

### 4. Backend API & Infra (`backend/src/Taza.Api/`, `docker-compose*.yml`, `frontend/nginx.conf`)

#### `Endpoints/FilesEndpoints.cs`, `Endpoints/OrdersEndpoints.cs`, `Endpoints/DesignQueueEndpoints.cs`
**Analog:** `backend/src/Taza.Api/Endpoints/OrdersEndpoints.cs` (lines 9–201)

- Group endpoints with `.RequireAuthorization(Permissions....)`, `.WithName(...)`, `.Produces<...>()` / `.ProducesProblem(...)`, and map `Result<T>` via `ProblemDetailsMapper.ToResult(result.Error!)` (`ProblemDetailsMapper.cs` lines 10–79):
  - Notice `ProblemDetailsMapper.MapStatusCode` (lines 59–78) already maps:
    - `VALIDATION_FAILED` and `*_REQUIRED` (including `ORDER_PROOF_FILE_REQUIRED`, `ORDER_NOTES_REQUIRED`) → `400`
    - `AUTH_FORBIDDEN` → `403`
    - `NOT_FOUND` → `404`
    - `CONCURRENCY_CONFLICT` and `ORDER_*` (including `ORDER_DEPOSIT_NOT_RECEIVED`, `ORDER_INVALID_TRANSITION`, `ORDER_LOCKED`) → `409`
    - **ADDITION NEEDED in `ProblemDetailsMapper.cs` line 70/74:** `ORDER_NOT_ASSIGNED` starts with `ORDER_`, so the wildcard `_ when code.StartsWith("ORDER_")` would return `409` unless explicitly mapped to `StatusCodes.Status403Forbidden`! Check `docs/02-backend-guide.md` line 159 & `E2E-04-12`: `ORDER_NOT_ASSIGNED` **MUST** return `403`!
- Multipart endpoint pattern for `POST /api/files`:
  - Accept `IFormFile file` (with `.DisableAntiforgery()` on Minimal API endpoint, since auth is JWT Bearer and endpoints use `AllowAnonymous`? No — `.RequireAuthorization()` + `.DisableAntiforgery()` is standard for Minimal API multipart endpoints in ASP.NET Core 8–10 when using Bearer auth).
- **CRITICAL — Upload body size limits (`frontend/nginx.conf`, `Program.cs`):**
  - `frontend/nginx.conf` line 8 **already has** `client_max_body_size 250m;` — no nginx change required.
  - **`Program.cs` MUST raise Kestrel & Multipart limits** (defaults are ~28.6 MB for Kestrel `MaxRequestBodySize` and 128 MB for `FormOptions.MultipartBodyLengthLimit`). Configure `builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 250 * 1024 * 1024);` and `builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 250 * 1024 * 1024);` (plus `[RequestSizeLimit(250 * 1024 * 1024)]` or endpoint metadata) so 200 MB AI/PSD/CDR uploads succeed and 60 MB JPG uploads reach `FileValidators` and return `400 VALIDATION_FAILED` (`E2E-04-10`) instead of Kestrel `413 Payload Too Large`!
- **`docker-compose.yml` & `docker-compose.test.yml`:**
  - Both already define `minio` (`infra/minio/Dockerfile`, port `9000`) with `MINIO_ROOT_USER` / `MINIO_ROOT_PASSWORD` (`docker-compose.yml` lines 19–35, `docker-compose.test.yml` lines 19–32).
  - Add `Storage__Endpoint: http://minio:9000`, `Storage__AccessKey`, `Storage__SecretKey`, `Storage__Bucket` to the `api` service environment and add `minio: condition: service_healthy` to `api.depends_on` in both compose files.
  - Ensure `MinioFileStore` (or startup hosted initializer) creates the private bucket if missing (`Exit checklist`: "MinIO bucket created by compose; files not publicly readable").

---

### 5. Frontend (`frontend/src/`) & E2E (`frontend/e2e/`)

#### `api/files.ts`, `api/orders.ts`, `api/contracts.ts`
**Analogs:** `frontend/src/api/orders.ts` (lines 12–59), `frontend/src/api/session.ts` (lines 156–188), `frontend/src/api/contracts.ts` (lines 218–318)

- **CRITICAL — Multipart & Binary Download via `authenticatedFetch` (`session.ts` lines 156–188):**
  - `orders.ts` line 15 hard-codes `'Content-Type': 'application/json'`. For `uploadFile(file: File)` (`POST /api/files`), pass a `FormData` body directly to `authenticatedFetch(new Request(..., { method: 'POST', body: formData }))` **without** setting a `Content-Type` header so `fetch` adds the multipart boundary automatically.
  - For `GET /api/files/{id}` (download) and `GET /api/files/{id}/thumbnail` (preview), `<img src="/api/files/...">` will **not** include the in-memory `Authorization: Bearer` header (`session.ts` lines 10, 168). Create a helper using `authenticatedFetch` → `response.blob()` → `URL.createObjectURL(blob)` (revoked on unmount) for thumbnails/previews and anchor-click download for `proof-download` (`E2E-04-03`).
- **`contracts.ts`**: add `ClientDecision`, `ShareChannel`, `DesignRejectOutcome`, `StoredFile`, `Proof`, `ApprovalLog`, `DesignQueueFilter`, and extend `OrderDetail` with `assignedDesignerName`, `proofs`, `approvalLogs`. (Keep `npm run gen:api` compatible once backend `/openapi/v1.json` is updated.)
- **Designer list for `start-design` picker (`UsersEndpoints.cs` line 13):**
  - `GET /api/users?role=designer&isActive=true` already allows `SecondManager` (since `SecondManager` has `Permissions.All`, which includes `Permissions.UsersManage`). Reuse `listUsers(new URLSearchParams({ role: 'designer', isActive: 'true', pageSize: '100' }))` from `frontend/src/api/users.ts`!

#### `App.tsx`, `components/AppLayout.tsx`, `providers/accessControl.ts`
**Analogs:** `frontend/src/App.tsx` (lines 31–40, 113–120), `frontend/src/components/AppLayout.tsx` (lines 13–22), `frontend/src/providers/accessControl.ts` (lines 5–14)

- Add `'design-queue': 'orders.upload-proof'` to `resources` in `accessControl.ts` (line 8–14) so only `Designer` and `SecondManager` see the Design Queue nav link and route (`App.tsx` `<RequireResource resource="design-queue">`, `AppLayout.tsx` `navigation` array with `HighlightOutlined` / `FormatPainterOutlined` icon).
- Keep `nav.designQueue` in both `en.json` and `am.json` (100% key parity enforced by Vitest `i18n.test.ts`).

#### `components/AllowedActions.tsx` & `pages/orders/show.tsx` & `pages/design-queue/index.tsx`
**Analogs:** `frontend/src/components/AllowedActions.tsx` (lines 16–176), `frontend/src/pages/orders/show.tsx` (lines 58–347), `frontend/src/pages/orders/index.tsx` (lines 34–353), `frontend/src/components/ResponsiveList.tsx` (lines 16–43)

- **`AllowedActions.tsx`**:
  - Already uses responsive `Modal` (`>= 768px`) / bottom `Drawer` (`< 768px`) (`AllowedActions.tsx` lines 152–173), `action-${action}` test IDs (line 130), and disabled `blockedActions` with `data-testid="action-blocked-reason"` translating `errors.${blocked.code}` (lines 136–149 — already handles `ORDER_DEPOSIT_NOT_RECEIVED` for `E2E-04-08` once translated in `en.json`/`am.json`!).
  - Replace the generic immediate `executeAction` call for P04 actions (`start-design`, `upload-proof`, `mark-proof-shared`, `log-design-decision`) with dedicated interactive forms inside the same `Modal` / bottom `Drawer` pattern.
  - Note for `log-design-decision`: conditionally hide or disable the `Cancel` outcome option in `decision-outcome` unless `user?.permissions.includes('orders.cancel')` (`SecondManager` only, matching `UT-04-13`).
- **`pages/orders/show.tsx`**:
  - Add Design section showing `design-revisions` (`order.designRevisions`), assigned designer name, `self-assign` button (when `order.status === 'designInProgress' && !order.assignedDesignerId && user?.role === 'designer'`), and the Proof Gallery (`proof-version-${proof.version}`, authenticated thumbnail, `proof-download`, `proof-approved-tag` when `proof.isApproved`).
  - Render Share & Decision `approvalLogs` details in the Design / Timeline section (channel, client contact, notes, evidence link) so `E2E-04-03` finds channel and contact in the timeline.
- **`pages/design-queue/index.tsx`**:
  - Container `data-testid="design-queue"`, `<Segmented>` or `<Tabs>` for `mine` / `unassigned` / `all` (with `mine` default for `Designer`, `all` or `unassigned` for `SecondManager`), `<ResponsiveList>` switching `Table` (`>= 768px`) to stacked `<Card>` (`< 768px`), displaying deadline (`<DualDate>`), client, latest revision notes, and `data-testid="self-assign"` button on unassigned items.

#### `frontend/e2e/tests/p04-design.spec.ts`
**Analog:** `frontend/e2e/tests/p03-orders.spec.ts` (lines 1–427)

- Follow exact structure: `resetDb(request)` in `beforeEach`, `seed(request, 'order-pending-printing')` / `seed(request, 'order-awaiting-design-approval')`, `apiAs(request, role)`, `loginAs(page, role)`, `expectProblem(response, status, code)`, `expectNoHorizontalScroll(page)`.
- Add `frontend/e2e/fixtures/proof.jpg` (small valid JPEG for `E2E-04-02` / `E2E-04-11`); for `E2E-04-10` (60 MB JPG rejection), construct a 60 MB `Buffer` with JPEG header bytes in-memory inside the Playwright API test rather than committing a 60 MB binary fixture to git.

---

## Shared Patterns

### Permission + Transaction + State Machine + Error Mapping
**Source:** `backend/src/Taza.Application/Features/Orders/OrderHandlers.cs` (lines 58–111) & `backend/src/Taza.Api/Errors/ProblemDetailsMapper.cs` (lines 59–79)
**Apply to:** All P04 Order/File/DesignQueue handlers & endpoints
- Permission check (`ICurrentUser.HasPermission`) → FluentValidation (`ValidationErrors.From`) → `IUnitOfWork.WithTransactionAsync` → domain `Result` (`Order.Apply` / `OrderStateMachine.Apply`) → `SaveChangesAsync` (`ConcurrencyConflictException` → `409 CONCURRENCY_CONFLICT`) → `ProblemDetailsMapper.ToResult`.
- **Remember:** explicitly map `ORDER_NOT_ASSIGNED` → `403` in `ProblemDetailsMapper.MapStatusCode` before the `ORDER_*` → `409` catch-all.

### Zero-Leak Price Redaction
**Source:** `backend/src/Taza.Api/Serialization/PriceFieldJsonTypeInfoModifier.cs` (lines 11–34), `frontend/src/components/Money.tsx`
**Apply to:** `OrderDetailDto`, Design Queue DTOs (`DesignQueueItemDto` must have no price fields or mark any with `[property: PriceField]`)
- Designers lack `prices.view`; never expose order amounts in design queue DTOs or bypass `PriceFieldJsonTypeInfoModifier`.

### Responsive 4-Viewport UI & i18n Parity
**Source:** `frontend/src/components/ResponsiveList.tsx`, `frontend/src/components/AllowedActions.tsx`, `frontend/src/theme.ts`, `frontend/eslint.config.js`
**Apply to:** `pages/design-queue/index.tsx`, `pages/orders/show.tsx`, `AllowedActions.tsx`, `ProofGallery.tsx`, `locales/en.json`, `locales/am.json`
- AntD `size="large"` (`>= 44px` touch target), `Modal` on `>= 768px` / bottom `Drawer` on `< 768px`, no raw JSX text strings (`i18next/no-literal-string`), 100% key parity between `en.json` and `am.json`, zero horizontal scroll at `360x640`.

---

## No Analog Found

Files/mechanisms with no existing P00–P03 implementation (follow `docs/02-backend-guide.md`, `docs/03-frontend-guide.md`, `docs/05-ui-screens.md`, and `docs/phases/P04-design-and-gate1.md`):

| File | Role | Data Flow | Reason |
|---|---|---|---|
| `backend/src/Taza.Domain/Orders/IDepositPolicy.cs` | domain policy | transform | First cross-feature policy stub (returns true for `OnDelivery`/`Credit` or `DepositGate != BeforeDesign`; false until P09 payments exist). |
| `backend/src/Taza.Application/Files/IFileStore.cs` & `Infrastructure/Storage/MinioFileStore.cs` | storage service | file-I/O | First S3/MinIO object storage integration in the codebase (bucket ensure, private put/get/delete). |
| `backend/src/Taza.Application/Files/IThumbnailGenerator.cs` & `Infrastructure/Storage/ThumbnailGenerator.cs` | media processor | transform | First 400 px image thumbnailing and PDF first-page / fallback rendering service (record chosen NuGet package in `docs/decisions/versions.md`). |
| `backend/src/Taza.Api/Endpoints/FilesEndpoints.cs` | HTTP multipart/stream endpoint | file-I/O | First `IFormFile` upload and authorized binary/stream download endpoint (`Results.File` / `Results.Stream`, `DisableAntiforgery`). |
| `frontend/src/api/files.ts` | API client (multipart + blob) | file-I/O | First `FormData` upload and authenticated `Blob` / `ObjectURL` preview & download client. |
| `frontend/src/components/ProofUploadPanel.tsx` & `ProofGallery.tsx` | UI components | file-I/O + UI | First AntD `Upload.Dragger` / mobile file-camera picker and versioned proof thumbnail gallery. |

---

## Metadata

**Analog search scope:** `backend/src/Taza.Domain/`, `backend/src/Taza.Application/`, `backend/src/Taza.Infrastructure/`, `backend/src/Taza.Api/`, `backend/tests/`, `frontend/src/`, `frontend/e2e/`, `frontend/nginx.conf`, `docker-compose*.yml`, `docs/`
**Files scanned:** 31 files across backend, frontend, infra, tests, and docs
**Pattern extraction date:** 2026-12-18
