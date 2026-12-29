"""Verify the archived UI measurements separately from Unity's runtime checks.

The Linux instrumented player logs one background sample per label at the
weakest pixel inside its final glyph quads. The sample may include scenery,
paper grain or an overlay. Only the authored inks must match the palette.
"""
import csv
import hashlib
import itertools
import json
import math
import re
import unittest
from collections import Counter, defaultdict
from functools import lru_cache
from pathlib import Path

import compare_interface
import shop_trace
import ui_review
import ui_sheets


ROOT = Path(__file__).resolve().parents[2]
REPORT = ROOT / "docs" / "renders" / "interface"
NATIVE = ("1920x1080", "2622x1206")
PRESSED = ("640x360", "852x393") + NATIVE
PALETTE = ("FFF9EF", "FFF1D6", "FFE3B3", "FFC93C", "FFB340", "E8930C", "4A3428",
           "7A5C48", "C9A689", "E56B8C", "6FBF9A", "7EC3E8", "D9534F")


def records(name):
    with (REPORT / name).open(encoding="utf-8-sig", newline="") as f:
        yield from csv.DictReader(f, delimiter="\t")


@lru_cache(maxsize=2048)
def luminance(rgb):
    if not re.fullmatch(r"#[0-9A-F]{6}", rgb):
        raise ValueError(f"Bad pixel {rgb!r}")
    result = 0.
    for i, weight in zip((1, 3, 5), (.2126, .7152, .0722)):
        channel = int(rgb[i:i+2], 16) / 255.
        linear = channel / 12.92 if channel <= .04045 else ((channel + .055) / 1.055) ** 2.4
        result += linear * weight
    return result


def contrast(ink, background, opacity):
    paper = luminance(background)
    foreground = luminance(ink) * opacity + paper * (1 - opacity)
    return (max(foreground, paper) + .05) / (min(foreground, paper) + .05)


