#!/usr/bin/env bash
set -euo pipefail

npm ci
npm run build:css
dotnet restore
dotnet format --verify-no-changes --no-restore
dotnet build --no-restore --configuration Release
dotnet test --no-build --configuration Release
