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

capture_dashboard() {
  local theme="$1"
  local image="$2"
  local text="$3"
  local log="$4"
  local -a app_args=(--demo --open-panel --evidence)
  if [[ "$theme" != "system" ]]; then
    app_args+=(--theme "$theme")
  fi

  cleanup
  app_pid=""
  dotnet run --project src/TokenCoffee.App/TokenCoffee.App.csproj -f net10.0 --no-build -- "${app_args[@]}" > "$log" 2>&1 &
  runner_pid="$!"

  for _ in $(seq 1 40); do
    app_pid="$(pgrep -P "$runner_pid" -f 'TokenCoffee.App.*--demo' | head -n 1 || true)"
    if [[ -n "$app_pid" ]] && brrainztools --app "$app_pid" >/dev/null 2>&1; then
      break
    fi
    sleep 0.25
  done

  if [[ -z "$app_pid" ]]; then
    echo "TokenCoffee.App child process did not start." >&2
    exit 1
  fi

  brrainztools --app "$app_pid" --frontmost-window --output "$image"
  brrainztools --ascii "$image" --ascii-width 120 --ascii-max-height 80 | sed 's/[[:blank:]]*$//' > "$text"
  cleanup
}

capture_dashboard light artifacts/evidence/macos-dev/demo-dashboard.png artifacts/evidence/macos-dev/demo-dashboard.txt artifacts/evidence/macos-dev/run.log
capture_dashboard dark artifacts/evidence/macos-dev/demo-dashboard-dark.png artifacts/evidence/macos-dev/demo-dashboard-dark.txt artifacts/evidence/macos-dev/run-dark.log
