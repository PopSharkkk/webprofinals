#!/usr/bin/env bash
set -euo pipefail

BASE_URL="${1:-http://localhost:8080}"

up_body="$(curl -fsS "$BASE_URL/up")"
grep -q '"ok"' <<< "$up_body"

home_body="$(curl -fsS "$BASE_URL/")"
grep -q "TeamUp" <<< "$home_body"

echo "Smoke checks passed against $BASE_URL"
