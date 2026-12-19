import plistlib
import tempfile
import unittest
from pathlib import Path

from verify_identity import APP_ID, check, project
from verify_result import ios


class IdentityTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name) / "build/iOS"

    def export(self, debug_id=APP_ID, release_id=APP_ID, plist_id="$(PRODUCT_BUNDLE_IDENTIFIER)"):
        path = self.root / "CheeseCatBakery/Unity-iPhone.xcodeproj/project.pbxproj"
        path.parent.mkdir(parents=True)
        (path.parent.parent / "Info.plist").write_bytes(plistlib.dumps({"CFBundleIdentifier": plist_id}))

        def config(plist, value, name):
            return (f'buildSettings = {{\n INFOPLIST_FILE = "{plist}";\n'
                    f' PRODUCT_BUNDLE_IDENTIFIER = "{value}";\n}};\nname = {name};\n')

        path.write_text(config("Info.plist", debug_id, "Debug") +
                        config("$(SRCROOT)/Info.plist", release_id, "Release") +
                        config("UnityFramework/Info.plist", "com.unity3d.framework", "Release") +
                        "/* CheeseCatMotion.mm in Sources */\n")
        bridge = path.parent.parent / "Libraries/Plugins/iOS/CheeseCatMotion.mm"
        bridge.parent.mkdir(parents=True)
        bridge.write_text("int CheeseCatReduceMotion(void) { return UIAccessibilityIsReduceMotionEnabled(); }\n")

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

    def test_export_without_the_reduce_motion_bridge_fails(self):
        self.export()
        bridge = next(self.root.rglob("CheeseCatMotion.mm"))
        text = bridge.read_text()
        bridge.unlink()
        with self.assertRaisesRegex(ValueError, "Reduce Motion bridge missing"):
            ios(self.root)
        bridge.write_text("// empty\n")
        with self.assertRaisesRegex(ValueError, "Reduce Motion bridge missing"):
            ios(self.root)
        bridge.write_text(text)
        self.assertGreater(ios(self.root), 0)
        f = next(self.root.rglob("project.pbxproj"))
        f.write_text(f.read_text().replace("CheeseCatMotion.mm in Sources", "CheeseCatMotion.mm"))
        with self.assertRaisesRegex(ValueError, "Reduce Motion bridge is not compiled"):
            ios(self.root)

    def test_no_app_configurations_fails(self):
        self.export()
        f = next(self.root.rglob("project.pbxproj"))
        f.write_text(f.read_text().replace("Info.plist", "Framework-Info.plist"))
        with self.assertRaises(ValueError):
            ios(self.root)
