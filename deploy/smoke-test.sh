#!/usr/bin/env bash
set -euo pipefail

BASE_URL="${1:-http://localhost:3000}"
BASE_URL="${BASE_URL%/}"
EMAIL="smoke-$(date +%s)-$$@example.com"

echo "Running VinoBase API smoke tests against ${BASE_URL}..."

# 1. Health check
HEALTH_BODY="$(curl -sf "${BASE_URL}/health")"
echo "Health: ${HEALTH_BODY}"
echo "${HEALTH_BODY}" | grep -q '"status":"ok"' || echo "${HEALTH_BODY}" | grep -q '"status": "ok"'

# 2. OpenAPI spec
SPEC_STATUS="$(curl -s -o /dev/null -w "%{http_code}" "${BASE_URL}/openapi.yaml")"
test "${SPEC_STATUS}" -eq 200
echo "GET /openapi.yaml -> ${SPEC_STATUS} OK"

# 3. Protected endpoint without API key must return 401
UNAUTH_STATUS="$(curl -s -o /dev/null -w "%{http_code}" "${BASE_URL}/wines")"
test "${UNAUTH_STATUS}" -eq 401
echo "GET /wines (no key) -> ${UNAUTH_STATUS} Unauthorized OK"

# 4. Signup to obtain a wk_ API key
SIGNUP_RESPONSE="$(curl -s -w "\n%{http_code}" -X POST "${BASE_URL}/signup" \
  -H "Content-Type: application/json" \
  -d "{\"email\":\"${EMAIL}\"}")"
SIGNUP_STATUS="$(echo "${SIGNUP_RESPONSE}" | tail -n1)"
SIGNUP_BODY="$(echo "${SIGNUP_RESPONSE}" | sed '$d')"
test "${SIGNUP_STATUS}" -eq 201
echo "POST /signup -> ${SIGNUP_STATUS} Created OK"

API_KEY="$(echo "${SIGNUP_BODY}" | sed -n 's/.*"api_key"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p')"
if [[ -z "${API_KEY}" || "${API_KEY}" != wk_* ]]; then
  echo "Failed to extract valid wk_ API key from signup response: ${SIGNUP_BODY}" >&2
  exit 1
fi

# 5. Authenticated calls
WINES_STATUS="$(curl -s -o /dev/null -w "%{http_code}" -H "x-api-key: ${API_KEY}" "${BASE_URL}/wines?limit=2")"
test "${WINES_STATUS}" -eq 200
echo "GET /wines?limit=2 (with key) -> ${WINES_STATUS} OK"

REGIONS_STATUS="$(curl -s -o /dev/null -w "%{http_code}" -H "x-api-key: ${API_KEY}" "${BASE_URL}/regions")"
test "${REGIONS_STATUS}" -eq 200
echo "GET /regions (with key) -> ${REGIONS_STATUS} OK"

VARIETIES_STATUS="$(curl -s -o /dev/null -w "%{http_code}" -H "x-api-key: ${API_KEY}" "${BASE_URL}/varieties")"
test "${VARIETIES_STATUS}" -eq 200
echo "GET /varieties (with key) -> ${VARIETIES_STATUS} OK"

echo "All smoke tests passed."
