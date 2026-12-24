---
phase: 12-p11-notifications
plan: 01
subsystem: notifications-domain
tags:
  - notifications
  - domain
  - tdd
  - price-redaction
status: complete
requires: []
provides:
  - NotificationTypes canonical constants, critical-type mute enforcement, and ValidateMutedTypes
  - NotificationOutbox transactional outbox entity with retry/backoff state machine
  - TelegramLinkToken 15-minute one-time SHA-256 hashed link token entity
  - NotificationRecipientResolver pure 14-row SRS §5.11 matrix resolver
  - NotificationTemplates pure EN/AM formatter with canViewPrices redaction and link suffix
affects:
  - backend/src/Taza.Application (Wave 2 handlers/jobs)
  - backend/src/Taza.Infrastructure (Wave 2 EF Core mappings & migration)
tech-stack:
  added: []
  patterns:
    - Private parameterless EF Core constructor with static Create(...) using Guid.CreateVersion7() and caller-supplied DateTimeOffset
    - Pure domain NotificationTemplates.Render(..., bool canViewPrices, ...) keeping Taza.Domain dependency-free
    - Local TestTimeProvider in Taza.Domain.Tests without adding external test packages
key-files:
  created:
    - backend/src/Taza.Domain/Notifications/NotificationTypes.cs
    - backend/src/Taza.Domain/Notifications/NotificationOutbox.cs
    - backend/src/Taza.Domain/Notifications/TelegramLinkToken.cs
    - backend/src/Taza.Domain/Notifications/NotificationRecipientResolver.cs
    - backend/src/Taza.Domain/Notifications/NotificationTemplates.cs
    - backend/tests/Taza.Domain.Tests/Notifications/RecipientResolverTests.cs
    - backend/tests/Taza.Domain.Tests/Notifications/TemplateTests.cs
    - backend/tests/Taza.Domain.Tests/Notifications/MuteTests.cs
    - backend/tests/Taza.Domain.Tests/Notifications/TelegramLinkTests.cs
  modified:
    - .planning/phases/12-p11-notifications/12-VALIDATION.md
decisions:
  - "No new NuGet packages added in Wave 1; TelegramLinkTests uses a local TestTimeProvider matching PaymentRulesTests.cs."
  - "NotificationTemplates.Render accepts bool canViewPrices so Taza.Application enforces PermissionMatrix.For(role).Contains(Permissions.PricesView) without coupling Taza.Domain to Taza.Application."
  - "Preserved exact English titles for P05-P09 compatibility: Low stock {ItemCode}, Out of stock {ItemCode}, Stock recovered {ItemCode}, Shortage {ItemCode}, Sample ready, Production completed, Cheque bounced."
metrics:
  tasks: 2
  completed: "2026-12-23"
---

# Phase 12 Plan 01: Notifications Domain Core Summary

Implemented the pure domain core for P11 Notifications (`T11-01`, `T11-02`, `T11-04`, `T11-05`, `T11-06`) using strict TDD with zero new NuGet packages and zero regressions across `Taza.Domain.Tests`.

## What Was Built

### Domain Source Files (`backend/src/Taza.Domain/Notifications/`)
- `NotificationTypes.cs` — Canonical event type constants (22 types covering existing P05–P09 and new P11 events), `AllTypes`, `CriticalTypes` (8 non-mutable workflow/safety types), `MutableTypes`, `NormalizeType`, `IsCritical`, `ShouldDeliver`, and `ValidateMutedTypes` returning `Result<IReadOnlyList<string>>`.
- `NotificationOutbox.cs` — `NotificationChannels` (`in_app`, `telegram`), `OutboxStatus` (`Pending`, `Delivered`, `Failed`), and `NotificationOutbox` entity with `Create(...)`, `MarkDelivered(DateTimeOffset)`, and `RecordFailure(string, DateTimeOffset, int maxAttempts = 5)` applying exponential backoff `2^AttemptCount * 30s`.
- `TelegramLinkToken.cs` — 15-minute (`DefaultTtl`) one-time token entity storing lowercase SHA-256 hex hashes (`HashToken`), with `CanConsume(now)`, `TryConsume(now)`, and `Revoke(now)`.
- `NotificationRecipientResolver.cs` — Pure static resolver implementing all 14 rows of the SRS §5.11 event matrix, filtering strictly to `IsActive == true` and deduplicating recipient IDs with `.Distinct()`.
- `NotificationTemplates.cs` — Pure static EN/AM renderer returning `RenderedNotification(Title, Body, TelegramText)`. Formats currency with `CultureInfo.InvariantCulture` (`{amount:N2} ETB`) only when `canViewPrices == true`, emits zero `"ETB"` substrings when `false`, preserves exact P05–P09 English titles, and appends record links (`/orders/{orderId}`, `/stock`, `/floor/tickets/{ticketId}`) to every `Body` and `TelegramText`.

### Unit Tests (`backend/tests/Taza.Domain.Tests/Notifications/`)
- `RecipientResolverTests.cs` — `UT-11-01..04` plus coverage of all remaining SRS §5.11 matrix rows, inactive filtering, and deduplication.
- `TemplateTests.cs` — `UT-11-05..07` plus P05–P09 exact English title preservation and `ChequeBounced` redaction check.
- `MuteTests.cs` — `UT-11-08..09` plus `ValidateMutedTypes` and `NotificationOutbox.RecordFailure` backoff/failure transition tests.
- `TelegramLinkTests.cs` — `UT-11-10..11` plus `Revoke` prevention test using a local `TestTimeProvider`.

## Verification Results

1. **TDD RED:** Ran `dotnet test backend/tests/Taza.Domain.Tests --disable-build-servers -m:1 --filter "Phase=P11"` after writing tests only → exited 1 (`CS0246`, missing domain types).
2. **Build:** `dotnet build backend/Taza.sln --disable-build-servers -m:1` → **0 Warning(s), 0 Error(s)**.
3. **P11 Domain Tests:** `dotnet test backend/tests/Taza.Domain.Tests --no-build --disable-build-servers -m:1 --filter "Phase=P11"` → **Passed: 17, Failed: 0, Skipped: 0, Total: 17** (125 ms).
4. **Full Domain Suite:** `dotnet test backend/tests/Taza.Domain.Tests --no-build --disable-build-servers -m:1` → **Passed: 179, Failed: 0, Skipped: 0, Total: 179** (435 ms).
5. **Formatting:** `dotnet format backend/Taza.sln --verify-no-changes --no-restore` → **exit 0**.

## Deviations from Plan

None — plan executed exactly as written. Git commit intentionally skipped per orchestrator instructions (orchestrator commits after all waves pass).

## Self-Check: PASSED

- All 5 domain files and 4 test files created on disk.
- `12-VALIDATION.md` rows `12-01-01` and `12-01-02` updated to `✅ green`.
- No `DateTime.Now`, `DateTime.UtcNow`, or `Guid.NewGuid()` introduced.
- Zero new NuGet packages added.
