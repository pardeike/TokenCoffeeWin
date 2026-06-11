# AGENTS.md

Before changing code, read `PLAN.md`, `PROGRESS.md`, and the relevant source files. This repository is not currently full feature parity with the macOS Token Coffee app; treat `PLAN.md` as the active parity checklist.

## Project Intent

TokenCoffeeWin is a separate Windows-focused port of Token Coffee. It should be practical to develop on macOS without a Windows machine, while still producing a Windows tray app that friends can test on real Windows.

Do not turn this into a shared cross-platform codebase with the Swift/macOS app. Port behavior intentionally, but keep this repo independent.

CloudKit/iCloud sync is out of scope for Windows v1. The Windows app is local-only.

## Stack

- .NET 10.
- Avalonia for UI.
- `net10.0` target for the macOS development harness.
- `net10.0-windows10.0.19041.0` plus `win-x64` publish for Windows.
- Windows-specific APIs must stay behind small interfaces/factories so the macOS harness keeps building and running.

## Workflow

Use the scripts instead of ad hoc commands when possible:

```sh
scripts/run-demo.sh
scripts/test.sh
scripts/capture-local-demo.sh
scripts/capture-signin-smoke.sh
scripts/export-demo-diagnostics.sh
scripts/package-windows.sh
```

For UI work, run `scripts/capture-local-demo.sh` and inspect both:

```text
artifacts/evidence/macos-dev/demo-dashboard.png
artifacts/evidence/macos-dev/demo-dashboard-dark.png
artifacts/evidence/macos-dev/signin-device-code.png
artifacts/evidence/macos-dev/signin-cancelled.png
artifacts/evidence/macos-dev/demo-diagnostics.json
```

For Windows-specific work, package from macOS and rely on friend testing until a real Windows machine is available:

```sh
scripts/package-windows.sh
```

Store real Windows evidence under:

```text
artifacts/evidence/windows-friend/YYYY-MM-DD-description/
```

## Evidence

This repo uses evidence-based development. Do not claim UI, tray, power, sign-in, or Windows behavior is done unless there is evidence.

Local evidence can prove:

- The app builds.
- Tests pass.
- The Avalonia dashboard renders on macOS.
- Light/dark visual states are plausible.
- Windows publish succeeds from macOS.
- Demo forecast diagnostics export succeeds.

Local evidence cannot prove:

- Real Windows tray behavior.
- Real Windows taskbar placement with display scaling.
- Real Windows DPAPI persistence.
- Real Windows power requests.
- Real Windows SmartScreen/signing behavior.

Use `FRIEND_TESTING.md` for the current tester checklist.

## Design Rules

- Keep the dashboard compact and operational, not marketing-like.
- Preserve the macOS app's information shape: power mode, weekly quota, estimate, reset time, 5h quota, sync/local status, pace, and graph.
- Use Windows wording where appropriate: tray/notification area, PC awake, taskbar.
- Keep light and dark mode working through Avalonia's effective theme.
- Keep the macOS development harness usable even for Windows-specific features; no-op platform behavior is acceptable only when documented or obvious from the interface boundary.
- Avoid paid dependencies, local Windows VMs, CrossOver assumptions, or Visual Studio-only workflows.

## Code Rules

- Follow the parent repository instructions too.
- Use clear files and folders by feature area.
- Keep Windows P/Invoke and platform-specific behavior isolated.
- Prefer tests for core logic and state transitions.
- Do not add iCloud, CloudKit, Apple Keychain, macOS LaunchAgent, or Swift dependencies.
- On Windows, protect stored tokens with DPAPI or a similarly native Windows mechanism.
- On non-Windows development builds, keep token storage clearly marked as a dev fallback.

## Documentation

Keep docs current as behavior changes:

- `PLAN.md` for remaining parity work and done criteria.
- `PROGRESS.md` for chronological progress.
- `README.md` for current user/developer instructions.
- `FRIEND_TESTING.md` for Windows tester instructions.
- `RELEASE_CHECKLIST.md` for local and Windows release gates.
- `EVIDENCE.md` for accepted proof.

If a change proves or disproves a Windows assumption, update the docs in the same turn.
