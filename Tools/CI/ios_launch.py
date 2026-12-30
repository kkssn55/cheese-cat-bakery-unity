"""Start the real app in the iOS Simulator and prove that it opens, pauses and comes back.

    python3 Tools/CI/ios_launch.py <CheeseCatBakery.app> <output folder> [--device "iPhone 17"]...

No other check runs the iOS app: CI only exports the Xcode project. An app built with the iOS 27 SDK
without a UIScene manifest archives, uploads and passes Apple's processing, then dies at launch.
Use --temporary for a throwaway simulator, or a fresh, shut-down simulator. The control uses the production bundle ID.

1. A copy of the app without its scene manifest must die at launch. That proves the check sees the crash.
2. The app must still run after 40 seconds, with Unity started.
3. Another app is opened over it: the shop must be saved at that moment. Then the game must come back in
   the same process and save the return. The saved time in the simulator's own preferences proves both:
   Unity's "-> application..." lines stay in the output buffer of a paused app, so the log cannot.
4. A forced quit and a second cold start must also work.
5. With --village, a separate simulator-only launch prepares a tray and walks through the square.
6. With --interface, the first device also records a full UI comparison using isolated test books.
Full screens, the walk recording, the app's output and a filtered crash summary go to the output folder.
"""
import argparse
import hashlib
import json
import plistlib
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import time
import uuid
from contextlib import contextmanager
from pathlib import Path
from typing import NamedTuple

import ui_review
from verify_identity import APP_ID

MANIFEST = "UIApplicationSceneManifest"
SAVE = "cheesecat.bakery.business.v1"
REVIEW = ("village-first", "prep-book", "prep-choice", "prep-ready", "village-open")
WALK = ("village-walk", "village-hello", "village-pair", "village-fountain",
        "village-park", "village-bridge", "village-back")
REPORTS = Path.home() / "Library/Logs/DiagnosticReports"


class Checkpoint(NamedTuple):
    revision: int
    utc: int
    elapsed: int


def require_fresh_install(udid):
    # A missing container and an unresponsive service can both return nonzero.
    # Require a successful inventory before installing either copy of the app.
    apps = simctl("listapps", udid).strip()
    if not apps or "CFBundleIdentifier" not in apps:
        raise ValueError("Could not verify the simulator's installed apps")
    if APP_ID in apps:
        raise ValueError(f"Use a fresh simulator: {APP_ID} is already installed")


class SimulatorTimeout(ValueError):
    pass


class ControlInstallTimeout(SimulatorTimeout):
    """The disposable control has not been launched or read any game data."""


def run(*command, check=True):
    # A stuck Simulator service used to consume the entire job, including
    # the time needed to upload the last successful screenshots.
    tool = " ".join(map(str, command[:3])) if command[0] == "xcrun" else command[0]
    # A cold simulator can spend several minutes registering and then
    # launching a Unity app. Never issue a second install or launch on
    # the same device after a timeout. Keep game and save checks independent.
    slow = tool in ("codesign", "xcrun simctl bootstatus", "xcrun simctl install", "xcrun simctl launch")
    # Capture can also block during a cold CoreSimulator start. Budget only
    # screenshots, not other io commands. Never repeat a failed capture.
    if tool == "xcrun simctl io" and command[4:5] == ("screenshot",):
        slow = True
    limit = 300 if slow else 90
    if slow:
        started = time.monotonic()
        print(tool, "started", flush=True)
    try:
        result = subprocess.run([str(c) for c in command], capture_output=True, text=True, timeout=limit)
    except subprocess.TimeoutExpired as exc:
        raise SimulatorTimeout(f"{tool} did not finish in {limit}s") from exc
    if slow:
        print(tool, f"exit={result.returncode} elapsed={time.monotonic() - started:.1f}s", flush=True)
    if check and result.returncode:
        raise ValueError(f"{' '.join(map(str, command))}\n{result.stdout}{result.stderr}")
    if result.returncode and tool == "xcrun simctl launch":
        # The negative control may fail before Unity starts or writes a log.
        # Report the host error separately. Never parse its output as a pid.
        print(tool + " failed", (result.stderr or result.stdout).strip()[:4096], sep="\n", flush=True)
        return ""
    return result.stdout


