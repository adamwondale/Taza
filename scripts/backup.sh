#!/usr/bin/env bash
set -euo pipefail

# Nightly Taza production backup:
#   1. PostgreSQL custom-format dump (pg_dump -Fc)
#   2. MinIO bucket mirror (via mc or aws s3 sync if configured)
#   3. SHA-256 checksums
#   4. Optional off-server sync (OFFSERVER_REMOTE)
#   5. 30-day retention pruning (BACKUP_RETENTION_DAYS, default 30)

COMPOSE_FILE="${COMPOSE_FILE:-docker-compose.prod.yml}"
ENV_FILE="${ENV_FILE:-.env.prod}"
BACKUP_DIR="${BACKUP_DIR:-/var/backups/taza}"
BACKUP_RETENTION_DAYS="${BACKUP_RETENTION_DAYS:-30}"
POSTGRES_DB="${POSTGRES_DB:-taza}"
POSTGRES_USER="${POSTGRES_USER:-taza}"
MINIO_BUCKET="${MINIO_BUCKET:-taza-files}"
OFFSERVER_REMOTE="${OFFSERVER_REMOTE:-}"

STAMP="$(date -u +%Y%m%dT%H%M%SZ)"
TARGET_DIR="${BACKUP_DIR}/${STAMP}"
DUMP_FILE="${TARGET_DIR}/taza-${STAMP}.dump"
MINIO_DIR="${TARGET_DIR}/minio-${STAMP}"

mkdir -p "${TARGET_DIR}" "${MINIO_DIR}"

echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] Starting Taza backup -> ${TARGET_DIR}"

# 1. PostgreSQL dump inside the running postgres container
docker compose -f "${COMPOSE_FILE}" --env-file "${ENV_FILE}" exec -T postgres \
  pg_dump -U "${POSTGRES_USER}" -d "${POSTGRES_DB}" -Fc --no-owner --no-acl \
  > "${DUMP_FILE}"

test -s "${DUMP_FILE}"
echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] PostgreSQL dump written: ${DUMP_FILE}"

# 2. MinIO object mirror
if command -v mc >/dev/null 2>&1 && mc alias ls taza >/dev/null 2>&1; then
  mc mirror --overwrite "taza/${MINIO_BUCKET}" "${MINIO_DIR}"
  echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] MinIO mirrored via mc -> ${MINIO_DIR}"
elif command -v aws >/dev/null 2>&1 && [ -n "${MINIO_ENDPOINT:-}" ]; then
  aws --endpoint-url "${MINIO_ENDPOINT}" s3 sync "s3://${MINIO_BUCKET}" "${MINIO_DIR}"
  echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] MinIO mirrored via aws s3 sync -> ${MINIO_DIR}"
else
  # Fallback: archive the container's /data bucket directory directly
  docker compose -f "${COMPOSE_FILE}" --env-file "${ENV_FILE}" exec -T minio \
    tar -C /data -cf - "${MINIO_BUCKET}" | tar -C "${MINIO_DIR}" -xf -
  echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] MinIO bucket copied from container -> ${MINIO_DIR}"
fi

# 3. Checksums manifest
(
  cd "${TARGET_DIR}"
  sha256sum "taza-${STAMP}.dump" > SHA256SUMS
  find "minio-${STAMP}" -type f -print0 | sort -z | xargs -0 -r sha256sum >> SHA256SUMS
)

# 4. Off-server copy (optional but strongly recommended for production)
if [ -n "${OFFSERVER_REMOTE}" ]; then
  if command -v aws >/dev/null 2>&1 && [[ "${OFFSERVER_REMOTE}" == s3://* ]]; then
    aws s3 sync "${TARGET_DIR}" "${OFFSERVER_REMOTE}/${STAMP}" --only-show-errors
    echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] Off-server sync complete -> ${OFFSERVER_REMOTE}/${STAMP}"
  elif command -v rclone >/dev/null 2>&1; then
    rclone copy "${TARGET_DIR}" "${OFFSERVER_REMOTE}/${STAMP}"
    echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] Off-server sync complete -> ${OFFSERVER_REMOTE}/${STAMP}"
  else
    echo "WARNING: OFFSERVER_REMOTE is set (${OFFSERVER_REMOTE}) but neither aws nor rclone is installed." >&2
  fi
fi

# 5. Enforce 30-day retention (prune old backup files and empty timestamp folders)
find "${BACKUP_DIR}" -mindepth 1 -maxdepth 2 -mtime "+${BACKUP_RETENTION_DAYS}" -delete
find "${BACKUP_DIR}" -mindepth 1 -maxdepth 1 -type d -empty -delete

echo "[$(date -u +%Y-%m-%dT%H:%M:%SZ)] Backup complete: ${STAMP} (retention: ${BACKUP_RETENTION_DAYS} days)"
