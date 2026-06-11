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
- Added light/dark theme plumbing through Avalonia's effective theme and captured forced-dark evidence:
  - `artifacts/evidence/macos-dev/demo-dashboard-dark.png`
- Added preferred power mode persistence and panel-open stale refresh behavior.
- Added forecast diagnostics export:
  - `artifacts/evidence/macos-dev/demo-diagnostics.json`
- Added package verification to `scripts/package-windows.sh`.
- Confirmed `scripts/test.sh` passes:
  - 14 tests passed.
- Confirmed `scripts/package-windows.sh` publishes a self-contained Windows package:
  - `dist/TokenCoffeeWin-win-x64.zip`
- Found RegionShot visible-window capture is not reliable for this Avalonia surface because it can include background pixels. ScreenCaptureKit frontmost-window capture works.

## Next

- Work through `PLAN.md` parity items before calling the app converted.
- Improve tray behavior after first friend feedback from real Windows.
- Add Windows screenshots from friend testing, especially tray placement, display scaling, and dark-mode behavior.
