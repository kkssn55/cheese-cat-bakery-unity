import plistlib
import tempfile
import unittest
from pathlib import Path

from verify_identity import APP_ID, check, project
from verify_result import ios
from test_ios_upload import add_icon


class IdentityTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name) / "build/iOS"

    def export(self, debug_id=APP_ID, release_id=APP_ID, plist_id="$(PRODUCT_BUNDLE_IDENTIFIER)",
               icon={}):
        path = self.root / "CheeseCatBakery/Unity-iPhone.xcodeproj/project.pbxproj"
        path.parent.mkdir(parents=True)
        (path.parent.parent / "Info.plist").write_bytes(plistlib.dumps({"CFBundleIdentifier": plist_id}))

        def config(plist, value, name):
            return (f'buildSettings = {{\n INFOPLIST_FILE = "{plist}";\n'
                    f' PRODUCT_BUNDLE_IDENTIFIER = "{value}";\n}};\nname = {name};\n')

        path.write_text(config("Info.plist", debug_id, "Debug") +
                        config("$(SRCROOT)/Info.plist", release_id, "Release") +
                        config("UnityFramework/Info.plist", "com.unity3d.framework", "Release"))
        if icon is not None:
            add_icon(path.parent.parent, **icon)

    def test_correct_project_settings(self):
        project(Path(__file__).resolve().parents[2])

    def test_exact_android_package_including_suffix(self):
        for kind in ("apk", "aab"):
            check(kind, APP_ID)
            for invalid in ("", APP_ID + ".debug", APP_ID[:-1], APP_ID + "\n" + APP_ID):
                with self.assertRaises(ValueError):
                    check(kind, invalid)

    def test_check_all_app_configurations_without_framework(self):
        self.export()
        self.assertGreater(ios(self.root), 0)

    def test_flat_export_still_supported(self):
        self.export()
        for path in (self.root / "CheeseCatBakery").iterdir():
            path.rename(self.root / path.name)
        self.assertGreater(ios(self.root), 0)

    def test_multiple_exports_are_rejected(self):
        self.export()
        extra = self.root / "Unity-iPhone.xcodeproj/project.pbxproj"
        extra.parent.mkdir()
        extra.write_text("stale")
        with self.assertRaisesRegex(ValueError, "Expected one Unity-iPhone project"):
            ios(self.root)

    def test_empty_nested_export_is_rejected(self):
        self.export()
        next(self.root.rglob("project.pbxproj")).write_bytes(b"")
        with self.assertRaisesRegex(ValueError, "Missing iOS Xcode project"):
            ios(self.root)

    def test_one_bad_configuration_fails_entire_export(self):
        self.export(release_id="org.example.other")
        with self.assertRaises(ValueError):
            ios(self.root)

    def test_incorrect_literal_plist_fails(self):
        self.export(plist_id="org.example.other")
        with self.assertRaises(ValueError):
            ios(self.root)

    def test_missing_or_transparent_store_icon_fails(self):
        for icon in (None, {"colour": 6}, {"width": 512, "height": 512}):
            with self.subTest(icon=icon):
                self.setUp()
                self.export(icon=icon)
                with self.assertRaises(ValueError):
                    ios(self.root)

    def test_no_app_configurations_fails(self):
        self.export()
        f = next(self.root.rglob("project.pbxproj"))
        f.write_text(f.read_text().replace("Info.plist", "Framework-Info.plist"))
        with self.assertRaises(ValueError):
            ios(self.root)
