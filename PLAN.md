# TokenCoffeeWin Plan

## Goal

Build a release-ready Windows version of Token Coffee in this separate repository. The v1 package target is a polished self-contained zip, not an installer. It should match the macOS app's core workflow closely enough for real use:

- Windows notification-area tray app instead of macOS menu-bar app.
- Compact 480x272 dashboard with the same information shape and visual density.
- Off, Keep PC awake, and Keep screen on modes.
- ChatGPT/Codex device-code sign-in, token refresh, usage fetch, local sample history, and quota forecasting.
- Light/dark UI following the Windows app theme.
- Evidence-based development with local macOS screenshots and real Windows screenshots from testers.

CloudKit/iCloud sync is out of scope for Windows v1. The Windows app is local-only.
Code signing is a release gate decision, not an implementation requirement for the local work cycle. The current friend-test/v1 zip path is intentionally unsigned unless real tester feedback changes that decision.

## Current State

The repository is a working MVP scaffold, not a full converted app yet.

Implemented:

- .NET/Avalonia solution with a macOS development harness and a Windows target.
- Deterministic demo dashboard.
- BrrainzTools screenshot evidence for forced light and forced dark mode.
- Self-contained `win-x64` publish from macOS.
- Packaged `README-Windows.txt` copied into the zip with run instructions, unsigned-build notice, and friend-test checklist.
- Basic tray app wiring for Windows.
- Shared panel/tray menu action set with Open/Close, Log in/Log out state, About, diagnostics export, Enable/Disable Demo Mode, and Quit.
- Local tray presentation tests for Open/Close title, Log in/Log out enabled state, demo-mode enabled state, active/off icon choice, and tooltip text for each power mode.
- Local panel placement helper that positions the dashboard near the bottom-right working area and clamps it on-screen for narrow, short, and negative-coordinate monitor cases.
- Windows panel position persistence with stale-coordinate clamping, plus a drag gesture for the borderless panel.
- Basic Codex native auth and usage client.
- DPAPI-backed token store on Windows and JSON dev token store on non-Windows.
- Local tests for JSON dev token persistence, token deletion, and Codex logout clearing stored tokens.
- Local JSONL quota sample store.
- Basic Windows power request controller.
- Local Windows power request-state tests for Off, Keep PC awake, and Keep screen on system/display request mapping.
- Preferred power mode settings store.
- Local AppModel tests for preferred power mode load/save, power-controller application, and panel-open quota refresh throttling.
- Mockable Codex client boundary for model tests.
- Tested sign-in lifecycle transitions for start cancellation, cancellation after the device code is shown, abandoned-login start retry, late canceled start/completion failures, successful completion refresh, and refresh while device-code login is active.
- Runtime demo mode toggle that snapshots live state, applies bundled demo data, and restores live state or starts live runtime when disabled.
- Clearer local model handling for expired sign-in and empty usage-refresh error messages.
- Local Codex client tests for stale-token refresh, unauthorized usage retry with refreshed tokens, rejected refresh-token cleanup, and `/backend-api` usage URL preservation.
- Local Codex device-login client tests for device-code request mapping, legacy `usercode` response fallback, pending poll handling, token-code exchange, and saved auth tokens.
- C# port of the macOS app's TokenUsageForecast-style projection, including burst-aware projection and cycle-run forecast structures.
- Graph rendering uses alternating day bands, over-limit shading, forecast corridor fill, and low/high forecast segments from the cycle forecast.
- Demo diagnostics export command.
- About window.
- Release checklist and evidence index.
- Package verification script that requires runtime files, `README-Windows.txt`, and an exact zip-to-publish file listing.
- Windows friend evidence packet template and verifier.

Not complete yet:

- Graph rendering still needs real Windows display-scaling feedback and possible visual tuning.
- Windows tray/window behavior proven on real Windows.
- Real Codex sign-in and usage fetch proven against the live service on real Windows.
- Power behavior proven with `powercfg /requests`.
- Real Windows evidence for settings persistence and panel-open refresh behavior.
- Real Windows evidence for dragging the dashboard and restoring its position across app restarts.
- Live login cancellation/restart behavior proven against the real Codex service.
- Tray menu actions proven on real Windows.
- Windows screenshots for display scaling, light/dark mode, tray placement, panel placement, and real usage.

## Development Rules

