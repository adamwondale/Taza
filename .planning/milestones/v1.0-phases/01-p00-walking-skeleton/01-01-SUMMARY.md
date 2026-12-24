---
phase: 01-p00-walking-skeleton
plan: "01"
provides: [backend-solution, persistence, health, openapi, problem-details, test-endpoints]
requirements-completed: [SKEL-01, SKEL-02]
---

# Plan 01-01 — Backend foundation

The .NET 10 solution contains the four Clean Architecture projects and two xUnit projects. The API exposes liveness, PostgreSQL-backed readiness and OpenAPI. It registers `TimeProvider`, applies the initial EF Core migration and maps `POST /api/test/reset` only in Testing. The error pipeline returns ProblemDetails with machine-readable codes.

The initial implementation is in `f14c184`, `6302341` and `234fd7d`. The preceding test commits were `0a73bd7` and `9e37f6f`. Continuation verified a zero-warning build, formatting and all six P00 backend tests. The full-stack check for the ProblemDetails media type belongs to plan 01-03.
