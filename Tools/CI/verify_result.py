"""Check real GameCI outputs. Never publish a build on an empty glob."""
from pathlib import Path
import plistlib
from xml.etree import ElementTree
from zipfile import ZipFile
import sys
import prepare_ios_upload
import verify_identity


MOTION_BRIDGE = "CheeseCatMotion.mm"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def tests(folder):
    paths = list(folder.rglob("*-results.xml"))
    require(len(paths) == 1, "Expected a single EditMode result")
    report = ElementTree.parse(paths[0]).getroot()
    cases = list(report.iter("test-case"))
    require(report.get("result") == "Passed" and len(cases) > 0, "No passing EditMode run")
    require(int(report.get("total", "0")) == len(cases) == int(report.get("passed", "0")),
            "Missing, failed, or skipped tests")
    require(all(case.get("result") == "Passed" for case in cases), "Non-passing test case")
    require(any("CheeseCat" in case.get("fullname", "") for case in cases),
            "CheeseCat tests missing")
    return len(cases)


def android(folder, kind):
    require(kind in ("apk", "aab"), "Invalid Android output")
    paths = list(folder.glob("*." + kind))
    require(len(paths) == 1, "Expected one Android " + kind)
    with ZipFile(paths[0]) as archive:
        manifest = "AndroidManifest.xml" if kind == "apk" else "base/manifest/AndroidManifest.xml"
        require(archive.getinfo(manifest).file_size > 0, "Missing Android manifest")
        require(any(entry.filename.endswith("/libunity.so") and entry.file_size > 0
                    for entry in archive.infolist()), "Unity player missing")
        require(archive.testzip() is None, "Invalid archive")
    return paths[0].stat().st_size


def ios(folder):
    # GameCI uses build/iOS/CheeseCatBakery/ with buildName and build/iOS/ for a flat export.
    paths = list(folder.rglob("Unity-iPhone.xcodeproj/project.pbxproj"))
    require(len(paths) == 1, "Expected one Unity-iPhone project")
    project = paths[0]
    require(project.is_file() and project.stat().st_size > 0, "Missing iOS Xcode project")
    print("Xcode project", project.as_posix())
    verify_identity.xcode(project)
    # Checklist 4-9: the Reduce Motion bridge of Assets/Plugins/iOS is exported and compiled.
    # Without it the app does not link.
    bridge = list(project.parent.parent.rglob(MOTION_BRIDGE))
    require(len(bridge) == 1 and "UIAccessibilityIsReduceMotionEnabled" in bridge[0].read_text(errors="replace"),
            "Reduce Motion bridge missing from the iOS export")
    source = bridge[0].read_text(errors="replace")
    require("CheeseCatViewScale" in source and "contentScaleFactor" in source,
            "View scale bridge missing from the iOS export")
    require(MOTION_BRIDGE + " in Sources" in project.read_text(errors="replace"),
            "Reduce Motion bridge is not compiled")
    print("UIScene delegate", prepare_ios_upload.scene_delegate(project.parent.parent))
    icon = prepare_ios_upload.store_icon(project.parent.parent)
    require(icon is not None, "Missing 1024x1024 App Store icon in AppIcon.appiconset")
    width, height, alpha = prepare_ios_upload.png_shape(icon)
    print("App Store icon", icon.name, f"{width}x{height}", "alpha" if alpha else "opaque")
    require((width, height) == (1024, 1024) and not alpha, "App Store icon must be opaque 1024x1024")
    return project.stat().st_size


def ios_app(app):
    """Check the processed plist and Objective-C class names in the built app before launch/signing."""
    info = plistlib.loads((app / "Info.plist").read_bytes())
    verify_identity.check("iOS app", info.get("CFBundleIdentifier"))
    delegate = prepare_ios_upload.scene_class(info)
    framework = app / "Frameworks/UnityFramework.framework/UnityFramework"
    require(framework.is_file(), "Missing UnityFramework binary")
    binary = framework.read_bytes()
    for name in (delegate, "CheeseCatAppController"):
        require(name.encode() + b"\0" in binary, f"UnityFramework is missing {name}")
    return delegate


if __name__ == "__main__":
    target = sys.argv[1]
    if target == "tests":
        print("EditMode passed", tests(Path("test-results")))
    elif target in ("apk", "aab"):
        print(target, "bytes", android(Path("build/Android"), target))
    elif target == "ios":
        print("Xcode project file bytes", ios(Path("build/iOS")))
    elif target == "ios-app" and len(sys.argv) == 3:
        print("Built app UIScene delegate", ios_app(Path(sys.argv[2])))
    else:
        sys.exit("Expected tests, apk, aab, ios or ios-app <path/to/Game.app>")
