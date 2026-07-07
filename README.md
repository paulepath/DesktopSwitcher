# EPath Desktop Switcher

Hidden Windows 11 virtual desktop hotkeys.

## Hotkeys

- `Ctrl + Alt + 1` through `Ctrl + Alt + 9`: switch to an existing desktop by left-to-right index.
- `Ctrl + Alt + Left`: previous desktop.
- `Ctrl + Alt + Right`: next desktop.

Number hotkeys only switch to desktops that already exist. Missing desktops are logged and ignored.

## Design

Windows services cannot receive global hotkeys from the logged-in desktop session. This project uses:

- `EPath Desktop Switcher`: a real Windows service that starts automatically and launches one hidden agent per active user session.
- `DesktopSwitcher.Agent`: a hidden WinForms process that registers global hotkeys and performs desktop navigation.
- `DesktopSwitcher.Shared`: shared error logging.

## Install

Run from an elevated PowerShell session:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

Logs are written to:

```text
%ProgramData%\DesktopSwitcher\logs\DesktopSwitcher.log
```

## Uninstall

Run from an elevated PowerShell session:

```powershell
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1
```

Add `-RemoveLogs` to remove logs as well.
