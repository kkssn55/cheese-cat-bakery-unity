"""Prepare a Unity iOS Xcode export from CI for archiving on macOS.

CI uploads the export as a zip artifact, which drops executable bits. Unity's build phases run
shell scripts and IL2CPP tools from inside the export, so restore the bit on scripts and Mach-O
files. Then check the bundle identifier and the App Store icon, and stamp the version.

    python3 Tools/CI/prepare_ios_upload.py <download folder> --build 202612181240 [--version 0.1.0]
        [--require-icon]

Prints project=<path to Unity-iPhone.xcodeproj>, version=..., build=... and icon=yes|no, also to
$GITHUB_OUTPUT when set.
"""
import argparse
import json
import os
import plistlib
import re
import stat
import sys
from pathlib import Path

import verify_identity

ROOT = Path(__file__).resolve().parents[2]
MACH_O = {b"\xfe\xed\xfa\xce", b"\xce\xfa\xed\xfe", b"\xfe\xed\xfa\xcf", b"\xcf\xfa\xed\xfe",
          b"\xca\xfe\xba\xbe"}


def project_version(root=ROOT):
    text = (root / "ProjectSettings/ProjectSettings.asset").read_text()
    match = re.search(r"^  bundleVersion: (\S+)$", text, re.M)
    if match is None:
        raise ValueError("Missing bundleVersion in ProjectSettings")
    return match[1]


def find_project(folder):
    paths = sorted(Path(folder).rglob("Unity-iPhone.xcodeproj"))
    if len(paths) != 1:
        raise ValueError(f"Expected one Unity-iPhone.xcodeproj, found {len(paths)}")
    return paths[0]


def restore_executables(folder):
    count = 0
    for path in Path(folder).rglob("*"):
        if not path.is_file() or path.is_symlink():
            continue
        with path.open("rb") as stream:
            head = stream.read(4)
        if head[:2] == b"#!" or head in MACH_O:
            mode = path.stat().st_mode
            path.chmod(mode | stat.S_IXUSR | stat.S_IXGRP | stat.S_IXOTH)
            count += 1
    return count


def has_store_icon(export):
    # App Store Connect rejects an upload without the 1024 px marketing icon.
    for contents in export.rglob("AppIcon.appiconset/Contents.json"):
        images = json.loads(contents.read_text()).get("images", [])
        for image in images:
            name = image.get("filename")
            if (name and image.get("size") == "1024x1024"
                    and image.get("idiom") in ("ios-marketing", "universal")
                    and (contents.parent / name).is_file()):
                return True
    return False


def stamp(export, version, build):
    if not re.fullmatch(r"\d+(\.\d+){0,2}", version):
        raise ValueError(f"Invalid marketing version {version!r}")
    if not re.fullmatch(r"\d{1,18}", build):
        raise ValueError(f"Invalid build number {build!r}")
    info = export / "Info.plist"
    with info.open("rb") as stream:
        data = plistlib.load(stream)
    data["CFBundleShortVersionString"] = version
    data["CFBundleVersion"] = build
    with info.open("wb") as stream:
        plistlib.dump(data, stream)


def prepare(folder, build, version=None, require_icon=False):
    project = find_project(folder)
    export = project.parent
    verify_identity.xcode(project / "project.pbxproj")
    executables = restore_executables(export)
    icon = has_store_icon(export)
    if require_icon and not icon:
        raise ValueError("The export has no 1024x1024 App Store icon. Set the iOS app icon in Unity "
                         "Player Settings before uploading. See docs/ios-testflight.md")
    version = version or project_version()
    stamp(export, version, build)
    return {"project": str(project), "version": version, "build": build,
            "icon": "yes" if icon else "no", "executables": str(executables)}


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("folder")
    parser.add_argument("--build", required=True)
    parser.add_argument("--version")
    parser.add_argument("--require-icon", action="store_true")
    args = parser.parse_args()
    try:
        result = prepare(args.folder, args.build, args.version, args.require_icon)
    except ValueError as error:
        print(f"::error::{error}")
        sys.exit(1)
    lines = [f"{key}={value}" for key, value in result.items()]
    print("\n".join(lines))
    if os.environ.get("GITHUB_OUTPUT"):
        with open(os.environ["GITHUB_OUTPUT"], "a") as out:
            out.write("\n".join(lines) + "\n")