def simctl(*command, check=True):
    try:
        return run("xcrun", "simctl", *command, check=check)
    except SimulatorTimeout:
        if command[0] not in ("listapps", "get_app_container") and not (
                command[0] == "spawn" and command[2:] == ("launchctl", "list")):
            raise
        print("Retrying read-only simctl query", command[0], flush=True)
        time.sleep(2)
        return run("xcrun", "simctl", *command, check=check)


def newest_device(listing, name):
    """udid and iOS version of the named simulator on the newest installed iOS."""
    found = []
    for runtime, devices in listing["devices"].items():
        version = re.search(r"\.iOS-(\d+)-(\d+)", runtime)
        for device in devices if version else []:
            if device["name"] == name and device.get("isAvailable", True):
                found.append(((int(version[1]), int(version[2])), device["udid"]))
    if not found:
        raise ValueError(f"No iOS simulator named {name}")
    version, udid = max(found)
    return udid, "%d.%d" % version


def temporary_device(listing, template):
    """Provision a blank device of the same model/runtime. Never clone another user's data."""
    for runtime, devices in listing["devices"].items():
        device = next((d for d in devices if d["udid"] == template), None)
        if not device:
            continue
        kind = device.get("deviceTypeIdentifier")
        if not kind or not runtime.startswith("com.apple.CoreSimulator.SimRuntime.iOS-"):
            break
        label = "CheeseCat-" + uuid.uuid4().hex
        created = simctl("create", label, kind, runtime).strip()
        known = {d["udid"].upper() for group in listing["devices"].values() for d in group}
        valid = re.fullmatch(r"[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}", created)
        if not valid or created.upper() in known:
            raise ValueError("Could not confirm a new simulator identifier")
        return created
    raise ValueError("Missing simulator type or runtime identifier")


@contextmanager
def booted(listing, name, temporary):
    template, version = newest_device(listing, name)
    print("Simulator", name, "iOS", version, flush=True)
    # CI gets a new data volume. In particular, do not depend on listapps
    # after switching models: it can hang even after bootstatus succeeded.
    udid = temporary_device(listing, template) if temporary else template
    try:
        # A failed boot may mean another session already owns the device.
        simctl("boot", udid)
        try:
            simctl("bootstatus", udid, "-b")
            if not temporary:
                print(name, "checking for existing saves", flush=True)
                require_fresh_install(udid)
            yield udid
        finally:
            simctl("shutdown", udid, check=False)
    finally:
        if temporary:
            simctl("delete", udid)


def crash_summary(text):
    """Only summarize reports for this app, not crashes from the simulator or host."""
    try:
        header, body = (json.loads(part) for part in text.split("\n", 1))
    except ValueError:
        return None
    if (header.get("bundleID") or body.get("bundleInfo", {}).get("CFBundleIdentifier")) != APP_ID:
        return None
    keep = {key: body[key] for key in ("exception", "termination", "asi", "osVersion") if key in body}
    threads = body.get("threads", [])
    index = body.get("faultingThread", 0)
    thread = threads[index] if 0 <= index < len(threads) else {}
    keep["frames"] = [f.get("symbol", "?") for f in thread.get("frames", [])[:14]]
    return json.dumps(keep, ensure_ascii=False, indent=1)


