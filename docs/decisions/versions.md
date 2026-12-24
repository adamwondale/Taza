# Pinned Versions

Filled in during P00 (task T00-01). Record every package with its exact version and the date it was pinned. Update this file in the same commit as any upgrade.

| Area | Package | Version | Pinned on | Notes |
|---|---|---|---|---|
| Backend | .NET SDK | 10.0.403 | 2026-12-10 | `net10.0` target framework (`backend/Directory.Build.props`) |
| Backend (`Taza.Application`) | `FluentValidation` | 12.2.0 | 2026-12-10 | Request/DTO validation returning `VALIDATION_FAILED` |
| Backend (`Taza.Application`) | `FluentValidation.DependencyInjectionExtensions` | 12.2.0 | 2026-12-10 | Assembly validator DI registration |
| Backend (`Taza.Infrastructure`) | `Npgsql.EntityFrameworkCore.PostgreSQL` | 10.0.4 | 2026-12-10 | PostgreSQL provider for EF Core 10 |
| Backend (`Taza.Infrastructure`) | `AWSSDK.S3` | 4.1.100.1 | 2026-12-18 | Private MinIO/S3 object storage (`ForcePathStyle = true`, `RequestChecksumCalculation.WHEN_REQUIRED`) |
| Backend (`Taza.Infrastructure`) | `ClosedXML` | 0.105.1 | 2026-12-23 | XLSX report exports (resolves `SixLabors.Fonts` `< 3.0.0` transitively; do not manually pin `SixLabors.Fonts` 3.x) |
| Backend (`Taza.Infrastructure`) | `QuestPDF` | 2026.9.2 | 2026-12-23 | Quotation PDF, Delivery Note PDF, and tabular PDF report exports — **Community License** (see below) |
| Backend (`Taza.Infrastructure`) | `SkiaSharp` | 4.159.0 | 2026-12-18 | 400 px PNG thumbnails for JPG/PNG uploads; PDFs use a generated 400 px PNG PDF-icon fallback |
| Backend (`Taza.Infrastructure`) | `SkiaSharp.NativeAssets.Linux.NoDependencies` | 4.159.0 | 2026-12-18 | Linux container native Skia runtime with zero extra system dependencies |
| Backend (`Taza.Infrastructure`) | `Telegram.Bot` | 22.5.0 | 2026-12-23 | Telegram Bot API client for deep-link notifications (`ITelegramSender`) |
| Backend (`Taza.Infrastructure`) | `EFCore.NamingConventions` | 10.0.1 | 2026-12-10 | `UseSnakeCaseNamingConvention()` |
| Backend (`Taza.Infrastructure`, `Taza.Api`) | `Microsoft.EntityFrameworkCore.Design` | 10.0.16 | 2026-12-11 | Matches the EF Core version required by the Identity storage package |
| Backend (`Taza.Infrastructure`) | `Microsoft.AspNetCore.Identity.EntityFrameworkCore` | 10.0.16 | 2026-12-11 | ASP.NET Core Identity persistence |
| Backend (`Taza.Infrastructure`) | `Microsoft.IdentityModel.JsonWebTokens` | 8.19.2 | 2026-12-11 | JWT signing |
| Backend (`Taza.Infrastructure`) | `Microsoft.Bcl.Cryptography` | 10.0.16 | 2026-12-11 | Pins the transitive dependency to the patched release from [GHSA-jhxf-6qff-p2jg](https://github.com/dotnet/runtime/security/advisories/GHSA-jhxf-6qff-p2jg) |
| Backend (`Taza.Api`) | `Microsoft.AspNetCore.Authentication.JwtBearer` | 10.0.16 | 2026-12-11 | JWT validation and authorization challenges |
| Backend (`Taza.Api`) | `Microsoft.AspNetCore.OpenApi` | 10.0.16 | 2026-12-10 | Native `/openapi/v1.json` |
| Backend (`Taza.Api`) | `Hangfire.AspNetCore` | 1.8.25 | 2026-12-23 | Background outbox delivery and daily 08:00 EAT reminder scheduling |
| Backend (`Taza.Api`) | `Hangfire.PostgreSql` | 1.21.1 | 2026-12-23 | PostgreSQL job storage for Hangfire |
| Backend (`Taza.Api`) | `Newtonsoft.Json` | 13.0.4 | 2026-12-23 | Pins Hangfire transitive dependency to patched release ([GHSA-5crp-9r3c-p9vr](https://github.com/advisories/GHSA-5crp-9r3c-p9vr)) |
| Backend (`Taza.Api`) | `Serilog.AspNetCore` | 10.0.0 | 2026-12-10 | Structured logging |
| Backend (`Tests`) | `Microsoft.NET.Test.Sdk` | 18.13.0 | 2026-12-10 | xUnit test host (`Taza.Domain.Tests`, `Taza.Application.Tests`) |
| Backend (`Tests`) | `xunit` | 2.9.3 | 2026-12-10 | xUnit v2 test framework |
| Backend (`Tests`) | `xunit.runner.visualstudio` | 3.1.0 | 2026-12-10 | Visual Studio / `dotnet test` adapter (`PrivateAssets="all"`) |
| Backend (`Tests`) | `Shouldly` | 4.3.0 | 2026-12-10 | Fluent test assertions |
| Backend (`Tests`) | `coverlet.collector` | 6.0.4 | 2026-12-10 | Code coverage collector included by xUnit template |
| Backend (`Taza.Application.Tests`) | `Microsoft.Extensions.TimeProvider.Testing` | 10.11.1 | 2026-12-10 | `FakeTimeProvider` deterministic clock testing |
| Backend (`Taza.Application.Tests`) | `PdfPig` | 0.1.16 | 2026-12-23 | Test-only PDF text extraction for verifying `UT-12-10` (Ethiopic + Gregorian dates and order number) |
| Frontend | Node.js | 24.x | 2026-12-10 | Node runtime for CI and Vite build |
| Frontend | `@ant-design/icons` | 5.6.1 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend | `@fontsource/noto-sans-ethiopic` | 5.3.1 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend | `@microsoft/signalr` | 10.0.0 | 2026-12-23 | Real-time notification hub client (`/hubs/notifications`) |
| Frontend | `@refinedev/antd` | 6.0.3 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend | `@refinedev/core` | 5.0.12 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend | `@refinedev/react-router` | 2.0.4 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend | `@tanstack/react-query` | 5.108.7 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend | `antd` | 5.29.3 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend | `i18next` | 27.2.11 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend | `openapi-fetch` | 0.17.0 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend | `qrcode.react` | 4.2.0 | 2026-12-23 | Desktop-only QR code for Telegram bot deep-link |
| Frontend | `react` | 18.3.1 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend | `react-dom` | 18.3.1 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend | `react-i18next` | 18.0.3 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend | `react-router` | 7.18.7 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `@eslint/js` | 9.39.5 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `@playwright/test` | 1.65.2 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `@types/node` | 24.19.5 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `@types/react` | 18.3.32 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `@types/react-dom` | 18.3.7 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `@vitejs/plugin-react` | 6.3.1 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `eslint` | 9.39.5 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `eslint-plugin-i18next` | 6.1.5 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `eslint-plugin-react-hooks` | 5.2.0 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `exceljs` | 4.4.0 | 2026-12-23 | Exact devDependency for `E2E-12-05` XLSX header verification (not bundled into production SPA) |
| Frontend (dev) | `openapi-typescript` | 7.13.0 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `typescript` | 5.9.3 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `typescript-eslint` | 8.75.0 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `vite` | 8.4.2 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (dev) | `vite-plugin-pwa` | 2.0.0 | 2026-12-23 | Exact pin; app-shell-only PWA with explicit `NetworkOnly` runtimeCaching for `/api/*`, `/hubs/*`, and `/openapi/*` |
| Frontend (dev) | `vitest` | 5.1.2 | 2026-12-10 | Locked in `frontend/package-lock.json` |
| Frontend (transitive) | `path-to-regexp` | 8.4.2 | 2026-12-10 | Override for `@ant-design/pro-layout` to use the patched 8.x release |
| Docker | `.NET SDK / ASP.NET Core` | `10.0` | 2026-12-10 | Official MCR images; API runtime includes Linux fonts and Addis Ababa timezone data |
| Docker | `postgres` | `17-alpine` | 2026-12-10 | Local and test persistence |
| Docker | `node` | `24-alpine` | 2026-12-10 | Frontend image build |
| Docker | `nginx` | `1.27-alpine` | 2026-12-10 | SPA and reverse proxy |
| Docker | `minio` | `RELEASE.2025-10-15T17-29-55Z` | 2026-12-10 | Built from the upstream Go module after the planned registry image became unavailable |
| Docker | `golang / alpine` | `1.24.8-alpine / 3.23` | 2026-12-10 | MinIO build and runtime images |

## License Decisions

- **QuestPDF (`2026.9.2`) — Community License (2026-12-23):** Taza Printing and Advertising qualifies for the QuestPDF Community License (`LicenseType.Community`) under the published eligibility criteria: annual gross revenue under USD $1,000,000, non-publicly-traded entity, and non-government entity. Re-evaluate before upgrading or if annual revenue/status changes.
