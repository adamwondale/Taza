# Taza Accountant Manual (English)

For **Accountant** role.

## Key Routes

- `/dashboard` — Financial KPIs, pending deposits, and overdue receivables.
- `/orders` and `/orders/:id` — Quotation review, invoices, payments, and cheque clearing.
- `/receivables` — Outstanding balances, credit orders, and overdue aging.
- `/reports` — Revenue, payment, and receivable exports (XLSX and PDF).
- `/profile` — Language, calendar (`GC`/`EC`), and Telegram alert pairing.

## Core Rules

1. **Append-Only Payments** — Payments are never edited or deleted. To correct a mistake, post a **reversal entry** with a clear reason.
2. **Cheques Count When Cleared** — Pending cheques do **not** satisfy deposit or final payment gates until marked **Cleared**.
3. **Credit Authorization** — Orders on credit terms require explicit credit authorization before delivery is unlocked.
4. **Deposit Gate** — Ensure deposit requirements are recorded before production authorization can proceed.
5. **Final Invoice** — Final invoices unlock automatically once production output reaches target and the order reaches `ProductionCompleted`.
