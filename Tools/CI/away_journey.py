"""Restart a Linux review build five times and verify one persistent shop.

Run manually with the dependencies in docs/interface-system.md. Each invocation
uses a fresh home and private Xvfb display for about seven minutes. Only normal
game controls create or change the shop. Delays include real time with no app
process running. No test command-line options or clock edits are used.
"""
import argparse
import csv
from contextlib import contextmanager
from datetime import datetime, timezone
import json
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
import time

from shop_input import MINT, MISSION, YELLOW, Shop, wait_for
from shop_trace import check, read_both, verify_receipt_frames, verify_returns
import village_audio

KEYS = ("cash opening day completed materials sales savedUtc savedMode automatic "
        "missionId missionProgress missionGold step count").split()


class Till(Shop):
    def __init__(self, out, profile, player, data):
        super().__init__(out)
        self.profile, self.player, self.data = profile, player, data

    def on_slip(self):
        return self.colour(473, 312, YELLOW) and self.pixels(290, 74, 110, 45)[:, :, 0].mean() > 192

    def wait_for_return(self, exe):
        # A cold software-rendered launch can spend several seconds on the
        # illustrated cover. Don't tap any part of it to focus the window.
        self.focus_when(exe, self.on_slip, "start", timeout=90)

    def at_shop(self):
        return self.colour(678, 34, MINT) and self.pixels(358, 345, 49, 26)[:, :, 0].mean() > 156

    def check(self, label, condition, timeout=15):
        start = time.monotonic()
        current = None
        while time.monotonic() < start + timeout:
            if self.player.poll() is not None:
                raise RuntimeError("Player exited")
            current = read_both(self.profile)
            if current and condition(current["book"]):
                return self.log(label, current)
            time.sleep(.15)
        self.save("error")
        if current:
            self.log("unexpected-" + label, current)
        raise RuntimeError(label + " not saved by the deadline")

    def log(self, label, record):
        book = record["book"]
        summary = {k: book[k] for k in KEYS}
        summary.update({"version": book["version"], "stock": book["stock"], "slip": book["returnSlip"]})
        summary.update(label=label, revision=record["revision"],
                       observedUtc=datetime.now(timezone.utc).isoformat(timespec="milliseconds"))
        self.data.append(summary)
        (self.out.parent / "timeline.json").write_text(json.dumps(self.data, indent=2) + "\n")
        print(summary["observedUtc"], label, record["revision"], *(book[k] for k in KEYS), book["stock"][1:3],
              list(book["returnSlip"].values())[:8], flush=True)
        return book


@contextmanager
def launch(exe, tag, dest, profile, env, trace):
    out = dest / tag
    out.mkdir()
    command = [str(exe), "-force-glcore", "-screen-fullscreen", "0", "-screen-width", "852",
               "-screen-height", "393", "-logFile", str(out / "play.log")]
    with subprocess.Popen(command, env=env, stdout=subprocess.DEVNULL) as app:
        viewer = None
        try:
            with village_audio.capture(env, out, out):
                viewer = Till(out, profile, app, trace)
                try:
                    yield viewer
                except Exception:
                    viewer.save("last")
                    raise
                if app.poll() is not None:
                    raise RuntimeError("Player closed before the final check")
            (out / "village.mp4").rename(out / "play.mp4")
            start = json.loads((out / "starts.json").read_text())["video"]
            with (out / "journey.tsv").open("w") as stream:
                log = csv.writer(stream, delimiter="\t", lineterminator="\n")
                log.writerow(("event", "videoSeconds"))
                for at, name in viewer.events:
                    log.writerow((name, f"{at + viewer.wall - start:.3f}"))
        finally:
            if viewer:
                viewer.connection.close()
            if app.poll() is None:
                app.terminate()
                try:
                    app.wait(timeout=12)
                except subprocess.TimeoutExpired:
                    app.kill()
                    app.wait()
            if viewer and sys.exc_info()[0] is None:
                record = read_both(profile)
                check(record is not None, "Save copies disagree on closing " + tag)
                viewer.log(tag + "-closed", record)


