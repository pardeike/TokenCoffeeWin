# Windows Friend Evidence

Store one packet per tester run under:

```text
artifacts/evidence/windows-friend/YYYY-MM-DD-description/
```

Use these required filenames for a packet that is meant to satisfy the Windows v1 release gate:

```text
summary.md
tray-icon.png
tray-menu.png
dashboard-placement.png
dashboard-light.png
dashboard-dark.png
powercfg-awake.txt
powercfg-off.txt
```

Optional but useful files:

```text
dashboard-signed-in.png
diagnostics-export.json
notes.txt
```

`summary.md` should use these fields. Behavior fields must say `pass` for `scripts/verify-windows-evidence.sh` to accept the packet. Add notes after `pass` if needed.

```md
# TokenCoffeeWin Windows Evidence

Windows version:
Architecture:
Display scaling:
SmartScreen:

Tray icon: pass
Tray menu: pass
Dashboard placement: pass
Open/Close: pass
About: pass
Export Forecast Diagnostics: pass
Log in/Log out: pass
Enable/Disable Demo Mode: pass
Quit: pass
Light dashboard: pass
Dark dashboard: pass
Panel position persists: pass
Real sign-in: pass
Token persistence after restart: pass
Logout clears token after restart: pass
Preferred power mode persists: pass
Panel-open refresh: pass
Keep PC awake power request: pass
Off clears power request: pass
No orphan tray icon after quit: pass

Notes:
```

Verify a packet before accepting it:

```sh
scripts/verify-windows-evidence.sh artifacts/evidence/windows-friend/YYYY-MM-DD-description
```
