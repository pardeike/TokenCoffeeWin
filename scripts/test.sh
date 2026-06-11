#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."
dotnet restore TokenCoffeeWin.slnx --source https://api.nuget.org/v3/index.json
dotnet test TokenCoffeeWin.slnx --no-restore
