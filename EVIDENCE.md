# Evidence

This file indexes proof collected for TokenCoffeeWin. Keep raw logs out of git unless they are needed to explain a failure.

## Local macOS Harness

`scripts/test.sh` passed with 24 tests after the forecasting parity increment.

| Date | Artifact | Proves |
| --- | --- | --- |
| 2026-06-11 | `artifacts/evidence/macos-dev/empty-window-sck.png` | Avalonia app can show a basic window on the Mac development harness. |
| 2026-06-11 | `artifacts/evidence/macos-dev/demo-dashboard.png` | Deterministic dashboard renders in forced light theme, including forecast corridor and low/high segment lines. |
| 2026-06-11 | `artifacts/evidence/macos-dev/demo-dashboard-dark.png` | Deterministic dashboard renders in forced dark theme, including forecast corridor and low/high segment lines. |
| 2026-06-11 | `artifacts/evidence/macos-dev/demo-diagnostics.json` | Demo projection, cycle-run forecast summary, input sample summary, and snapshot diagnostics export from the local harness. |

Current local evidence command:

```sh
scripts/capture-local-demo.sh
scripts/export-demo-diagnostics.sh
```

## Windows Friend Evidence

No real Windows tester packet has been accepted yet.

Store future packets under:

```text
artifacts/evidence/windows-friend/YYYY-MM-DD-description/
```

Each accepted packet should include the Windows version, display scaling, screenshots, power request output, and sign-in persistence result.

## Current Limits

Local macOS evidence does not prove Windows tray behavior, taskbar placement, DPAPI persistence, SmartScreen behavior, or Windows power requests.
