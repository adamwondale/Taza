# Backup and Restore Runbook

Covers **T13-06** (nightly `pg_dump` + MinIO mirror to off-server storage, 30-day retention, fresh-VM restore rehearsal).

## Objectives

| Metric | Target |
|---|---|
| **RPO** (Recovery Point Objective) | 24 hours (nightly backup at 02:00 EAT) |
| **RTO** (Recovery Time Objective) | ≤ 60 minutes on a fresh VM |
| **Retention** | 30 days (`BACKUP_RETENTION_DAYS=30`) |

## What Is Backed Up

1. **PostgreSQL database** (`taza`): custom-format dump via `pg_dump -Fc --no-owner --no-acl` (`taza-<UTC_STAMP>.dump`).
2. **MinIO object storage** (`taza-files` bucket): design proofs, sample photos, delivery evidence (`minio-<UTC_STAMP>/`).
3. **Integrity manifest**: `SHA256SUMS` covering both the database dump and every mirrored object.

Secrets (`.env.prod`) and Let's Encrypt certificates are **not** stored inside the backup archive — store `.env.prod` in your password manager / secrets vault.

## Nightly Schedule (Cron)

Run as a privileged ops user on the production host (`crontab -e`):

```cron
# 02:00 EAT (23:00 UTC) daily
0 23 * * * cd /opt/taza && COMPOSE_FILE=docker-compose.prod.yml ENV_FILE=.env.prod BACKUP_DIR=/var/backups/taza BACKUP_RETENTION_DAYS=30 OFFSERVER_REMOTE=s3://taza-backups-prod ./scripts/backup.sh >> /var/log/taza-backup.log 2>&1
```

## Off-Server Storage Setup

Set `OFFSERVER_REMOTE` in `.env.prod` (for example `s3://taza-backups-prod` or an `rclone` remote like `b2:taza-backups-prod`). `scripts/backup.sh` automatically syncs the timestamped snapshot and verifies checksums before pruning local archives older than 30 days.

## Fresh-VM Restore Rehearsal Procedure

1. Provision a clean Linux VM with Docker Engine + Docker Compose plugin.
2. Clone the repository to `/opt/taza` and restore `.env.prod` from the secrets vault (`chmod 600 .env.prod`).
3. Download the target snapshot from off-server storage into `/var/backups/taza/<STAMP>`.
4. Start the stack so PostgreSQL, MinIO, API, and Nginx are up:
   ```bash
   docker compose -f docker-compose.prod.yml --env-file .env.prod up -d postgres minio
   ```
5. Run the restore script:
   ```bash
   ./scripts/restore.sh /var/backups/taza/<STAMP>
   ```
6. Start the remaining services and verify readiness:
   ```bash
   docker compose -f docker-compose.prod.yml --env-file .env.prod up -d api nginx
   curl -fsS https://taza.example.com/api/health/ready
   ```
7. Spot-check in the browser:
   - Log in as Second Manager and confirm recent orders match pre-backup counts.
   - Open an order with an uploaded proof image and verify the thumbnail and full file load from MinIO.
   - Verify stock balances and payment ledger totals match pre-backup values.
8. Record the rehearsal result in the log table below.

## Rehearsal Log

| Date (UTC) | Operator | Snapshot | Duration | Row-Count Match | MinIO Check | Health Check | Status |
|---|---|---|---|---|---|---|---|
| _Pending pre-go-live_ | — | — | — | — | — | — | Pending |
