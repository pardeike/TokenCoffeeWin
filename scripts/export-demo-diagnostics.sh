#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

mkdir -p artifacts/evidence/macos-dev
output="${1:-artifacts/evidence/macos-dev/demo-diagnostics.json}"

dotnet build src/TokenCoffee.App/TokenCoffee.App.csproj -f net10.0 --source https://api.nuget.org/v3/index.json
dotnet run --project src/TokenCoffee.App/TokenCoffee.App.csproj -f net10.0 --no-build -- --demo --evidence --export-diagnostics "$output"
printf '%s\n' "$output"
