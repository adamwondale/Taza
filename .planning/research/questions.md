# Research Questions

## OpenAPI Schema & Generated TypeScript Types for `[PriceField]` Redaction

- **Added:** 2026-12-01 (from backend & RBAC exploration)
- **Context:** Money fields on shared DTOs will be tagged with `[PriceField]` and dynamically omitted from JSON responses via a `System.Text.Json` `DefaultJsonTypeInfoResolver` modifier when `ICurrentUser` lacks `prices.view` (`docs/02-backend-guide.md` §4, §8).
- **Question:** How does `.NET 10` OpenAPI document generation (`/openapi/v1.json`) and the frontend client generator (`npm run gen:api`) represent `[PriceField]` properties? Specifically, do we need a custom OpenAPI schema transformer so generated TypeScript types mark `[PriceField]` properties as optional (`?: number`)—preventing runtime `undefined` crashes in frontend code when a non-`prices.view` role receives redacted JSON—while still keeping strict types for `FirstManager`, `SecondManager`, and `Accountant`?
