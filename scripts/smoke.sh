#!/usr/bin/env bash
set -euo pipefail

BASE_URL="${1:-http://localhost:8080}"

curl -fsS "$BASE_URL/up" | grep -q '"ok"'
curl -fsS "$BASE_URL/" | grep -q "TeamUp"

echo "Smoke checks passed against $BASE_URL"
