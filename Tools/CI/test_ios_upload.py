import json
import os
import plistlib
import struct
import tempfile
import unittest
from pathlib import Path

from prepare_ios_upload import has_store_icon, png_shape, prepare, project_version
from verify_identity import APP_ID


def png(width=1024, height=1024, colour=2, trns=False):
    """Just enough of a PNG for header checks: signature, IHDR, optional tRNS, IDAT, IEND."""
    def chunk(kind, body=b""):
        return struct.pack(">I", len(body)) + kind + body + b"\0\0\0\0"
    head = struct.pack(">IIBBBBB", width, height, 8, colour, 0, 0, 0)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", head) + (chunk(b"tRNS", b"\0\0") if trns else b"")
            + chunk(b"IDAT", b"x") + chunk(b"IEND"))


def add_icon(export, **kwargs):
    folder = export / "Unity-iPhone/Images.xcassets/AppIcon.appiconset"
    folder.mkdir(parents=True)
    (folder / "Contents.json").write_text(json.dumps({"images": [
        {"idiom": "iphone", "size": "60x60", "scale": "3x"},
        {"idiom": "ios-marketing", "size": "1024x1024", "scale": "1x", "filename": "Icon-1024.png"}]}))
    (folder / "Icon-1024.png").write_bytes(png(**kwargs))


SCENE = {"UIApplicationSceneManifest": {
    "UIApplicationSupportsMultipleScenes": False,
    "UISceneConfigurations": {"UIWindowSceneSessionRoleApplication": [
        {"UISceneConfigurationName": "Default Configuration",
         "UISceneDelegateClassName": "CheeseCatSceneDelegate"}]}}}
SCENE_SOURCE = """isa = PBXSourcesBuildPhase;
files = (
    9D25ABE3213FB76500354C27 /* UnityAppController.mm in Sources */,
    2834496DCAC32E83881964EB /* CheeseCatScene.mm in Sources */,
);
"""


def add_scene_delegate(export):
    source = export / "Libraries/Plugins/iOS/CheeseCatScene.mm"
    source.parent.mkdir(parents=True, exist_ok=True)
    source.write_text("@implementation CheeseCatSceneDelegate\n@end\n")
    return source


class IosUploadTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.export = self.root / "ios-xcode/CheeseCatBakery"
        pbx = self.export / "Unity-iPhone.xcodeproj/project.pbxproj"
        pbx.parent.mkdir(parents=True)
        pbx.write_text('buildSettings = {\n INFOPLIST_FILE = Info.plist;\n'
                       f' PRODUCT_BUNDLE_IDENTIFIER = "{APP_ID}";\n}};\nname = Release;\n' + SCENE_SOURCE)
        self.delegate = add_scene_delegate(self.export)
        (self.export / "Info.plist").write_bytes(plistlib.dumps({
            "CFBundleIdentifier": "$(PRODUCT_BUNDLE_IDENTIFIER)",
            "CFBundleShortVersionString": "0.0.1", "CFBundleVersion": "1", **SCENE}))
        self.script = self.export / "MapFileParser.sh"
        self.script.write_text("#!/bin/sh\nexit 0\n")
        self.tool = self.export / "Il2CppOutputProject/IL2CPP/build/deploy/il2cpp"
        self.tool.parent.mkdir(parents=True)
        self.tool.write_bytes(b"\xcf\xfa\xed\xfe" + b"\0" * 12)
        self.source = self.export / "Classes/main.mm"
        self.source.parent.mkdir(parents=True)
        self.source.write_text("int main() { return 0; }\n")
        for path in (self.script, self.tool, self.source):
            path.chmod(0o644)

    def icon(self, size="1024x1024", idiom="ios-marketing", file=True):
        folder = self.export / "Unity-iPhone/Images.xcassets/AppIcon.appiconset"
        folder.mkdir(parents=True)
        (folder / "Contents.json").write_text(json.dumps({"images": [
            {"idiom": "iphone", "size": "60x60", "scale": "3x"},
            {"idiom": idiom, "size": size, "scale": "1x", "filename": "Icon-1024.png"}]}))
        if file:
            (folder / "Icon-1024.png").write_bytes(png())

    def test_stamps_version_and_restores_only_scripts_and_binaries(self):
        result = prepare(self.root, "202612181240", "0.1.0")
        with (self.export / "Info.plist").open("rb") as stream:
            info = plistlib.load(stream)
        self.assertEqual(info["CFBundleShortVersionString"], "0.1.0")
        self.assertEqual(info["CFBundleVersion"], "202612181240")
        self.assertTrue(os.access(self.script, os.X_OK))
        self.assertTrue(os.access(self.tool, os.X_OK))
        self.assertFalse(os.access(self.source, os.X_OK))
        self.assertEqual(result["executables"], "2")
        self.assertEqual(result["icon"], "no")

    def test_default_version_comes_from_project_settings(self):
        self.assertRegex(project_version(), r"^\d+\.\d+\.\d+$")
        self.assertEqual(prepare(self.root, "7")["version"], project_version())

    def test_app_that_ios_27_would_close_at_launch_is_not_uploaded(self):
        # The builds of 2026-12-25 and 26 had no manifest: uploaded, accepted by Apple, dead at launch.
        info = self.export / "Info.plist"
        data = plistlib.loads(info.read_bytes())
        del data["UIApplicationSceneManifest"]
        info.write_bytes(plistlib.dumps(data))
        with self.assertRaisesRegex(ValueError, "no UIScene manifest"):
            prepare(self.root, "7")

    def test_scene_manifest_must_name_a_compiled_delegate(self):
        project = self.export / "Unity-iPhone.xcodeproj/project.pbxproj"
        original = project.read_text()
        project.write_text(original.replace(SCENE_SOURCE, ""))
        with self.assertRaisesRegex(ValueError, "does not compile the scene delegate"):
            prepare(self.root, "7")
        project.write_text(original)
        self.delegate.write_text("@implementation AnotherDelegate\n@end\n")
        with self.assertRaisesRegex(ValueError, "does not compile the scene delegate"):
            prepare(self.root, "7")

    def test_scene_name_must_match_the_whole_class(self):
        self.delegate.write_text("@implementation CheeseCatSceneDelegateOld\n@end\n")
        with self.assertRaisesRegex(ValueError, "does not compile the scene delegate"):
            prepare(self.root, "7")

    def test_build_file_or_test_target_is_not_framework_membership(self):
        pbx = self.export / "Unity-iPhone.xcodeproj/project.pbxproj"
        # Leaving the plugin in the project or in the test bundle does not link it into Unity.
        pbx.write_text(pbx.read_text().replace(SCENE_SOURCE,
            "/* CheeseCatScene.mm in Sources */ = {isa = PBXBuildFile;};\n" +
            SCENE_SOURCE.replace("UnityAppController.mm", "Unity_iPhone_Tests.m")))
        with self.assertRaisesRegex(ValueError, "does not compile the scene delegate"):
            prepare(self.root, "7")

    def test_rejects_invalid_scene_configurations_before_stamping(self):
        path = self.export / "Info.plist"
        original = path.read_bytes()
        for change in ("multiwindow", "duplicate", "empty", "not-a-list", "not-a-dict"):
            with self.subTest(change=change):
                data = plistlib.loads(original)
                manifest = data["UIApplicationSceneManifest"]
                configs = manifest["UISceneConfigurations"]
                scenes = configs["UIWindowSceneSessionRoleApplication"]
                if change == "multiwindow":
                    manifest["UIApplicationSupportsMultipleScenes"] = True
                elif change == "duplicate":
                    scenes.append(scenes[0].copy())
                elif change == "empty":
                    scenes.clear()
                elif change == "not-a-list":
                    configs["UIWindowSceneSessionRoleApplication"] = scenes[0]
                else:
                    scenes[0] = "Default Configuration"
                path.write_bytes(plistlib.dumps(data))
                with self.assertRaisesRegex(ValueError, "UIScene"):
                    prepare(self.root, "7")
                self.assertEqual(plistlib.loads(path.read_bytes())["CFBundleVersion"], "1")

    def test_upload_requires_the_store_icon(self):
        with self.assertRaises(ValueError):
            prepare(self.root, "7", require_icon=True)
        self.icon()
        self.assertEqual(prepare(self.root, "7", require_icon=True)["icon"], "yes")

    def test_icon_must_be_1024_and_present(self):
        for kwargs in ({"size": "180x180"}, {"file": False}, {"idiom": "iphone"}):
            with self.subTest(**kwargs):
                self.setUp()
                self.icon(**kwargs)
                self.assertFalse(has_store_icon(self.export))

    def test_rejects_bad_numbers_and_wrong_identity(self):
        for version, build in (("1.0-beta", "7"), ("0.1.0", "12a"), ("0.1.0", "")):
            with self.subTest(version=version, build=build), self.assertRaises(ValueError):
                prepare(self.root, build, version)
        pbx = self.export / "Unity-iPhone.xcodeproj/project.pbxproj"
        pbx.write_text(pbx.read_text().replace(APP_ID, APP_ID + ".dev"))
        with self.assertRaises(ValueError):
            prepare(self.root, "7")

    def test_icon_pixels_must_be_1024_and_opaque(self):
        for kwargs, ok in (({}, True), ({"width": 512, "height": 512}, False),
                           ({"width": 1024, "height": 1023}, False), ({"colour": 6}, False),
                           ({"colour": 4}, False), ({"colour": 2, "trns": True}, False),
                           ({"colour": 0}, True)):
            with self.subTest(**kwargs):
                self.setUp()
                add_icon(self.export, **kwargs)
                self.assertEqual(has_store_icon(self.export), ok)

    def test_shipped_icon_source_is_opaque_1024(self):
        source = Path(__file__).resolve().parents[2] / "Assets/Art/AppIcon/app_icon_1024.png"
        self.assertEqual(png_shape(source), (1024, 1024, False))

    def test_needs_exactly_one_project(self):
        (self.root / "copy/Unity-iPhone.xcodeproj").mkdir(parents=True)
        with self.assertRaises(ValueError):
            prepare(self.root, "7")


if __name__ == "__main__":
    unittest.main()
