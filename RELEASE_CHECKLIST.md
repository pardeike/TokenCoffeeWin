# Release Checklist

Use this checklist before calling a Windows zip release-ready.

## Local Baseline

- Confirm the worktree only contains intended changes.
- Run tests:

```sh
scripts/test.sh
```

- Capture local evidence:

```sh
scripts/capture-local-demo.sh
scripts/capture-signin-smoke.sh
```

- Inspect local screenshots:

```text
artifacts/evidence/macos-dev/demo-dashboard.png
artifacts/evidence/macos-dev/demo-dashboard-dark.png
artifacts/evidence/macos-dev/signin-needs-signin.png
artifacts/evidence/macos-dev/signin-device-code.png
artifacts/evidence/macos-dev/signin-cancelled.png
```

## Package

- Publish and verify the Windows zip:

```sh
scripts/package-windows.sh
```

- Confirm the script reports the expected zip, required runtime files, `README-Windows.txt`, and no stale or extra archive entries.
- Record the zip size in `PROGRESS.md` if it materially changes.

## Windows Friend Test Gate

Before a public Windows release, collect at least one tester packet under:

```text
artifacts/evidence/windows-friend/YYYY-MM-DD-description/
```

Required evidence:

- Windows version, architecture, and display scaling.
- Tray icon screenshot.
- Tray menu screenshot.
- Dashboard placement result showing it opens fully on-screen near the taskbar notification area.
- Dashboard position restart test showing a moved panel position is restored and still on-screen.
- Tray menu action result for Open/Close, About, Export Forecast Diagnostics, Log in/Log out, Enable/Disable Demo Mode, and Quit.
- Dashboard screenshot in light mode.
- Dashboard screenshot in dark mode.
- Real sign-in screenshot if the tester is comfortable testing it.
- Restart test showing token persistence after real sign-in.
- Logout and restart test showing the token store was cleared.
- Preferred power mode restart test.
- Panel-open refresh result after stale quota data.
- `powercfg /requests` while Keep PC awake is active.
- `powercfg /requests` after switching back to Off.
- Restart test result showing whether sign-in persisted.
- Quit test result showing no orphaned tray icon.

Verify the packet before accepting it:

```sh
scripts/verify-windows-evidence.sh artifacts/evidence/windows-friend/YYYY-MM-DD-description
```

## Release Decision

- Current v1/friend-test zip decision: intentionally unsigned.
- Confirm the expected SmartScreen warning remains documented in `README.md`, `FRIEND_TESTING.md`, and packaged `README-Windows.txt`.
- Confirm installer/MSIX/winget/auto-update remain out of scope for v1.
- Confirm known Windows limitations are documented.

## Final Docs

- `README.md` matches the package contents.
- `FRIEND_TESTING.md` matches the current tester flow.
- `EVIDENCE.md` references the latest accepted local and Windows evidence.
- `PROGRESS.md` has the latest completed work and next known gaps.
