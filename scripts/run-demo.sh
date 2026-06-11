#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."
dotnet run --project src/TokenCoffee.App/TokenCoffee.App.csproj -f net10.0 -- --demo --open-panel --evidence
