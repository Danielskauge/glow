#!/bin/bash
# Builds a universal (Apple Silicon + Intel) Glow.app into ./build.
#   --install   copy it to /Applications and launch it
#   --zip       also create build/Glow.zip for a GitHub release
set -euo pipefail
cd "$(dirname "$0")"

swift build -c release --arch arm64 --arch x86_64
BIN="$(swift build -c release --arch arm64 --arch x86_64 --show-bin-path)/Glow"

APP=build/Glow.app
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp "$BIN" "$APP/Contents/MacOS/Glow"
cp Resources/Info.plist "$APP/Contents/Info.plist"
codesign --force --sign - "$APP"
echo "Built $APP"

for arg in "$@"; do
    case "$arg" in
        --zip)
            rm -f build/Glow.zip
            ditto -c -k --keepParent "$APP" build/Glow.zip
            echo "Zipped build/Glow.zip"
            ;;
        --install)
            pkill -x Glow 2>/dev/null || true
            rm -rf /Applications/Glow.app
            cp -R "$APP" /Applications/
            open /Applications/Glow.app
            echo "Installed and launched /Applications/Glow.app"
            ;;
    esac
done
