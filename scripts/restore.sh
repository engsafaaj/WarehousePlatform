#!/usr/bin/env bash
# Restore a WarehousePlatform database backup (drill this in staging). After restore, run the
# inventory reconcile→rebuild and assert drift = 0 (see RUNBOOK).
# Usage: DB_PROVIDER=Postgres ./scripts/restore.sh <backup-file>
set -euo pipefail

PROVIDER="${DB_PROVIDER:-Postgres}"
FILE="${1:?usage: restore.sh <backup-file>}"
[ -f "$FILE" ] || { echo "Backup not found: $FILE"; exit 1; }

case "$PROVIDER" in
  Postgres|postgres)
    : "${PGHOST:?}" "${PGDATABASE:?}" "${PGUSER:?}" "${PGPASSWORD:?}"
    pg_restore --clean --if-exists --no-owner --dbname "$PGDATABASE" "$FILE"
    ;;
  SqlServer|sqlserver)
    : "${SQL_SERVER:?}" "${SQL_DATABASE:?}" "${SQL_USER:?}" "${SQL_PASSWORD:?}"
    sqlcmd -S "$SQL_SERVER" -U "$SQL_USER" -P "$SQL_PASSWORD" -C \
      -Q "RESTORE DATABASE [$SQL_DATABASE] FROM DISK='$FILE' WITH REPLACE;"
    ;;
  *) echo "Unknown DB_PROVIDER '$PROVIDER'"; exit 2 ;;
esac

echo "Restore complete from: $FILE  — now run reconcile→rebuild and verify drift = 0."