class App:
    def __init__(self, udid, out, tag):
        self.udid, self.out, self.tag = udid, out, tag
        self.log = out / f"{tag}.log"
        self.pid = None
        self.data_folder = None

    def start(self):
        """Cold start, or bring the running app to the front (simctl gives the same pid then)."""
        self.pid = None
        try:
            text = simctl("launch", f"--stdout={self.log}", f"--stderr={self.log}.err", self.udid, APP_ID, check=False)
        except SimulatorTimeout:
            # A simctl timeout alone isn't evidence of a crash. A resumed
            # app can also have an old log. Preserve the partial output and
            # record only whether files exist, without another simctl call.
            print(self.tag, "launch timed out",
                  f"stdout={self.log.is_file()} stderr={Path(str(self.log) + '.err').is_file()}",
                  flush=True)
            raise
        match = re.search(r": (\d+)\s*$", text)
        self.pid = int(match[1]) if match else None
        return self.pid

    def alive(self):
        listing = simctl("spawn", self.udid, "launchctl", "list")
        return any(APP_ID in line and line.split()[0] == str(self.pid) for line in listing.splitlines())

    def process_identity(self):
        """Host pid, start time and executable of the already verified Simulator app.

        Simulator processes are macOS processes. During recordVideo, another
        simctl spawn can block for minutes. Pin the same task across the clip,
        and verify the bundle with launchctl on either side of recording.
        """
        if not self.pid or self.pid < 1:
            return None
        row = run("/bin/ps", "-p", str(self.pid), "-o", "pid=", "-o", "lstart=", "-o", "comm=", check=False)
        fields = row.strip().split(maxsplit=6)
        if len(fields) != 7 or fields[0] != str(self.pid) or not fields[-1].strip():
            return None
        return tuple(fields)

    def checkpoint(self):
        """Read only the revision, save time and receipt duration from matching simulator saves."""
        missing = Checkpoint(0, 0, 0)
        # Each App owns a single install. Re-read the plist, including its backup,
        # on every poll without asking the simulator for the same path each time.
        if not self.data_folder:
            self.data_folder = simctl("get_app_container", self.udid, APP_ID, "data", check=False).strip()
        path = Path(self.data_folder) / "Library/Preferences" / f"{APP_ID}.plist"
        if not self.data_folder or not path.is_file():
            return missing
        data = plistlib.loads(path.read_bytes())
        if not data.get(SAVE) or data[SAVE] != data.get(SAVE + ".backup"):
            return missing
        save = json.loads(data[SAVE])
        book = save["book"]
        if book.get("version") != 6 or save.get("revision", 0) < 1:
            return missing
        return Checkpoint(save["revision"], book["savedUtc"], book["returnSlip"]["elapsed"])

    def saved(self):
        return self.checkpoint().utc

    def saves_after(self, moment, seconds=30):
        """The simulator writes preferences a little later than the app asks."""
        for _ in range(seconds):
            if self.saved() >= moment:
                return True
            time.sleep(1)
        return False

    def lines(self, text):
        return self.log.read_text(errors="replace").count(text) if self.log.exists() else 0

    def shot(self, name):
        path = self.out / f"{self.tag}-{name}.png"
        simctl("io", self.udid, "screenshot", path)
        return path

    def expect(self, condition, message):
        if not condition:
            self.shot("failed")
            tail = self.log.read_text(errors="replace")[-6000:] if self.log.exists() else "(no output)"
            raise ValueError(f"{self.tag}: {message}\n--- app output\n{tail}")


def without_manifest(app, folder):
    data = plistlib.loads((app / "Info.plist").read_bytes())
    if data.pop(MANIFEST, None) is None:
        raise ValueError("The app has no " + MANIFEST)
    copy = folder / "before" / app.name
    shutil.copytree(app, copy, symlinks=True)
    (copy / "Info.plist").write_bytes(plistlib.dumps(data))
    run("codesign", "--force", "--sign", "-", "--timestamp=none", copy)
    return copy


def expect_crash(udid, app, out):
    game = App(udid, out, "before")
    known = set(REPORTS.glob("*.ips")) if REPORTS.exists() else set()
    try:
        simctl("install", udid, app)
    except SimulatorTimeout as exc:
        raise ControlInstallTimeout(str(exc)) from exc
    pid = game.start()
    time.sleep(20)
    died = not game.alive()
    game.shot("20s")
    time.sleep(10)
    summary = None
    for report in sorted(set(REPORTS.glob("*.ips")) - known):
        summary = crash_summary(report.read_text(errors="replace"))
        if summary:
            (out / "before-crash.json").write_text(summary)
            print("crash report", summary, sep="\n")
            break
    simctl("uninstall", udid, APP_ID)
    if not pid and not summary:
        raise ValueError("Control app did not launch and no matching crash was reported")
    print("Without the scene manifest the app", "died at launch" if died else "kept running")
    if not died:
        raise ValueError("The copy without a scene manifest did not crash: this check no longer proves the fix")
    if not summary:
        print("::warning::Control process exited but iOS did not write a crash report. Cause unconfirmed.")
    elif not any("NoSceneLifecycleAdoption" in frame for frame in json.loads(summary)["frames"]):
        raise ValueError("The control crash did not confirm the iOS 27 scene lifecycle check")


