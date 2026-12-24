---
phase: 01-p00-walking-skeleton
plan: "02"
provides: [frontend-shell, responsive-navigation, i18n, typed-api-client]
---

# Plan 01-02 — Frontend shell

Vite, React 18, Refine 5 and Ant Design 5 provide the brand page at `/login` and responsive navigation at `/_shell`. English and Amharic share a locale contract, and Vite bundles the Ethiopic fonts locally. The API client types were generated from the running Taza API, with liveness and readiness paths in the schema. Resolved npm versions are recorded in `docs/decisions/versions.md`.

`VT-00-01` failed on the missing Amharic dictionary before the locale files existed and passed after both dictionaries were added. ESLint, strict TypeScript and the Vite production build passed. npm resolved a single Ant Design 5.29.3 installation. A scoped override moved the layout package's `path-to-regexp` dependency to 8.4.2 and npm audit reported zero vulnerabilities.

All 11 P00 Playwright executions passed on the local frontend and API backed by a fresh PostgreSQL instance. Plan 01-03 verifies the same checks against the Compose topology.
