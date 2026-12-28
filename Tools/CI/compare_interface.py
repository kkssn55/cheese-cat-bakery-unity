"""Pair the two complete UI runs, report changed frames and compare with an optional prior run."""
import argparse
import csv
import hashlib
import math
from pathlib import Path

import ui_review


# Report visual changes, even when they are intended. An animated background, a different
# platform, or a change of font rasterizer can alter pixels without changing layout.
METRICS = ("minTouchPt", "gap", "minText", "contrast", "controls", "primaries", "labels")
FIELDS = ("file", "page", "size", "safeLeft", "safeBottom", "safeRight", "safeTop",
          *METRICS, *ui_review.STYLE, "weakest", "sha256", "changes")


def measurements(root, screen, expected=None):
    rows = ui_review.validate(root, expected)
    width, height = screen
    for row in rows:
        if (int(row["width"]), int(row["height"])) != screen:
            raise ValueError(f"Expected {width}x{height} for {row['file']}")
        for axis, limit in ((("Left", "Right"), width), (("Top", "Bottom"), height)):
            edges = [float(row["safe" + name]) for name in axis]
            if not all(math.isfinite(e) and e >= 0 for e in edges) or sum(edges) >= limit:
                raise ValueError(f"Invalid safe area on {row['file']}")
        row["size"] = f"{width}x{height}"
        row["sha256"] = hashlib.sha256((root / row["file"]).read_bytes()).hexdigest()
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

    for left, right in zip(reference, phone):
        name = left["file"]
        for key in ("file", "page", "controls", "primaries", "panels", "dialogues", "cards", "selected", "close"):
            if left[key] != right[key]:
                raise ValueError(f"Different {key} across devices on {name}")
        if left["size"] == right["size"]:
            raise ValueError("Expected two different resolutions")
        for row in left, right:
            changes = []
            old = previous.pop((name, row["size"]), None)
            if old:
                changes.extend(k for k in FIELDS if k != "changes" and k in old and old[k] != row[k])
            elif prior is not None:
                changes.append("added")
            # Count label changes for review. Compact layouts reuse a heading
            # for transient notices where the taller screen has a separate row.
            if left["labels"] != right["labels"]:
                changes.append("responsive-labels")
            result.append({**{k: row[k] for k in FIELDS[:-1]}, "changes": ",".join(changes)})
    if previous:
        raise ValueError(f"Prior screen missing from this run: {next(iter(previous))}")
    return result


def save(rows, target):
    with target.open("w", newline="", encoding="utf-8") as table:
        writer = csv.DictWriter(table, fieldnames=FIELDS, delimiter="\t", lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reference", type=Path, help="Extracted reference-interface artifact")
    parser.add_argument("phone", type=Path, help="Extracted ios-interface artifact")
    parser.add_argument("output", type=Path)
    parser.add_argument("--baseline", type=Path, help="Previous TSV, never overwritten")
    parser.add_argument("--phone-size", default="2622x1206", help="iPhone landscape pixels")
    args = parser.parse_args()
    prior = None
    if args.baseline:
        if args.output.resolve() == args.baseline.resolve():
            parser.error("Keep the baseline and the new run separate")
        with args.baseline.open(newline="", encoding="utf-8-sig") as table:
            prior = list(csv.DictReader(table, delimiter="\t"))
    sides = (measurements(args.reference, (1920, 1080)),
             measurements(args.phone, tuple(map(int, args.phone_size.split("x")))))
    rows = compare(*sides, prior)
    save(rows, args.output)
    for side in sides:
        print(side[0]["size"], len(side), "states", sum(int(s["controls"]) for s in side), "targets",
              *(f"{k}={min(float(s[k]) for s in side if s[k] != '-'):.3f}" for k in METRICS[:4]))
    print("Responsive label counts", sum("responsive-labels" in r["changes"] for r in rows) // 2)
    if prior is not None:
        print("Frames to compare with the previous run",
              sum(r["changes"] not in ("", "responsive-labels") for r in rows))


if __name__ == "__main__":
    main()
