"""Verify whole player frames and per-screen UI measurements without image libraries."""
import argparse
import csv
import hashlib
import math
import re
import shutil
import statistics
import struct
import zipfile
import zlib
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


def capture_size(path):
    if isinstance(path, zipfile.Path):
        return path.root.getinfo(path.at).file_size
    return path.stat().st_size


def check_png(path, size):
    """Check each unmodified Unity RGB/RGBA capture, including the pixel data between the two markers."""
    def bad():
        raise ValueError(f"Not a complete PNG {path.name}")

    if capture_size(path) > 64 * 1024 * 1024:
        bad()
    data = memoryview(path.read_bytes())
    if data[:8] != b"\x89PNG\r\n\x1a\n" or data[8:16] != b"\0\0\0\rIHDR":
        bad()
    pos = 8
    remaining = 0
    decoder = zlib.decompressobj()
    while pos + 12 <= len(data):
        length, tag = struct.unpack_from(">I4s", data, pos)
        end = pos + 8 + length
        if end + 4 > len(data) or zlib.crc32(data[pos+4:end]) != struct.unpack_from(">I", data, end)[0]:
            bad()
        if tag == b"IHDR":
            if pos != 8 or length != 13:
                bad()
            width, height, bits, colour, encoding, filters, interlace = struct.unpack_from(">IIBBBBB", data, pos+8)
            if (width, height) != size or not 0 < height < width <= 8192:
                raise ValueError(f"Unexpected resolution on {path.name}, got {width}x{height}")
            if (bits, encoding, filters, interlace) != (8, 0, 0, 0) or colour not in (2, 6):
                bad()
            remaining = (1 + width * (3 if colour == 2 else 4)) * height
        elif tag == b"IDAT":
            try:
                remaining -= len(decoder.decompress(data[pos+8:end], remaining+1))
            except zlib.error as exc:
                raise ValueError(f"Bad pixel data in {path.name}") from exc
            if remaining < 0 or decoder.unused_data:
                bad()
        elif tag == b"IEND":
            if length or end + 4 != len(data) or not decoder.eof or remaining:
                bad()
            return hashlib.sha256(data).hexdigest()
        pos = end + 4
    bad()


def contact_map(row):
    """Read Unity's nine hit tests per control, in bottom-left screen coordinates."""
    actual = {}
    for record in (row.get("contacts") or "").split("|"):
        fields = record.split(":")
        if len(fields) != 7:
            raise ValueError(f"Invalid touch record on {row['file']}")
        name, state, count, *rect = fields
        passive = (name == "Calendar" and row["page"] == "Floor"
                   and row["file"].startswith("bakery/"))
        valid = (state == "pass" and count == "0") if passive else (state in ("on", "off") and count == "9")
        if (not re.fullmatch(r"[A-Za-z][A-Za-z0-9 -]{0,47}", name) or name in actual
                or not valid
                or any(not re.fullmatch(r"[0-9]{1,4}\.[0-9]{3}", q) for q in rect)):
            raise ValueError(f"Invalid touch result on {row['file']}")
        actual[name] = (state, *map(float, rect))
    if len(actual) != int(row["controls"]):
        raise ValueError(f"Touch count on {row['file']}")

    scale = math.sqrt(int(row["width"]) * int(row["height"]) / (1920 * 1080))
    density = float(row["density"])
    narrowest = spacing = math.inf
    rectangles = []
    for name, (_, x, y, w, h) in actual.items():
        # Rects, scale and DPI are rounded to 3 decimals when exported.
        if (min(w, h) + .031 < 56 * density
                or min(x - float(row["safeLeft"]), y - float(row["safeBottom"]),
                       int(row["width"]) - float(row["safeRight"]) - x - w,
                       int(row["height"]) - float(row["safeTop"]) - y - h) + .01 < 48 * scale):
            raise ValueError(f"Unsafe touch area on {row['file']} ({name})")
        narrowest = min(narrowest, w, h)
        for u, v, right, top in rectangles:
            spacing = min(spacing, max(x - right, u - x - w, y - top, v - y - h))
        rectangles.append((x, y, x + w, y + h))
    minimum = float(row["minTouchPt"])
    if abs(narrowest - minimum * density) > .002 + .00051 * (density + minimum):
        raise ValueError(f"Touch minimum differs on {row['file']}")
    if len(actual) > 1 and (spacing + .003 < 16 * scale
                            or abs(spacing - float(row["gap"]) * scale) > .003 + .00051 * scale):
        raise ValueError(f"Touch gap differs on {row['file']}")
    return actual


