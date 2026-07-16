#!/usr/bin/env bash
# Post-deploy smoke test against a running deployment. Verifies the anonymous surface is healthy;
# authenticated read/write smoke needs a token (pass BEARER) and is exercised in CI/staging.
# Usage: BASE_URL=https://warehousepro.runasp.net ./scripts/smoke.sh
set -euo pipefail

BASE_URL="${BASE_URL:?set BASE_URL, e.g. https://host}"
fail() { echo "SMOKE FAIL: $1"; exit 1; }

echo "Smoke testing $BASE_URL"

code=$(curl -sk -o /dev/null -w '%{http_code}' "$BASE_URL/health/live")
[ "$code" = "200" ] || fail "/health/live returned $code"

code=$(curl -sk -o /dev/null -w '%{http_code}' "$BASE_URL/health/ready")
[ "$code" = "200" ] || fail "/health/ready returned $code (DB not reachable?)"

code=$(curl -sk -o /dev/null -w '%{http_code}' "$BASE_URL/api/v1/ping")
[ "$code" = "200" ] || fail "/api/v1/ping returned $code"

# A protected endpoint must reject anonymous access (401), proving auth is enforced.
code=$(curl -sk -o /dev/null -w '%{http_code}' "$BASE_URL/api/v1/me")
[ "$code" = "401" ] || fail "/api/v1/me returned $code (expected 401 for anonymous)"

if [ -n "${BEARER:-}" ]; then
  code=$(curl -sk -o /dev/null -w '%{http_code}' -H "Authorization: Bearer $BEARER" "$BASE_URL/api/v1/me")
  [ "$code" = "200" ] || fail "/api/v1/me with token returned $code"
  echo "authenticated read OK"
fi

echo "SMOKE PASS"
