"""Run the launch checks, then verify an in-place update on the disposable CI simulator.
Only report versions and revision numbers from the synthetic installation.
"""
import json
from pathlib import Path
import plistlib
import sys
import time

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "CI"))
from ios_launch import APP_ID, App, newest_device, simctl

KEY = "cheesecat.bakery.business.v1"


def read_book(udid):
    container = Path(simctl("get_app_container", udid, APP_ID, "data").strip())
    pref = container / "Library/Preferences" / (APP_ID + ".plist")
    if not pref.is_file():
        raise ValueError("No player preferences in the simulator sandbox")
    data = plistlib.loads(pref.read_bytes())
    raw = data.get(KEY)
    if not raw or raw != data.get(KEY + ".backup"):
        raise ValueError("The two simulator save slots are missing or differ")
    save = json.loads(raw)
    book = save["book"]
    if book["version"] != 6 or book["savedUtc"] < 1 or save["revision"] < 1:
        raise ValueError("Simulator failed to create a v6 shop")
    return save["revision"], book["savedUtc"]


def check_upgrade(app, folder):
    listing = json.loads(simctl("list", "devices", "available", "-j"))
    udid, version = newest_device(listing, "iPhone 17")
    print("Checking saved shop on iPhone 17, iOS", version)
    simctl("boot", udid, check=False)
    try:
        simctl("bootstatus", udid, "-b")
        prior = read_book(udid)
        simctl("install", udid, app)
        if read_book(udid) != prior:
            raise ValueError("Installation overwrote the existing simulator shop")
        game = App(udid, folder, "update")
        game.expect(game.start(), "Could not open the updated installation")
        time.sleep(30)
        game.expect(game.alive(), "The updated game quit while restoring")
        game.shot("restored")
        simctl("launch", udid, "com.apple.Preferences")
        time.sleep(7)
        background = read_book(udid)
        previous_pid = game.pid
        time.sleep(28)
        game.expect(game.start() == previous_pid, "Process replaced on return")
        time.sleep(10)
        game.expect(game.alive(), "Process closed on return")
        game.shot("return")
        restored = read_book(udid)
        if not (prior[0] < background[0] < restored[0] and prior[1] < background[1] < restored[1]):
            raise ValueError("Unity save checkpoints did not advance through the update and return")
        print("Simulator v6 primary and backup matched. Install, leave, return revisions:", prior[0], background[0], restored[0])
        simctl("terminate", udid, APP_ID)
    finally:
        simctl("shutdown", udid, check=False)


if __name__ == "__main__":
    check_upgrade(Path(sys.argv[1]), Path(sys.argv[2]))
