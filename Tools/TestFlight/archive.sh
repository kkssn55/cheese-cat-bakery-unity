#!/bin/bash
set -euo pipefail
# Use the newest stable Xcode on a standard macOS runner.
export DEVELOPER_DIR="$(python3 - <<'PY'
from pathlib import Path
import re
choices = [(tuple(map(int, m.group(1).split('.'))), p)
           for p in Path('/Applications').glob('Xcode*.app')
           if (m := re.fullmatch(r'Xcode[_-]([0-9]+(?:\.[0-9]+)*)\.app', p.name))]
print((max(choices)[1] if choices else Path('/Applications/Xcode.app'))/'Contents/Developer')
PY
)"
xcodebuild -version
sdk="$(xcrun --sdk iphoneos --show-sdk-version)"
echo "iOS SDK $sdk"
test "${sdk%%.*}" -ge 26
root="$RUNNER_TEMP/ios39"
mkdir -p "$root"
python3 Tools/TestFlight/prepare.py "$RUNNER_TEMP/ios-xcode.zip" "$root"
cd "$root"
build=$(cat build-number)
if ! xcodebuild archive -project CheeseCatBakery/Unity-iPhone.xcodeproj \
    -scheme Unity-iPhone -configuration Release -destination 'generic/platform=iOS' \
    -archivePath "$root/CheeseCatBakery.xcarchive" -derivedDataPath "$root/Derived" \
    CURRENT_PROJECT_VERSION="$build" CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO \
    CODE_SIGN_IDENTITY="" COMPILER_INDEX_STORE_ENABLE=NO >"$root/archive.log" 2>&1; then
    grep -Ei 'error:|fatal error|exception|No such file|permission denied|undefined symbols|^clang:|command failed|BUILD FAILED' "$root/archive.log" | tail -n 45 || true
    tail -n 15 "$root/archive.log" | cut -c1-300
    exit 1
fi
grep -F 'ARCHIVE SUCCEEDED' "$root/archive.log"
apps=(CheeseCatBakery.xcarchive/Products/Applications/*.app)
test "${#apps[@]}" -eq 1
app="${apps[0]}"
test -s "$app/Frameworks/UnityFramework.framework/UnityFramework"
test -s "$app/Assets.car"
test -s "$app/Data/level0" || test -s "$app/Frameworks/UnityFramework.framework/Data/level0"
read_info() { /usr/libexec/PlistBuddy -c "Print :$1" "$app/Info.plist"; }
test "$(read_info CFBundleIdentifier)" = com.studioashbell.cheesecatbakery
test "$(read_info CFBundleVersion)" = "$build"
test "$(read_info CFBundleShortVersionString)" = 0.1.0
exe="$app/$(read_info CFBundleExecutable)"
lipo -archs "$exe"
lipo "$exe" -verify_arch arm64
# The upload step separately requires explicit internal-only support.
if xcodebuild -help > "$root/xcode-help.txt" 2>&1 && grep -qF testFlightInternalTestingOnly "$root/xcode-help.txt"; then
  echo 'Internal-only export supported'
else
  echo '::warning::Verify Xcode internal-only support before signing'
fi
echo "Unsigned Unity archive ready: 0.1.0 ($build) arm64"
COPYFILE_DISABLE=1 tar -czf "$RUNNER_TEMP/Unity39.xcarchive.tar.gz" CheeseCatBakery.xcarchive
shasum -a 256 "$RUNNER_TEMP/Unity39.xcarchive.tar.gz"
