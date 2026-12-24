# Performance Decision Report (NFR-03)

Covers **T13-05** — verifying that order list and dashboard meet **p95 < 2 s** on a throttled 4G profile with **50,000 seeded orders**.

## Target (NFR-03)

| Endpoint / View | Dataset | Network Profile | Target p95 |
|---|---|---|---|
| Order List (`GET /api/orders?page=1&pageSize=25`) & `/orders` | 50,000 orders | Throttled 4G (1.6 Mbps down / 750 Kbps up / 150 ms RTT) | `< 2,000 ms` |
| Dashboard (`GET /api/dashboard`) & `/dashboard` | 50,000 orders | Throttled 4G | `< 2,000 ms` |

## PostgreSQL Indexes

Existing indexes verified in `TazaDbContextModelSnapshot.cs`:

- `pk_orders` (`id`)
- `ix_orders_order_no` (`order_no`, unique)
- `ix_orders_client_id` (`client_id`)
- `ix_orders_status_deadline` (`status`, `deadline`)

Recommended follow-up index to monitor during rehearsal if `ORDER BY created_at DESC` scans grow on 50k+ rows:

```sql
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_orders_status_created_at
    ON orders (status, created_at DESC);
```

## Benchmark Methodology

1. Start the test or staging stack with PostgreSQL 17 and apply all EF migrations.
2. Seed 50,000 orders:
   ```bash
   psql "$DATABASE_URL" -v ON_ERROR_STOP=1 -f scripts/seed-perf.sql
   ```
3. Warm PostgreSQL buffer cache with 2–3 requests, then capture 30 consecutive timings per endpoint (`GET /api/orders?page=1&pageSize=25`, `GET /api/orders?status=MassProductionActive&page=1&pageSize=25`, `GET /api/dashboard`).
4. Repeat in Chromium DevTools with the **Fast 4G** throttling preset (`1.6 Mbps` / `150 ms` RTT) to measure full UI render p95.
5. Clean up synthetic orders afterward:
   ```sql
   DELETE FROM orders WHERE order_no LIKE 'PERF-%';
   ANALYZE orders;
   ```

## Results Log

| Date (UTC) | Environment | Orders | Endpoint / Page | p50 (ms) | p95 (ms) | Target Met |
|---|---|---|---|---|---|---|
| _Pending staging rehearsal_ | — | 50,000 | `GET /api/orders?page=1&pageSize=25` | — | — | Pending |
| _Pending staging rehearsal_ | — | 50,000 | `GET /api/dashboard` | — | — | Pending |
| _Pending staging rehearsal_ | — | 50,000 | `/orders` (4G throttled) | — | — | Pending |
| _Pending staging rehearsal_ | — | 50,000 | `/dashboard` (4G throttled) | — | — | Pending |
