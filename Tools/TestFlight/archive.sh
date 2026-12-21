#!/bin/bash
# This step runs without signing credentials. Stage a release archive of only the checked artifact.
set -euo pipefail
export DEVELOPER_DIR="$(python3 - <<'PY'
from pathlib import Path
import re
choices = [(tuple(map(int, m.group(1).split('.'))), p)
           for p in Path('/Applications').glob('Xcode*.app')
           if (m := re.fullmatch(r'Xcode[_-]([0-9]+(?:\.[0-9]+)*)\.app', p.name))]
preferred = [x for x in choices if x[0][0] == 26]
print((max(preferred or choices)[1] if choices else Path('/Applications/Xcode.app'))/'Contents/Developer')
PY
)"
xcodebuild -version
sdk="$(xcrun --sdk iphoneos --show-sdk-version)"
echo "iOS SDK $sdk"
test "${sdk%%.*}" -ge 26
root="$RUNNER_TEMP/ios-qa"
mkdir "$root"
python3 Tools/TestFlight/prepare.py "$RUNNER_TEMP/ios-xcode.zip" "$root"
cd "$root"
build=$(cat build-number)
if ! xcodebuild archive -project CheeseCatBakery/Unity-iPhone.xcodeproj \
    -scheme Unity-iPhone -configuration Release -destination 'generic/platform=iOS' \
    -archivePath "$root/CheeseCatBakery.xcarchive" -derivedDataPath "$root/Derived" \
    MARKETING_VERSION=0.9.0 CURRENT_PROJECT_VERSION="$build" CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO \
    CODE_SIGN_IDENTITY="" COMPILER_INDEX_STORE_ENABLE=NO >"$root/archive.log" 2>&1; then
    grep -Ei 'error:|fatal error|exception|No such file|permission denied|undefined symbols|^clang:|command failed|BUILD FAILED' "$root/archive.log" | tail -n 30 | cut -c1-320 || true
    exit 1
fi
grep -F 'ARCHIVE SUCCEEDED' "$root/archive.log"
apps=(CheeseCatBakery.xcarchive/Products/Applications/*.app)
test "${#apps[@]}" -eq 1
app="${apps[0]}"
framework="$app/Frameworks/UnityFramework.framework"
test -s "$framework/UnityFramework"
test -s "$app/Assets.car"
test -s "$app/Data/level0" || test -s "$framework/Data/level0"
test -s "$framework/PrivacyInfo.xcprivacy" || test -s "$app/PrivacyInfo.xcprivacy"
read_info() { /usr/libexec/PlistBuddy -c "Print :$1" "$app/Info.plist"; }
test "$(read_info CFBundleIdentifier)" = com.studioashbell.cheesecatbakery
test "$(read_info CFBundleVersion)" = "$build"
test "$(read_info CFBundleShortVersionString)" = 0.9.0
echo "Device deployment target $(read_info MinimumOSVersion)"
read_info CFBundleIcons:CFBundlePrimaryIcon:CFBundleIconName
exe="$app/$(read_info CFBundleExecutable)"
lipo -archs "$exe"
lipo "$exe" -verify_arch arm64
lipo "$framework/UnityFramework" -verify_arch arm64
xcodebuild -help > "$root/xcode-help.txt" 2>&1
grep -qF testFlightInternalTestingOnly "$root/xcode-help.txt" || { echo "::error::Internal-only export unavailable"; exit 1; }
echo "Internal-only export supported"
echo "Unsigned Unity archive ready: 0.9.0 ($build) arm64"
du -sh "$app"
COPYFILE_DISABLE=1 tar -czf "$RUNNER_TEMP/Unity.xcarchive.tar.gz" CheeseCatBakery.xcarchive
shasum -a 256 "$RUNNER_TEMP/Unity.xcarchive.tar.gz"
