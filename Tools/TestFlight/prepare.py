"""Prepare the exact, checked Unity export for a device archive. No Apple credentials."""
from datetime import datetime, timezone
from pathlib import Path
import plistlib
import re
import stat
import sys
import zipfile

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "CI"))
import prepare_ios_upload
import verify_result


def require(test, message):
    if not test:
        raise SystemExit(message)


def prepare(artifact, output):
    with zipfile.ZipFile(artifact) as z:
        paths = z.namelist()
        require(len(set(paths)) == len(paths), "Duplicate paths in the iOS export")
        require(all(x.filename.startswith("CheeseCatBakery/") and ".." not in Path(x.filename).parts
                    and not stat.S_ISLNK(x.external_attr >> 16) for x in z.infolist()), "Unexpected archive path")
        z.extractall(output)
    verify_result.ios(output)
    project = output / "CheeseCatBakery"
    pbx = (project / "Unity-iPhone.xcodeproj/project.pbxproj").read_text()
    require("ARCHS = arm64;" in pbx, "Expected an arm64 device export")
    app_configs = [cfg for cfg in re.findall(r"buildSettings\s*=\s*\{(.*?)\n\s*\};\s*name\s*=", pbx, re.S)
                   if re.search(r'INFOPLIST_FILE\s*=\s*"?Info\.plist"?;', cfg)]
    require(app_configs and all("IPHONEOS_DEPLOYMENT_TARGET = 13.0;" in cfg for cfg in app_configs),
            "Unexpected minimum iOS version")
    plist = project / "Info.plist"
    data = plistlib.loads(plist.read_bytes())
    require(data["CFBundleShortVersionString"] == "0.1.0" and data["CFBundleVersion"] == "1",
            "Unexpected Unity version or build")
    require("arm64" in data["UIRequiredDeviceCapabilities"], "Wrong device capabilities")
    require(set(data["UISupportedInterfaceOrientations"]) ==
            {"UIInterfaceOrientationLandscapeLeft", "UIInterfaceOrientationLandscapeRight"},
            "Unexpected orientations")
    # Keep the offline app's existing declaration from Tools/TestFlight in the earlier release branch.
    require(data.get("ITSAppUsesNonExemptEncryption", False) is False, "Encryption declaration changed")
    data["ITSAppUsesNonExemptEncryption"] = False
    plist.write_bytes(plistlib.dumps(data))
    build = datetime.now(timezone.utc).strftime("%Y%m%d%H%M")
    result = prepare_ios_upload.prepare(output, build, version="0.9.0", require_icon=True)
    require(result["version"] == "0.9.0" and result["icon"] == "yes", "Unexpected distribution metadata")
    stamped = plistlib.loads(plist.read_bytes())
    require(stamped["CFBundleShortVersionString"] == "0.9.0" and stamped["CFBundleVersion"] == build,
            "Internal build stamp mismatch")
    for host, arch in [("arm64", "arm64"), ("x86_64", "x64")]:
        root = project / "Il2CppOutputProject/IL2CPP/build" / ("deploy_" + host)
        for path in (root/"il2cpp", root/"bee_backend"/("mac-"+arch)/"bee_backend"):
            require(path.is_file(), "Missing IL2CPP tool")
            path.chmod(0o755)
    (output / "build-number").write_text(build + "\n")
    print("Prepared iOS 0.9.0", build, "arm64")


if __name__ == "__main__":
    prepare(Path(sys.argv[1]), Path(sys.argv[2]))
