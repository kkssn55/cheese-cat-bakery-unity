"""Lay out the two uncut game captures side by side. No Unity install required.

Run after compare_interface.py. The reference and iPhone inputs are original
Actions ZIPs. Requires ImageMagick 7 with FreeType and WebP support.
"""
import argparse
import csv
import hashlib
import re
import shutil
import subprocess
import tempfile
import zipfile
from collections import Counter
from pathlib import Path

import ui_review


ROOT = Path(__file__).resolve().parents[2]
REPORT = ROOT / "docs/renders/interface"
FONT = ROOT / "Assets/Fonts/BakeryPaper-Regular.ttf"
SIZES = ("1920x1080", "2622x1206")
WIDTH = 720
PAPER, EDGE, INK, SECONDARY = "#FFF9EF", "#FFF1D6", "#4A3428", "#7A5C48"


def read_table(path):
    with path.open(encoding="utf-8-sig", newline="") as source:
        return list(csv.DictReader(source, delimiter="\t"))


def live_titles(archive, orders, menu):
    """Keep reference numbers intact and splice in each new sequence by file."""
    files = [row["파일"] for row in archive]
    at = files.index("interface/ui-trade-mill.png") + 1
    counter = files.index("interface/ui-trade-refill-till.png") + 1
    merged = archive[:at] + orders + archive[at:counter] + menu + archive[counter:]
    if [row["파일"] for row in merged] != [s.split("\t")[0] for s in ui_review.capture_list()]:
        raise ValueError("Captions do not match the live UI capture order")
    return [dict(row, 번호=str(n)) for n, row in enumerate(merged, 1)]


def paired(metrics, checklist, states):
    """Use stable screen numbers and names. Do not pair by ZIP order or by count."""
    frames = {}
    for row in metrics:
        key = row["file"], row["size"]
        if row["size"] in SIZES:
            if key in frames:
                raise ValueError(f"Duplicate measurement {key}")
            frames[key] = row
    result = []
    for number, (state, title) in enumerate(zip(states, checklist, strict=True), 1):
        file, page = state.split("\t")
        if title["번호"] != str(number) or file != title["파일"]:
            raise ValueError(f"Review order changed on {state}")
        # Screen titles are plain text, never ImageMagick property lookups.
        if not re.fullmatch(r"[가-힣A-Za-z0-9 %,·]{1,22}", title["화면"]) or not title["화면"].strip():
            raise ValueError(f"Check the caption on {file}")
        sides = []
        for size in SIZES:
            side = frames.pop((file, size), None)
            if not side or side["page"] != page:
                raise ValueError(f"Missing or mismatched {size} on {file}")
            for key in ("minTouchPt", "minText", "contrast"):
                if not re.fullmatch(r"[0-9]{1,4}(?:\.[0-9]{1,5})?", side[key]):
                    raise ValueError(f"Invalid {key} on {file}")
            sides.append(side)
        result.append((number, title["화면"], sides))
    if frames or not result:
        raise ValueError("Unexpected or empty measurements")
    return result


def checked_frame(archive, row, dest):
    path = row["file"]
    with archive.open(path) as member, dest.open("wb") as fp:
        shutil.copyfileobj(member, fp)
    # Every single caption references the pixels of this exact original.
    with dest.open("rb") as fp:
        sha = hashlib.sha256()
        for part in iter(lambda: fp.read(1024 ** 2), b""):
            sha.update(part)
    if sha.hexdigest() != row["sha256"]:
        raise ValueError(f"Frame does not belong to this review: {path} {row['size']}")


def type_line(t, left, top, size, color=INK):
    # left and top include a margin around the two complete frames.
    return ["-fill", color, "-pointsize", str(size), "-annotate", f"+{left}+{top}", t.replace("%", "%%")]


def make_sheet(folder, target, sources, entries):
    start, end = entries[0][0], entries[-1][0]
    name = f"{start:03}-{end:03}.webp"
    command = ["magick", "-limit", "thread", "1", "-font", str(FONT)]
    for index, title, pair in entries:
        command += ["(", "-size", f"{2 * WIDTH + 60}x520", "xc:" + PAPER, "+size", "-gravity", "NorthWest"]
        command += type_line(f"{index:03}    {title}", 20, 10, 26)
        command += type_line("1920 × 1080    Linux", 541, 12, 22, SECONDARY)
        command += type_line("2622 × 1206    iPhone 17 시뮬레이터", 760, 12, 22, SECONDARY)
        for j, (src, row) in enumerate(zip(sources, pair, strict=True)):
            path = folder / f"{index}-{j}.png"
            checked_frame(src, row, path)
            x = 20 + j * (WIDTH + 20)
            px, py = map(int, row["size"].split("x"))
            height = round(WIDTH * py / px)
            y = 55 + (405 - height) // 2
            command += ["(", str(path), "-resize", f"{WIDTH}x", ")", "-geometry", f"+{x}+{y}", "-composite"]
            touch, text, ratio = (f"{float(row[k]):g}" for k in ("minTouchPt", "minText", "contrast"))
            command += type_line(f"최소 터치 {touch}pt        글자 {text}        대비 {ratio} 대 1", x, 473, 23)
        command += ["-background", EDGE, "-splice", "0x3", ")"]
    command += ["-append", "-strip", "-quality", "87", "-define", "webp:use-sharp-yuv=true", str(target / name)]
    subprocess.run(command, check=True, timeout=150)
    return name


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reference", type=Path)
    parser.add_argument("phone", type=Path)
    parser.add_argument("metrics", type=Path, help="TSV from compare_interface or the full three-device table")
    parser.add_argument("output", type=Path, help="A new folder, separate from the review inputs")
    args = parser.parse_args()
    names = live_titles(read_table(REPORT / "comparison.tsv"),
                        read_table(REPORT / "handheld/alternatives/captions.tsv"),
                        read_table(REPORT / "handheld/menu-pricing/captions.tsv"))
    items = paired(read_table(args.metrics), names, ui_review.capture_list())
    with zipfile.ZipFile(args.reference) as ref, zipfile.ZipFile(args.phone) as phone:
        for archive in (ref, phone):
            count = Counter(archive.namelist())
            for _, _, pair in items:
                if count[pair[0]["file"]] != 1:
                    raise ValueError("Missing or duplicated frame " + pair[0]["file"])
        args.output.mkdir()
        for start in range(0, len(items), 7):
            with tempfile.TemporaryDirectory() as work:
                print(make_sheet(Path(work), args.output, (ref, phone), items[start:start+7]), flush=True)


if __name__ == "__main__":
    main()