def expect_play(udid, app, out, tag):
    print(tag, "installing and checking launch", flush=True)
    game = App(udid, out, tag)
    simctl("install", udid, app)
    game.expect(game.start(), "did not launch")
    first = game.pid
    time.sleep(15)
    game.shot("15s")
    time.sleep(25)
    game.expect(game.alive(), "is not running 40 seconds after launch")
    game.expect(game.lines("-> applicationDidBecomeActive()") == 1, "Unity was not told that the app is active")
    game.expect("Exception" not in game.log.read_text(errors="replace"), "threw an exception")
    game.shot("40s")

    initial = game.checkpoint()
    game.expect(initial.revision > 0 and initial.utc > 0, "missing initial shop")
    left = int(time.time())
    simctl("launch", udid, "com.apple.Preferences")
    game.expect(game.saves_after(left), "did not save the shop when the player left")
    game.shot("away")
    time.sleep(12)
    away = game.checkpoint()
    game.expect(away.revision > initial.revision, "no new revision when leaving")
    # Wait beyond the 30 second offline interval, even on a fast simulator.
    time.sleep(35)
    game.expect(game.alive() and game.checkpoint() == away, "died or kept running behind the other app")
    returned = int(time.time())
    game.expect(game.start() == first, "was restarted instead of coming back")
    game.expect(game.saves_after(returned) and game.alive(), "did not come back")
    resumed = game.checkpoint()
    print(tag, "launch", initial, "pause", away, "return", resumed, flush=True)
    game.expect(resumed.revision > away.revision and resumed.utc > away.utc and resumed.elapsed >= 30,
                "no return settlement after the offline interval")
    game.shot("back")

    simctl("terminate", udid, APP_ID)
    time.sleep(3)
    game.log.rename(out / f"{tag}-first.log")
    game.expect(game.start() not in (None, first), "did not start again after a forced quit")
    time.sleep(20)
    game.expect(game.alive(), "died on the second start")
    game.expect(game.lines("-> applicationDidBecomeActive()") == 1, "Unity did not become active on second start")
    game.expect("Exception" not in game.log.read_text(errors="replace"), "threw an exception on second start")
    game.shot("again")
    game.expect(game.checkpoint().revision >= resumed.revision, "lost shop data during restart")
    simctl("terminate", udid, APP_ID)
    print(tag, "opened, paused, came back and started again after a forced quit")


@contextmanager
def record_walk(udid, path):
    """Keep recording through the held screenshot frames. Stop before terminating the app."""
    with path.with_suffix(".log").open("wb") as log:
        video = subprocess.Popen(["xcrun", "simctl", "io", udid, "recordVideo", "--codec=h264", str(path)],
                                 stdout=log, stderr=subprocess.STDOUT)
        try:
            time.sleep(1)
            if video.poll() is not None:
                raise ValueError(f"Could not start {path.name}")
            yield
            if video.poll() is not None:
                raise ValueError(f"Recording stopped during {path.name}")
        finally:
            if video.poll() is None:
                video.send_signal(signal.SIGINT)
                try:
                    video.wait(timeout=30)
                except subprocess.TimeoutExpired:
                    video.kill()
                    video.wait()
                    raise ValueError(f"Recorder did not finish {path.name}")
    if not path.is_file() or path.stat().st_size < 4096:
        raise ValueError(f"Missing walk video {path.name}")
    with path.open("rb") as movie:
        if b"ftyp" not in movie.read(32):
            raise ValueError(f"Invalid walk video {path.name}")


def check_point_scale(tag, density, shortest_px):
    """Check known UIKit scales independently of Unity's reported panel DPI."""
    scale = {"iphone-17": 3, "ipad-a16": 2}.get(tag)
    if scale is None:
        return
    if not scale <= density <= 10 or not 56 * scale <= shortest_px <= 8192:
        raise ValueError(f"{tag}: {shortest_px}px at {density} must fit 56 UIKit points at {scale}x")


