#!/usr/bin/env bash
# Backup the WarehousePlatform database. This is the rollback anchor before a migration deploy step.
# Usage: BACKUP_DIR=/backups ./scripts/backup.sh
# Provider is read from DB_PROVIDER (Postgres|SqlServer). Secrets come from the environment.
set -euo pipefail

PROVIDER="${DB_PROVIDER:-Postgres}"
BACKUP_DIR="${BACKUP_DIR:-./backups}"
STAMP="$(date -u +%Y%m%dT%H%M%SZ)"
mkdir -p "$BACKUP_DIR"

case "$PROVIDER" in
  Postgres|postgres)
    : "${PGHOST:?}" "${PGDATABASE:?}" "${PGUSER:?}" "${PGPASSWORD:?}"
    OUT="$BACKUP_DIR/warehouse-$STAMP.dump"
    pg_dump --format=custom --no-owner --file "$OUT"
    ;;
  SqlServer|sqlserver)
    : "${SQL_SERVER:?}" "${SQL_DATABASE:?}" "${SQL_USER:?}" "${SQL_PASSWORD:?}"
    OUT="$BACKUP_DIR/warehouse-$STAMP.bak"
    sqlcmd -S "$SQL_SERVER" -U "$SQL_USER" -P "$SQL_PASSWORD" -C \
      -Q "BACKUP DATABASE [$SQL_DATABASE] TO DISK='$OUT' WITH INIT, COMPRESSION;"
    ;;
  *) echo "Unknown DB_PROVIDER '$PROVIDER'"; exit 2 ;;
esac

echo "Backup written: $OUT"
