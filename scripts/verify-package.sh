#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

zip_path="${1:-dist/TokenCoffeeWin-win-x64.zip}"
publish_dir="${2:-dist/publish-win-x64}"

if [[ ! -f "$zip_path" ]]; then
  echo "Missing zip: $zip_path" >&2
  exit 1
fi

required=(
  "TokenCoffee.App.exe"
  "README-Windows.txt"
  "Resources/DemoQuotaData.json"
  "av_libglesv2.dll"
  "libHarfBuzzSharp.dll"
  "libSkiaSharp.dll"
)

for path in "${required[@]}"; do
  if [[ ! -f "$publish_dir/$path" ]]; then
    echo "Missing published file: $publish_dir/$path" >&2
    exit 1
  fi
done

published_listing="$(cd "$publish_dir" && find . -type f -print | sed 's#^\./##' | LC_ALL=C sort)"
zip_listing="$(unzip -Z1 "$zip_path" | grep -v '/$' | LC_ALL=C sort)"
if [[ "$published_listing" != "$zip_listing" ]]; then
  echo "Zip contents do not exactly match published files." >&2
  diff -u <(printf '%s\n' "$published_listing") <(printf '%s\n' "$zip_listing") >&2 || true
  exit 1
fi

for path in "${required[@]}"; do
  if ! grep -Fxq "$path" <<<"$zip_listing"; then
    echo "Missing zipped file: $path" >&2
    exit 1
  fi
done

readme="$publish_dir/README-Windows.txt"
for text in \
  "TokenCoffee.App.exe" \
  "unsigned test build" \
  "Windows SmartScreen" \
  "powercfg /requests" \
  "notification area" \
  "moved position"
do
  if ! grep -Fq "$text" "$readme"; then
    echo "README-Windows.txt missing expected text: $text" >&2
    exit 1
  fi
done

du -sh "$zip_path" "$publish_dir"
