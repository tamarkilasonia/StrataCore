#!/usr/bin/env bash
# Signs in to a running StrataCore site and stores the cookie in a cookie jar.
# Usage: login.sh <user> <password> <cookie-jar> [base-url]
set -euo pipefail
BASE="${4:-http://localhost:5100}"
rm -f "$3"
TOKEN=$(curl -s -c "$3" -b "$3" "$BASE/Login" | grep -o 'name="__RequestVerificationToken" type="hidden" value="[^"]*' | head -1 | sed 's/.*value="//')
curl -s -o /dev/null -w "login %{http_code} -> %{redirect_url}\n" -c "$3" -b "$3" -X POST "$BASE/Login" \
  --data-urlencode "LoginForm.UserName=$1" --data-urlencode "LoginForm.Password=$2" \
  --data-urlencode "__RequestVerificationToken=$TOKEN"
