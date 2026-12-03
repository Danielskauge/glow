#!/bin/bash
# Builds Glow.app into ./build. Pass --install to copy it to /Applications and launch it.
set -euo pipefail
cd "$(dirname "$0")"

swift build -c release

APP=build/Glow.app
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp .build/release/Glow "$APP/Contents/MacOS/Glow"
cp Resources/Info.plist "$APP/Contents/Info.plist"
codesign --force --sign - "$APP"
echo "Built $APP"

if [[ "${1:-}" == "--install" ]]; then
    pkill -x Glow 2>/dev/null || true
    rm -rf /Applications/Glow.app
    cp -R "$APP" /Applications/
    open /Applications/Glow.app
    echo "Installed and launched /Applications/Glow.app"
fi