- Keep this as its own Windows-focused repository. Do not share a codebase with the Swift/macOS app.
- Continue developing primarily on macOS through the Avalonia `net10.0` harness.
- Keep Windows APIs isolated behind small interfaces/factories so the macOS harness keeps building and running.
- Avoid paid dependencies, Visual Studio-only workflows, CrossOver, local Windows VMs, or heavy virtualization.
- Prefer boring .NET/Avalonia code over clever cross-platform abstractions.
- Keep package output unsigned for now. Signing and installers are separate release-hardening work.
- Keep `scripts/test.sh`, `scripts/capture-local-demo.sh`, `scripts/export-demo-diagnostics.sh`, and `scripts/package-windows.sh` as the canonical local cycle.
- Use `RELEASE_CHECKLIST.md` before calling a zip release-ready.
- Record accepted proof in `EVIDENCE.md`.

## Evidence Rules

Every UI-facing change should leave evidence.

Local macOS evidence:

```sh
scripts/test.sh
scripts/capture-local-demo.sh
scripts/export-demo-diagnostics.sh
```

Expected local screenshot outputs:

```text
artifacts/evidence/macos-dev/demo-dashboard.png
artifacts/evidence/macos-dev/demo-dashboard-dark.png
artifacts/evidence/macos-dev/signin-needs-signin.png
artifacts/evidence/macos-dev/signin-device-code.png
artifacts/evidence/macos-dev/signin-cancelled.png
artifacts/evidence/macos-dev/demo-diagnostics.json
```

Windows tester evidence should be stored under:

```text
artifacts/evidence/windows-friend/YYYY-MM-DD-description/
```

Ask testers for:

- Windows version and display scaling percentage.
- Screenshot of the tray icon/menu.
- Screenshot of the dashboard in light mode.
- Screenshot of the dashboard in dark mode.
- Screenshot after real sign-in, if they are comfortable testing that.
- `powercfg /requests` while Keep PC awake is active.
- `powercfg /requests` after switching back to Off.

## Parity Work

### 0. Work-Cycle Hardening

- Keep release gates explicit:
  - Tests pass.
  - Local light/dark screenshots are current.
  - Demo diagnostics export is current.
  - Windows package verification passes.
  - At least one real Windows tester packet is accepted.
  - Signing decision is recorded.
- Keep package shape to a polished zip for v1.
- Keep installer, MSIX, winget, and auto-update out of v1.

Acceptance:

- `RELEASE_CHECKLIST.md` can be followed without repo-specific guesswork.
- `EVIDENCE.md` points to the current local evidence and any accepted Windows evidence.
- `scripts/package-windows.sh` recreates the zip from scratch and fails if the zip misses required runtime files, misses `README-Windows.txt`, or contains entries that do not match the publish directory.
- `scripts/verify-windows-evidence.sh` rejects incomplete Windows tester packets before they are accepted as release evidence.

### 1. Core Model Parity

- Keep local sign-in restart behavior aligned with the macOS app:
  - Cancelled start/completion failures must not overwrite a cancelled or restarted device-code flow.
- Keep CloudKit excluded, but preserve local sample retention and merge semantics.
- Add tests for model state transitions that do not require Windows.

Acceptance:

- `scripts/test.sh` passes.
- Local demo still screenshots correctly.
- Model tests cover login start cancellation, cancellation after the device code is shown, restartable abandoned-login start failure, late canceled start/completion failures, successful login completion refresh, and refresh not interrupting active device-code login.
- `scripts/capture-signin-smoke.sh` can start the local harness with a Debug-only mock Codex client, enter device-code sign-in, cancel sign-in, and return to needs-sign-in state.

### 2. Forecasting Parity

- Keep the Windows forecast aligned with the macOS `TokenUsageForecast` behavior.
- Preserve the seven-day window, sample filtering, burst-aware projection, low/high range, cycle-run forecast segments, corridor points, and pace states.
- Add fixture-based tests as the macOS forecast model evolves.

Acceptance:

- Demo dashboard values still match the expected evidence scenario.
- Forecast tests cover low/high estimates and pace state.
- Graph input data includes enough structure to render forecast bands/segments.
- Demo evidence projects `72% estimate 104-147%`, matching the current macOS forecast expectation.

### 3. Graph and UI Parity

- Bring the graph closer to the macOS app:
  - Full seven-day x-axis.
  - Alternating local-day bands.
  - Forecast corridor or low/high visual range.
  - Over-limit red section.
  - Renew deadline bar.
  - Monospaced digits where the original uses them.
- Keep the current compact dashboard dimensions unless Windows display scaling proves a need to adjust.
- Keep text and controls readable in light and dark mode.

Acceptance:

- `scripts/capture-local-demo.sh` produces good forced-light and forced-dark screenshots.
- No clipped text at 480x272 in the demo scenario.
- Local screenshots show the forecast corridor and low/high segment lines.
- First Windows tester screenshots show acceptable layout at common scaling values.

### 4. Tray and Window Behavior

