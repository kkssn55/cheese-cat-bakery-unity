"""Prepare a Unity iOS Xcode export from CI for archiving on macOS.

CI uploads the export as a zip artifact, which drops executable bits. Unity's build phases run
shell scripts and IL2CPP tools from inside the export, so restore the bit on scripts and Mach-O
files. Then check the bundle identifier, the UIScene manifest and the App Store icon, and stamp the version.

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
import struct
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


def png_shape(path):
    """Width, height and whether the PNG can carry alpha (colour type 4/6 or a tRNS chunk)."""
    data = Path(path).read_bytes()
    if not data.startswith(b"\x89PNG\r\n\x1a\n") or data[12:16] != b"IHDR":
        raise ValueError(f"Not a PNG: {path}")
    width, height = struct.unpack_from(">II", data, 16)
    alpha = data[25] in (4, 6) or b"tRNS" in data[:data.find(b"IDAT")]
    return width, height, alpha


def store_icon(export):
    # App Store Connect rejects an upload without an opaque 1024x1024 marketing icon.
    for contents in sorted(export.rglob("AppIcon.appiconset/Contents.json")):
        for image in json.loads(contents.read_text()).get("images", []):
            name = image.get("filename")
            if (name and image.get("size") == "1024x1024"
                    and image.get("idiom") in ("ios-marketing", "universal")
                    and (contents.parent / name).is_file()):
                return contents.parent / name
    return None


def has_store_icon(export):
    icon = store_icon(export)
    if icon is None:
        return False
    width, height, alpha = png_shape(icon)
    return (width, height) == (1024, 1024) and not alpha


def scene_class(info):
    """Unity owns one window. The iOS 27 SDK requires scene lifecycle adoption (TN3187)."""
    manifest = info.get("UIApplicationSceneManifest")
    if not isinstance(manifest, dict):
        raise ValueError("The export has no UIScene manifest. See Assets/Editor/IosScene.cs")
    configs = manifest.get("UISceneConfigurations")
    scenes = configs.get("UIWindowSceneSessionRoleApplication") if isinstance(configs, dict) else None
    if (manifest.get("UIApplicationSupportsMultipleScenes", False) is not False
            or not isinstance(scenes, list) or len(scenes) != 1 or not isinstance(scenes[0], dict)):
        raise ValueError("Expected a single window UIScene configuration for Unity")
    name = scenes[0].get("UISceneDelegateClassName")
    if not isinstance(name, str) or not re.fullmatch(r"[A-Za-z_]\w*", name):
        raise ValueError("Missing or invalid UIScene delegate class")
    return name


def scene_delegate(export):
    """Check target membership, not just the presence of a PBXBuildFile or a test target."""
    name = scene_class(plistlib.loads((export / "Info.plist").read_bytes()))
    project = (export / "Unity-iPhone.xcodeproj/project.pbxproj").read_text(errors="replace")
    phases = re.findall(r"isa\s*=\s*PBXSourcesBuildPhase;[^{}]*?\bfiles\s*=\s*\((.*?)\);", project, re.S)
    framework = [phase for phase in phases if "/* UnityAppController.mm in Sources */" in phase]
    implementation = re.compile(rf"^\s*@implementation\s+{re.escape(name)}\b", re.M)
    if not any(implementation.search(path.read_text(errors="replace"))
               and any(f"/* {path.name} in Sources */" in phase for phase in framework)
               for path in export.glob("Libraries/Plugins/iOS/*.mm")):
        raise ValueError(f"The export does not compile the scene delegate {name} of its UIScene manifest")
    return name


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
    scene_delegate(export)
    executables = restore_executables(export)
    icon = has_store_icon(export)
    if require_icon and not icon:
        raise ValueError("The export has no opaque 1024x1024 App Store icon. "
                         "See Assets/Editor/IosAppIcon.cs and docs/ios-testflight.md")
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