def expect_village(udid, out, tag):
    """Use only a new folder in this run's fresh, already stopped simulator app."""
    data = Path(simctl("get_app_container", udid, APP_ID, "data").strip())
    directory = data / "Documents" / "BakerySimulatorReview"
    if not data.is_absolute() or not directory.parent.is_dir() or directory.exists():
        raise ValueError("Expected a fresh simulator review directory")
    game = App(udid, out, tag + "-review")
    before = game.checkpoint()
    if before.revision <= 0:
        raise ValueError("No saved game before the village check")
    directory.mkdir()
    try:
        game.expect(game.start(), "could not open the village review")
        screens = set()

        def capture(scene, identity=None):
            def present():
                return game.alive() if identity is None else game.process_identity() == identity

            marker = directory / scene
            for tick in range(120):
                if marker.is_file():
                    break
                time.sleep(.5)
                if tick % 10 == 9 and not present():
                    break
            game.expect(marker.is_file() and present(), "did not reach " + scene)
            # Let the simulator compositor present the held Unity frame.
            time.sleep(.4)
            png = game.shot(scene).read_bytes()
            digest = hashlib.sha256(png).digest()
            game.expect(png.startswith(b"\x89PNG\r\n\x1a\n") and digest not in screens,
                        "missing or repeated screen " + scene)
            screens.add(digest)
            detail = marker.read_text().strip()
            if scene.startswith("village-"):
                touch = re.search(r"\btouchPx=([0-9.]+) density=([0-9.]+)\b", detail)
                if not touch:
                    raise ValueError(f"Missing touch measurement on {scene}")
                check_point_scale(tag, float(touch[2]), float(touch[1]))
            print(tag, scene, detail, len(png), "bytes", flush=True)
            return marker

        for scene in REVIEW[:-1]:
            capture(scene).unlink()
        start = capture(REVIEW[-1])
        identity = game.process_identity()
        game.expect(identity is not None, "could not identify the running village app")
        with record_walk(udid, out / f"{tag}-review-walk.mp4"):
            start.unlink()
            for scene in WALK:
                capture(scene, identity).unlink()
        game.expect(game.process_identity() == identity and game.alive(), "village app changed during recording")
        game.expect("Exception" not in game.log.read_text(errors="replace"), "exception during village review")
    finally:
        if game.pid:
            simctl("terminate", udid, APP_ID, check=False)
        for scene in REVIEW + WALK:
            (directory / scene).unlink(missing_ok=True)
        directory.rmdir()
    if game.checkpoint() != before:
        raise ValueError("Review changed the saved game")
    print(tag, "village and recipe screens", len(screens), "saved revision unchanged", before.revision)


def wait_for_interface(game, directory, count, idle=240):
    """Allow large displays to take longer per frame. A stalled review still fails fast."""
    done, error = directory / "complete.txt", directory / "error.txt"
    manifest = directory / "screens.tsv"
    reached = last = 0
    # The first boot, two reads per frame and a full oven rush can take over
    # 20 minutes on a software-rendered simulator. Bound both total and idle time.
    started = time.monotonic()
    for tick in range(300 + 12 * count):
        if error.is_file():
            game.expect(False, error.read_text(errors="replace"))
        if done.is_file() and done.stat().st_size:
            game.expect(game.alive(), "process exited after interface review")
            return
        if tick % 10 == 0:
            if manifest.is_file():
                # Count fully committed rows, excluding the heading. Never log any save contents.
                rows = manifest.read_bytes().count(b"\n") - 1
                if rows > reached:
                    reached, last = rows, tick
                    # This is outside the app container. Keep only progress
                    # counts even if a subsequent simctl call times out.
                    elapsed = int(time.monotonic() - started)
                    with (game.out / f"{game.tag}-progress.tsv").open("a", encoding="utf-8") as trace:
                        trace.write(f"{elapsed}\t{reached}\t{count}\n")
            game.expect(game.alive() and not game.lines("Unhandled Exception"),
                        f"interface review stopped after {reached}/{count} states")
            game.expect(tick - last < idle, f"stalled interface review after {reached}/{count} states")
            if tick % 60 == 0:
                print(game.tag, "interface review", f"{reached}/{count}", int(time.monotonic() - started), "seconds", flush=True)
        time.sleep(1)
    game.expect(False, f"incomplete interface review after {reached}/{count} states")


def keep_render_comparison(directory, out, tag):
    """Keep just the two review frames on a GPU mismatch, even after app cleanup."""
    for kind in ("shift", "menu"):
        for phase in ("baseline", "actual"):
            frame = directory / f"{kind}-{phase}.png"
            if frame.is_file() and not frame.is_symlink() and frame.stat().st_size <= 32 * 1024 * 1024:
                with frame.open("rb") as source:
                    if source.read(8) != b"\x89PNG\r\n\x1a\n":
                        continue
                shutil.copyfile(frame, out / f"{tag}-{frame.name}")