class InterfaceEvidenceTests(unittest.TestCase):
    def test_reference_colors_and_paper_sizes(self):
        theme = (ROOT / "Assets/Art/Atelier/BakeryTheme.asset").read_text(encoding="utf-8")
        raw = re.findall(r"^  - \{r: ([\d.]+), g: ([\d.]+), b: ([\d.]+), a: 1\}$", theme, re.M)
        self.assertEqual(tuple("".join(f"{round(255 * float(v)):02X}" for v in rgb) for rgb in raw), PALETTE)
        values = dict(re.findall(r"^  (\w+): ([-\d.]+)$", theme, re.M))
        sizes = dict(panelRadius=24, cardRadius=20, buttonRadius=16, touch=56, gap=16, inset=48,
                     pressScale=.96, keyDrop=4, pressedDrop=1, minimum=18, minContrast=4.5)
        self.assertEqual({key: float(values[key]) for key in sizes}, sizes)

    def test_contrast_examples(self):
        self.assertAlmostEqual(contrast("#4A3428", "#E8930C", 1), 4.749, places=3)
        self.assertLess(contrast("#C9A689", "#FFE3B3", 1), 4.5)
        self.assertLess(contrast("#4A3428", "#E8930C", .8), 4.5)

    def test_palette_pairs(self):
        expected = {(f"#{left}", f"#{right}") for left, right in itertools.combinations(PALETTE, 2)}
        for row in records("contrast.tsv"):
            pair = row["값 1"], row["값 2"]
            expected.remove(pair)
            ratio = contrast(*pair, 1)
            self.assertAlmostEqual(ratio, float(row["WCAG 대비"]), delta=.00051, msg=pair)
            self.assertEqual(row["일반 텍스트 4.5"], "가능" if ratio >= 4.5 else "사용 금지", pair)
        self.assertFalse(expected)

    def test_native_pairs_and_checklist(self):
        states = ui_review.capture_list()
        left, right = [], []
        metrics = iter(records("metrics.tsv"))
        labels = ("터치 pt", "간격", "글자", "대비", "측정 위치", "라벨 수", "패널",
                  "말풍선", "카드", "선택 카드", "종이", "삽화", "닫기")
        keys = ("minTouchPt", "gap", "minText", "contrast", "weakest", "labels", *ui_review.STYLE)
        checks = ("패널 바탕", "버튼과 반경", "글꼴과 크기", "그림자", "아이콘", "닫기와 뒤로",
                  "재화 바", "선택 표시", "팝업과 순서", "그림과 문구", "안전영역과 대비", "눌림 반응")
        for index, (state, entry) in enumerate(zip(states, records("comparison.tsv"), strict=True), 1):
            filename, page = state.split("\t")
            self.assertEqual((int(entry["번호"]), entry["파일"]), (index, filename))
            for key in ("화면", "화면별 메모", *checks):
                self.assertTrue(entry[key].strip(), (filename, key))
            for target, size in zip((left, right), NATIVE):
                row = next(metrics)
                target.append(row)
                self.assertEqual((row["file"], row["page"], row["size"]), (filename, page, size))
                self.assertRegex(row["sha256"], r"^[a-f0-9]{64}$")
                self.assertEqual(row["controls"], entry["터치 대상"], filename)
                self.assertEqual(row["primaries"], entry["주 버튼"], filename)
                for label, key in zip(labels, keys, strict=True):
                    self.assertEqual(row[key], entry[size.replace("x", "×") + " " + label], (filename, key))
                self.assertGreaterEqual(float(row["contrast"]), 4.5, filename)
                self.assertGreaterEqual(float(row["minText"]), 18, filename)
                self.assertGreaterEqual(float(row["minTouchPt"]), 56, filename)
                if int(row["controls"]) > 1:
                    self.assertGreaterEqual(float(row["gap"]), 16, filename)
        self.assertIsNone(next(metrics, None))
        self.assertEqual(compare_interface.compare(left, right), list(records("metrics.tsv")))
        for start in range(1, len(states) + 1, 7):
            sheet = REPORT / f"{start:03}-{min(start + 6, len(states)):03}.webp"
            with sheet.open("rb") as f:
                header = f.read(12)
            self.assertEqual(header[:4] + header[8:], b"RIFFWEBP", sheet)
            self.assertEqual(int.from_bytes(header[4:8], "little") + 8, sheet.stat().st_size, sheet)

    def test_tablet_has_the_same_labels_and_illustrations_as_the_reference(self):
        reference = list(records("metrics.tsv"))[::2]
        tablet = list(records("tablet.tsv"))
        for row, page in zip(tablet, records("comparison.tsv"), strict=True):
            for key in ("번호", "화면군", "화면"):
                self.assertEqual(row[key], page[key], row["file"])
            self.assertEqual(row["size"], "2360x1640")
            self.assertRegex(row["sha256"], r"^[a-f0-9]{64}$")
            self.assertGreaterEqual(float(row["minTouchPt"]), 56)
            self.assertGreaterEqual(float(row["minText"]), 18)
            self.assertGreaterEqual(float(row["contrast"]), 4.5)
            if int(row["controls"]) > 1:
                self.assertGreaterEqual(float(row["gap"]), 16)
        for row in compare_interface.compare(reference, tablet):
            self.assertFalse(row["changes"], row["file"])

    def test_all_sheet_frames_match_the_two_archived_sources(self):
        pages = ui_sheets.paired(records("final.tsv"), records("comparison.tsv"), ui_review.capture_list())
        sheets = iter(records("sheets.tsv"))
        frames = iter(records("sheet-match.tsv"))
        for start in range(0, len(pages), 7):
            batch = pages[start:start + 7]
            first, last = batch[0][0], batch[-1][0]
            name = f"{first:03}-{last:03}.webp"
            entry = next(sheets)
            self.assertEqual((entry["sheet"], int(entry["first"]), int(entry["last"])), (name, first, last))
            self.assertEqual(int(entry["frames"]), 2 * len(batch))
            raw = (REPORT / name).read_bytes()
            self.assertEqual(int(entry["bytes"]), len(raw))
            self.assertEqual(hashlib.sha256(raw).hexdigest(), entry["sha256"])
            for slot, (number, _, pair) in enumerate(batch):
                for side, (size, row) in enumerate(zip(NATIVE, pair, strict=True)):
                    proof = next(frames)
                    self.assertEqual((int(proof["index"]), int(proof["device"]), proof["sheet"]),
                                     (number, side, name))
                    self.assertEqual((proof["file"], proof["size"], proof["frameSHA"]),
                                     (row["file"], size, row["sha256"]))
                    w, h = map(int, size.split("x"))
                    height = round(h * 720 / w)
                    self.assertEqual(tuple(int(proof[k]) for k in ("x", "y", "width", "height")),
                                     (20 + 740 * side, 58 + slot * 523 + (405 - height) // 2, 720, height))
                    self.assertTrue(0 <= float(proof["meanDelta"]) < 5, row["file"])
                    self.assertTrue(0 <= float(proof["meanEdgePeak"]) < 8, row["file"])
        self.assertIsNone(next(frames, None))
        self.assertIsNone(next(sheets, None))

    def test_native_pixel_differences_have_locations(self):
        detail = {(r["size"], r["file"]): r for r in records("pixel-review.tsv")}
        self.assertEqual(len(detail), sum(1 for _ in records("pixel-review.tsv")))
        for row in records("final.tsv"):
            key = row["size"], row["file"]
            w, h = map(int, row["size"].split("x"))
            count = int(row["gt5"])
            self.assertTrue(0 <= int(row["gt12"]) <= count <= int(row["changed"]) <= w * h, key)
            self.assertAlmostEqual(float(row["percentOver5"]), count * 100 / (w * h), delta=.00001)
            self.assertEqual(count > 0, int(row["max"]) > 5, key)
            self.assertEqual(int(row["gt12"]) > 0, int(row["max"]) > 12, key)
            if not count:
                continue
            spot = detail.pop(key)
            for column, field in (("index", "index"), ("page", "page"), ("over5", "gt5"),
                                  ("over12", "gt12"), ("maximum", "max"), ("originalTextCount", "labels")):
                self.assertEqual(spot[column], row[field], key)
            x, y, right, bottom = (int(spot[k]) for k in
                                   ("topLeftPixelX", "topLeftPixelY", "rightInclusive", "bottomInclusive"))
            self.assertTrue(0 <= x <= right < w and 0 <= y <= bottom < h, key)
            self.assertLessEqual(count, (right + 1 - x) * (bottom + 1 - y))
            for field in ("inTouch", "inTextBoxEstimate"):
                self.assertTrue(0 <= int(spot[field]) <= count, key)
        self.assertFalse(detail)

    def test_hud_notices_leave_controls_in_place(self):
        sizes = NATIVE + ("2360x1640",)
        wanted = set(itertools.product((61, 65, 86, 147, 270, 290, 291), sizes))
        states = ui_review.capture_list()
        notices = {}
        for item in records("timed-notices.tsv"):
            n, size = int(item["n"]), item["size"]
            wanted.remove((n, size))
            self.assertEqual(states[n-1], item["file"] + "\tFloor")
            self.assertEqual(item["notice"], notices.setdefault(n, item["notice"]))
            self.assertEqual(int(item["labels"]), int(item["clearedLabels"]) + 1)
            self.assertGreaterEqual(float(item["minTouch"]), 56)
            self.assertGreaterEqual(float(item["gap"]), 16)
            for key in ("before", "pressed", "after", "noticeContrast"):
                self.assertGreaterEqual(float(item[key]), 4.5)
            hashes = {item[k] for k in ("contactsHash", "beforeSHA", "pressedSHA", "afterSHA")}
            self.assertEqual(len(hashes), 4)
            for value in hashes:
                self.assertRegex(value, r"^[0-9a-f]{64}$")
        self.assertFalse(wanted)

    def test_simulator_walk_preserves_landscape_and_shot_order(self):
        expected = ("walk", "village-first", "prep-book", "prep-choice", "prep-ready", "village-open",
                    "village-walk", "village-hello", "village-pair", "village-fountain",
                    "village-park", "village-bridge", "village-back")
        shots = iter(records("ios-walk.tsv"))
        hashes = set()
        for device, width, height in (("iphone-17", 2622, 1206), ("ipad-a16", 2360, 1640)):
            for scene in expected:
                row = next(shots)
                self.assertEqual((row["device"], row["scene"]), (device, scene))
                ext = ".mp4" if scene == "walk" else ".png"
                self.assertEqual(row["original"], f"{device}-review-{scene}{ext}")
                key = row["sourceSha256"]
                self.assertRegex(key, r"^[a-f0-9]{64}$")
                self.assertNotIn(key, hashes)
                hashes.add(key)
                self.assertEqual(sorted([int(row["rawWidth"]), int(row["rawHeight"])]), [height, width])
                view = int(row["viewWidth"]), int(row["viewHeight"])
                if scene == "walk":
                    self.assertEqual(view[0], 1280)
                    self.assertAlmostEqual(view[1], 1280 * height / width, delta=2)
                    self.assertAlmostEqual(min(48, float(row["seconds"])), float(row["previewSeconds"]), delta=.05)
                    self.assertRegex(row["previewSha256"], r"^[a-f0-9]{64}$")
                else:
                    self.assertEqual(view, (width, height))
        self.assertIsNone(next(shots, None))

    def test_down_state_keeps_every_button_caption_legible(self):
        base = {(r["file"], r["size"]): r for f in ("safes.tsv", "final.tsv") for r in records(f)}
        totals = defaultdict(Counter)
        active = Counter()
        for item in records("held-scenes.tsv"):
            size = item["size"]
            row = base.pop((item["file"], size))
            self.assertEqual((item["n"], item["label"]), (row["index"], row["title"]))
            count = int(item["texts"])
            # A brief notice above the bottom actions can time out before
            # the Linux diagnostic replay but the buttons must be identical.
            if count != int(row["labels"]):
                self.assertIn(int(item["n"]), (61, 65, 86, 147, 270, 290, 291))
                self.assertEqual(count + 1, int(row["labels"]))
                self.assertEqual(row["page"], "Floor")
            self.assertGreaterEqual(float(item["type"]), 18)
            for action in ("before", "after"):
                self.assertGreaterEqual(float(item[action]), 4.5)
            pressed = int(item["buttons"])
            self.assertTrue(0 <= int(item["fresh"]) <= pressed <= int(row["controls"]))
            self.assertLessEqual(pressed, int(item["fresh"]) + int(item["held"]))
            self.assertEqual(active.setdefault(item["n"], pressed), pressed, item["file"])
            self.assertTrue(0 <= int(item["activeText"]) <= count)
            self.assertTrue(item["weakest"].strip())
            totals[size].update(states=1, pressedKeys=pressed, pressedLabels=count,
                                pressedKeyLabels=int(item["activeText"]))
        self.assertFalse(base)
        self.assertEqual(len(totals), 7)
        for entry in records("held.tsv"):
            counts = totals.pop(entry["size"])
            for name, value in counts.items():
                self.assertEqual(value, int(entry[name]))
            self.assertEqual(entry["normalLabels"], entry["pressedLabels"])
            self.assertEqual(int(entry["targets"]), int(entry["active"]) + int(entry["disabled"]) +
                             int(entry["pass"]))
            for k, floor in (("normalTouch", 56), ("normalGap", 16), ("normalType", 18), ("pressedType", 18),
                             ("normalContrast", 4.5), ("pressedContrast", 4.5)):
                self.assertGreaterEqual(float(entry[k]), floor)
        self.assertFalse(totals)

    def test_pressed_and_idle_ink_totals(self):
        totals = list(records("held.tsv"))
        background = list(records("held-backgrounds.tsv"))
        pressed = list(records("held-inks.tsv"))
        self.assertEqual(sum(int(v["labels"]) for v in background),
                         sum(int(v["normalLabels"]) for v in totals))
        self.assertEqual(sum(int(v["count"]) for v in pressed),
                         sum(int(v["pressedKeyLabels"]) for v in totals))
        for row in background:
            self.assertIn(row["ink"][1:], PALETTE)
            ratio = contrast(row["ink"], row["background"], float(row["alpha"]))
            self.assertGreaterEqual(ratio, 4.5)
            self.assertAlmostEqual(float(row["contrast"]), ratio, delta=.00025)
        for row in pressed:
            self.assertIn(row["ink"][1:], PALETTE)
            self.assertIn(row["pressedToken"][1:], PALETTE)
            for key, expected in (("pressedToken", "designContrast"), ("sample", "actualContrast")):
                ratio = contrast(row["ink"], row[key], 1)
                self.assertGreaterEqual(ratio, 4.5)
                self.assertAlmostEqual(float(row[expected]), ratio, delta=.0001)

    def test_recording_includes_volume_controls_and_walk(self):
        log = list(records("walk-settings.tsv"))
        times = {r["event"]: float(r["videoSeconds"]) for r in log}
        shots = list(records("walk-frames.tsv"))
        self.assertEqual(len(shots), 24)
        for row in shots:
            self.assertIn(row["event"], times)
            self.assertLess(abs(float(row["offsetSeconds"])), 1)
            self.assertLess(float(row["errorRGB"]), 8)
        subtitles = (REPORT / "walk-settings.ko.srt").read_text(encoding="utf-8")
        self.assertEqual(subtitles.count(" --> "), len(shots))
        trace = json.loads((REPORT / "walk-settings.json").read_text(encoding="utf-8"))
        levels = trace["levels"]
        self.assertGreater(levels["turn-up"] - levels["listen"], 6)
        quiet = {name for name, db in levels.items() if db <= -90}
        self.assertEqual(quiet, {"mute", "master-off", "restore", "return", "back-to-shop"})
        self.assertGreater(trace["walk"]["seconds"], 30)
        failed, rerun = records("walk-audio.tsv")
        self.assertGreater(float(failed["ms"]), 5)
        self.assertEqual(trace["walk"]["longestZeroFrames"], int(rerun["peakFrames"]))
        self.assertLess(float(rerun["ms"]), 5)
        self.assertAlmostEqual(float(rerun["end"]) - float(rerun["start"]),
                               trace["walk"]["seconds"], places=2)

    def test_opaque_panel_skips_only_hidden_pixels(self):
        # Same instant with both render paths in an instrumented Linux player.
        # Some cards are translucent and must keep their original layers.
        indices = {(r["file"], r["page"]): r for r in list(records("metrics.tsv"))[::2]}
        sizes = ("568x320", "640x360", "852x393", "1920x1080")
        remaining = set(itertools.product(sizes, indices))
        sampled = Counter()
        differences = Counter()
        for spot in records("panel-detail.tsv"):
            # Unity's queue check logged the guest in x=1640..1847, y=282..617.
            # The order panel starts at y=632 measured up from the bottom.
            size = spot["size"]
            self.assertEqual((size, spot["file"], spot["region"]),
                             ("1920x1080", "queue/queue-advance.png", "guest"))
            self.assertEqual(int(spot["index"]), 428)
            y = int(spot["yFromBottom"])
            self.assertIn(y, range(282, 618))
            self.assertIn(int(spot["x"]), range(1640, 1848))
            self.assertEqual(y + int(spot["yFromTop"]), 1079)
            self.assertLess(y, 632 - 32)
            before, after = (bytes.fromhex(spot[k][1:]) for k in ("before", "after"))
            self.assertEqual(len(before), 3)
            self.assertEqual(sum(abs(x-y) for x, y in zip(before, after, strict=True)), 1)
            differences[size, spot["file"]] += 1
        self.assertEqual(sum(differences.values()), 3)
        for row in records("panel-pixels.tsv"):
            size, key = row["size"], (row["file"], row["page"])
            remaining.remove((size, key))
            total = 0
            for name in ("panels", "dialogues", "cards"):
                count = int(row[name])
                self.assertIn(count, range(int(indices[key][name]) + 1), (key, name))
                total += count
            self.assertEqual(total, int(row["opaque"]))
            self.assertEqual(row["test"], "compared" if total else "no-opaque-panel")
            delta = differences.pop((size, row["file"]), 0)
            self.assertEqual((int(row["changed"]), int(row["peak"])), (delta, int(delta > 0)), (size, key))
            sampled[size] += bool(total)
        self.assertFalse(remaining)
        self.assertFalse(differences)
        self.assertEqual(sampled, Counter({size: 408 for size in sizes}))

    def test_same_panel_rendered_before_and_after_skipping_the_center(self):
        groups = defaultdict(list)
        for row in records("panel-cost.tsv"):
            key = row["size"], int(row["threads"])
            groups[key].append(row)
            self.check_response(row)
        self.assertEqual(set(groups), {(s, 3) for s in ("568x320", "852x393", "1024x768", "1920x1080")}
                         | {("852x393", 1), ("1920x1080", 1)})
        for key, rows in groups.items():
            self.assertEqual([r["mode"] for r in rows], ["base"] * 12 + ["trim"] * 24 + ["finish"] * 12)
            order = [int(r["sequence"]) for r in rows]
            self.assertEqual(order, sorted(set(order)))
            self.assertRegex(rows[0]["frameSha256"], r"^[a-f0-9]{64}$")
            self.assertEqual(len({r["frameSha256"] for r in rows}), 1, key)

    def check_response(self, row):
        callback, readback = float(row["callbackMs"]), float(row["readbackMs"])
        self.assertTrue(0 <= callback <= readback and 0 < readback < math.inf)
        self.assertTrue(0 < int(row["changed"]) <= int(row["pixels"]) <= int(row["changed"]) * 10)

    def test_player_and_simulator_responses_include_slow_reads(self):
        # The first reference run includes slow readbacks. Never filter them
        # out, or substitute the much shorter callback time for rendered pixels.
        series = defaultdict(list)
        initial = []
        for row in records("panel-response.tsv"):
            build = row.pop("build")
            self.check_response(row)
            series[build, row["model"]].append((int(row["sample"]), row["button"]))
            if build == "0c6797d":
                initial.append(row)
        self.assertEqual(initial, list(records("readback.tsv")))
        self.assertEqual(set(series), set(itertools.product(
            ("0c6797d", "a02c3ea"), ("reference", "phone", "tablet"))))
        probes = list(enumerate(["Options"] * 12 + ["Close page"] * 12, 1))
        for key, values in series.items():
            self.assertEqual(values, probes, key)

    def test_x11_presses_have_visible_feedback_before_release(self):
        # Do not pool the timings. The five extra runs include scheduler
        # sampling around the pixel checks, which itself costs time.
        events = [(page, i, int(i == n)) for page, n in (("live", 27), ("menu", 18))
                  for i in range(1, n + 1)]
        for source, builds, count in (("tap-serial.tsv", ("0c6797d", "a02c3ea"), 4),
                                      ("tap-observe.tsv", ("a02c3ea",), 5)):
            runs = defaultdict(list)
            for row in records(source):
                duration = float(row["ms"])
                self.assertTrue(0 < duration < math.inf)
                self.assertTrue(560 <= int(row["pixels"]) <= 40 * 40)
                if source == "tap-observe.tsv":
                    # The largest polling gap cannot exceed the entire trial.
                    gap = float(row["gap"])
                    self.assertTrue(0 < gap <= duration + .006)
                    self.assertLessEqual(duration, (gap + .0005) * int(row["polls"]) + .005)
                runs[row.get("build", "a02c3ea"), int(row["run"])].append(
                    (row["page"], int(row["sample"]), int(row["activate"])))
            self.assertEqual(set(runs), set(itertools.product(builds, range(1, count + 1))))
            for key, values in runs.items():
                self.assertEqual(values, events, key)

    def test_long_prices_and_cat_names_are_measured_after_layout(self):
        totals = list(records("total-sizes.tsv"))
        self.assertEqual(len(totals), 16)
        self.assertEqual(len({(r["width"], r["height"], r["density"]) for r in totals}), 16)
        for row in totals:
            self.assertEqual((int(row["labels"]), int(row["balances"])), (389, 25))
            self.assertGreaterEqual(float(row["minSize1080"]), 18)
            for key in ("minBalanceSparePx", "leftPx", "rightPx", "bottomPx", "topPx"):
                self.assertGreater(float(row[key]), 0)
        coats = defaultdict(list)
        for row in records("profile-names.tsv"):
            coats[row["화면 크기"]].append(row["털색"])
            self.assertEqual(int(row["인쇄한 글자"]), len(row["저장 직전 이름"].replace(" ", "")))
            for field in ("이름 여백 x px", "이름 여백 y px"):
                self.assertGreater(float(row[field]), 0)
            for field, minimum in (("터치 pt", 56), ("간격", 16), ("최소 글자", 18), ("최소 대비", 4.5)):
                self.assertGreaterEqual(float(row[field]), minimum)
            self.assertRegex(row["SHA-256"], r"^[a-f0-9]{64}$")
        self.assertEqual(len(coats), 9)
        for names in coats.values():
            self.assertCountEqual(names, ("치즈", "삼색", "초코", "회색", "우유"))

    def test_switch_text_moves_off_the_rim_but_hitboxes_stay_put(self):
        rows = list(records("switch-padding.tsv"))
        keys = [(size, name) for size in NATIVE for name in ("음악 음소거", "전체 소리")]
        self.assertEqual(len(rows), 8)
        for key, before, after in zip(keys, rows[:4], rows[4:], strict=True):
            for row in (before, after):
                self.assertEqual((row["크기"], row["항목"]), key)
                ink, paper = row["인쇄색RGBA"], row["대비표본배경RGB"]
                self.assertEqual(ink, "4A3428FF")
                self.assertIn(paper, PALETTE)
                self.assertAlmostEqual(contrast("#" + ink[:6], "#" + paper, 1),
                                       float(row["최저대비"]), delta=.00006)
            for field in ("영역왼쪽px", "영역위px", "너비px", "높이px"):
                self.assertEqual(before[field], after[field], key)
            self.assertGreater(float(after["글상자왼쪽px"]), float(before["글상자왼쪽px"]))
            self.assertEqual(after["대비표본배경RGB"], "FFE3B3")
            self.assertGreater(float(after["최저대비"]), float(before["최저대비"]))

    def check_replay_pixels(self, row, key):
        for field in ("originalSHA256", "sha256"):
            self.assertRegex(row[field], r"^[a-f0-9]{64}$", key)
        changes, over5, over12, peak = (int(row[k]) for k in ("changed", "gt5", "gt12", "max"))
        area = row["width"] * row["height"]
        self.assertTrue(0 <= over12 <= over5 <= changes <= area, key)
        self.assertTrue(0 <= peak <= 255 and 0 <= float(row["mean"]) <= peak, key)
        self.assertEqual(bool(changes), peak > 0, key)
        self.assertEqual(bool(over12), peak > 12, key)
        self.assertEqual(bool(over5), peak > 5, key)
        self.assertAlmostEqual(float(row["percentOver5"]), 100 * over5 / area, delta=.000006, msg=key)
        if row["originalSHA256"] == row["sha256"]:
            self.assertEqual((changes, peak), (0, 0), key)

    def check_replay_contacts(self, row, expected, mappings):
        path, size = row["file"], row["size"]
        hits = ui_review.contact_map(row)
        self.assertGreaterEqual(float(row["minTouchPt"]), 56, (path, size))
        if len(hits) > 1:
            self.assertGreaterEqual(float(row["gap"]), 16, (path, size))
        states = {name: point[0] for name, point in hits.items()}
        self.assertEqual(mappings.setdefault(path, states), states, (path, size))
        # The first tour predates the 568pt run. All seven screen sizes
        # still need the same set of active, disabled and passive controls.
        if size == "568x320":
            return
        fields = ("화면 왼쪽부터 px", "화면 위부터 px", "너비 px", "높이 px")
        for name, (state, x, y, w, h) in hits.items():
            key = size, path, name
            target = expected.pop(key)
            self.assertEqual(target["입력 구분"], {"on": "실행", "off": "안내", "pass": "표시만"}[state], key)
            for field, actual in zip(fields, (x, row["height"] - y - h, w, h), strict=True):
                self.assertAlmostEqual(float(target[field]), actual, delta=.02, msg=(key, field))

    def check_replay_baseline(self, rows, sizes, by_size):
        for other in sizes[1:]:
            pair = (sizes[0], other)
            baseline = compare_interface.baseline_for_devices(rows, pair)
            rerun = compare_interface.compare(by_size[sizes[0]], by_size[other], baseline)
            for r in rerun:
                self.assertTrue(all(not k or k.startswith("responsive-") for k in r["changes"].split(",")),
                                (pair, r["file"], r["changes"]))

    def test_final_replay_keeps_all_device_targets_and_safe_margins(self):
        names = {r["파일"]: r["화면"] for r in records("comparison.tsv")}
        previous = {(r["file"], r["size"]): r for name in ("metrics.tsv", "tablet.tsv")
                    for r in records(name)}
        expected = {(r["가로 px"] + "x" + r["세로 px"], r["파일"], r["코드"]): r for r in records("touch.tsv")}
        states = [s.split("\t") for s in ui_review.capture_list()]
        mappings = {}
        for table, sizes in (("final.tsv", NATIVE + ("2360x1640",)),
                             ("safes.tsv", ("568x320", "640x360", "852x393", "1024x768"))):
            rows = list(records(table))
            self.assertEqual(len(rows), len(sizes) * len(states))
            by_size = defaultdict(list)
            for row, ((number, (path, page)), size) in zip(
                    rows, itertools.product(enumerate(states, 1), sizes), strict=True):
                key = path, size
                self.assertEqual((row["file"], row["size"]), key)
                self.assertEqual((int(row["index"]), row["title"], row["page"]), (number, names[path], page))
                row["width"], row["height"] = map(int, size.split("x"))
                by_size[size].append(row)
                self.assertGreaterEqual(float(row["minText"]), 18, key)
                self.assertGreaterEqual(float(row["contrast"]), 4.5, key)
                self.check_replay_contacts(row, expected, mappings)
                self.check_replay_pixels(row, key)
                if table == "final.tsv":
                    reference = previous.pop(key)
                    self.assertEqual(reference["sha256"], row["originalSHA256"], key)
                    for field in compare_interface.FIELDS[:-1]:
                        if field not in ("contrast", "weakest", "sha256"):
                            self.assertEqual(row[field], reference[field], (key, field))
                else:
                    inset = [float(row["safe" + side]) for side in ("Left", "Bottom", "Right", "Top")]
                    side = 44 if size == "640x360" else 59
                    self.assertEqual(inset, [side, 21, side, 0], key)
                    self.assertEqual(row["originalSHA256"], row["sha256"], key)
            self.check_replay_baseline(rows, sizes, by_size)
        self.assertFalse(previous)
        self.assertFalse(expected)

    def test_compact_notice_restores_the_borrowed_heading_or_hint(self):
        # Tie every one-label difference in the native comparison to the
        # additional same-window captures with and without the notice.
        states = [s.split("\t")[0] for s in ui_review.capture_list()]
        phone = {r["file"]: r for r in records("metrics.tsv")
                 if r["size"] == NATIVE[1] and r["changes"] == "responsive-labels"}
        prior = {r["파일"]: r["1920x1080"] for r in records("line-diffs.tsv")}
        labels = defaultdict(list)
        for r in records("return-type.tsv"):
            place = r["번호"], r["순간"]
            ink, alpha = r["글자색"], float(r["불투명도"])
            self.assertIn(ink[1:], PALETTE, place)
            self.assertTrue(0 < alpha <= 1, place)
            score = contrast(ink, r["바탕"], alpha)
            self.assertGreaterEqual(score, 4.5, place)
            self.assertAlmostEqual(float(r["대비"]), score, delta=.002, msg=place)
            self.assertGreaterEqual(int(r["글자_px"]) / math.sqrt(2622 * 1206 / (1920 * 1080)), 18, place)
            labels[place].append(r)

        hashes = set()
        for r in records("notices.tsv"):
            stamp, path = r["번호"], r["파일"]
            self.assertEqual(states[int(stamp)-1], path)
            record = phone.pop(path)
            self.assertIn(r["자리"], ("제목", "안내"))
            self.assertEqual(prior[path], r["돌아온_문구"])
            self.assertEqual(r["터치_대상"], record["controls"])
            self.assertEqual(int(r["재검사_지점"]), 9 * int(record["controls"]))
            before, after = Counter(), Counter()
            for moment, lines, text, role in (("알림", before, r["결과_알림"], "Toast"),
                                               ("복귀", after, r["돌아온_문구"], "Panel")):
                digest = r[moment + "_SHA256"]
                self.assertRegex(digest, r"^[a-f0-9]{64}$")
                self.assertNotIn(digest, hashes)
                hashes.add(digest)
                frame = labels.pop((stamp, moment))
                self.assertEqual(len(frame), int(record["labels"]), path)
                self.assertAlmostEqual(min(float(k["대비"]) for k in frame), float(r[moment + "_화면_최저"]),
                                       delta=.0006, msg=path)
                matches = [k for k in frame if k["역할"] == role and k["문구"] == text]
                self.assertEqual(len(matches), 1, path)
                self.assertEqual(matches[0]["대비"], r[moment + "_대비"], path)
                lines.update((k["문구"], k["역할"]) for k in frame if k is not matches[0])
                self.assertFalse(any(k["역할"] == "Toast" for k in frame if k is not matches[0]), path)
            if r["잔액_변화"]:
                # The till can finish counting down during the two-second notice.
                start, cost, end = map(int, re.fullmatch(r"(\d+) - (\d+) = (\d+)",
                                                        r["잔액_변화"].replace(",", "")).groups())
                self.assertEqual(start - cost, end, path)
                self.assertIn(f"-{cost:,}골드", r["결과_알림"], path)
                cash, = (before - after).elements()
                self.assertEqual(cash[1], "Panel")
                self.assertTrue(cash[0].startswith(f"보유 {start:,}골드"), path)
                before[cash] -= 1
                before[cash[0].replace(f"{start:,}", f"{end:,}", 1), "Panel"] += 1
            self.assertEqual(+before, after, path)
        self.assertFalse(phone)
        self.assertFalse(labels)
        self.assertTrue(hashes)

    def test_touch_geometry_and_pressed_controls(self):
        sizes = PRESSED + ("1024x768", "2360x1640")
        states = {line.split("\t")[0] for line in ui_review.capture_list()}
        hits = {}
        for row in records("touch.tsv"):
            size = row["가로 px"] + "x" + row["세로 px"]
            key = size, row["파일"], row["코드"]
            self.assertNotIn(key, hits)
            hits[key] = row["입력 구분"]
            for length in ("너비", "높이"):
                px, points = (float(row[length + " " + unit]) for unit in ("px", "pt"))
                self.assertAlmostEqual(px / float(row["px/pt"]), points, delta=.002, msg=key)
                self.assertGreaterEqual(points, 56, key)
            for side in ("안전영역 왼쪽 여백", "오른쪽 여백", "위 여백", "아래 여백"):
                self.assertGreaterEqual(float(row[side]), 47.99, key)
            if row["가장 가까운 버튼 간격"]:
                self.assertGreaterEqual(float(row["가장 가까운 버튼 간격"]), 15.99, key)
            probes = int(row["수신한 지점"]), int(row["입력 통과 지점"]), int(row["검사 지점"])
            self.assertEqual(probes, (0, 9, 9) if hits[key] == "표시만" else (9, 0, 9), key)
        self.assertEqual({(s, p) for s, p, _ in hits}, set(itertools.product(sizes, states)))
        reference = {(p, i): t for (s, p, i), t in hits.items() if s == NATIVE[0]}
        for size in sizes:
            self.assertEqual({(p, i): t for (s, p, i), t in hits.items() if s == size}, reference)
        pending = {key for key in hits if key[0] in PRESSED}
        for row in records("press.tsv"):
            key = row["검사 크기 Linux"], row["파일"], row["항목"]
            pending.remove(key)
            kind = row["결과 코드"]
            self.assertIn(kind, ("button", "knob", "held", "locked", "disabled", "pass", "input"), key)
            self.assertEqual(hits[key], {"disabled": "안내", "pass": "표시만"}.get(kind, "실행"), key)
            before, down = row["원래 바탕 RGBA"], row["누른 바탕 RGBA"]
            for color in (before, down):
                if color != "hidden":
                    self.assertIn(color[:6], PALETTE, key)
            scale = .96 if kind in ("button", "knob", "held") else 1
            self.assertEqual(float(row["그림 배율"]), scale, key)
            if kind in ("button", "knob"):
                self.assertNotEqual(before, down, key)
                self.assertTrue(down.endswith("FF"), key)
                if float(row["원래 그림자 높이"]) == 4:
                    self.assertEqual(float(row["누른 그림자 높이"]), 1, key)
            else:
                self.assertEqual(before, down, key)
        self.assertFalse(pending)

    def check_labels(self, table, sizes, pressed):
        screens = [line.split("\t")[0] for line in ui_review.capture_list()]
        groups = defaultdict(list)
        for row in records(table):
            size = row["화면 크기" if pressed else "검사 빌드 화면"]
            path, text = row["파일"], row["글자"]
            context = f"{size} {path} {text}"
            self.assertIn(size, sizes, context)
            n = int(row["번호"])
            self.assertGreater(n, 0, context)
            self.assertEqual(screens[n-1], path, context)
            self.assertTrue(text.strip(), context)
            self.assertNotRegex(text, r"[\u200d\u20e3\u2600-\u27bf\ufe0f\U00010000-\U0010ffff]", context)
            ink = row["글자색"]
            self.assertIn(ink, ("#4A3428", "#7A5C48", "#FFF9EF"), context)
            if pressed:
                applied = row["입력"] in ("button", "held")
                shade = row["눌림 지정색"]
                self.assertEqual(bool(shade), applied, context)
                if applied:
                    self.assertIn(shade, ("#FFE3B3", "#FFB340", "#E8930C"), context)
                    self.assertGreaterEqual(contrast(ink, shade, 1), 4.5, context)
                scale = .96 if applied else 1
            else:
                self.assertEqual(row["폰트"], "BakeryPaper-Regular", context)
                scale = float(row["눌림 배율"])
                self.assertIn(scale, (1, .96), context)
            w, h = map(int, size.split("x"))
            em = int(row["폰트 px"]) * scale / math.sqrt(w * h / (1920 * 1080))
            self.assertAlmostEqual(float(row["기준 크기"]), em, delta=.00051, msg=context)
            self.assertGreaterEqual(em, 18, context)
            alpha = float(row["글자 불투명도" if pressed else "불투명도"])
            self.assertTrue(0 < alpha <= 1, context)
            ratio = contrast(ink, row["바탕 표본" if pressed else "배경 표본"], alpha)
            self.assertAlmostEqual(float(row["최저 대비"]), ratio, delta=.002, msg=context)
            self.assertGreaterEqual(ratio, 4.5, context)
            groups[size, path].append((em, ratio, bool(row.get("눌림 지정색"))))
        self.assertEqual(set(groups), {(s, p) for s in sizes for p in screens})
        return groups

    def test_all_normal_labels(self):
        self.check_labels("letter-ink.tsv", NATIVE, False)

    def test_all_pressed_labels_and_screen_minima(self):
        groups = self.check_labels("pressed-letters.tsv", PRESSED, True)
        for screen in records("pressed-state.tsv"):
            key = screen["크기"], screen["파일"]
            lines = groups.pop(key)
            self.assertEqual(len(lines), int(screen["글자_전체"]), key)
            self.assertEqual(sum(button for _, _, button in lines), int(screen["버튼_글자"]), key)
            self.assertAlmostEqual(min(em for em, _, _ in lines), float(screen["눌림_최소글자"]),
                                   delta=.00051, msg=key)
            self.assertAlmostEqual(min(cr for _, cr, _ in lines), float(screen["눌림_대비"]),
                                   delta=.002, msg=key)
        self.assertFalse(groups)

    def test_playback_links_match_the_recorded_transactions(self):
        ledger = json.loads((REPORT / "ladder.json").read_text(encoding="utf-8"))
        shop_trace.verify_ladder(ledger)
        at = {r["event"]: r for r in ledger}
        source = {r["event"]: r for r in records("ladder-full.tsv")}
        edited = {r["event"]: r for r in records("ladder.tsv")}
        frames = iter(records("ladder-frames.tsv"))
        expected = {}
        cursor, last = 0, -1
        # Link every video time to the original 12 fps timeline. Adjacent
        # purchases and tips can share a continuous clip.
        for part, cut in enumerate(records("ladder-cuts.tsv"), 1):
            start, stop = int(cut["rawFirstFrame"]), int(cut["rawEndExclusive"])
            self.assertTrue(last < start < stop)
            self.assertEqual(cursor, int(cut["editFirstFrame"]))
            self.assertEqual(stop - start, int(cut["durationFrames"]))
            for event, original in source.items():
                t = float(original["videoSeconds"]) * 12
                if start <= t < stop:
                    expected[event] = (cursor + t - start) / 12
            for frame in range(start, stop):
                row = next(frames)
                self.assertEqual([int(row[k]) for k in ("cut", "sourceFrame", "editFrame")],
                                 [part, frame, cursor])
                self.assertEqual(row["losslessMatch"], "1")
                self.assertRegex(row["sourceSha256YUV420"], r"^[a-f0-9]{64}$")
                for key in ("mp4MeanErrorRGB", "webmMeanErrorRGB"):
                    self.assertTrue(0 <= float(row[key]) < 4)
                cursor += 1
            last = stop - 1
        self.assertIsNone(next(frames, None))
        self.assertEqual(list(edited), list(expected))
        for event, stamp in expected.items():
            self.assertEqual(edited[event]["gameWallSeconds"], source[event]["gameWallSeconds"])
            self.assertAlmostEqual(float(edited[event]["videoSeconds"]), stamp, delta=.001)
        for (name, _, cost), receipt in zip(shop_trace.LADDER, records("investments.tsv"), strict=True):
            paid = name + "-bought"
            self.assertEqual(int(receipt["cost"]), cost)
            self.assertEqual(int(receipt["day"]), at[paid]["day"])
            self.assertEqual(int(receipt["before"]), at[name + "-before"]["cash"])
            self.assertEqual(int(receipt["after"]), at[paid]["cash"])
            self.assertAlmostEqual(float(receipt["wallSeconds"]), float(edited[paid]["gameWallSeconds"]), delta=.001)
            self.assertAlmostEqual(float(receipt["videoSeconds"]), expected[paid], delta=.001)

    def test_full_frame_button_cancel(self):
        samples = Counter()
        for row in records("press-controls.tsv"):
            key = row["size"], row["button"]
            samples[key] += 1
            self.assertGreater(int(row["changed"]), .5 * int(row["pixels"]), key)
            self.assertEqual(int(row["cancelled"]), 0, key)
            self.assertGreaterEqual(float(row["minTouch"]), 56, key)
            self.assertGreaterEqual(float(row["minText"]), 18, key)
            self.assertGreaterEqual(float(row["minContrast"]), 4.5, key)
        controls = ("Calendar", "Ledger", "Mission", "Recipes", "Shop door", "Recipe Cheese",
                    "Recipe mode", "Milk sets", "Close page", "Mute music", "Switch sound", "Rush")
        self.assertEqual(samples, Counter((size, k) for size in NATIVE for k in controls))
