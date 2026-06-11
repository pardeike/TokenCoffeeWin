# Evidence

This file indexes proof collected for TokenCoffeeWin. Keep raw logs out of git unless they are needed to explain a failure.

## Local macOS Harness

`scripts/test.sh` passed with 66 tests after the Windows panel position persistence increment.

| Date | Artifact | Proves |
| --- | --- | --- |
| 2026-06-11 | `artifacts/evidence/macos-dev/empty-window-sck.png` | Avalonia app can show a basic window on the Mac development harness. |
| 2026-06-11 | `artifacts/evidence/macos-dev/demo-dashboard.png` | Deterministic dashboard renders in forced light theme, including forecast corridor and low/high segment lines. |
| 2026-06-11 | `artifacts/evidence/macos-dev/demo-dashboard-dark.png` | Deterministic dashboard renders in forced dark theme, including forecast corridor and low/high segment lines. |
| 2026-06-11 | `artifacts/evidence/macos-dev/signin-needs-signin.png` | Debug local harness can show the Codex needs-sign-in state without using the live service. |
| 2026-06-11 | `artifacts/evidence/macos-dev/signin-device-code.png` | Debug local harness can enter the device-code sign-in UI and show a deterministic code. |
| 2026-06-11 | `artifacts/evidence/macos-dev/signin-cancelled.png` | Debug local harness can cancel sign-in and return to needs-sign-in state. |
| 2026-06-11 | `artifacts/evidence/macos-dev/signin-cancel-smoke.json` | Scripted local smoke summary for needs-sign-in, device-code, and cancelled sign-in states. |
| 2026-06-11 | `artifacts/evidence/macos-dev/demo-diagnostics.json` | Demo projection, cycle-run forecast summary, input sample summary, and snapshot diagnostics export from the local harness. |
| 2026-06-11 | `scripts/test.sh` | Tests cover sign-in lifecycle including start cancellation, late start failure after cancellation, cancellation after the device code is shown, late completion failure after cancellation and restart, successful completion refresh, expired sign-in handling, usage-error fallback text, authentication menu state, tray presentation state, runtime demo-mode restore/start behavior, Windows power request-state mapping, Codex device-login request/poll/token exchange, Codex token refresh and unauthorized retry, local JSON token storage and logout cleanup, preferred power mode load/save, panel position persistence, panel-open refresh throttling, panel placement math, forecast projection, diagnostics export shape, and default diagnostics path generation. |

Current local evidence command:

```sh
scripts/test.sh
scripts/capture-local-demo.sh
scripts/capture-signin-smoke.sh
scripts/export-demo-diagnostics.sh
```

## Local Windows Package

`scripts/package-windows.sh` passed on 2026-06-11 and produced:

```text
dist/TokenCoffeeWin-win-x64.zip
```

The package includes `README-Windows.txt`, and `scripts/verify-package.sh` checks that it is present in both the publish directory and zip with expected tester instructions. Verification also compares the complete zip file list against the publish directory to catch stale, missing, or extra archive entries.

Latest observed sizes:

```text
112M dist/TokenCoffeeWin-win-x64.zip
301M dist/publish-win-x64
```

## Windows Friend Evidence

No real Windows tester packet has been accepted yet.

Store future packets under:

```text
artifacts/evidence/windows-friend/YYYY-MM-DD-description/
```

Each accepted packet should include the Windows version, display scaling, screenshots, power request output, and sign-in persistence result. Use `artifacts/evidence/windows-friend/README.md` for the packet format and verify it with:

```sh
scripts/verify-windows-evidence.sh artifacts/evidence/windows-friend/YYYY-MM-DD-description
```

## Current Limits

Local macOS evidence does not prove Windows tray behavior, real taskbar placement, tray menu interaction, DPAPI persistence, SmartScreen behavior, real Codex service behavior, or native Windows power requests as reported by `powercfg`.