def expect_interface(udid, out, tag):
    """Collect the phone's whole framebuffer at every checkpoint, with no simulator save writes."""
    data = Path(simctl("get_app_container", udid, APP_ID, "data").strip())
    directory = data / "Documents" / "BakeryInterfaceReview"
    if not data.is_absolute() or not directory.parent.is_dir() or directory.exists():
        raise ValueError("Expected a fresh simulator interface directory")
    game = App(udid, out, tag + "-interface")
    before = game.checkpoint()
    if before.revision <= 0:
        raise ValueError("No saved game before the interface check")
    directory.mkdir()
    try:
        for name in ("V1Posted.json", "V5Posted.json"):
            shutil.copyfile(Path(__file__).parents[1] / "CoreTests" / "Fixtures" / name, directory / name)
        game.expect(game.start(), "could not open the interface review")
        states = Path(__file__).with_name("ui_states.tsv").read_text(encoding="utf-8").splitlines()
        wait_for_interface(game, directory, len(states))
        rows = ui_review.collect(directory, out / "interface")
        for row in rows:
            density = float(row["density"])
            check_point_scale(tag, density, density * float(row["minTouchPt"]))
    except Exception:
        try:
            keep_render_comparison(directory, out, tag)
        except OSError as error:
            print(tag, "failed to keep render comparison", type(error).__name__, flush=True)
        raise
    finally:
        try:
            if game.pid:
                simctl("terminate", udid, APP_ID, check=False)
        finally:
            shutil.rmtree(directory)
    if game.checkpoint() != before:
        raise ValueError("Interface review changed the saved game")
    print(tag, "interface review saved revision unchanged", before.revision)


@contextmanager
def checked_device(listing, name, temporary, control, out):
    """Allow one fresh volume if the throwaway control stalls *before* launch."""
    discarded = None
    for attempt in range(2):
        with booted(listing, name, temporary) as udid:
            if control is None:
                yield udid
                return
            if discarded is not None and udid.upper() == discarded.upper():
                raise ValueError("Cannot reuse a simulator after a control install timeout")
            print("Installing the control copy", flush=True)
            try:
                expect_crash(udid, control, out)
            except ControlInstallTimeout:
                if not temporary or attempt != 0:
                    raise
                discarded = udid
                # The context manager must successfully delete this temporary
                # device before the next attempt. No game, save or UI retries.
                print("::warning::Control installation timed out before launch. "
                      "Discarding the temporary device and trying one new simulator.", flush=True)
                continue
            yield udid
            return


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("app", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("--device", action="append")
    parser.add_argument("--temporary", action="store_true", help="create and remove a blank simulator per model")
    parser.add_argument("--village", action="store_true", help="also visit the simulator-only shop and village fixtures")
    parser.add_argument("--interface", action="store_true", help="capture the UI checklist on the first device")
    args = parser.parse_args()
    out = args.out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    # Finish the ad hoc signature before the first simulator starts its
    # background services. Keep the copy alive until the control is tested.
    with tempfile.TemporaryDirectory() as folder:
        print("Preparing the control copy before boot", flush=True)
        control = without_manifest(args.app, Path(folder))
        listing = json.loads(simctl("list", "devices", "available", "-j"))
        for index, name in enumerate(args.device or ["iPhone 17"]):
            before = control if index == 0 else None
            with checked_device(listing, name, args.temporary, before, out) as udid:
                tag = re.sub(r"\W+", "-", name).strip("-").lower()
                expect_play(udid, args.app, out, tag)
                if args.village or args.interface and index == 0:
                    # Let the last normal termination flush its preferences before comparison.
                    time.sleep(3)
                if args.village:
                    print(tag, "begin village walk", flush=True)
                    expect_village(udid, out, tag)
                if args.interface and index == 0:
                    print(tag, "begin interface review", flush=True)
                    expect_interface(udid, out, tag)


if __name__ == "__main__":
    try:
        main()
    except ValueError as error:
        print(f"::error::{str(error).splitlines()[0]}")
        sys.exit(str(error))
