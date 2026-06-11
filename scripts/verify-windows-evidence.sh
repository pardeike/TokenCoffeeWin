#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

if [[ $# -ne 1 ]]; then
  echo "Usage: scripts/verify-windows-evidence.sh artifacts/evidence/windows-friend/YYYY-MM-DD-description" >&2
  exit 64
fi

packet_dir="${1%/}"
summary="$packet_dir/summary.md"

if [[ ! -d "$packet_dir" ]]; then
  echo "Missing evidence packet directory: $packet_dir" >&2
  exit 1
fi

required_files=(
  "summary.md"
  "tray-icon.png"
  "tray-menu.png"
  "dashboard-placement.png"
  "dashboard-light.png"
  "dashboard-dark.png"
  "powercfg-awake.txt"
  "powercfg-off.txt"
)

missing=0
for file in "${required_files[@]}"; do
  if [[ ! -s "$packet_dir/$file" ]]; then
    echo "Missing or empty required evidence file: $packet_dir/$file" >&2
    missing=1
  fi
done

if [[ "$missing" -ne 0 ]]; then
  exit 1
fi

required_value_fields=(
  "Windows version"
  "Architecture"
  "Display scaling"
  "SmartScreen"
)

for field in "${required_value_fields[@]}"; do
  if ! grep -Eq "^${field}:[[:space:]]*[^[:space:]].*$" "$summary"; then
    echo "summary.md is missing a non-empty field: $field" >&2
    missing=1
  fi
done

required_pass_fields=(
  "Tray icon"
  "Tray menu"
  "Dashboard placement"
  "Open/Close"
  "About"
  "Export Forecast Diagnostics"
  "Log in/Log out"
  "Enable/Disable Demo Mode"
  "Quit"
  "Light dashboard"
  "Dark dashboard"
  "Panel position persists"
  "Real sign-in"
  "Token persistence after restart"
  "Logout clears token after restart"
  "Preferred power mode persists"
  "Panel-open refresh"
  "Keep PC awake power request"
  "Off clears power request"
  "No orphan tray icon after quit"
)

for field in "${required_pass_fields[@]}"; do
  if ! grep -Eq "^${field}:[[:space:]]*pass([[:space:]]|$)" "$summary"; then
    echo "summary.md must mark as pass: $field" >&2
    missing=1
  fi
done

if ! grep -qi "Token Coffee" "$packet_dir/powercfg-awake.txt"; then
  echo "powercfg-awake.txt does not mention Token Coffee." >&2
  missing=1
fi

if grep -qi "Token Coffee" "$packet_dir/powercfg-off.txt"; then
  echo "powercfg-off.txt still mentions Token Coffee." >&2
  missing=1
fi

if [[ "$missing" -ne 0 ]]; then
  exit 1
fi

echo "Windows evidence packet accepted: $packet_dir"
