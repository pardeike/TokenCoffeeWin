#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

rm -rf dist/publish-win-x64
rm -f dist/TokenCoffeeWin-win-x64.zip
mkdir -p dist

dotnet publish src/TokenCoffee.App/TokenCoffee.App.csproj \
  -f net10.0-windows10.0.19041.0 \
  -r win-x64 \
  -c Release \
  --self-contained true \
  --source https://api.nuget.org/v3/index.json \
  -p:PublishSingleFile=true \
  -p:PublishReadyToRun=true \
  -o dist/publish-win-x64

cp packaging/README-Windows.txt dist/publish-win-x64/README-Windows.txt

(
  cd dist/publish-win-x64
  zip -qr ../TokenCoffeeWin-win-x64.zip .
)

scripts/verify-package.sh dist/TokenCoffeeWin-win-x64.zip dist/publish-win-x64
