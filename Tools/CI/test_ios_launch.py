import json
import plistlib
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import ios_launch


class PointScaleTests(unittest.TestCase):
    def test_physical_dpi_is_not_uikit_scale(self):
        for device, scale, ppi in (("ipad-a16", 2, 1.65), ("iphone-17", 3, 2.038)):
            with self.subTest(device=device):
                ios_launch.check_point_scale(device, scale, 56 * scale)
                for density, touch in ((ppi, 56 * ppi), (ppi, 56 * scale), (scale, 56 * scale - .1),
                                       (float("nan"), 56 * scale), (scale, float("nan"))):
                    with self.assertRaisesRegex(ValueError, "UIKit points"):
                        ios_launch.check_point_scale(device, density, touch)


class TemporaryDeviceTests(unittest.TestCase):
    runtime = "com.apple.CoreSimulator.SimRuntime.iOS-27-2"
    pad = "com.apple.CoreSimulator.SimDeviceType.iPad-A16"
    template = "11111111-1111-1111-1111-111111111111"
    fresh = "A0000000-0000-0000-0000-000000000002"

    def setUp(self):
        self.listing = {"devices": {self.runtime: [
            {"name": "iPad (A16)", "udid": self.template, "deviceTypeIdentifier": self.pad},
        ]}}

    def test_cleanup_after_success_and_interrupted_review(self):
        for interrupted in (False, True):
            with self.subTest(interrupted=interrupted), mock.patch.object(
                    ios_launch, "simctl", return_value=self.fresh + "\n") as simctl:
                def run():
                    with ios_launch.booted(self.listing, "iPad (A16)", True) as device:
                        self.assertEqual(device, self.fresh)
                        if interrupted:
                            raise RuntimeError("interrupted")

                if interrupted:
                    self.assertRaisesRegex(RuntimeError, "interrupted", run)
                else:
                    run()
                self.assertEqual(simctl.call_args_list, [
                    mock.call("create", mock.ANY, self.pad, self.runtime),
                    mock.call("boot", self.fresh),
                    mock.call("bootstatus", self.fresh, "-b"),
                    mock.call("shutdown", self.fresh, check=False),
                    mock.call("delete", self.fresh),
                ])

    def test_bad_create_output_never_operates_on_existing_device(self):
        other = self.fresh.lower()
        self.listing["devices"]["com.apple.CoreSimulator.SimRuntime.tvOS-27-1"] = [
            {"name": "Apple TV", "udid": other}]
        for text in ("", self.template, self.fresh, other, "booted", "all", "failed " + self.fresh):
            with self.subTest(text=text), mock.patch.object(ios_launch, "simctl", return_value=text) as simctl:
                with self.assertRaisesRegex(ValueError, "new simulator"):
                    with ios_launch.booted(self.listing, "iPad (A16)", True):
                        self.fail("Entered an unverified simulator")
                self.assertEqual(simctl.call_count, 1)

    def test_missing_type_does_not_use_an_existing_pad(self):
        del self.listing["devices"][self.runtime][0]["deviceTypeIdentifier"]
        with mock.patch.object(ios_launch, "simctl") as simctl:
            with self.assertRaisesRegex(ValueError, "Missing simulator type"):
                with ios_launch.booted(self.listing, "iPad (A16)", True):
                    self.fail("Entered an existing simulator")
            simctl.assert_not_called()

    def test_existing_device_still_requires_inventory_and_is_never_deleted(self):
        with mock.patch.object(ios_launch, "simctl", return_value="") as simctl:
            with self.assertRaisesRegex(ValueError, "Could not verify"):
                with ios_launch.booted(self.listing, "iPad (A16)", False):
                    self.fail("Used a device of unknown state")
            self.assertIn(mock.call("listapps", self.template), simctl.call_args_list)
            self.assertEqual(simctl.call_args, mock.call("shutdown", self.template, check=False))
            self.assertEqual(simctl.call_count, 4)
        with mock.patch.object(ios_launch, "simctl", side_effect=ValueError("already booted")) as simctl:
            with self.assertRaisesRegex(ValueError, "already booted"):
                with ios_launch.booted(self.listing, "iPad (A16)", False):
                    self.fail("Took over an existing session")
            simctl.assert_called_once_with("boot", self.template)


    def test_only_the_fresh_control_volume_can_be_replaced(self):
        other = "A0000000-0000-0000-0000-000000000003"
        created = iter((self.fresh, other))

        def fake(command, *args, **kwargs):
            if command == "create":
                return next(created)
            if command == "install" and args[0] == self.fresh:
                raise ios_launch.SimulatorTimeout("stalled before launch")
            return ""

        with tempfile.TemporaryDirectory() as folder, \
                mock.patch.object(ios_launch, "simctl", side_effect=fake) as simctl, \
                mock.patch.object(ios_launch.App, "start", return_value=25) as launch, \
                mock.patch.object(ios_launch.App, "alive", return_value=False), \
                mock.patch.object(ios_launch.App, "shot"), mock.patch.object(ios_launch.time, "sleep"), \
                mock.patch.object(ios_launch, "REPORTS", Path(folder)):
            with ios_launch.checked_device(self.listing, "iPad (A16)", True, "control", Path(folder)) as device:
                self.assertEqual(device, other)
                launch.assert_called_once()
                self.assertEqual(simctl.call_args, mock.call("uninstall", other, ios_launch.APP_ID))
            self.assertEqual(simctl.call_args_list, [
                mock.call("create", mock.ANY, self.pad, self.runtime),
                mock.call("boot", self.fresh),
                mock.call("bootstatus", self.fresh, "-b"),
                mock.call("install", self.fresh, "control"),
                mock.call("shutdown", self.fresh, check=False),
                mock.call("delete", self.fresh),
                mock.call("create", mock.ANY, self.pad, self.runtime),
                mock.call("boot", other),
                mock.call("bootstatus", other, "-b"),
                mock.call("install", other, "control"),
                mock.call("uninstall", other, ios_launch.APP_ID),
                mock.call("shutdown", other, check=False),
                mock.call("delete", other),
            ])

    def test_control_retry_budget_identity_and_cleanup(self):
        other = "A0000000-0000-0000-0000-000000000003"
        for replacement, cleanup_error, message in ((other, False, "still stuck"),
                                                     (self.fresh.lower(), False, "Cannot reuse"),
                                                     (other, True, "could not delete")):
            created = iter((self.fresh, replacement))

            def fake(command, *args, **kwargs):
                if command == "create":
                    return next(created)
                if command == "delete" and cleanup_error:
                    raise ValueError("could not delete")
                if command == "install":
                    raise ios_launch.SimulatorTimeout("still stuck")
                return ""

            with self.subTest(message=message), mock.patch.object(ios_launch, "simctl", side_effect=fake) as simctl, \
                    self.assertRaisesRegex(ValueError, message):
                with ios_launch.checked_device(self.listing, "iPad (A16)", True, "control", Path(".")):
                    self.fail("No game may run")
            calls = [c.args[0] for c in simctl.call_args_list]
            self.assertEqual(calls.count("install"), 2 if message == "still stuck" else 1)
            self.assertEqual(calls.count("delete"), 1 if cleanup_error else 2)
            self.assertNotIn("launch", calls)

    def test_no_retry_on_manual_device_launch_or_game_timeout(self):
        for stage in ("manual", "launch", "install failed", "game", "without control"):
            with self.subTest(stage=stage), mock.patch.object(ios_launch, "booted") as boot, \
                    mock.patch.object(ios_launch, "simctl") as simctl, \
                    mock.patch.object(ios_launch.App, "start", side_effect=ios_launch.SimulatorTimeout("launch")):
                boot.return_value.__enter__.return_value = self.fresh
                if stage == "manual":
                    simctl.side_effect = ios_launch.SimulatorTimeout(stage)
                if stage == "install failed":
                    simctl.side_effect = ValueError(stage)
                if stage in ("game", "without control"):
                    control = None if stage == "without control" else "control"
                    with mock.patch.object(ios_launch, "expect_crash") as crash, self.assertRaisesRegex(
                            ios_launch.SimulatorTimeout, stage):
                        with ios_launch.checked_device(self.listing, "iPad (A16)", True, control, Path(".")):
                            raise ios_launch.SimulatorTimeout(stage)
                    self.assertEqual(crash.call_count, int(control is not None))
                else:
                    with self.assertRaisesRegex(ValueError, stage):
                        with ios_launch.checked_device(self.listing, "iPad (A16)", stage != "manual",
                                                       "control", Path(".")):
                            self.fail("No game may run")
                    simctl.assert_called_once_with("install", self.fresh, "control")
                boot.assert_called_once()


