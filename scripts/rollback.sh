#!/usr/bin/env bash
# Roll the API back to the previous image tag. Data rollback is the pre-migration backup (restore.sh);
# forward-only migration discipline means a schema rollback is a deliberate, backup-anchored action.
# Usage: PREVIOUS_TAG=ghcr.io/org/warehouseplatform-api:1.0.0 ./scripts/rollback.sh
set -euo pipefail

: "${PREVIOUS_TAG:?set PREVIOUS_TAG to the last-known-good image}"
cd "$(dirname "$0")/../deploy"

echo "Rolling API back to $PREVIOUS_TAG …"
IMAGE_TAG="$PREVIOUS_TAG" docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d api proxy

echo "Rolled back. Verify /health/ready is green and reconciliation drift = 0 (RUNBOOK)."
