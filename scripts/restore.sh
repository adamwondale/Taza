#!/usr/bin/env bash
set -euo pipefail

# Restore Taza production PostgreSQL database and MinIO objects from a backup snapshot.
# Usage:
#   ./scripts/restore.sh /var/backups/taza/20261223T020000Z
#   or
#   ./scripts/restore.sh 20261223T020000Z

if [ "$#" -lt 1 ]; then
  echo "Usage: $0 <backup-dir-or-timestamp>" >&2
  exit 1
fi

COMPOSE_FILE="${COMPOSE_FILE:-docker-compose.prod.yml}"
ENV_FILE="${ENV_FILE:-.env.prod}"
BACKUP_DIR="${BACKUP_DIR:-/var/backups/taza}"
POSTGRES_DB="${POSTGRES_DB:-taza}"
POSTGRES_USER="${POSTGRES_USER:-taza}"
MINIO_BUCKET="${MINIO_BUCKET:-taza-files}"
HEALTH_URL="${HEALTH_URL:-http://127.0.0.1/api/health/ready}"

ARG="$1"
if [ -d "${ARG}" ]; then
  TARGET_DIR="${ARG}"
else
  TARGET_DIR="${BACKUP_DIR}/${ARG}"
fi

if [ ! -d "${TARGET_DIR}" ]; then
  echo "ERROR: Backup directory not found: ${TARGET_DIR}" >&2
  exit 1
fi

DUMP_FILE="$(find "${TARGET_DIR}" -maxdepth 1 -name 'taza-*.dump' | head -n 1)"
MINIO_DIR="$(find "${TARGET_DIR}" -maxdepth 1 -type d -name 'minio-*' | head -n 1)"

if [ -z "${DUMP_FILE}" ] || [ ! -s "${DUMP_FILE}" ]; then
  echo "ERROR: PostgreSQL dump file not found or empty in ${TARGET_DIR}" >&2
  exit 1
fi

# Verify checksums if present
if [ -f "${TARGET_DIR}/SHA256SUMS" ]; then
  echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] Verifying SHA256SUMS..."
  (cd "${TARGET_DIR}" && sha256sum -c SHA256SUMS)
fi

echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] Restoring PostgreSQL from ${DUMP_FILE}..."
docker compose -f "${COMPOSE_FILE}" --env-file "${ENV_FILE}" exec -T postgres \
  pg_restore -U "${POSTGRES_USER}" -d "${POSTGRES_DB}" \
  --clean --if-exists --no-owner --no-acl \
  < "${DUMP_FILE}"

if [ -n "${MINIO_DIR}" ] && [ -d "${MINIO_DIR}" ]; then
  echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] Restoring MinIO objects from ${MINIO_DIR}..."
  if command -v mc >/dev/null 2>&1 && mc alias ls taza >/dev/null 2>&1; then
    mc mirror --overwrite "${MINIO_DIR}/${MINIO_BUCKET}" "taza/${MINIO_BUCKET}"
  elif command -v aws >/dev/null 2>&1 && [ -n "${MINIO_ENDPOINT:-}" ]; then
    aws --endpoint-url "${MINIO_ENDPOINT}" s3 sync "${MINIO_DIR}/${MINIO_BUCKET}" "s3://${MINIO_BUCKET}"
  else
    tar -C "${MINIO_DIR}" -cf - "${MINIO_BUCKET}" | \
      docker compose -f "${COMPOSE_FILE}" --env-file "${ENV_FILE}" exec -T minio \
      tar -C /data -xf -
  fi
fi

echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] Verifying table row counts..."
docker compose -f "${COMPOSE_FILE}" --env-file "${ENV_FILE}" exec -T postgres \
  psql -U "${POSTGRES_USER}" -d "${POSTGRES_DB}" -c \
  "SELECT 'clients' AS table_name, COUNT(*) FROM clients
   UNION ALL SELECT 'orders', COUNT(*) FROM orders
   UNION ALL SELECT 'stock_movements', COUNT(*) FROM stock_movements
   UNION ALL SELECT 'payments', COUNT(*) FROM payments;"

echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] Checking API readiness at ${HEALTH_URL}..."
if command -v curl >/dev/null 2>&1; then
  curl -fsS "${HEALTH_URL}"
  echo ""
fi

echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] Restore complete and verified."