PIGMENTS = frozenset(("Cream50", "Cream100", "Cream200", "Cheese400", "Cheese500", "Cheese600",
                      "Cocoa900", "Cocoa600", "Cocoa300", "Berry500", "Mint500", "Sky400", "Danger500"))
ROLES = frozenset(("Primary", "Secondary", "Icon", "Card", "Tab", "Chip", "Gauge"))


def skin_map(row):
    """Compare print semantics by static control name, independent of wrapping and screen position."""
    result = {}
    for record in (row.get("skins") or "").split("|"):
        parts = record.split(":")
        if len(parts) != 5:
            raise ValueError(f"Invalid control print on {row['file']}")
        key, role, selected, fill, edge = parts
        if (key in result or role not in ROLES or selected not in ("0", "1")
                or fill not in PIGMENTS or edge not in PIGMENTS):
            raise ValueError(f"Invalid control print on {row['file']}")
        result[key] = (role, selected, fill, edge)
    expected = {record.partition(":")[0] for record in (row.get("contacts") or "").split("|")}
    if row["page"] == "Floor":
        # These two readouts are intentionally not hit targets.
        labels = {"Task", "Baking"} & result.keys()
        if (len(labels) != 1 or result.get("Balance", ())[:2] != ("Chip", "0")
                or result[next(iter(labels))][:2] != ("Card", "0")):
            raise ValueError(f"Wrong wallet or work card on {row['file']}")
        expected.update({"Balance", *labels})
    elif row["page"] in ("Compare", "Till", "Fair") or (
            row["page"] == "Alternative" and "Compare loaf" in expected):
        # The chosen recipe is a read-only card. Only its neighbour
        # can switch the selection. The footer starts the actual job.
        if row["page"] == "Alternative" and (
                result.get("Compare loaf") != ("Card", "0", "Cream100", "Cocoa300")
                or not any(v.startswith("Compare loaf:on:") for v in row["contacts"].split("|"))):
            raise ValueError(f"Wrong alternative choice on {row['file']}")
        if ("Current offer" in expected
                or result.get("Current offer") != ("Card", "1", "Cream100", "Cream100")):
            raise ValueError(f"Wrong active comparison on {row['file']}")
        expected.add("Current offer")
    if expected != result.keys():
        raise ValueError(f"Control print coverage on {row['file']}")
    if (sum(v[:2] == ("Card", "1") for v in result.values()) != int(row["selected"])
            or sum(v[0] == "Primary" for v in result.values()) != int(row["primaries"])):
        raise ValueError(f"Control print counts on {row['file']}")
    return result


