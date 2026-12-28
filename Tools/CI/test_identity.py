import plistlib
import tempfile
import unittest
from pathlib import Path

from verify_identity import APP_ID, check, project
from verify_result import ios, ios_app
from test_ios_upload import SCENE, SCENE_SOURCE, add_icon, add_scene_delegate, png


class IdentityTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name) / "build/iOS"

    def export(self, debug_id=APP_ID, release_id=APP_ID, plist_id="$(PRODUCT_BUNDLE_IDENTIFIER)",
               icon=True, scene=SCENE):
        path = self.root / "CheeseCatBakery/Unity-iPhone.xcodeproj/project.pbxproj"
        path.parent.mkdir(parents=True)
        (path.parent.parent / "Info.plist").write_bytes(plistlib.dumps({"CFBundleIdentifier": plist_id, **scene}))

        def config(plist, value, name):
            return (f'buildSettings = {{\n INFOPLIST_FILE = "{plist}";\n'
                    f' PRODUCT_BUNDLE_IDENTIFIER = "{value}";\n}};\nname = {name};\n')

        path.write_text(config("Info.plist", debug_id, "Debug") +
                        config("$(SRCROOT)/Info.plist", release_id, "Release") +
                        config("UnityFramework/Info.plist", "com.unity3d.framework", "Release") +
                        "/* CheeseCatMotion.mm in Sources */\n" + SCENE_SOURCE)
        add_scene_delegate(path.parent.parent)
        bridge = path.parent.parent / "Libraries/Plugins/iOS/CheeseCatMotion.mm"
        bridge.parent.mkdir(parents=True, exist_ok=True)
        bridge.write_text("int CheeseCatReduceMotion(void) { return UIAccessibilityIsReduceMotionEnabled(); }\n"
                          "float CheeseCatViewScale(void) { return GetAppController().rootView.contentScaleFactor; }\n")

        if icon:
            add_icon(path.parent.parent)

    def test_missing_or_transparent_store_icon_fails(self):
        self.export(icon=False)
        export = self.root / "CheeseCatBakery"
        with self.assertRaisesRegex(ValueError, "Missing 1024x1024"):
            ios(self.root)
        add_icon(export)
        icon = export / "Unity-iPhone/Images.xcassets/AppIcon.appiconset/Icon-1024.png"
        for options in ({"colour": 6}, {"trns": True}, {"width": 512, "height": 512}):
            with self.subTest(**options):
                icon.write_bytes(png(**options))
                with self.assertRaisesRegex(ValueError, "must be opaque"):
                    ios(self.root)

    def test_export_without_a_scene_manifest_fails(self):
        self.export(scene={})
        with self.assertRaisesRegex(ValueError, "no UIScene manifest"):
            ios(self.root)

    def test_final_app_needs_scene_declaration_and_linked_classes(self):
        app = self.root / "Game.app"
        framework = app / "Frameworks/UnityFramework.framework/UnityFramework"
        framework.parent.mkdir(parents=True)
        info = app / "Info.plist"
        info.write_bytes(plistlib.dumps({"CFBundleIdentifier": APP_ID}))
        framework.write_bytes(b"\0CheeseCatAppController\0CheeseCatSceneDelegate\0")
        with self.assertRaisesRegex(ValueError, "no UIScene manifest"):
            ios_app(app)
        info.write_bytes(plistlib.dumps({"CFBundleIdentifier": APP_ID, **SCENE}, fmt=plistlib.FMT_BINARY))
        self.assertEqual(ios_app(app), "CheeseCatSceneDelegate")
        for binary in (b"CheeseCatSceneDelegate\0", b"\0CheeseCatAppController\0CheeseCatSceneDelegateOld\0"):
            framework.write_bytes(binary)
            with self.assertRaisesRegex(ValueError, "UnityFramework"):
                ios_app(app)

    def test_correct_project_settings(self):
        project(Path(__file__).resolve().parents[2])

    def test_ios_settings_cannot_silently_revert_to_the_editor_defaults(self):
        source = Path(__file__).resolve().parents[2]
        for name in ("Assets/Editor/ProjectSetup.cs", "ProjectSettings/ProjectSettings.asset"):
            copy = self.root / name
            copy.parent.mkdir(parents=True, exist_ok=True)
            copy.write_bytes((source / name).read_bytes())
        project(self.root)
        settings = self.root / "ProjectSettings/ProjectSettings.asset"
        original = settings.read_text()
        for key, message in (("iOSTargetOSVersionString", "target version"), ("buildNumber", "build number")):
            with self.subTest(key=key):
                settings.write_text(original.replace(key + ":", "unrecognized:"))
                with self.assertRaisesRegex(ValueError, message):
                    project(self.root)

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
        bridge.write_text(text.splitlines()[0])
        with self.assertRaisesRegex(ValueError, "View scale bridge missing"):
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
