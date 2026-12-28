"""Verify whole player frames and per-screen UI measurements without image libraries."""
import argparse
import csv
import math
import re
import shutil
import struct
from pathlib import Path


def check_bubble_crop(size, screen):
    """Check the 1x player smoke crop independently of WorkshopBubbleCheck."""
    width, height = screen
    scale = math.sqrt(width * height / (1920 * 1080))
    # ShiftHud uses a 339 x 94 ticket. ShopHud.Fit enlarges its contents on
    # small screens. The crop includes 4 px of the shop on all four sides.
    unit = max(scale, height / 1080, .60, math.ceil(56 / scale) * scale / 104)
    for pixels, length in zip(size, (339, 94)):
        # Independent floor(min) and ceil(max) can add one extra pixel.
        minimum = math.ceil(length * unit) + 8
        if pixels not in (minimum, minimum + 1):
            raise ValueError(f"Unexpected order bubble crop {size} on {screen}")


STYLE = ("panels", "dialogues", "cards", "selected", "surfaces", "art", "close")


def check_screen(row, root):
    name = row["file"]
    if not re.fullmatch(r"(?:[a-z]+/)?[A-Za-z0-9-]+\.png", name):
        raise ValueError(f"Unexpected capture name {name}")
    source = root / name
    if not source.is_file() or source.is_symlink() or not source.resolve().is_relative_to(root.resolve()):
        raise ValueError(f"Missing or invalid frame {name}")
    with source.open("rb") as picture:
        signature, length, kind, width, height = struct.unpack(">8sI4sII", picture.read(24))
        picture.seek(-12, 2)
        end = picture.read(12)
    if (signature != b"\x89PNG\r\n\x1a\n" or kind != b"IHDR" or length != 13
            or end != b"\x00\x00\x00\x00IEND\xaeB\x60\x82"):
        raise ValueError(f"Not a complete PNG {name}")
    if (width, height) != (int(row["width"]), int(row["height"])) or width <= height:
        raise ValueError(f"Unexpected resolution on {name}, got {width}x{height}")
    for key, low, high in (
        ("controls", 1, 200), ("labels", 1, 500), ("primaries", 0, 1),
        ("minTouchPt", 56, 2000), ("minText", 18, 120), ("contrast", 4.5, 21),
        ("density", 1, 10), ("scale", .1, 10)
    ):
        if not low <= float(row[key]) <= high:
            raise ValueError(f"{key} on {name} was {row[key]}")
    for key in ("controls", "labels", "primaries", *STYLE):
        if not re.fullmatch(r"[0-9]{1,4}", str(row.get(key, ""))):
            raise ValueError(f"Missing or invalid {key} on {name}")
    panels, dialogues, cards, selected, surfaces, art, close = (int(row[key]) for key in STYLE)
    if (not 0 < surfaces <= 500 or panels + dialogues + cards > surfaces or selected > cards
            or close > 1 or art < close + selected or panels + dialogues > 2):
        raise ValueError(f"Inconsistent paper counts on {name}")
    if int(row["controls"]) > 1 and not 16 <= float(row["gap"]) < width / float(row["scale"]):
        raise ValueError(f"Control gap on {name} was {row['gap']}")
    if not math.isclose(float(row["scale"]), math.sqrt(width * height / (1920 * 1080)), abs_tol=.00051):
        raise ValueError(f"Unexpected canvas scale on {name}")
    return width, height


def validate(source, expected=None):
    with (source / "screens.tsv").open(encoding="utf-8-sig", newline="") as table:
        rows = list(csv.DictReader(table, delimiter="\t"))
    count = int((source / "complete.txt").read_text(encoding="utf-8-sig"))
    if len(rows) != count or len({r["file"] for r in rows}) != count:
        raise ValueError("Incomplete or repeated UI states")
    if expected is None:
        expected = Path(__file__).with_name("ui_states.tsv").read_text(encoding="utf-8").splitlines()
    if [r["file"] + "\t" + r["page"] for r in rows] != expected or not rows:
        raise ValueError("UI coverage changed. Review every added or missing state before updating ui_states.tsv.")
    sizes = {check_screen(r, source) for r in rows}
    if len(sizes) != 1:
        raise ValueError(f"Multiple resolutions in one review {sizes}")
    return rows


def tap_probes(path):
    """Export only named controls and bounded, finite timing and pixel counts."""
    if path.is_symlink() or not path.is_file() or path.stat().st_size > 4096:
        raise ValueError("Missing or invalid tap probes")
    fields = ["button", "callbackMs", "readbackMs", "changed", "pixels"]
    with path.open(encoding="utf-8-sig", newline="") as table:
        data = list(csv.reader(table, delimiter="\t"))
    if not data or data[0] != fields or len(data) != 25:
        raise ValueError("Incomplete tap samples")
    for i, r in enumerate(data[1:]):
        if (len(r) != len(fields) or r[0] != ("Options" if i < 12 else "Close page")
                or not all(re.fullmatch(r"[0-9]{1,6}\.\d{4}", d, re.ASCII) for d in r[1:3])
                or not all(re.fullmatch(r"[0-9]{1,7}", d) for d in r[3:])
                or not 0 <= float(r[1]) <= float(r[2]) or float(r[2]) <= 0
                or not 1 <= int(r[3]) <= int(r[4]) <= 1000000 or int(r[3])*10 < int(r[4])):
            raise ValueError(f"Invalid tap sample {i+1}")
    return data[1:]


def collect(source, target, expected=None):
    """Export only validated full frames. Never include user data or cropped test assets."""
    rows = validate(source, expected)
    samples = tap_probes(source / "response.tsv")
    for name in ("Options", "Close page"):
        times = sorted(float(r[2]) for r in samples if r[0] == name)
        median = (times[5]+times[6])/2
        print(f"Button {name} pointer to pixel readback ms median={median:.2f} "
              f"peak={max(times):.2f} under100={sum(v < 100 for v in times)}/{len(times)}")
    target.mkdir(parents=True)
    shutil.copyfile(source / "response.tsv", target / "response.tsv")
    for path in ["screens.tsv", "complete.txt", *(row["file"] for row in rows)]:
        (target / path).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source / path, target / path)
    print(f"UI {rows[0]['width']}x{rows[0]['height']} states={len(rows)}",
          *(f"{key}={min(float(r[key]) for r in rows):.3f}" for key in ("minTouchPt", "minText", "contrast")))
    return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("target", type=Path)
    args = parser.parse_args()
    collect(args.source, args.target)