- Prove and refine Windows tray behavior:
  - Tray icon appears in the notification area or overflow.
  - Left click toggles the dashboard.
  - Right click opens a menu.
  - Window positions near the taskbar tray area and remains on screen with display scaling.
  - Dragged window position is saved and restored across app restarts.
  - Active/off tray icon updates when power mode changes.
- Keep menu actions aligned across the tray menu and in-panel menu:
  - Open/Close.
  - Log in/Log out with correct enabled state.
  - About.
  - Quit.
  - Forecast diagnostics export.
  - Enable/disable demo mode.

Acceptance:

- Local tray presentation tests cover menu labels/enabled state, active/off icon choice, and power-mode tooltip text.
- Local placement tests cover the bottom-right working-area calculation and on-screen clamping.
- Local settings/placement tests cover stored panel position round-trip, preservation across power-mode saves, and stale-position clamping.
- Friend screenshots confirm tray icon, tray menu, panel placement, and dark-mode panel.
- Friend tester confirms a moved panel position survives quit and relaunch.
- Friend tester confirms Open/Close, About, Export Forecast Diagnostics, Log in/Log out, and Quit actions behave as expected.
- No obvious duplicate windows or orphaned tray icons after quit.

### 5. Windows Power Behavior

- Validate the current `PowerCreateRequest`/`PowerSetRequest` implementation on real Windows.
- Confirm Off clears system/display requests.
- Keep local tests for the expected system/display request mapping:
  - Off: no system or display request.
  - Keep PC awake: system request only.
  - Keep screen on: system and display requests.
- Decide whether any Windows lid-close behavior is worth documenting. Do not promise macOS-style closed-lid behavior unless it is actually proven.

Acceptance:

- Local request-state tests prove the intended mode-to-request mapping.
- Friend `powercfg /requests` output shows Token Coffee while Keep PC awake is active.
- `powercfg /requests` no longer shows Token Coffee after Off or Quit.
- The README clearly documents Windows power behavior and limitations.

### 6. Real Codex Flow

- Prove live device-code login on Windows.
- Verify token storage survives restart through DPAPI.
- Prove token refresh and unauthorized retry against the real Codex service on Windows.
- Prove logout clears the DPAPI token store on real Windows.

Acceptance:

- Local fake-service client tests cover device-code request, pending poll, token-code exchange, and saved tokens.
- Tester can sign in, see real quota, restart the app, and still see quota without signing in again.
- Logout returns to needs-sign-in and removes stored tokens.
- Error states are comprehensible in the compact panel.

### 7. Packaging

- Keep `scripts/package-windows.sh` as the no-license local packaging path.
- Keep self-contained zip until a real installer is justified.
- Later evaluate:
  - Framework-dependent smaller zip.
  - Single-file size tradeoffs.
  - Code signing.
  - Installer/startup integration.

Acceptance:

- `scripts/package-windows.sh` publishes from macOS.
- The zip extracts and starts on a friend's Windows machine.
- README, `README-Windows.txt`, and friend-testing docs match the package contents.

## Done Criteria For Windows v1

Windows v1 is done when:

- `scripts/test.sh` passes.
- `scripts/capture-local-demo.sh` produces current light and dark evidence.
- `scripts/export-demo-diagnostics.sh` produces current forecast diagnostics.
- `scripts/package-windows.sh` produces a tested `win-x64` zip.
- At least one real Windows tester has verified startup, tray behavior, light/dark dashboard, real sign-in, token persistence after restart, and power requests.
- The signing decision is recorded as intentionally unsigned for the current v1/friend-test zip.
- Known limitations are documented in README and friend-testing notes.
- iCloud/CloudKit remains explicitly out of scope.

## Friend-Test Ready Criteria

The current local work cycle can be considered ready to hand to friends when:

- `scripts/test.sh` passes.
- `scripts/capture-local-demo.sh` produces current light and dark dashboard evidence.
- `scripts/capture-signin-smoke.sh` produces current needs-sign-in, device-code, and cancelled sign-in evidence.
- `scripts/export-demo-diagnostics.sh` produces current forecast diagnostics.
- `scripts/package-windows.sh` produces a verified unsigned `win-x64` zip.
- `README.md`, `FRIEND_TESTING.md`, `RELEASE_CHECKLIST.md`, `EVIDENCE.md`, and packaged `README-Windows.txt` describe the handoff and evidence packet flow.

## Out Of Scope For Windows V1

- iCloud/CloudKit sync or any cross-device history sync.
- Installer, MSIX, winget, Microsoft Store, auto-update, or startup integration.
- macOS-style closed-lid/clamshell promises.
- Local Windows VM, CrossOver, or Visual Studio-only workflows.
- Shared Swift/C# codebase or cross-platform core extraction.
- Pixel-perfect macOS UI matching.
- Windows architectures beyond `win-x64` unless tester evidence shows demand.
