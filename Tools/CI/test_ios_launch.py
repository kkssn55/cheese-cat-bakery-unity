import json
import plistlib
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import ios_launch


class IosLaunchTests(unittest.TestCase):
    def test_newest_ios_with_that_device(self):
        listing = {"devices": {
            "com.apple.CoreSimulator.SimRuntime.iOS-26-5": [{"name": "iPhone 17", "udid": "old"}],
            "com.apple.CoreSimulator.SimRuntime.iOS-27-2": [{"name": "iPhone 17", "udid": "new"},
                                                            {"name": "iPad (A16)", "udid": "pad"}],
            "com.apple.CoreSimulator.SimRuntime.iOS-27-10": [{"name": "iPhone 17", "udid": "gone", "isAvailable": False}],
            "com.apple.CoreSimulator.SimRuntime.tvOS-27-2": [{"name": "iPhone 17", "udid": "tv"}]}}
        self.assertEqual(ios_launch.newest_device(listing, "iPhone 17"), ("new", "27.2"))
        with self.assertRaisesRegex(ValueError, "No iOS simulator"):
            ios_launch.newest_device(listing, "iPhone 9")

    def test_crash_report_says_why(self):
        report = json.dumps({"bundleID": ios_launch.APP_ID}) + "\n" + json.dumps({
            "termination": {"indicator": "Abort trap: 6"}, "faultingThread": 0,
            "threads": [{"frames": [{"symbol": "abort"}, {}]}], "usedImages": ["long"]})
        text = ios_launch.crash_summary(report)
        self.assertIn("Abort trap: 6", text)
        self.assertIn("abort", text)
        self.assertNotIn("usedImages", text)
        self.assertIsNone(ios_launch.crash_summary(report.replace(ios_launch.APP_ID, "other.bundle")))

    def test_alive_uses_the_launched_process(self):
        game = ios_launch.App("sim", Path("."), "test")
        game.pid = 123
        with mock.patch.object(ios_launch, "simctl") as simctl:
            simctl.return_value = f"567  0  UIKitApplication:{ios_launch.APP_ID}[abc]\n"
            self.assertFalse(game.alive())
            simctl.return_value += f"123\t0\tUIKitApplication:{ios_launch.APP_ID}[abc]\n"
            self.assertTrue(game.alive())

    def test_control_launch_error_alone_does_not_prove_a_crash(self):
        with tempfile.TemporaryDirectory() as folder, mock.patch.object(ios_launch, "simctl", return_value=""), \
                mock.patch.object(ios_launch.time, "sleep"), mock.patch.object(ios_launch, "REPORTS", Path(folder)):
            with self.assertRaisesRegex(ValueError, "did not launch"):
                ios_launch.expect_crash("sim", Path("Game.app"), Path(folder))

    def test_copy_without_the_manifest_leaves_the_app_alone(self):
        with tempfile.TemporaryDirectory() as folder, mock.patch.object(ios_launch, "run") as run:
            app = Path(folder) / "Game.app"
            app.mkdir()
            (app / "Info.plist").write_bytes(plistlib.dumps({ios_launch.MANIFEST: {}, "CFBundleName": "Game"}))
            copy = ios_launch.without_manifest(app, Path(folder))
            self.assertEqual(plistlib.loads((copy / "Info.plist").read_bytes()), {"CFBundleName": "Game"})
            self.assertIn(ios_launch.MANIFEST, plistlib.loads((app / "Info.plist").read_bytes()))
            run.assert_called_once()
            (app / "Info.plist").write_bytes(plistlib.dumps({}))
            with self.assertRaisesRegex(ValueError, "has no"):
                ios_launch.without_manifest(app, Path(folder))

    def test_saved_time_needs_both_copies(self):
        with tempfile.TemporaryDirectory() as folder, mock.patch.object(ios_launch, "simctl", return_value=folder + "\n"):
            game = ios_launch.App("sim", Path(folder), "test")
            self.assertEqual(game.saved(), 0)
            path = Path(folder) / "Library/Preferences" / f"{ios_launch.APP_ID}.plist"
            path.parent.mkdir(parents=True)
            book = json.dumps({"book": {"savedUtc": 1700000000}})
            path.write_bytes(plistlib.dumps({ios_launch.SAVE: book, ios_launch.SAVE + ".backup": book}))
            self.assertEqual(game.saved(), 1700000000)
            path.write_bytes(plistlib.dumps({ios_launch.SAVE: book, ios_launch.SAVE + ".backup": "old"}))
            self.assertEqual(game.saved(), 0)

    def run_app(self, before_alive, output, pids, saves=(1000, 1000, 1000, 2000)):
        """Play the two scenarios with a pretend simulator. The player leaves at 1000 and returns at 2000."""
        saves = list(saves)
        with tempfile.TemporaryDirectory() as folder, \
                mock.patch.object(ios_launch, "simctl") as simctl, mock.patch.object(ios_launch.time, "sleep"), \
                mock.patch.object(ios_launch.time, "time", side_effect=[1000, 2000]), \
                mock.patch.object(ios_launch.App, "saved", side_effect=lambda: saves.pop(0) if len(saves) > 1 else saves[0]), \
                mock.patch.object(ios_launch.App, "alive", side_effect=before_alive), \
                mock.patch.object(ios_launch.App, "lines", side_effect=output), \
                mock.patch.object(ios_launch.App, "start", autospec=True) as start:
            def launch(game):
                game.log.write_text("ready")
                game.pid = pids.pop(0)
                return game.pid
            start.side_effect = launch
            simctl.return_value = ""
            ios_launch.expect_play("id", Path("Game.app"), Path(folder), "iphone")

    def test_whole_visit_passes(self):
        self.run_app([True] * 4, [1, 1], [7, 7, 9])

    def test_process_without_unity_on_second_visit_fails(self):
        with self.assertRaisesRegex(ValueError, "Unity did not become active"):
            self.run_app([True] * 4, [1, 0], [7, 7, 9])

    def test_dead_app_fails(self):
        with self.assertRaisesRegex(ValueError, "not running 40 seconds"):
            self.run_app([False], [], [7])

    def test_leaving_without_a_save_fails(self):
        with self.assertRaisesRegex(ValueError, "did not save the shop"):
            self.run_app([True], [1], [7], [999])

    def test_game_running_behind_another_app_fails(self):
        with self.assertRaisesRegex(ValueError, "died or kept running behind"):
            self.run_app([True, True], [1], [7], [1000, 1000, 1010])

    def test_app_dying_behind_another_app_fails(self):
        with self.assertRaisesRegex(ValueError, "died or kept running behind"):
            self.run_app([True, False], [1], [7])

    def test_restart_instead_of_return_fails(self):
        with self.assertRaisesRegex(ValueError, "restarted instead"):
            self.run_app([True, True], [1], [7, 8])

    def test_frozen_return_fails(self):
        with self.assertRaisesRegex(ValueError, "did not come back"):
            self.run_app([True, True], [1], [7, 7], [1000])


if __name__ == "__main__":
    unittest.main()
