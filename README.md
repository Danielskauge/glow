# Glow

A tiny macOS menu bar app that slowly turns your screen red in the evening. Three times and a slider — no location, no sunset maths, no account.

**Website:** https://danielskauge.github.io/glow

## Install

Paste into Terminal (macOS 13+, Apple Silicon & Intel):

```bash
curl -fsSL https://raw.githubusercontent.com/Danielskauge/glow/main/install.sh | bash
```

It downloads the latest release into `/Applications` and opens it. Run it again to update. Quit f.lux first — both apps set the display colours and will fight.

**Windows 10/11** — paste into PowerShell:

```powershell
irm https://raw.githubusercontent.com/Danielskauge/glow/main/install.ps1 | iex
```

Installs to `%LOCALAPPDATA%\Programs\Glow`, adds a Start menu shortcut and starts it in the tray. Windows limits strong tints by default, so the installer offers to unlock deep red (one admin prompt, then sign out and back in). The Windows source is in [`windows/`](windows) and is built by GitHub Actions; attach the `Glow.exe` artifact to the release.

## How it works

- **Start fading** (default 20:00) → **Full strength** (23:00) → **Back to normal** (07:00)
- **Strength** slider from soft warm (~4000 K) to pure red, previewed live while you drag
- Tints every display by scaling its gamma tables; macOS restores normal colours if Glow quits or crashes
- Launch at login toggle in Settings

## Build from source

```bash
./build.sh            # universal build into build/Glow.app
./build.sh --install  # also copy to /Applications and launch
./build.sh --zip      # also create build/Glow.zip for a release
```

## Uninstall

Quit Glow from the menu bar and delete `Glow.app` from Applications.
