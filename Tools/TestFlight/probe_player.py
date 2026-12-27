"""Run the launch checks, then verify an in-place update on the disposable CI simulator.
Only report versions and revision numbers from the synthetic installation.
"""
import json
from pathlib import Path
import sys
import time

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "CI"))
from ios_launch import APP_ID, App, checkpoint, newest_device, simctl

def check_upgrade(app, folder):
    listing = json.loads(simctl("list", "devices", "available", "-j"))
    udid, version = newest_device(listing, "iPhone 17")
    print("Checking saved shop on iPhone 17, iOS", version)
    simctl("boot", udid, check=False)
    try:
        simctl("bootstatus", udid, "-b")
        prior = checkpoint(udid)
        simctl("install", udid, app)
        if checkpoint(udid) != prior:
            raise ValueError("Installation overwrote the existing simulator shop")
        game = App(udid, folder, "update")
        game.expect(game.start(), "Could not open the updated installation")
        time.sleep(30)
        game.expect(game.alive(), "The updated game quit while restoring")
        game.shot("restored")
        simctl("launch", udid, "com.apple.Preferences")
        time.sleep(12)
        background = checkpoint(udid)
        previous_pid = game.pid
        time.sleep(35)
        game.expect(game.start() == previous_pid, "Process replaced on return")
        time.sleep(10)
        game.expect(game.alive(), "Process closed on return")
        game.shot("return")
        restored = checkpoint(udid)
        if not (prior[0] < background[0] < restored[0] and prior[1] < background[1] < restored[1]):
            raise ValueError("Unity save checkpoints did not advance through the update and return")
        print("Simulator v6 primary and backup matched. Install, leave, return revisions:", prior[0], background[0], restored[0])
        simctl("terminate", udid, APP_ID)
    finally:
        simctl("shutdown", udid, check=False)


if __name__ == "__main__":
    check_upgrade(Path(sys.argv[1]), Path(sys.argv[2]))