class IosLaunchTests(unittest.TestCase):
    def test_stuck_simulator_command_preserves_an_artifact_window(self):
        for cmd, limit in (("bootstatus", 300), ("io", 90), ("spawn", 90), ("launch", 300), ("install", 300)):
            timeout = ios_launch.subprocess.TimeoutExpired("xcrun", limit)
            with mock.patch.object(ios_launch.subprocess, "run", side_effect=timeout) as run:
                with self.assertRaisesRegex(ValueError, f"simctl {cmd} did not finish in {limit}s"):
                    ios_launch.simctl(cmd, "sim", check=False)
                self.assertEqual(run.call_args.kwargs["timeout"], limit)
                self.assertEqual(run.call_count, 1)

    def test_screenshot_on_a_cold_device_is_bounded_and_not_repeated(self):
        with tempfile.TemporaryDirectory() as folder:
            game = ios_launch.App("sim", Path(folder), "ipad-a16")
            timeout = ios_launch.subprocess.TimeoutExpired("xcrun", 300)
            with mock.patch.object(ios_launch.subprocess, "run", side_effect=timeout) as run:
                with self.assertRaisesRegex(ios_launch.SimulatorTimeout, "simctl io did not finish in 300s"):
                    game.shot("first")
                run.assert_called_once_with(
                    ["xcrun", "simctl", "io", "sim", "screenshot", str(Path(folder) / "ipad-a16-first.png")],
                    capture_output=True, text=True, timeout=300)

    def test_each_isolated_device_checks_the_control_save_and_walk(self):
        for model, tag, extra in (("iPhone 17", "iphone-17", ["--interface"]), ("iPad (A16)", "ipad-a16", [])):
            with self.subTest(model=model), tempfile.TemporaryDirectory() as folder:
                out = Path(folder).resolve()
                app = out / "Game.app"
                args = ["test", str(app), folder, "--device", model, "--temporary", "--village", *extra]
                with mock.patch.object(ios_launch.sys, "argv", args), \
                        mock.patch.object(ios_launch, "without_manifest", return_value="control"), \
                        mock.patch.object(ios_launch, "simctl", return_value="{}"), \
                        mock.patch.object(ios_launch, "booted") as boot, \
                        mock.patch.object(ios_launch, "expect_crash") as crash, \
                        mock.patch.object(ios_launch, "expect_play") as play, \
                        mock.patch.object(ios_launch, "expect_village") as village, \
                        mock.patch.object(ios_launch, "expect_interface") as interface, \
                        mock.patch.object(ios_launch.time, "sleep"):
                    boot.return_value.__enter__.return_value = "fresh"
                    ios_launch.main()
                    boot.assert_called_once_with({}, model, True)
                    crash.assert_called_once_with("fresh", "control", out)
                    play.assert_called_once_with("fresh", app, out, tag)
                    village.assert_called_once_with("fresh", out, tag)
                    if extra:
                        interface.assert_called_once_with("fresh", out, tag)
                    else:
                        interface.assert_not_called()

    def test_slow_launch_must_return_a_real_pid(self):
        for stdout, expected in ((f"{ios_launch.APP_ID}: 882\n", 882), ("", None)):
            result = ios_launch.subprocess.CompletedProcess("xcrun", 0, stdout, "")
            with self.subTest(pid=expected), mock.patch.object(
                    ios_launch.subprocess, "run", return_value=result) as run, \
                    mock.patch.object(ios_launch.time, "monotonic", side_effect=[1, 167.5]), \
                    mock.patch("builtins.print") as output:
                game = ios_launch.App("sim", Path("."), "ipad")
                self.assertEqual(game.start(), expected)
                self.assertEqual(run.call_count, 1)
                self.assertEqual(run.call_args.kwargs["timeout"], 300)
                output.assert_any_call("xcrun simctl launch", "exit=0 elapsed=166.5s", flush=True)

    def test_launch_error_reports_reason_without_reusing_or_trusting_pid(self):
        result = ios_launch.subprocess.CompletedProcess("xcrun", 1, f"{ios_launch.APP_ID}: 882\n",
                                                        "FBSOpenApplicationErrorDomain\nDenied")
        with mock.patch.object(ios_launch.subprocess, "run", return_value=result) as run, \
                mock.patch("builtins.print") as output:
            game = ios_launch.App("sim", Path("."), "ipad")
            game.pid = 33
            self.assertIsNone(game.start())
            self.assertIsNone(game.pid)
            run.assert_called_once()
            output.assert_any_call("xcrun simctl launch failed", "FBSOpenApplicationErrorDomain\nDenied",
                                   sep="\n", flush=True)

    def test_launch_timeout_preserves_diagnostics_without_second_launch(self):
        for logging in (False, True):
            with self.subTest(logging=logging), tempfile.TemporaryDirectory() as folder, \
                    mock.patch.object(ios_launch.subprocess, "run", side_effect=
                                      ios_launch.subprocess.TimeoutExpired("xcrun", 300)) as run, \
                    mock.patch("builtins.print") as output:
                game = ios_launch.App("sim", Path(folder), "ipad")
                game.pid = 33
                if logging:
                    game.log.write_text("earlier launch")
                with self.assertRaisesRegex(ios_launch.SimulatorTimeout, "launch did not finish in 300s"):
                    game.start()
                self.assertIsNone(game.pid)
                self.assertEqual(run.call_count, 1)
                output.assert_any_call("ipad", "launch timed out", f"stdout={logging} stderr=False", flush=True)
                if logging:
                    self.assertEqual(game.log.read_text(), "earlier launch")

    def test_control_signature_timeout_stops_before_boot_and_cleans_up(self):
        with tempfile.TemporaryDirectory() as folder:
            app = Path(folder) / "Game.app"
            app.mkdir()
            raw = plistlib.dumps({ios_launch.MANIFEST: {}})
            (app / "Info.plist").write_bytes(raw)
            timeout = ios_launch.subprocess.TimeoutExpired("codesign", 300)
            with mock.patch.object(ios_launch.sys, "argv", ["test", str(app), folder, "--temporary"]), \
                    mock.patch.object(ios_launch.subprocess, "run", side_effect=timeout) as run, \
                    mock.patch.object(ios_launch, "simctl") as simctl:
                with self.assertRaisesRegex(ios_launch.SimulatorTimeout, "codesign did not finish in 300s"):
                    ios_launch.main()
                simctl.assert_not_called()
                self.assertEqual(run.call_count, 1)
                self.assertEqual(run.call_args.kwargs["timeout"], 300)
                self.assertFalse(Path(run.call_args.args[0][-1]).exists())
                self.assertEqual((app / "Info.plist").read_bytes(), raw)

    def test_only_retry_stuck_read_queries_once(self):
        timeout = ios_launch.subprocess.TimeoutExpired("xcrun", 90)
        success = ios_launch.subprocess.CompletedProcess("xcrun", 0, "ready", "")
        for command in (("listapps", "sim"), ("get_app_container", "sim", "app", "data"),
                        ("spawn", "sim", "launchctl", "list")):
            with mock.patch.object(ios_launch.subprocess, "run", side_effect=[timeout, success, timeout, timeout]) as run, \
                 mock.patch.object(ios_launch.time, "sleep"), mock.patch("builtins.print"):
                self.assertEqual(ios_launch.simctl(*command), "ready")
                self.assertEqual(run.call_count, 2)
                with self.assertRaises(ios_launch.SimulatorTimeout):
                    ios_launch.simctl(*command, check=False)
                self.assertEqual(run.call_count, 4)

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

    def test_host_identity_rejects_missing_or_wrong_process(self):
        game = ios_launch.App("sim", Path("."), "test")
        with mock.patch.object(ios_launch, "run") as run:
            self.assertIsNone(game.process_identity())
            run.assert_not_called()
            game.pid = 77
            for text in ("", "77 game", "78 Thu Dec 31 11:43:00 2026 /a path/Game"):
                run.return_value = text
                self.assertIsNone(game.process_identity())
            run.return_value = "   77 Thu Dec 31 11:43:00 2026 /a path/Game\n"
            before = game.process_identity()
            self.assertIsNotNone(before)
            run.return_value = "   77 Thu Dec 31 11:43:01 2026 /a path/Game\n"
            self.assertNotEqual(before, game.process_identity())
            run.return_value = "   77 Thu Dec 31 11:43:00 2026 /other/Game\n"
            self.assertNotEqual(before, game.process_identity())
            run.assert_called_with("/bin/ps", "-p", "77", "-o", "pid=", "-o", "lstart=", "-o", "comm=", check=False)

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

    def test_control_exit_without_an_ips_file_leaves_the_cause_open(self):
        with tempfile.TemporaryDirectory() as folder, mock.patch.object(ios_launch, "simctl", return_value=""), \
                mock.patch.object(ios_launch.time, "sleep"), mock.patch.object(ios_launch, "REPORTS", Path(folder)), \
                mock.patch.object(ios_launch.App, "start", return_value=123), mock.patch("builtins.print") as output:
            ios_launch.expect_crash("sim", Path("Game.app"), Path(folder))
            self.assertIn("Cause unconfirmed", output.call_args.args[0])

    def test_refuse_to_overwrite_an_existing_shop_on_the_simulator(self):
        settings = '{ CFBundleIdentifier = "com.apple.Preferences"; }'
        with mock.patch.object(ios_launch, "simctl", return_value=settings + ios_launch.APP_ID) as simctl:
            with self.assertRaisesRegex(ValueError, "already installed"):
                ios_launch.require_fresh_install("phone")
            simctl.assert_called_once_with("listapps", "phone")
            for invalid in ("", "Simulator service unavailable"):
                simctl.return_value = invalid
                with self.assertRaisesRegex(ValueError, "Could not verify"):
                    ios_launch.require_fresh_install("phone")
            simctl.return_value = settings
            ios_launch.require_fresh_install("phone")

    def test_control_must_die_in_the_scene_lifecycle_check(self):
        for symbol in ("abort", "___UIApplicationEvaluateRuntimeIssueForNoSceneLifecycleAdoption_block_invoke"):
            with self.subTest(symbol=symbol), tempfile.TemporaryDirectory() as folder, \
                    mock.patch.object(ios_launch, "simctl", return_value=""), \
                    mock.patch.object(ios_launch.time, "sleep"), mock.patch.object(ios_launch, "REPORTS", Path(folder)), \
                    mock.patch.object(ios_launch.App, "start", return_value=123), \
                    mock.patch.object(ios_launch.App, "alive", return_value=False):
                def report(_):
                    text = json.dumps({"bundleID": ios_launch.APP_ID}) + "\n" + json.dumps({
                        "threads": [{"frames": [{"symbol": symbol}]}]})
                    (Path(folder) / "control.ips").write_text(text)
                with mock.patch.object(ios_launch.App, "shot", side_effect=report):
                    if symbol == "abort":
                        with self.assertRaisesRegex(ValueError, "did not confirm"):
                            ios_launch.expect_crash("phone", Path("Game.app"), Path(folder))
                    else:
                        ios_launch.expect_crash("phone", Path("Game.app"), Path(folder))

    def test_copy_without_the_manifest_leaves_the_app_alone(self):
        with tempfile.TemporaryDirectory() as folder, mock.patch.object(ios_launch, "run") as run:
            app = Path(folder) / "Game.app"
            app.mkdir()
            (app / "Info.plist").write_bytes(plistlib.dumps({ios_launch.MANIFEST: {}, "CFBundleName": "Game"}))
            copy = ios_launch.without_manifest(app, Path(folder))
            self.assertEqual(plistlib.loads((copy / "Info.plist").read_bytes()), {"CFBundleName": "Game"})
            self.assertIn(ios_launch.MANIFEST, plistlib.loads((app / "Info.plist").read_bytes()))
            run.assert_called_once_with("codesign", "--force", "--sign", "-", "--timestamp=none", copy)
            (app / "Info.plist").write_bytes(plistlib.dumps({}))
            with self.assertRaisesRegex(ValueError, "has no"):
                ios_launch.without_manifest(app, Path(folder))

    def test_saved_time_needs_both_copies(self):
        with tempfile.TemporaryDirectory() as folder, mock.patch.object(ios_launch, "simctl", return_value=folder + "\n") as simctl:
            game = ios_launch.App("sim", Path(folder), "test")
            self.assertEqual(game.saved(), 0)
            path = Path(folder) / "Library/Preferences" / f"{ios_launch.APP_ID}.plist"
            path.parent.mkdir(parents=True)
            book = json.dumps({"revision": 7, "book": {"version": 6, "savedUtc": 1700000000,
                                                        "returnSlip": {"elapsed": 58}}})
            path.write_bytes(plistlib.dumps({ios_launch.SAVE: book, ios_launch.SAVE + ".backup": book}))
            self.assertEqual(game.saved(), 1700000000)
            self.assertEqual(game.checkpoint(), ios_launch.Checkpoint(7, 1700000000, 58))
            simctl.assert_called_once_with("get_app_container", "sim", ios_launch.APP_ID, "data", check=False)
            path.write_bytes(plistlib.dumps({ios_launch.SAVE: book, ios_launch.SAVE + ".backup": "old"}))
            self.assertEqual(game.saved(), 0)

    def run_app(self, before_alive, output, pids, saves=(1000, 2000), *, elapsed=60, idle=6, final=8, first=5):
        """Play the two scenarios with a pretend simulator. The player leaves at 1000 and returns at 2000."""
        saves = list(saves)
        cp = ios_launch.Checkpoint
        checkpoints = [cp(first, 980, 0), cp(6, 1000, 0), cp(idle, 1000, 0),
                       cp(7, 2000, elapsed), cp(final, 2010, elapsed)]
        with tempfile.TemporaryDirectory() as folder, \
                mock.patch.object(ios_launch, "simctl") as simctl, mock.patch.object(ios_launch.time, "sleep"), \
                mock.patch.object(ios_launch.time, "time", side_effect=[1000, 2000]), \
                mock.patch.object(ios_launch.App, "checkpoint", side_effect=checkpoints), \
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

    def test_updated_timestamp_alone_does_not_prove_the_shop_was_saved(self):
        with self.assertRaisesRegex(ValueError, "no new revision"):
            self.run_app([True], [1], [7], first=6)

    def test_game_running_behind_another_app_fails(self):
        with self.assertRaisesRegex(ValueError, "died or kept running behind"):
            self.run_app([True, True], [1], [7], idle=7)

    def test_app_dying_behind_another_app_fails(self):
        with self.assertRaisesRegex(ValueError, "died or kept running behind"):
            self.run_app([True, False], [1], [7])

    def test_restart_instead_of_return_fails(self):
        with self.assertRaisesRegex(ValueError, "restarted instead"):
            self.run_app([True, True], [1], [7, 8])

    def test_frozen_return_fails(self):
        with self.assertRaisesRegex(ValueError, "did not come back"):
            self.run_app([True, True], [1], [7, 7], [1000])

    def test_resume_without_a_receipt_fails(self):
        with self.assertRaisesRegex(ValueError, "no return settlement"):
            self.run_app([True] * 3, [1], [7, 7], elapsed=0)

    def test_forced_restart_cannot_roll_back_the_saved_revision(self):
        with self.assertRaisesRegex(ValueError, "lost shop data"):
            self.run_app([True] * 4, [1, 1], [7, 7, 9], final=5)


class VillageReviewTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.out = Path(temp.name)
        self.folder = self.out / "Documents" / "BakerySimulatorReview"
        self.folder.parent.mkdir()

    def interface(self, at, idle=20, alive=True):
        game = ios_launch.App("sim", self.out, "phone")
        t = 0

        def step(_):
            nonlocal t
            t += 1
            if t in at:
                name, contents = at[t]
                (self.out / name).write_text(contents)

        with mock.patch.object(game, "shot"), mock.patch.object(game, "alive", return_value=alive), \
                mock.patch.object(ios_launch.time, "sleep", side_effect=step):
            ios_launch.wait_for_interface(game, self.out, 200, idle)

    def test_gallery_extends_while_the_player_is_saving_new_frames(self):
        self.interface({6: ("screens.tsv", "file\nfirst\n"), 13: ("screens.tsv", "file\nfirst\nsecond\n"),
                        33: ("complete.txt", "2")})

    def test_gpu_failure_only_keeps_comparison_images(self):
        self.folder.mkdir()
        png = b"\x89PNG\r\n\x1a\n"
        (self.folder / "shift-actual.png").write_bytes(png + b"full")
        (self.folder / "shift-baseline.png").write_bytes(png + b"direct")
        (self.folder / "menu-actual.png").symlink_to(self.folder / "shift-actual.png")
        (self.folder / "menu-baseline.png").write_text("not a picture")
        (self.folder / "V1Posted.json").write_text("test save")
        (self.folder / "other.png").write_bytes(png)
        ios_launch.keep_render_comparison(self.folder, self.out, "phone")
        self.assertEqual(sorted(p.name for p in self.out.glob("phone-*")),
                         ["phone-shift-actual.png", "phone-shift-baseline.png"])
        self.assertEqual((self.out / "phone-shift-baseline.png").read_bytes(), png + b"direct")
        self.assertEqual((self.out / "phone-shift-actual.png").read_bytes(), png + b"full")

    def test_only_count_complete_states_in_the_failure_trace(self):
        with self.assertRaisesRegex(ValueError, "stalled interface"):
            self.interface({5: ("screens.tsv", "file\nprivate label\nunfinished")})
        entries = (self.out / "phone-progress.tsv").read_text().splitlines()
        self.assertEqual(len(entries), 1)
        self.assertRegex(entries[0], r"^\d+\t1\t200$")

    def test_rewriting_a_row_is_not_progress(self):
        with self.assertRaisesRegex(ValueError, "stalled interface review after 1/200"):
            self.interface({4: ("screens.tsv", "file\nfirst\n"), 26: ("screens.tsv", "file\nfirst\nunfinished")})

    def test_gallery_fails_immediately_on_app_exit(self):
        with self.assertRaisesRegex(ValueError, "review stopped"):
            self.interface({}, alive=False)

    def test_gallery_error_precedes_done_marker(self):
        (self.out / "complete.txt").write_text("200")
        (self.out / "error.txt").write_text("low contrast")
        with self.assertRaisesRegex(ValueError, "low contrast"):
            self.interface({})

    def test_review_refuses_an_existing_folder(self):
        self.folder.mkdir()
        original = self.folder / "prep-ready"
        original.write_text("existing")
        with mock.patch.object(ios_launch, "simctl", return_value=str(self.out)) as simctl:
            with self.assertRaisesRegex(ValueError, "fresh simulator"):
                ios_launch.expect_village("sim", self.out, "test")
            simctl.assert_called_once_with("get_app_container", "sim", ios_launch.APP_ID, "data")
        self.assertEqual(original.read_text(), "existing")

    def review(self, *, duplicate=False, changed=False, stuck=False, identity=None, exit_after=False):
        scenes = iter(ios_launch.REVIEW + ios_launch.WALK)
        before = ios_launch.Checkpoint(16, 1234, 41)
        after = before._replace(revision=17) if changed else before

        def bundle_alive():
            self.assertFalse(recorder.called and not recorder.return_value.__exit__.called,
                             "spawned launchctl alongside recordVideo")
            return not stuck and not (exit_after and recorder.called)

        def simulate(command, *args, **kwargs):
            if command == "get_app_container":
                return str(self.out)
            if command == "terminate":
                return ""
            if command == "launch":
                (self.out / "test-review.log").write_text("ready")
            else:
                self.assertEqual(command, "io")
                path = args[-1]
                frame = b"same" if duplicate else path.name.encode()
                path.write_bytes(b"\x89PNG\r\n\x1a\n" + frame)
            name = next(scenes, None)
            if name and not stuck:
                (self.folder / name).write_text("2360x1640 touchPx=112.0 density=2.000")
            return "game: 77"

        with mock.patch.object(ios_launch, "simctl", side_effect=simulate) as simctl, \
             mock.patch.object(ios_launch, "record_walk") as recorder, \
             mock.patch.object(ios_launch.App, "checkpoint", side_effect=[before, after]), \
             mock.patch.object(ios_launch.App, "alive", side_effect=bundle_alive) as alive, \
             mock.patch.object(ios_launch.App, "process_identity", return_value=("77", "Game"),
                               side_effect=identity) as host_task, \
             mock.patch.object(ios_launch.time, "sleep"), mock.patch("builtins.print"):
            try:
                ios_launch.expect_village("sim", self.out, "test")
                recorder.assert_called_once_with("sim", self.out / "test-review-walk.mp4")
                self.assertEqual(host_task.call_count, len(ios_launch.WALK) + 2)
                self.assertEqual(alive.call_count, len(ios_launch.REVIEW) + 1)
            finally:
                self.assertFalse(self.folder.exists())
                simctl.assert_called_with("terminate", "sim", ios_launch.APP_ID, check=False)

    def test_recorder_rejects_missing_or_replaced_app(self):
        with self.assertRaisesRegex(ValueError, "could not identify"):
            self.review(identity=[None])
        for task in (None, ("77", "New starter")):
            with self.assertRaisesRegex(ValueError, "did not reach"):
                self.review(identity=[("77", "Game"), ("77", "Game"), task])
        with self.assertRaisesRegex(ValueError, "app changed"):
            self.review(exit_after=True)

    def test_twelve_simulator_screens_with_unchanged_save(self):
        self.review()
        files = {p.name for p in self.out.glob("*.png")}
        self.assertEqual(len(files), 12)
        self.assertEqual(files, {f"test-review-{name}.png" for name in ios_launch.REVIEW + ios_launch.WALK})

    def test_recording_includes_return_to_map_and_flushes(self):
        with mock.patch.object(ios_launch.subprocess, "Popen") as launch, mock.patch.object(ios_launch.time, "sleep"):
            path = self.out / "walk.mp4"
            process = launch.return_value
            process.poll.return_value = None
            process.wait.side_effect = lambda **kw: path.write_bytes(b"\0\0\0\x18ftyp" + bytes(4096))
            with ios_launch.record_walk("sim", path):
                self.assertEqual(launch.call_args.args[0][2:6], ["io", "sim", "recordVideo", "--codec=h264"])
                process.send_signal.assert_not_called()
            process.send_signal.assert_called_once_with(ios_launch.signal.SIGINT)
            process.wait.assert_called_once_with(timeout=30)

    def test_partial_movie_never_passes(self):
        with mock.patch.object(ios_launch.subprocess, "Popen") as launch, mock.patch.object(ios_launch.time, "sleep"):
            path = self.out / "walk.mp4"
            process = launch.return_value
            process.poll.side_effect = [None, 1, 1]
            with self.assertRaisesRegex(ValueError, "stopped during"):
                with ios_launch.record_walk("sim", path):
                    path.write_bytes(b"ftyp" + bytes(4096))
            process.poll.side_effect = None
            process.poll.return_value = None
            with self.assertRaisesRegex(ValueError, "Missing walk video"):
                with ios_launch.record_walk("sim", path):
                    path.write_bytes(b"ftyp")

    def test_recording_stops_even_if_a_screenshot_fails(self):
        with mock.patch.object(ios_launch.subprocess, "Popen") as launch, mock.patch.object(ios_launch.time, "sleep"):
            process = launch.return_value
            process.poll.return_value = None
            with self.assertRaisesRegex(ValueError, "missing frame"):
                with ios_launch.record_walk("sim", self.out / "walk.mp4"):
                    raise ValueError("missing frame")
            process.send_signal.assert_called_once()
            process.wait.assert_called_once()

    def test_repeated_screen_fails(self):
        with self.assertRaisesRegex(ValueError, "repeated screen"):
            self.review(duplicate=True)

    def test_interrupted_review_fails_and_removes_markers(self):
        with self.assertRaisesRegex(ValueError, "did not reach"):
            self.review(stuck=True)

    def test_review_must_not_write_the_live_book(self):
        with self.assertRaisesRegex(ValueError, "changed the saved game"):
            self.review(changed=True)


if __name__ == "__main__":
    unittest.main()
