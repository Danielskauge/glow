#!/bin/bash
# Installs the latest Glow release into /Applications (or ~/Applications) and opens it.
#   curl -fsSL https://raw.githubusercontent.com/Danielskauge/glow/main/install.sh | bash
set -euo pipefail

URL="https://github.com/Danielskauge/glow/releases/latest/download/Glow.zip"

if [[ "$(uname)" != "Darwin" ]]; then
    echo "Glow only runs on macOS." >&2
    exit 1
fi

major="$(sw_vers -productVersion | cut -d. -f1)"
if (( major < 13 )); then
    echo "Glow needs macOS 13 Ventura or newer." >&2
    exit 1
fi

DEST=/Applications
[[ -w "$DEST" ]] || DEST="$HOME/Applications"
mkdir -p "$DEST"

tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT

echo "Downloading Glow…"
curl -fsSL "$URL" -o "$tmp/Glow.zip"
ditto -x -k "$tmp/Glow.zip" "$tmp"

pkill -x Glow 2>/dev/null || true
rm -rf "$DEST/Glow.app"
ditto "$tmp/Glow.app" "$DEST/Glow.app"
xattr -dr com.apple.quarantine "$DEST/Glow.app" 2>/dev/null || true

open "$DEST/Glow.app"
echo "Installed $DEST/Glow.app — look for the sun icon in your menu bar."
if pgrep -xi flux >/dev/null; then
    echo "Note: f.lux is running. Quit it, or the two apps will fight over your screen colours."
fi
