---
phase: 01-p00-walking-skeleton
plan: "03"
provides: [compose-stack, nginx-proxy, four-viewport-tests, phase-gate, github-ci]
requirements-completed: [SKEL-03, SKEL-04]
---

# Plan 01-03 — Full-stack verification

Both Compose files wire PostgreSQL 17, MinIO, ASP.NET Core and Nginx. The test project uses disposable storage and exposes only Nginx on loopback. The API image runs as a non-root user with EAT and Noto Sans Ethiopic. The original MinIO image could not be pulled, so the Dockerfile builds the pinned upstream `RELEASE.2025-10-15T17-29-55Z` module.

The Playwright harness runs the three API checks on desktop and both UI checks on all four viewports. It verifies readiness against PostgreSQL, preserves the 404 ProblemDetails response through Nginx, and checks the 44 px menu control and horizontal overflow. The phase gate now drives GitHub Actions, runs the phase-filtered checks and follows them with full regression.

The four services became healthy and the Playwright suite passed on [GitHub Actions run 48558312001](https://github.com/adamwondale/Taza/actions/runs/48558312001). The complete phase gate later passed on Windows and on [run 48559720115](https://github.com/adamwondale/Taza/actions/runs/48559720115). Implementation commits are `b3733fd` and `eb408b5`.
