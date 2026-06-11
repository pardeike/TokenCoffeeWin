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
- Added shared panel/tray menu actions:
  - Open/Close.
  - Log in/Log out title and enabled state from the model.
  - About window.
  - Forecast diagnostics export to the default local diagnostics folder.
  - Enable/disable demo mode.
  - Quit.
- Added active/off tray icon and tooltip state updates tied to the selected power mode.
- Added tests for authentication menu state and default diagnostics export paths.
- Added runtime demo mode toggle behavior:
  - Live quota/auth display state is snapshotted before enabling demo mode.
  - Bundled demo data is applied while demo mode is active.
  - Disabling demo mode restores previous live state or starts live runtime if the app was launched in demo mode.
  - Demo mode cannot be enabled while a device-code sign-in flow is active.
- Added clearer local model handling for expired sign-in and empty usage-refresh errors:
  - Expired sign-in moves the model back to `NeedsSignIn` with a re-sign-in prompt.
  - Empty usage-refresh exception messages display `Could not refresh Codex usage.`
- Added local Codex client tests for token-refresh behavior:
  - Stale stored tokens are refreshed before usage fetch.
  - Unauthorized usage fetch retries once with refreshed tokens.
  - Rejected refresh tokens are deleted and reported as needing sign-in.
  - The configured `/backend-api` base path is preserved in the usage URL.
- Added local auth token store tests:
  - JSON dev tokens round-trip across store instances.
  - JSON dev token deletion removes the file.
  - `CodexNativeClient.LogoutAsync` clears stored tokens.
- Confirmed `scripts/test.sh` passes:
  - 38 tests passed.
- Refreshed local RegionShot evidence:
  - `artifacts/evidence/macos-dev/demo-dashboard.png`
  - `artifacts/evidence/macos-dev/demo-dashboard-dark.png`
- Refreshed demo forecast diagnostics:
  - `artifacts/evidence/macos-dev/demo-diagnostics.json`
- Confirmed `scripts/package-windows.sh` publishes a self-contained Windows package:
  - `dist/TokenCoffeeWin-win-x64.zip`
  - Current local package output: 112M zip, 301M publish directory.
- Found RegionShot visible-window capture is not reliable for this Avalonia surface because it can include background pixels. ScreenCaptureKit frontmost-window capture works.
- Found RegionShot AX pressing cannot currently click the in-panel Avalonia menu button because the exposed element tree only resolves the window chrome group at those coordinates. A useful RegionShot improvement would be a raw coordinate click fallback for visible UI that is not AX-addressable.

## Next

- Work through `PLAN.md` parity items before calling the app converted.
- Manually exercise live sign-in/cancel/retry paths in the macOS harness before asking Windows friends to test the real Codex flow.
- Keep graph visual tuning open until Windows display-scaling screenshots are available.
- Improve tray behavior after first friend feedback from real Windows, especially tray menu actions and active/off icon state.
- Add Windows screenshots from friend testing, especially tray placement, display scaling, and dark-mode behavior.
