# Friend Testing

Ask testers to extract `TokenCoffeeWin-win-x64.zip`, read `README-Windows.txt`, and run `TokenCoffee.App.exe`.

For evidence that can satisfy the Windows v1 release gate, store the packet under:

```text
artifacts/evidence/windows-friend/YYYY-MM-DD-description/
```

Use the packet format in `artifacts/evidence/windows-friend/README.md` and verify it with:

```sh
scripts/verify-windows-evidence.sh artifacts/evidence/windows-friend/YYYY-MM-DD-description
```

Useful feedback:

- Windows version.
- CPU architecture.
- Display scaling percentage.
- Whether SmartScreen warned or blocked the intentionally unsigned executable.
- Whether the tray icon appears in the notification area or overflow menu.
- Whether left click opens and closes the dashboard.
- Whether the dashboard opens near the taskbar notification area and stays fully on-screen.
- Whether dragging the dashboard, quitting, and reopening restores that dashboard position.
- Whether right click opens the menu.
- Whether the tray menu includes Open/Close, About, Export Forecast Diagnostics, Log in or Log out, Enable or Disable Demo Mode, and Quit.
- Whether Enable Demo Mode switches to the bundled 72% demo dashboard and Disable Demo Mode returns to the previous live or sign-in state.
- Whether Export Forecast Diagnostics creates a JSON file under `%LocalAppData%\TokenCoffee\Diagnostics`.
- Whether the tray icon/tooltip changes when switching between `Off`, `Keep PC awake`, and `Keep screen on`.
- Whether the preferred power mode survives app restart.
- Whether opening the dashboard after it has been closed for a while refreshes stale quota data.
- Screenshot of the dashboard in demo mode.
- Screenshot of the dashboard with Windows app mode set to Dark.
- Screenshot of the tray menu.
- Screenshot of the dashboard after real sign-in, if they are comfortable testing that.
- Whether signing in, quitting, and reopening keeps the account signed in through the Windows token store.
- Whether Log out clears the signed-in state, and reopening still requires sign-in.
- Output of `powercfg /requests` while `Keep PC awake` is active.
- Output of `powercfg /requests` after switching back to `Off`.
- Whether quitting removes the tray icon without leaving an orphan.

Do not expect pixel perfection yet. For this stage, useful results are startup, tray behavior, panel placement, light/dark mode, sign-in behavior, display scaling issues, and whether power requests are set and cleared.
