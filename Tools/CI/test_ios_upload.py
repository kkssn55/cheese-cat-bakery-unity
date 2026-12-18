import json
import os
import plistlib
import tempfile
import unittest
from pathlib import Path

from prepare_ios_upload import has_store_icon, prepare, project_version
from verify_identity import APP_ID


class IosUploadTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.export = self.root / "ios-xcode/CheeseCatBakery"
        pbx = self.export / "Unity-iPhone.xcodeproj/project.pbxproj"
        pbx.parent.mkdir(parents=True)
        pbx.write_text('buildSettings = {\n INFOPLIST_FILE = Info.plist;\n'
                       f' PRODUCT_BUNDLE_IDENTIFIER = "{APP_ID}";\n}};\nname = Release;\n')
        (self.export / "Info.plist").write_bytes(plistlib.dumps({
            "CFBundleIdentifier": "$(PRODUCT_BUNDLE_IDENTIFIER)",
            "CFBundleShortVersionString": "0.0.1", "CFBundleVersion": "1"}))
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
            (folder / "Icon-1024.png").write_bytes(b"png")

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

    def test_needs_exactly_one_project(self):
        (self.root / "copy/Unity-iPhone.xcodeproj").mkdir(parents=True)
        with self.assertRaises(ValueError):
            prepare(self.root, "7")


if __name__ == "__main__":
    unittest.main()
