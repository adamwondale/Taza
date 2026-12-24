# Taza Manager Manual (English)

For **First Manager** and **Second Manager**.

## Key Routes

- `/dashboard` — Live order KPIs, overdue alerts, and low-stock warnings.
- `/clients` — Client directory and phone/credit profile management.
- `/orders` and `/orders/create` — Intake, quotation, design/sample approvals, material status, authorization, and delivery closure.
- `/stock` and `/items` — Raw material catalog, stock-in, reservations, and manual override approvals (Second Manager).
- `/suppliers` — Supplier records and purchasing references.
- `/receivables` — Credit authorizations and overdue monitoring.
- `/reports` — Operational and financial exports (XLSX and PDF).
- `/audit` — Immutable system audit trail.
- `/users` — User provisioning, role/floor assignment, and deactivation (Second Manager).
- `/profile` — Language (`en`/`am`), calendar (`GC`/`EC`), password, and Telegram deep-link QR pairing.

## Daily Workflow

1. **Order Intake (`/orders/create`)** — Select client, category (`Printing`, `Garment`, or `Mixed`), deadline, payment terms, and line items.
2. **Design & Sample Approvals (`/orders/:id`)** — Review uploaded proofs, record client decisions (`Approved`, `ChangesRequested`, `Rejected`), and advance samples when required.
3. **Production Authorization (`/orders/:id`)** — Ensure deposit/credit gates and material reservations are satisfied before authorizing mass production.
4. **Stock Overrides & Data Import (Second Manager)** — Use `POST /api/import/clients` and `POST /api/import/opening-stock` (always run `?dryRun=true` first to verify row errors before committing).
5. **Reports & Audit (`/reports`, `/audit`)** — Export daily/monthly summaries and verify critical approvals and reversals.
6. **Hangfire Dashboard (Second Manager)** — Background jobs at `/hangfire` are restricted to authenticated Second Manager accounts.
