#!/usr/bin/env bash
# Calls the StrataCore REST API with the cookie of login.sh, adding the antiforgery header to unsafe requests.
# Usage: api.sh <cookie-jar> <METHOD> <path> [json-body]
set -euo pipefail
BASE="${STRATA_URL:-http://localhost:5100}"
JAR="$1"; METHOD="$2"; PATH_="$3"; BODY="${4:-}"
SESSION=$(curl -s -b "$JAR" -c "$JAR" "$BASE/api/strata/session")
HEADER=$(printf '%s' "$SESSION" | python3 -c 'import json,sys; print(json.load(sys.stdin)["antiforgeryHeaderName"])')
TOKEN=$(printf '%s' "$SESSION" | python3 -c 'import json,sys; print(json.load(sys.stdin)["antiforgeryToken"])')
ARGS=(-s -w '\n%{http_code}\n' -b "$JAR" -c "$JAR" -X "$METHOD" -H "$HEADER: $TOKEN")
if [[ -n "$BODY" ]]; then ARGS+=(-H 'Content-Type: application/json' --data "$BODY"); fi
curl "${ARGS[@]}" "$BASE/$PATH_"
