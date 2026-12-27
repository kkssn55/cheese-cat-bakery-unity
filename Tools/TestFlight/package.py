"""Verify the PR #32 device export before packaging, without signing or modifying game data."""
import hashlib
from pathlib import Path
import os
import plistlib
import re
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "CI"))
import prepare_ios_upload
import verify_result


def require(value, message):
    if not value:
        raise ValueError(message)


def prepare(folder, build, version):
    require(re.fullmatch(r"20\d{10}", build) and version == '0.1.0', "Not a dated build of this version")
    verify_result.ios(folder)
    root = prepare_ios_upload.find_project(folder).parent
    project = (root / "Unity-iPhone.xcodeproj/project.pbxproj").read_text()
    require("ARCHS = arm64;" in project and "SDKROOT = iphonesimulator" not in project, "Expected device build")
    source = root / "Libraries/Plugins/iOS/CheeseCatScene.mm"
    require(hashlib.sha256(source.read_bytes()).hexdigest() == '1d9f051c92e28a5531ad40b600ac50ccdd40f07b962a3d06a22d27018ba62790', "Unverified iOS lifecycle bridge")
    data = plistlib.loads((root / "Info.plist").read_bytes())
    require(data["CFBundleShortVersionString"] == version and data["CFBundleVersion"] == "1",
            "Unexpected unprepared export")
    require(data.get("UIRequiredDeviceCapabilities") and "arm64" in data["UIRequiredDeviceCapabilities"],
            "Device architecture missing")
    require(prepare_ios_upload.scene_class(data) == "CheeseCatSceneDelegate", "Unexpected scene")
    # Keep the existing app metadata from Tools/TestFlight/prepare.py at 3f16a60.
    # Delivery also checks the live setting of the exact preceding build.
    require(data.get("ITSAppUsesNonExemptEncryption", False) is False, "App metadata differs from previous build")
    data["ITSAppUsesNonExemptEncryption"] = False
    (root / "Info.plist").write_bytes(plistlib.dumps(data))
    return prepare_ios_upload.prepare(folder, build, version, require_icon=True)


if __name__ == "__main__":
    result = prepare(Path(sys.argv[1]), sys.argv[2], sys.argv[3])
    lines = [f"{k}={v}" for k,v in result.items()]
    print("\n".join(lines))
    with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as outputs:
        outputs.write("\n".join(lines)+"\n")