def away(exe, dest):
    dest.mkdir()
    with TemporaryDirectory() as work, village_audio.sound_device(Path(work)) as env:
        profile = Path(work) / "store"
        profile.mkdir()
        env.update(HOME=str(profile), XDG_CONFIG_HOME=str(profile/"config"), XDG_DATA_HOME=str(profile/"data"),
                   XDG_CACHE_HOME=str(profile/"cache"), LIBGL_ALWAYS_SOFTWARE="1")
        rows = []

        def session(tag):
            return launch(exe, tag, dest, profile, env, rows)

        with session("one") as s:
            s.focus(exe)
            s.check("automatic-off", lambda b: not b["automatic"] and b["savedMode"] == 1)
            time.sleep(2.0)
            s.save("off")
        time.sleep(32)

        with session("two") as s:
            s.wait_for_return(exe)
            s.check("off-return", lambda b: b["returnSlip"]["elapsed"] >= 30)
            time.sleep(2.6)
            s.tap("continue", (514, 325), .34, ready=lambda: s.colour(225, 45, MINT))
            s.tap("enable", (743, 344), .34, .7, ready=s.at_shop)
            s.check("cooking", lambda b: b["automatic"] and b["savedMode"] == 2 and
                    b["step"] == 3 and b["cash"] == 25 and b["returnSlip"]["elapsed"] == 0, 35)
            s.save("paid")
            time.sleep(.78)
        # Six 30s steps cover the remaining 6s bake, pickup, display and checkout.
        time.sleep(182)

        with session("three") as s:
            s.wait_for_return(exe)
            s.check("first-receipt", lambda b: b["returnSlip"]["elapsed"] >= 180)
            time.sleep(3.1)
            s.save("receipt")
        closed_at = rows[-1]["savedUtc"]

        with session("four") as s:
            s.wait_for_return(exe)
            s.check("receipt-reopened", lambda b: b["savedUtc"] > closed_at)
            time.sleep(2)
            s.tap("back", (514, 325), .34, ready=s.at_shop)
            s.check("dismissed", lambda b: b["returnSlip"]["elapsed"] == 0)
            s.tap("first-task", MISSION)
            time.sleep(1.7)
            s.tap("serve", (514, 306))
            wait_for(s.at_shop, "live floor")
            for n in range(1, 10):
                s.check(f"sale-{n}", lambda b: b["missionProgress"] == n and b["missionId"] == 0, 108)
                s.save(f"sale-{n}")
            time.sleep(.65)
            s.tap("task-done", MISSION)
            s.check("before-reward", lambda b: b["missionProgress"] == 9)
            time.sleep(2)
            s.tap("claim", (514, 306), .23, .52)
            s.check("reward", lambda b: b["missionId"] == 1)
            time.sleep(2.15)
            s.save("next-card")

        with session("five") as s:
            s.focus_when(exe, s.at_shop)
            s.tap("restored", MISSION)
            s.check("reward-restored", lambda b: b["missionId"] == 1 and b["returnSlip"]["elapsed"] == 0)
            time.sleep(1.75)
            s.tap("same-button", (514, 306))
            wait_for(s.at_shop, "live after card")
            again = s.check("no-double-claim", lambda b: b["missionId"] == 1)
            # The same tap now closes the goal. Wait for the next real sale
            # to write a fresh snapshot instead of accepting a stale read.
            s.check("next-sale", lambda b: b["savedUtc"] > again["savedUtc"] and
                    b["sales"] > again["sales"], 60)
            time.sleep(.6)
            s.save("playing")
        verify_returns(rows)
        digest = verify_receipt_frames([dest / "three/start.png", dest / "three/receipt.png", dest / "four/start.png"])
        evidence = {"receiptSHA256": digest, "events": rows}
        (dest / "reopening.json").write_text(json.dumps(evidence, indent=2) + "\n", encoding="utf-8")
        print("Off and on, receipt restart and reward restart passed", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("player", type=Path, help="Linux player executable")
    parser.add_argument("out", type=Path, help="A new output directory")
    args = parser.parse_args()
    exe = args.player.resolve(strict=True)
    if exe.name != "CheeseCatBakery.x86_64" or not os.access(exe, os.X_OK):
        parser.error("Expected an executable Linux review build")
    child = "from away_journey import away; from pathlib import Path; import sys; " \
            "away(Path(sys.argv[1]), Path(sys.argv[2]))"
    subprocess.run(["xvfb-run", "-a", "-s", "-screen 0 852x393x24", sys.executable,
                    "-u", "-c", child, str(exe), str(args.out.resolve())],
                   cwd=Path(__file__).resolve().parent, check=True)


if __name__ == "__main__":
    main()
