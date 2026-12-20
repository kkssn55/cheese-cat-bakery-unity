"""Require the same application identifier in settings and actual build outputs."""
from pathlib import Path
import plistlib
import re
import sys

APP_ID = "com.studioashbell.cheesecatbakery"


def check(tag, value):
    if value != APP_ID:
        raise ValueError(f"{tag} application ID mismatch. Expected {APP_ID}")
    print(tag, "application ID", value)


def project(root):
    yaml = (root / "ProjectSettings/ProjectSettings.asset").read_text()
    entries = re.search(r"^  applicationIdentifier:\n((?:    .+\n)+)", yaml, re.M)
    if entries is None:
        raise ValueError("Missing applicationIdentifier block")
    for key in ("Android", "iPhone", "Standalone"):
        if re.findall(rf"^    {key}: (\S+)$", entries[1], re.M) != [APP_ID]:
            raise ValueError(f"Invalid {key} application identifier")
    setup = (root / "Assets/Editor/ProjectSetup.cs").read_text()
    if f'const string BundleId = "{APP_ID}";' not in setup:
        raise ValueError("Mobile settings would override the application identifier")
    # GameCI builds directly from the serialized Unity settings. The editor's setup
    # menu does not run in that path. A misspelled key silently selects Unity defaults.
    target = re.search(r"^  iOSTargetOSVersionString: (\d+\.\d+)$", yaml, re.M)
    builds = re.search(r"^  buildNumber:\n((?:    .+\n)+)", yaml, re.M)
    build = builds and re.search(r"^    iPhone: ([1-9]\d*)$", builds[1], re.M)
    if not target or f'PlayerSettings.iOS.targetOSVersionString = "{target[1]}";' not in setup:
        raise ValueError("iOS target version differs from ProjectSetup")
    if not build or f'PlayerSettings.iOS.buildNumber = "{build[1]}";' not in setup:
        raise ValueError("iOS build number differs from ProjectSetup")


def xcode(project_file):
    folder = project_file.parent.parent
    with (folder / "Info.plist").open("rb") as stream:
        identifier = plistlib.load(stream)["CFBundleIdentifier"]
    if identifier not in ("$(PRODUCT_BUNDLE_IDENTIFIER)", "${PRODUCT_BUNDLE_IDENTIFIER}"):
        check("iOS Info.plist", identifier)
    # Unity exports a framework and test target with separate identifiers.
    # Inspect the configurations that use the app's root Info.plist.
    configs = re.findall(r"buildSettings\s*=\s*\{(.*?)\n\s*\};\s*name\s*=",
                         project_file.read_text(), re.S)
    app = [c for c in configs if re.search(
        r'INFOPLIST_FILE\s*=\s*"?(?:\$\((?:SRCROOT|PROJECT_DIR)\)/|\./)?Info\.plist"?;', c)]
    if not app:
        raise ValueError("Missing Unity-iPhone app configurations")
    for config in app:
        match = re.search(r'PRODUCT_BUNDLE_IDENTIFIER\s*=\s*"?([^";\s]+)"?;', config)
        if match is None:
            raise ValueError("Missing iOS product bundle identifier")
        check("Unity-iPhone", match[1])


if __name__ == "__main__":
    if len(sys.argv) != 3 or sys.argv[1] not in ("apk", "aab"):
        sys.exit("Expected apk or aab and the package read from its manifest")
    check(sys.argv[1], sys.argv[2])