def check_screen(row, root):
    name = row["file"]
    if not re.fullmatch(r"(?:[a-z]+/)?[A-Za-z0-9-]+\.png", name):
        raise ValueError(f"Unexpected capture name {name}")
    source = root / name
    if not source.is_file() or (isinstance(source, Path) and (
            source.is_symlink() or not source.resolve().is_relative_to(root.resolve()))):
        raise ValueError(f"Missing or invalid frame {name}")
    width, height = int(row["width"]), int(row["height"])
    row["sha256"] = check_png(source, (width, height))
    for axis, limit in ((("Left", "Right"), width), (("Top", "Bottom"), height)):
        edges = [float(row["safe" + name]) for name in axis]
        if not all(math.isfinite(e) and e >= 0 for e in edges) or sum(edges) >= limit:
            raise ValueError(f"Invalid safe area on {name}")
    # TextContrast records the pixel under the weakest glyph, measured from
    # the lower left. Keep it usable in a side-by-side review, even for "0".
    point = re.fullmatch(r"([^\t\r\n]+) at ([0-9]{1,4}),([0-9]{1,4})", row.get("weakest") or "")
    if not point or not point[1].strip():
        raise ValueError(f"Missing contrast location on {name}")
    x, y = int(point[2]) + .5, int(point[3]) + .5
    if not (float(row["safeLeft"]) <= x < width - float(row["safeRight"])
            and float(row["safeBottom"]) <= y < height - float(row["safeTop"])):
        raise ValueError(f"Contrast location outside safe area on {name}")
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
    if int(row["controls"]) == 1 and row["gap"] != "-":
        raise ValueError(f"Unexpected gap on single control {name}")
    if int(row["controls"]) > 1 and not 16 <= float(row["gap"]) < width / float(row["scale"]):
        raise ValueError(f"Control gap on {name} was {row['gap']}")
    if not math.isclose(float(row["scale"]), math.sqrt(width * height / (1920 * 1080)), abs_tol=.00051):
        raise ValueError(f"Unexpected canvas scale on {name}")
    # Earlier galleries remain readable. New captures require both maps in collect().
    if "contacts" in row:
        contact_map(row)
    if "skins" in row:
        skin_map(row)
    return width, height


def capture_list():
    return Path(__file__).with_name("ui_states.tsv").read_text(encoding="utf-8").splitlines()


def validate(source, expected=None):
    if expected is None:
        expected = capture_list()
    with (source / "screens.tsv").open(encoding="utf-8-sig", newline="") as table:
        rows = list(csv.DictReader(table, delimiter="\t"))
    count = int((source / "complete.txt").read_text(encoding="utf-8-sig"))
    if len(rows) != count or len({r["file"] for r in rows}) != count:
        raise ValueError("Incomplete or repeated UI states")
    if [r["file"] + "\t" + r["page"] for r in rows] != expected or not rows:
        raise ValueError("UI coverage changed. Review every added or missing state before updating ui_states.tsv.")
    sizes = {check_screen(r, source) for r in rows}
    if len(sizes) != 1:
        raise ValueError(f"Multiple resolutions in one review {sizes}")
    for key in ("safeLeft", "safeBottom", "safeRight", "safeTop", "density"):
        if len({float(r[key]) for r in rows}) > 1:
            raise ValueError(f"Device changed during UI review ({key})")
    return rows


MENU_PROBES = ("Options", "Close page")
ORDER_PROBES = MENU_PROBES + ("Recipes", "Batch", "Recipe Croissant", "Quantity 1")
PRESS_COUNT = 12


