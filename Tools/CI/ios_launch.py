"""Start the real app in the iOS Simulator and prove that it opens, pauses and comes back.

    python3 Tools/CI/ios_launch.py <CheeseCatBakery.app> <output folder> [--device "iPhone 17"]...

No other check runs the iOS app: CI only exports the Xcode project. An app built with the iOS 27 SDK
without a UIScene manifest archives, uploads and passes Apple's processing, then dies at launch.

1. A copy of the app without its scene manifest must die at launch. That proves the check sees the crash.
2. The app must still run after 40 seconds, with Unity started.
3. Another app is opened over it: Unity must get the pause. Then the game must come back in the same process.
4. A forced quit and a second cold start must also work.
Screenshots, the app's output and a filtered crash summary go to the output folder.
"""
import argparse
import json
import plistlib
import re
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path
from typing import NamedTuple

from verify_identity import APP_ID

MANIFEST = "UIApplicationSceneManifest"
REPORTS = Path.home() / "Library/Logs/DiagnosticReports"
SHOP = "cheesecat.bakery.business.v1"


class Checkpoint(NamedTuple):
    revision: int
    utc: int
    elapsed: int


def checkpoint(udid):
    """Inspect only the fixture created by the game itself on the disposable simulator."""
    data = Path(simctl("get_app_container", udid, APP_ID, "data").strip())
    path = data / "Library/Preferences" / (APP_ID + ".plist")
    if not path.is_file():
        raise ValueError("No simulator player preferences")
    prefs = plistlib.loads(path.read_bytes())
    raw = prefs.get(SHOP)
    if not raw or raw != prefs.get(SHOP + ".backup"):
        raise ValueError("The primary shop and backup are missing or differ")
    save = json.loads(raw)
    book = save["book"]
    if book["version"] != 6 or book["savedUtc"] < 1 or save["revision"] < 1:
        raise ValueError("No valid v6 simulator shop")
    return Checkpoint(save["revision"], book["savedUtc"], book["returnSlip"]["elapsed"])


def run(*command, check=True):
    result = subprocess.run([str(c) for c in command], capture_output=True, text=True)
    if check and result.returncode:
        raise ValueError(f"{' '.join(map(str, command))}\n{result.stdout}{result.stderr}")
    return result.stdout


def simctl(*command, check=True):
    # Unity uses printf for active/pause events. macOS normally buffers redirected stdout.
    return run("env", "SIMCTL_CHILD_NSUnbufferedIO=YES", "xcrun", "simctl", *command, check=check)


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

    def start(self):
        """Cold start, or bring the running app to the front (simctl gives the same pid then)."""
        redirect = [] if self.pid else [f"--stdout={self.log}", f"--stderr={self.log}.err"]
        text = simctl("launch", *redirect, self.udid, APP_ID, check=False)
        match = re.search(r": (\d+)\s*$", text)
        self.pid = int(match[1]) if match else None
        return self.pid

    def alive(self):
        listing = simctl("spawn", self.udid, "launchctl", "list")
        return any(APP_ID in line and line.split()[0] == str(self.pid) for line in listing.splitlines())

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
    run("codesign", "--force", "--sign", "-", copy)
    return copy


def expect_crash(udid, app, out):
    game = App(udid, out, "before")
    known = set(REPORTS.glob("*.ips")) if REPORTS.exists() else set()
    simctl("install", udid, app)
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


def expect_play(udid, app, out, tag):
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

    # Test what reaches the game. Console output alone can remain buffered until the next Unity log.
    first_save = checkpoint(udid)
    print(tag, "first checkpoint", first_save, flush=True)
    simctl("launch", udid, "com.apple.Preferences")
    time.sleep(12)
    game.shot("away")
    paused = checkpoint(udid)
    print(tag, "background checkpoint", paused, flush=True)
    time.sleep(35)
    idle = checkpoint(udid)
    game.expect(game.start() == first, "was restarted instead of coming back")
    time.sleep(12)
    game.expect(game.alive(), "did not come back")
    game.shot("back")
    resumed = checkpoint(udid)
    print(tag, "return checkpoint", resumed, flush=True)
    print(tag, "resign/background/active log counts",
          game.lines("-> applicationWillResignActive()"), game.lines("-> applicationDidEnterBackground()"),
          game.lines("-> applicationDidBecomeActive()"), flush=True)
    game.expect(first_save.revision < paused.revision and idle == paused,
                "Unity was not paused with a stable shop checkpoint")
    game.expect(resumed.revision > paused.revision and resumed.utc > paused.utc and resumed.elapsed >= 30,
                "No return settlement after a full offline interval")

    simctl("terminate", udid, APP_ID)
    time.sleep(3)
    game.log.rename(out / f"{tag}-first.log")
    game.pid = None
    game.expect(game.start() not in (None, first), "did not start again after a forced quit")
    time.sleep(20)
    game.expect(game.alive(), "died on the second start")
    game.expect(game.lines("-> applicationDidBecomeActive()") == 1, "Unity did not become active on second start")
    game.expect("Exception" not in game.log.read_text(errors="replace"), "threw an exception on second start")
    game.shot("again")
    restarted = checkpoint(udid)
    game.expect(restarted.revision >= resumed.revision, "Lost shop data during restart")
    simctl("terminate", udid, APP_ID)
    print(tag, "opened, paused, came back and started again after a forced quit")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("app", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("--device", action="append")
    args = parser.parse_args()
    out = args.out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    listing = json.loads(simctl("list", "devices", "available", "-j"))
    for index, name in enumerate(args.device or ["iPhone 17"]):
        udid, version = newest_device(listing, name)
        print("Simulator", name, "iOS", version)
        simctl("boot", udid, check=False)
        simctl("bootstatus", udid, "-b")
        try:
            if index == 0:
                with tempfile.TemporaryDirectory() as folder:
                    expect_crash(udid, without_manifest(args.app, Path(folder)), out)
            expect_play(udid, args.app, out, re.sub(r"\W+", "-", name).strip("-").lower())
        finally:
            simctl("shutdown", udid, check=False)


if __name__ == "__main__":
    try:
        main()
    except ValueError as error:
        print(f"::error::{str(error).splitlines()[0]}")
        sys.exit(str(error))
