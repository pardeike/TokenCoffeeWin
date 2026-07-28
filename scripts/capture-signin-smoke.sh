#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

mkdir -p artifacts/evidence/macos-dev
dotnet build src/TokenCoffee.App/TokenCoffee.App.csproj -f net10.0 --source https://api.nuget.org/v3/index.json

runner_pid=""
app_pid=""

cleanup() {
  if [[ -n "$app_pid" ]]; then
    kill "$app_pid" >/dev/null 2>&1 || true
  fi
  kill "$runner_pid" >/dev/null 2>&1 || true
  app_pid=""
  runner_pid=""
}
trap cleanup EXIT

capture_and_text() {
  local image="$1"
  local text="$2"
  brrainztools --app "$app_pid" --frontmost-window --output "$image" >/dev/null
  brrainztools --ascii "$image" --ascii-width 120 --ascii-max-height 80 | sed 's/[[:blank:]]*$//' > "$text"
}

wait_for_text() {
  local pattern="$1"
  local image="$2"
  local text="$3"
  for _ in $(seq 1 40); do
    capture_and_text "$image" "$text"
    if grep -Eiq "$pattern" "$text"; then
      return 0
    fi
    sleep 0.25
  done

  echo "Timed out waiting for screenshot text matching: $pattern" >&2
  sed -n '1,140p' "$text" >&2 || true
  return 1
}

press_button() {
  local title="$1"
  local fallback_point="$2"
  if brrainztools --app "$app_pid" --frontmost-window --press --role AXButton --title "$title" >/dev/null 2>&1; then
    return 0
  fi

  brrainztools --app "$app_pid" --frontmost-window --press-at "$fallback_point" >/dev/null
}

dotnet run --project src/TokenCoffee.App/TokenCoffee.App.csproj \
  -f net10.0 \
  --no-build \
  -- \
  --mock-codex-auth \
  --open-panel \
  --theme light \
  > artifacts/evidence/macos-dev/signin-smoke.log 2>&1 &
runner_pid="$!"

for _ in $(seq 1 40); do
  app_pid="$(pgrep -P "$runner_pid" -f 'TokenCoffee.App.*--mock-codex-auth' | head -n 1 || true)"
  if [[ -n "$app_pid" ]] && brrainztools --app "$app_pid" >/dev/null 2>&1; then
    break
  fi
  sleep 0.25
done

if [[ -z "$app_pid" ]]; then
  echo "TokenCoffee.App child process did not start." >&2
  exit 1
fi

wait_for_text \
  "Sign in to Codex" \
  artifacts/evidence/macos-dev/signin-needs-signin.png \
  artifacts/evidence/macos-dev/signin-needs-signin.txt

press_button "Sign in" "240,204"

wait_for_text \
  "Token Coffee Device Code|LOCAL" \
  artifacts/evidence/macos-dev/signin-device-code.png \
  artifacts/evidence/macos-dev/signin-device-code.txt

press_button "Cancel" "305,230"

wait_for_text \
  "Sign in to Codex" \
  artifacts/evidence/macos-dev/signin-cancelled.png \
  artifacts/evidence/macos-dev/signin-cancelled.txt

generated_at="$(date -u +"%Y-%m-%dT%H:%M:%SZ")"
cat > artifacts/evidence/macos-dev/signin-cancel-smoke.json <<EOF
{
  "generatedAt": "$generated_at",
  "command": "scripts/capture-signin-smoke.sh",
  "mockCodexAuth": "Debug-only --mock-codex-auth",
  "validatedStates": [
    "needs-sign-in",
    "device-code",
    "cancelled-needs-sign-in"
  ],
  "artifacts": [
    "signin-needs-signin.png",
    "signin-device-code.png",
    "signin-cancelled.png"
  ]
}
EOF

printf '%s\n' \
  artifacts/evidence/macos-dev/signin-needs-signin.png \
  artifacts/evidence/macos-dev/signin-device-code.png \
  artifacts/evidence/macos-dev/signin-cancelled.png \
  artifacts/evidence/macos-dev/signin-cancel-smoke.json
