# Progress

## 2026-06-11

- Created `TokenCoffeeWin` as a separate .NET/Avalonia repository.
- Added `PLAN.md` to track the remaining feature-parity work. Current state is a working MVP scaffold, not full parity with the macOS app.
- Added repo-local `AGENTS.md` with development, evidence, and documentation rules for the Windows port.
- Added `RELEASE_CHECKLIST.md` and `EVIDENCE.md` to make the release/evidence cycle explicit.
- Added a fail-fast empty-window milestone and captured it with RegionShot:
  - `artifacts/evidence/macos-dev/empty-window-sck.png`
- Added a deterministic demo dashboard and captured it with RegionShot:
  - `artifacts/evidence/macos-dev/demo-dashboard.png`
- Enlarged the selected power segment so the active tab fills its full cell.
- Added light/dark theme plumbing through Avalonia's effective theme and captured forced light/dark evidence:
  - `artifacts/evidence/macos-dev/demo-dashboard-dark.png`
- Added preferred power mode persistence and panel-open stale refresh behavior.
- Added forecast diagnostics export:
  - `artifacts/evidence/macos-dev/demo-diagnostics.json`
- Added package verification to `scripts/package-windows.sh`.
- Added a mockable Codex client boundary and test dispatcher so model behavior can be tested without Windows or an Avalonia UI loop.
- Added model tests for Codex sign-in cancellation, abandoned-login start retry, friendly abandoned-login error text, and refresh while device-code login is active.
- Ported the macOS app's TokenUsageForecast-style core projection to C#, including current-window filtering, burst-aware projection, cycle-run forecast segments, corridor points, and forecast diagnostics summary.
- Updated `QuotaGraphControl` to render day bands, over-limit shading, forecast corridor fill, and low/high forecast segments from the cycle forecast.
- Confirmed `scripts/test.sh` passes:
  - 24 tests passed.
- Confirmed `scripts/package-windows.sh` publishes a self-contained Windows package:
  - `dist/TokenCoffeeWin-win-x64.zip`
- Found RegionShot visible-window capture is not reliable for this Avalonia surface because it can include background pixels. ScreenCaptureKit frontmost-window capture works.

## Next

- Work through `PLAN.md` parity items before calling the app converted.
- Manually exercise live sign-in/cancel/retry paths in the macOS harness before asking Windows friends to test the real Codex flow.
- Keep graph visual tuning open until Windows display-scaling screenshots are available.
- Improve tray behavior after first friend feedback from real Windows.
- Add Windows screenshots from friend testing, especially tray placement, display scaling, and dark-mode behavior.