def tap_probes(path, *, current=False):
    """Export only named controls and bounded, finite timing and pixel counts."""
    if not path.is_file() or (isinstance(path, Path) and path.is_symlink()) or capture_size(path) > 8192:
        raise ValueError("Missing or invalid tap probes")
    fields = ["button", "callbackMs", "readbackMs", "changed", "pixels"]
    with path.open(encoding="utf-8-sig", newline="") as table:
        data = list(csv.reader(table, delimiter="\t"))
    # Historical builds have five columns. New probes also mark the
    # instant before ReadPixels. Do not infer this time from the total.
    legacy = not current and len(data) == 1 + PRESS_COUNT * len(MENU_PROBES)
    keys = MENU_PROBES if legacy else ORDER_PROBES
    if (len(data) != 1 + PRESS_COUNT * len(keys)
            or data[0] != fields + ["endOfFrameMs"] and not (legacy and data[0] == fields)):
        raise ValueError("Incomplete tap samples")
    split = len(data[0]) == 6
    for i, r in enumerate(data[1:]):
        if (len(r) != len(data[0]) or r[0] != keys[i // PRESS_COUNT]
                or not all(re.fullmatch(r"[0-9]{1,6}\.\d{4}", d, re.ASCII) for d in r[1:3] + r[5:])
                or not all(re.fullmatch(r"[0-9]{1,7}", d) for d in r[3:5])
                or not 0 <= float(r[1]) <= float(r[2]) or float(r[2]) <= 0
                or split and not float(r[1]) <= float(r[5]) <= float(r[2])
                or not 1 <= int(r[3]) <= int(r[4]) <= 1000000 or int(r[3])*10 < int(r[4])):
            raise ValueError(f"Invalid tap sample {i+1}")
    return data[1:]


def check_tray(row):
    """Keep historical captures readable. Enforce the current tray on new exports."""
    if row["page"] not in ("Floor", "Prepare"):
        return
    hits, skins = contact_map(row), skin_map(row)
    if row["page"] == "Prepare":
        names = ("Recipe mode", "Batch", "Close page")
        if any(skins.get(k, ())[:2] != ("Secondary", "0") for k in names[:-1]):
            raise ValueError(f"Missing quantity shortcut on {row['file']}")
    else:
        names = ("Recipes", "Bin Flour", "Bin Milk", "Bin Egg", "Shop door")
        # Controls higher on screen (including a guest order) cannot
        # masquerade as a fifth target. Check the bottom row itself.
        if ("Batch" in hits or skins.get("Recipes", ())[:2] != ("Secondary", "0")
                or any(skins.get(k, ("",))[0] != "Secondary" for k in names[1:4])
                or skins.get("Shop door", ())[:2] != ("Primary", "0")):
            raise ValueError(f"Split tray on {row['file']}")
        floor = min(v[2] for v in hits.values())
        if {k for k, v in hits.items() if abs(v[2] - floor) <= .01} != set(names):
            raise ValueError(f"Unexpected bottom controls on {row['file']}")
    if any(k not in hits or hits[k][0] != "on" for k in names):
        raise ValueError(f"Missing or disabled tray control on {row['file']}")
    for left, right in zip(names, names[1:]):
        a, b = hits[left], hits[right]
        if a[1] + a[3] > b[1] or abs(a[2] - b[2]) > .01 or abs(a[4] - b[4]) > .01:
            raise ValueError(f"Misaligned tray controls on {row['file']}")


def collect(source, target, expected=None):
    """Export only validated full frames. Never include user data or cropped test assets."""
    rows = validate(source, expected)
    if "contacts" not in rows[0]:
        raise ValueError("Missing touch map in the new gallery")
    if "skins" not in rows[0]:
        raise ValueError("Missing control print map in the new gallery")
    for row in rows:
        check_tray(row)
    samples = tap_probes(source / "response.tsv", current=True)
    touches = [record.split(":")[1] for row in rows for record in row["contacts"].split("|")]
    print("Unity touch map", *(f"{kind}={touches.count(kind)}" for kind in ("on", "off", "pass")),
          f"probes={9*len(touches)}")
    for name in ORDER_PROBES:
        events = [r for r in samples if r[0] == name]
        times = [float(r[2]) for r in events]
        median = statistics.median(times)
        print(f"Button {name} pointer to pixel readback ms median={median:.2f} "
              f"peak={max(times):.2f} under100={sum(v < 100 for v in times)}/{len(times)}")
        if len(events[0]) == 6:
            frame = [float(r[5]) for r in events]
            stall = [float(r[2])-float(r[5]) for r in events]
            print(f"Button {name} pointer to end of frame ms median={statistics.median(frame):.2f} "
                  f"peak={max(frame):.2f} under100={sum(v < 100 for v in frame)}/{len(frame)} "
                  f"ReadPixels ms median={statistics.median(stall):.2f} peak={max(stall):.2f}")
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
