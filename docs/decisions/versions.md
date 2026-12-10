# Pinned Versions

Filled in during P00 (task T00-01). Record every package with its exact version and the date it was pinned. Update this file in the same commit as any upgrade.

| Area | Package | Version | Pinned on | Notes |
|---|---|---|---|---|
| Backend | .NET SDK | 10.0.403 | 2026-12-10 | `net10.0` target framework (`backend/Directory.Build.props`) |
| Backend (`Taza.Application`) | `FluentValidation` | 12.2.0 | 2026-12-10 | Request/DTO validation returning `VALIDATION_FAILED` |
| Backend (`Taza.Application`) | `FluentValidation.DependencyInjectionExtensions` | 12.2.0 | 2026-12-10 | Assembly validator DI registration |
| Backend (`Taza.Infrastructure`) | `Npgsql.EntityFrameworkCore.PostgreSQL` | 10.0.4 | 2026-12-10 | Requested `10.0.*` (blocks `11.0.x` auto-resolution) |
| Backend (`Taza.Infrastructure`) | `EFCore.NamingConventions` | 10.0.1 | 2026-12-10 | Requested `10.0.*` for `UseSnakeCaseNamingConvention()` |
| Backend (`Taza.Infrastructure`, `Taza.Api`) | `Microsoft.EntityFrameworkCore.Design` | 10.0.15 | 2026-12-10 | Pinned `10.0.15` (`PrivateAssets="all"`) to match `Npgsql.EntityFrameworkCore.PostgreSQL` `10.0.4` EF Core `10.0.15` dependency |
| Backend (`Taza.Api`) | `Microsoft.AspNetCore.OpenApi` | 10.0.16 | 2026-12-10 | Requested `10.0.*`; native `/openapi/v1.json` (no Swashbuckle) |
| Backend (`Taza.Api`) | `Serilog.AspNetCore` | 10.0.0 | 2026-12-10 | Requested `10.0.*`; structured logging |
| Backend (`Tests`) | `Microsoft.NET.Test.Sdk` | 18.13.0 | 2026-12-10 | xUnit test host (`Taza.Domain.Tests`, `Taza.Application.Tests`) |
| Backend (`Tests`) | `xunit` | 2.9.3 | 2026-12-10 | xUnit v2 test framework |
| Backend (`Tests`) | `xunit.runner.visualstudio` | 3.1.0 | 2026-12-10 | Visual Studio / `dotnet test` adapter (`PrivateAssets="all"`) |
| Backend (`Tests`) | `Shouldly` | 4.3.0 | 2026-12-10 | Fluent test assertions |
| Backend (`Tests`) | `coverlet.collector` | 6.0.4 | 2026-12-10 | Code coverage collector included by xUnit template |
| Backend (`Taza.Application.Tests`) | `Microsoft.Extensions.TimeProvider.Testing` | 10.11.1 | 2026-12-10 | `FakeTimeProvider` deterministic clock testing |
| Frontend | Node.js | 24.x | 2026-12-10 | Frontend npm pins filled in Plan 01-02 (`T00-06`/`T00-07`) |
