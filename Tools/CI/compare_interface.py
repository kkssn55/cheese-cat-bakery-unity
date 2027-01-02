"""Pair the two complete UI runs, report changed frames and compare with an optional prior run."""
import argparse
import csv
import zipfile
from pathlib import Path

import ui_review


# Report visual changes, even when they are intended. An animated background, a different
# platform, or a change of font rasterizer can alter pixels without changing layout.
METRICS = ("minTouchPt", "gap", "minText", "contrast", "controls", "primaries", "labels")
FIELDS = ("file", "page", "size", "safeLeft", "safeBottom", "safeRight", "safeTop",
          *METRICS, *ui_review.STYLE, "weakest", "sha256", "changes")
TOUCH = ("density", "contacts")


def archive_rows(path, expected=None):
    """Validate an original Actions ZIP in place, reading only the expected members."""
    if expected is None:
        expected = ui_review.capture_list()
    files = {line.partition("\t")[0] for line in expected}
    files.update(("screens.tsv", "complete.txt", "response.tsv"))
    with zipfile.ZipFile(path) as archive:
        # Check before constructing zipfile.Path, which adds implied folders.
        if sorted(archive.namelist()) != sorted(files):
            raise ValueError(f"Unexpected, missing or duplicate member in {path.name}")
        if archive.getinfo("screens.tsv").file_size > 2**21 or archive.getinfo("complete.txt").file_size > 32:
            raise ValueError(f"Oversized screen index in {path.name}")
        root = zipfile.Path(archive)
        ui_review.tap_probes(root / "response.tsv")
        return ui_review.validate(root, expected)


def measurements(root, screen, expected=None):
    rows = archive_rows(root, expected) if root.is_file() else ui_review.validate(root, expected)
    width, height = screen
    for row in rows:
        if (int(row["width"]), int(row["height"])) != screen:
            raise ValueError(f"Expected {width}x{height} for {row['file']}")
        row["size"] = f"{width}x{height}"
    return rows


def compare(reference, phone, prior=None):
    if len(reference) != len(phone) or not reference:
        raise ValueError("Two complete runs are required")
    result = []
    previous = {}
    for old in prior or []:
        key = old["file"], old["size"]
        if key in previous:
            raise ValueError(f"Duplicate baseline row {key}")
        previous[key] = old

    # Layout can differ across devices. A baseline from the same device must
    # expose a moved or disabled key even when its size, neighbours and PNG did
    # not change. Old comparison sheets have no per-button measurements.
    track = "contacts" in reference[0]
    printed = "skins" in reference[0]
    for left, right in zip(reference, phone):
        name = left["file"]
        for key in ("file", "page", "controls", "primaries", "panels", "dialogues", "cards", "selected", "close"):
            if left[key] != right[key]:
                raise ValueError(f"Different {key} across devices on {name}")
        # The same number of controls can mask a missing button, blocked
        # slider or enabled purchase on just one device.
        def receivers(row):
            if "contacts" not in row:
                return None
            return {name: state for name, (state, *_) in ui_review.contact_map(row).items()}

        if ("contacts" in left) != track or receivers(left) != receivers(right):
            raise ValueError(f"Different touch receivers on {name}")
        if (any(("skins" in row) != printed for row in (left, right))
                or printed and ui_review.skin_map(left) != ui_review.skin_map(right)):
            raise ValueError(f"Different control prints on {name}")
        if left["size"] == right["size"]:
            raise ValueError("Expected two different resolutions")
        for row in left, right:
            changes = []
            values = {k: row[k] for k in FIELDS[:-1]}
            if track:
                values["density"] = row["density"]
                values["contacts"] = "|".join(sorted(row["contacts"].split("|")))
            if printed:
                values["skins"] = "|".join(sorted(row["skins"].split("|")))
            old = previous.pop((name, row["size"]), None)
            if old:
                if "skins" in old and not printed:
                    raise ValueError(f"Missing control prints on {name}")
                if "contacts" in old and not track:
                    raise ValueError(f"Missing touch measurements on {name}")
                changes.extend(k for k, v in values.items() if k in old and old[k] != v)
            elif prior is not None:
                changes.append("added")
            # Count label changes for review. Compact layouts reuse a heading
            # for transient notices where the taller screen has a separate row.
            for key in ("labels", "art", "surfaces"):
                if left[key] != right[key]:
                    changes.append("responsive-" + key)
            result.append({**values, "changes": ",".join(changes)})
    if previous:
        raise ValueError(f"Prior screen missing from this run: {next(iter(previous))}")
    return result


def save(rows, target):
    fields = FIELDS + TOUCH if rows and "contacts" in rows[0] else FIELDS
    if rows and "skins" in rows[0]:
        fields += ("skins",)
    with target.open("w", newline="", encoding="utf-8") as table:
        writer = csv.DictWriter(table, fieldnames=fields, delimiter="\t", lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def baseline_for_devices(rows, sizes):
    """Select a pair from the multi-device review without hiding a missing device."""
    if not rows or any(not row.get("size") for row in rows):
        raise ValueError("Incomplete comparison baseline")
    present = {row["size"] for row in rows}
    if not set(sizes).issubset(present):
        raise ValueError("Baseline does not cover both requested resolutions")
    return [row for row in rows if row["size"] in sizes]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reference", type=Path, help="reference-interface ZIP or extracted folder")
    parser.add_argument("phone", type=Path, help="ios-interface ZIP or extracted folder")
    parser.add_argument("output", type=Path)
    parser.add_argument("--baseline", type=Path, help="Previous TSV, never overwritten")
    parser.add_argument("--phone-size", default="2622x1206", help="iPhone landscape pixels")
    args = parser.parse_args()
    for path in (args.reference, args.phone, args.baseline):
        if path is None:
            continue
        if (args.output.resolve().is_relative_to(path.resolve()) or
                (args.output.exists() and path.exists() and args.output.samefile(path))):
            parser.error("Keep comparison separate from original captures and baseline")
    prior = None
    if args.baseline:
        with args.baseline.open(newline="", encoding="utf-8-sig") as table:
            prior = baseline_for_devices(list(csv.DictReader(table, delimiter="\t")),
                                         ("1920x1080", args.phone_size))
    sides = (measurements(args.reference, (1920, 1080)),
             measurements(args.phone, tuple(map(int, args.phone_size.split("x")))))
    rows = compare(*sides, prior)
    save(rows, args.output)
    for side in sides:
        print(side[0]["size"], len(side), "states", sum(int(s["controls"]) for s in side), "targets",
              *(f"{k}={min(float(s[k]) for s in side if s[k] != '-'):.3f}" for k in METRICS[:4]))
    for key in ("labels", "art", "surfaces"):
        print("Responsive", key, sum("responsive-" + key in r["changes"] for r in rows) // 2)
    if prior is not None:
        print("Frames to compare with the previous run",
              sum(any(k and not k.startswith("responsive-") for k in r["changes"].split(",")) for r in rows))
        if "contacts" in prior[0]:
            print("Changed touch maps", sum("contacts" in r["changes"].split(",") for r in rows))
        else:
            print("Legacy baseline has no per-button coordinates")


if __name__ == "__main__":
    main()
