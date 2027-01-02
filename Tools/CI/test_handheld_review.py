"""Replay committed Unity evidence without a display, image library or player."""
import csv
import hashlib
import json
from pathlib import Path
import unittest

import journey_settings
import shop_trace
import ui_review
import ui_sheets


ROOT = Path(__file__).resolve().parents[2] / "docs" / "renders" / "interface" / "handheld"


def table(name):
    with (ROOT / name).open(encoding="utf-8-sig", newline="") as source:
        return list(csv.DictReader(source, delimiter="\t"))


def capture(name):
    return json.loads((ROOT / (name + ".json")).read_text(encoding="utf-8-sig"))


class HandheldReview(unittest.TestCase):
    def test_live_sheets_keep_old_names_and_include_every_order_decision(self):
        states = ui_review.capture_list()
        old = ui_sheets.read_table(ROOT.parent / "comparison.tsv")
        extra = table("alternatives/captions.tsv")
        menu = table("menu-pricing/captions.tsv")
        titles = ui_sheets.live_titles(old, extra, menu)
        measurements = (dict(file=path, page=page, size=size, minTouchPt="56", minText="16", contrast="4.5")
                        for path, page in (state.split("\t") for state in states)
                        for size in ui_sheets.SIZES)
        pairs = ui_sheets.paired(measurements, titles, states)
        self.assertEqual(len(pairs), 519)
        self.assertEqual(len(set(row["화면"] for row in extra)), 58)
        self.assertEqual([title for _, title, _ in pairs[74:132]], [row["화면"] for row in extra])
        self.assertEqual(pairs[132][1], old[74]["화면"])
        for invalid in (extra[:-1], extra + extra[:1], list(reversed(extra))):
            with self.assertRaises(ValueError):
                ui_sheets.live_titles(old, invalid, menu)
        self.assertEqual([title for _, title, _ in pairs[413:423]], [row["화면"] for row in menu])
        self.assertEqual(pairs[423][1], old[355]["화면"])
        for invalid in (menu[:-1], menu + menu[:1], list(reversed(menu))):
            with self.assertRaises(ValueError):
                ui_sheets.live_titles(old, extra, invalid)

    def test_customer_can_buy_after_a_shortfall_but_never_twice(self):
        story = capture("alternatives/substitute")
        shop_trace.verify_substitute(story)
        visits = {s["event"]: s for s in story}
        self.assertEqual([5, 5, 0, 0, 7], [visits[k]["cash"] for k in
                         ("shortfall", "roll-wanted", "only-one", "displayed", "substitute-sale")])
        self.assertEqual((34, 22, 45), tuple(story[-1][k] for k in ("sales", "materials", "purchases")))
        trail = table("alternatives/journey.tsv")
        when = {r["event"]: float(r["gameWallSeconds"]) for r in trail}
        marks = [when[k] for k in ("shortfall", "compare", "one-loaf", "only-one", "oven", "check-payment",
                                   "displayed", "ready-to-offer", "offer-up", "substitute-sale", "receipt")]
        self.assertTrue(all(a < b for a, b in zip(marks, marks[1:])))
        for bad in (story + story[-1:], story[:-1], story[:22] + [dict(story[22], cash=5)] + story[23:]):
            with self.assertRaises(RuntimeError):
                shop_trace.verify_substitute(bad)

    def test_overpriced_loaf_and_unpaid_bowl_have_distinct_actions(self):
        cases = table("alternatives/screens.tsv")
        before = table("alternatives/before.tsv")
        sizes = {r["screen"] for r in table("totals/sizes.tsv")}
        self.assertEqual(len(cases), 58 * len(sizes))
        self.assertEqual(len(before), 38)
        for size in sizes:
            frames = {r["case"]: r for r in cases if r["size"] == size}
            with self.subTest(size=size):
                self.assertEqual(len(frames), 58)
                self.assertEqual(32, sum(r["wallet"] == "Chip" for r in frames.values()))
                for name, r in frames.items():
                    self.assertGreaterEqual(float(r["touch"]), 56)
                    self.assertGreaterEqual(float(r["contrast"]), 4.5)
                    self.assertEqual(r["wallet"], "Chip" if r["page"] == "Floor" else "–")
                for name, cue, action, state in (
                    ("high-wait", "예산22골드빵값29골드", "가격 비교", "예산 초과"),
                    ("low-wait", "원가7골드1골드부족", "다른 빵 보기", "잔액 부족"),
                    ("both-wait", "원가7골드1골드부족", "다른 빵 보기", "잔액 부족"),
                    ("scoop-more", "치즈빵원가5골드", "다른 빵 보기", "잔액 부족"),
                    ("cake", "예산120골드빵값192골드", "가격 비교", "예산 초과"),
                    ("cake-low", "원가25골드8골드부족", "다른 빵 보기", "잔액 부족"),
                ):
                    r = frames[name]
                    self.assertEqual(cue, "".join(r["cue"].replace("·", "").split()))
                    self.assertEqual(action, r["action"])
                    self.assertIn(state, r["order"])
                self.assertIn("구매 가능", frames["high-match"]["lines"])
                self.assertEqual("가격 비교", frames["high-cancel"]["action"])
                self.assertEqual("재료 담기", frames["high-done"]["action"])
                self.assertIn("다른 빵 보기", frames["scoop-guest"]["lines"])
                self.assertIn("밀가루 1개 돌려놓기", frames["scoop-other"]["lines"])
                self.assertIn("반죽할 때 결제", frames["once-before"]["lines"])
                self.assertIn("결제 완료", frames["once-paid"]["lines"])
                for mark in ("go", "bill", "bake", "tray"):
                    self.assertEqual("이어받기", frames["once-" + mark]["action"])
                for mark in ("before", "paid"):
                    self.assertIn("이어받기", frames["once-" + mark]["lines"])
                for mark in ("hand", "take"):
                    self.assertEqual("다음 빵 / 크루아상", frames["once-" + mark]["recipe"])
                self.assertEqual("1", frames["once-hand"]["cash"])
                self.assertEqual("1", frames["once-take"]["cash"])
                self.assertNotIn("품절", frames["once-bake"]["order"])
                for name in ("low", "once"):
                    self.assertEqual(["6", "1", "11"], [frames[f"{name}-{k}"]["cash"]
                                     for k in ("go", "ready", "done")])
                    self.assertEqual("대신 권하기 / 10골드", frames[name + "-ready"]["action"])
                self.assertEqual("대신 권하기 / 113골드", frames["cake-ready"]["action"])
                self.assertIn("+113골드", frames["cake-done"]["order"])
        for group, prefix in ((cases, ""), (before, "old-")):
            for row in group:
                if row["size"] not in ("1136x640", "2622x1206"):
                    continue
                p = ROOT / "alternatives" / f'{row["size"]}-{prefix}{row["case"]}.webp'
                self.assertEqual(row["webpSha256"], hashlib.sha256(p.read_bytes()).hexdigest())

    def test_income_and_speed_choices_share_a_button_grid_and_touch_feedback(self):
        cases = {(x["size"], x["case"]): x for x in table("alternatives/screens.tsv")}
        keys = table("alternatives/keys.tsv")
        self.assertEqual(sum(int(r["controls"]) for r in cases.values()), len(keys))
        self.assertEqual(563 * 12, len(keys))
        groups = {}
        for v in keys:
            size, name, key = v["size"], v["case"], v["key"]
            by = groups.setdefault(size, {})
            self.assertNotIn((name, key), by)
            by[name, key] = v
            w, h = map(int, size.split("x"))
            scene = cases[size, name]
            x, y, bw, bh = (float(v[k]) for k in ("x", "y", "width", "height"))
            self.assertGreaterEqual(min(bw, bh) / float(scene["density"]), 55.999)
            self.assertGreaterEqual(min(x - float(scene["left"]), y - float(scene["bottom"]),
                                        w - x - bw - float(scene["right"]),
                                        h - y - bh - float(scene["top"])), -.1)
            self.assertEqual(v["state"] == "off", v["motion"] == "disabled")
            rest = v["motion"] in ("locked", "disabled")
            self.assertEqual((1, 0) if rest else (.96, -3), (float(v["scale"]), float(v["down"])))
        self.assertEqual(len(groups), 12)

        def style(row):
            return tuple(row[k] for k in ("role", "chosen", "fill", "edge", "state", "motion"))

        def rect(row):
            return tuple(row[k] for k in ("x", "y", "width", "height"))

        reference = {k: style(row) for k, row in groups["1136x640"].items()}
        for size, by in groups.items():
            with self.subTest(size=size):
                self.assertEqual(reference, {k: style(row) for k, row in by.items()})
                self.assertEqual(sum(v["chosen"] == "1" for v in by.values()), 10)
                self.assertEqual(sum(v["motion"] == "disabled" for v in by.values()), 14)
                self.assertEqual([("scoop-hand", "Bin Flour")], [k for k, v in by.items() if v["motion"] == "held"])
                self.assertEqual(by["low-disabled", "Quantity 1"]["state"], "off")
                self.assertEqual(by["scoop-choose", "Recipe Croissant"]["state"], "off")
                self.assertEqual(by["once-short", "Gather other"]["state"], "off")
                self.assertEqual(by["scoop-guest", "Check other"]["state"], "on")
                for k in ("Gather other", "Bake once", "Close page"):
                    self.assertEqual(rect(by["cake-both", k]), rect(by["cake-fast", k]))
                    self.assertEqual(rect(by["cake-both", k]), rect(by["cake-return", k]))
                self.assertEqual(["off", "on", "off"], [by["cake-" + c, "Gather other"]["state"]
                                 for c in ("both", "fast", "return")])
                for c, under in (("both", "Bake once"), ("fast", "Gather other"), ("return", "Bake once")):
                    scene = "cake-" + c
                    link = by[scene, "Compare loaf"]
                    footer = by[scene, under]
                    self.assertEqual((link["role"], link["chosen"], link["state"]), ("Card", "0", "on"))
                    self.assertNotIn((scene, "Current offer"), by)
                    for axis in ("x", "width"):
                        self.assertAlmostEqual(float(link[axis]), float(footer[axis]), delta=.02)
                    lines = cases[size, scene]["lines"]
                    for text in ("남은 29초", "직접 약 28초", "직접 약 36초", "이익 21골드", "이익 6골드"):
                        self.assertIn(text, lines)
                    self.assertIn("반죽 후 잔액 " + ("13" if c == "fast" else "8") + "골드", lines)

    def test_offer_swaps_keep_the_same_type_and_geometry(self):
        rows = table("alternatives/choices.tsv")
        self.assertEqual(len(rows), 12 * 3 * 6)
        for screen in table("totals/sizes.tsv"):
            size, density = screen["screen"], float(screen["density"])
            initial = None
            for c in ("both", "fast", "return"):
                with self.subTest(size=size, scene=c):
                    labels = [r for r in rows if r["size"] == size and r["case"] == "cake-" + c]
                    self.assertEqual([r["recipe"] for r in labels], ["Melon"] * 3 + ["Cheese"] * 3)
                    self.assertEqual([r["text"] for r in labels if r["selected"] == "yes"],
                                     ["치즈빵", "직접 약 28초", "이익 6골드"] if c == "fast" else
                                     ["멜론빵", "직접 약 36초", "이익 21골드"])
                    for label in labels:
                        self.assertGreaterEqual(float(label["fontPx"]) / density, 16)
                    layout = [tuple(r[k] for k in ("text", "fontPx", "x", "y", "width", "height")) for r in labels]
                    if initial is None:
                        initial = layout
                    self.assertEqual(initial, layout)

    def test_timed_trays_reconcile_sales_and_unsold_costs(self):
        orders = table("../../../balance/order_choices.tsv")
        self.assertEqual(3108, len(orders))
        self.assertEqual(len(orders), len({tuple(r[k] for k in ("case", "day", "pose", "delayMs", "leftSec",
                                                                  "start", "decision")) for r in orders}))
        for r in orders:
            self.assertEqual(int(r["cash"]), int(r["start"]) + int(r["revenue"]) - int(r["paid"]))
            self.assertEqual(int(r["gain"]), int(r["revenue"]) - int(r["paid"]))
            self.assertLessEqual(int(r["revenue"]), int(r["limit"]))
            if r["bread"] != "None" and r["decision"] in ("Faster", "Swap", "Delegate"):
                self.assertLessEqual(int(r["budgetSec"]), int(r["leftSec"]))
                self.assertGreater(int(r["gain"]), 0)
                self.assertEqual("0", r["stock"])
        for kind, decision, offered, sales, gain in (
            ("price", "Keep", 12, 0, -84), ("price", "Regular", 12, 12, 132), ("price", "Match", 12, 12, 180),
            ("tables", "Swap", 12, 12, 60), ("tables", "Delegate", 12, 12, 60),
            ("cake", "Rushed", 540, 351, 3090), ("cake", "Swap", 44, 44, 340),
            ("cake", "Faster", 252, 252, 1836), ("cake", "Delegate", 540, 540, 7068)
        ):
            group = [r for r in orders if r["case"] == kind and r["decision"] == decision]
            self.assertEqual(len(group), 756 if kind == "cake" else 12)
            self.assertEqual(offered, sum(r["bread"] != "None" for r in group))
            self.assertEqual(sales, sum(int(r["revenue"]) > 0 for r in group))
            self.assertEqual(gain, sum(int(r["gain"]) for r in group))

    def test_receipt_and_following_tray_keep_separate_amounts_across_the_door(self):
        sizes = {r["screen"] for r in table("totals/sizes.tsv")}
        trail = capture("guests/tray")
        shop_trace.verify_tray(trail)
        sales = {step["event"]: step for step in trail}
        self.assertEqual((10, 28), tuple(sales[k + "-sold"]["sales"] for k in ("cheese", "croissant")))
        frames = table("guests/screens.tsv")
        self.assertEqual(len(frames), len(sizes) * 11)
        before = table("guests/before.tsv")
        self.assertEqual(len(before), 6)
        self.assertEqual({r["size"] for r in before}, {"1136x640", "2622x1206"})
        for size in sizes:
            by = {r["case"]: r for r in frames if r["size"] == size}
            with self.subTest(size=size):
                self.assertEqual(len(by), 11)
                self.assertEqual(sum(int(r["controls"]) for r in by.values()), 150)
                for name, row in by.items():
                    self.assertGreaterEqual(float(row["touch"]), 56)
                    self.assertGreaterEqual(float(row["contrast"]), 4.5)
                    self.assertEqual(row["wallet"], "Chip")
                    if name.startswith("auto-"):
                        self.assertNotIn("예상 구매", row["cue"])
                        self.assertNotEqual("재료 담기", row["action"])
                for kind, start, end, bread, count, receipt, cue in (
                    ("cheese", "first-sale", "next-sale", "크루아상", 1,
                     "+10골드 / 새 손님 · 삼색이", "예상 구매 1명 · 재료비 7골드"),
                    ("croissant", "second-sale", "third-order", "치즈빵", 2,
                     "+18골드 / 새 손님 · 우유", "예상 구매 2명 · 재료비 10골드")
                ):
                    self.assertEqual(receipt, by[start]["order"])
                    self.assertEqual("–", by[end]["order"])
                    cash = str(sales[kind + "-sold"]["cash"])
                    for step in (start, end):
                        self.assertEqual((cash, bread, f"{count}개", cue, "재료 담기"),
                                         tuple(by[step][k] for k in ("cash", "bread", "count", "cue", "action")))
                self.assertEqual("반죽하기 / -7골드", by["second-full"]["action"])
                self.assertEqual("목표 달성 · 8골드 받기", by["new-goal"]["reward"])
                self.assertEqual(by["first-sale"]["order"], by["new-goal"]["order"])
                for step in ("new-goal", "press", "accepted"):
                    self.assertEqual("45", by[step]["cash"])
                self.assertEqual("재료 수정", by["accepted"]["action"])
        for rows, prefix in ((before, "old-"), (frames, "")):
            for r in rows:
                if r["size"] in ("1136x640", "2622x1206"):
                    name = f'{r["size"]}-{prefix}{r["case"]}.webp'
                    content = (ROOT / "guests" / name).read_bytes()
                    self.assertEqual(hashlib.sha256(content).hexdigest(), r["webpSha256"])

    def test_guest_handoff_keeps_the_hit_target_and_only_one_held_button(self):
        frames = {(r["size"], r["case"]): r for r in table("guests/screens.tsv")}
        seen, positions = set(), {}
        roles = {"Recipes": "Secondary", "Batch": "Secondary", "Shop door": "Primary", "Order": "Card"}
        for r in table("guests/keys.tsv"):
            size, case, key = r["size"], r["case"], r["key"]
            scene = frames[size, case]
            self.assertNotIn((size, case, key), seen)
            seen.add((size, case, key))
            self.assertEqual((roles[key], "0"), (r["role"], r["chosen"]))
            motion = "button"
            if case == "press":
                motion = "held" if key == "Shop door" else "locked"
            self.assertEqual((motion, 1 if motion == "locked" else .96), (r["motion"], float(r["scale"])))
            area = tuple(float(r[k]) for k in ("x", "y", "width", "height"))
            self.assertEqual(positions.setdefault((size, key), area), area)
            x, y, w, h = area
            screen_w, screen_h = map(float, size.split("x"))
            self.assertGreaterEqual(min(w, h) / float(scene["density"]), 55.999)
            self.assertGreaterEqual(min(x - float(scene["left"]), y - float(scene["bottom"]),
                                        screen_w - x - w - float(scene["right"]),
                                        screen_h - y - h - float(scene["top"])), -.1)
        self.assertEqual({(size, case, key) for (size, case), r in frames.items()
                          for key in roles if key != "Order" or r["order"] != "–"}, seen)

    def test_order_backdrop_benchmark_alternated_with_the_same_composition(self):
        sizes = ("1136x640", "2622x1206")
        frames = table("taps/frames.tsv")
        presses = table("taps/background.tsv")
        self.assertEqual((len(frames), len(presses)), (10, 96))
        for size in sizes:
            shots = [r for r in frames if r["size"] == size]
            self.assertEqual([(r["step"], r["page"]) for r in shots], [
                ("recipes", "Prepare"), ("first", "Portions"), ("steady", "Portions"),
                ("back", "Prepare"), ("choice", "PickBread")])
            for shot in shots:
                self.assertEqual(shot["preview"], size + "-" + shot["step"] + ".webp")
                info = (ROOT / "taps" / shot["preview"]).read_bytes()
                self.assertEqual(hashlib.sha256(info).hexdigest(), shot["previewSha"])
                self.assertRegex(shot["pngSha"], "^[a-f0-9]{64}$")
                self.assertGreaterEqual(float(shot["minTouchPt"]), 56)
                self.assertGreaterEqual(float(shot["contrast"]), 4.5)
                self.assertEqual([float(shot[k]) for k in ("left", "bottom", "right", "top")],
                                 [0, 0, 0, 0] if size == sizes[0] else [186, 60, 186, 0])
            data = [r for r in presses if r["size"] == size]
            self.assertEqual(len(data), 48)
            self.assertEqual(len({r["stillSha"] for r in data}), 1)
            for i, row in enumerate(data):
                self.assertRegex(row["stillSha"], "^[a-f0-9]{64}$")
                self.assertEqual(row["button"], "Batch")
                self.assertEqual((int(row["block"]), int(row["cropped"]), int(row["sample"])),
                                 (i // 12 + 1, i // 12 % 2, i % 12 + 1))
                self.assertTrue(0 <= float(row["callbackMs"]) <= float(row["endOfFrameMs"])
                                <= float(row["readbackMs"]))
                self.assertTrue(0 < int(row["pixels"]) <= 10 * int(row["changed"]) <= 10 * int(row["pixels"]))

    def test_costs_choices_and_stock_on_the_recipe_sheet(self):
        screens = table("batch/screens.tsv")
        keys = table("batch/keys.tsv")
        self.assertEqual((len(screens), len(keys)), (240, 2520))
        self.assertEqual(len({(k["size"], k["case"], k["key"]) for k in keys}), len(keys))
        groups, devices = {}, {}
        for k in keys:
            groups.setdefault((k["size"], k["case"]), {})[k["key"]] = k
        self.assertEqual(len(groups), len(screens))
        for r in screens:
            size, step = r["size"], r["case"]
            devices.setdefault(size, {})[step] = r
            buttons = groups[size, step]
            self.assertEqual(int(r["controls"]), len(buttons))
            self.assertGreaterEqual(float(r["touch"]), 56)
            self.assertGreaterEqual(float(r["contrast"]), 4.5)
            if r["page"] == "Prepare":
                for name in ("Batch", "Recipe mode", "Close page"):
                    self.assertEqual(buttons[name]["state"], "on")
                self.assertTrue(r["batch"].endswith(" / 수량"))
            if size in ("1136x640", "2622x1206"):
                data = (ROOT / "batch" / (size + "-" + step + ".webp")).read_bytes()
                self.assertEqual(hashlib.sha256(data).hexdigest(), r["webpSha256"])
            for k in buttons.values():
                disabled = k["state"] == "off"
                self.assertEqual(k["motion"], "disabled" if disabled else "button")
                self.assertEqual(float(k["scale"]), 1 if disabled else 0.96)
                self.assertEqual(float(k["down"]), 0 if disabled else -3)
                for dim in ("width", "height"):
                    self.assertGreaterEqual(float(k[dim]) / float(r["density"]), 55.999)
        self.assertEqual(len(devices), 12)
        for size, rows in devices.items():
            self.assertEqual(len(rows), 20)
            first = rows["batch-first"]
            self.assertEqual(first["batch"], "치즈빵 / 수량")
            self.assertEqual(first["cheese"], "치즈빵 / 15골드  3개  6초")
            self.assertEqual(first["croissant"], "크루아상 / 14골드  2개  9초")
            self.assertEqual(first["cake"], "딸기 케이크 / 수업 12,000골드")
            self.assertIn("3개 15골드", rows["batch-excess"]["lines"])
            self.assertEqual(rows["batch-board"]["action"], "반죽하기 / -15골드")
            self.assertEqual([rows["batch-" + k]["cash"] for k in ("fetch", "swap", "board", "pay")],
                             ["40", "40", "40", "25"])
            self.assertEqual(rows["batch-hand"]["cheese"], "치즈빵 / 5골드  1개  6초")
            self.assertEqual(rows["batch-hand"]["croissant"], first["croissant"])
            self.assertEqual(rows["batch-price"]["croissant"], "크루아상 / 7골드  1개  9초")
            self.assertIn("무료", rows["batch-free"]["cheese"])
            self.assertEqual(rows["batch-nine"]["cake"], "딸기 케이크 / 29골드  1개  28초")
            self.assertIn("1골드 부족", rows["batch-short"]["croissant"])
            short = groups[size, "batch-short"]
            self.assertEqual((short["Recipe Cheese"]["state"], short["Recipe Croissant"]["state"]), ("on", "off"))
            self.assertEqual(sum(k["state"] == "off" for k in groups[size, "batch-full"].values()), 8)
            self.assertEqual(rows["batch-full"]["lines"].count("진열 중 2개"), 2)
            self.assertEqual(rows["batch-full"]["lines"].count("진열 중 1개"), 6)
        before = table("batch/before.tsv")
        self.assertEqual(len(before), 16)
        for r in before:
            image = ROOT / "batch" / (r["size"] + "-old-" + r["case"] + ".webp")
            self.assertEqual(hashlib.sha256(image.read_bytes()).hexdigest(), r["webpSha256"])

    def test_recipe_and_count_captions_stay_inside_their_own_button(self):
        # The ink table also has the width of the rendered string. It is not x.
        for folder, count in (("baking", 480), ("tray", 264)):
            def key(row):
                return row["size"], row["case"], row["key"]

            targets = {key(r): r for r in table(folder + "/keys.tsv")}
            captions = table(folder + "/direct.tsv")
            self.assertEqual(len(captions), count)
            for caption in captions:
                button = targets[key(caption)]
                for start, length in (("x", "width"), ("y", "height")):
                    inset = float(caption[start]) - float(button[start])
                    self.assertGreaterEqual(inset, 0, caption)
                    self.assertGreater(float(caption[length]), 0, caption)
                    self.assertLessEqual(inset + float(caption[length]), float(button[length]), caption)

    def test_five_counter_buttons_and_two_paths_to_the_same_amount(self):
        screens = table("tray/screens.tsv")
        keys = table("tray/keys.tsv")
        self.assertEqual((len(screens), len(keys)), (204, 2088))
        cases = {}
        for key in keys:
            group = cases.setdefault((key["size"], key["case"]), {})
            self.assertNotIn(key["key"], group)
            group[key["key"]] = key
        self.assertEqual(len(cases), len(screens))
        layouts, journeys = {}, {}
        bottom = ("Recipes", "Bin Flour", "Bin Milk", "Bin Egg", "Shop door")
        for r in screens:
            size, step = r["size"], r["case"][5:]
            group = cases[size, r["case"]]
            self.assertEqual(len(group), int(r["controls"]))
            self.assertGreaterEqual(float(r["contrast"]), 4.5)
            self.assertGreaterEqual(float(r["touch"]), 56)
            width, height = map(int, size.split("x"))
            for k in group.values():
                x, y, w, h = (float(k[field]) for field in ("x", "y", "width", "height"))
                self.assertGreaterEqual(min(w, h) / float(r["density"]), 55.999, k)
                self.assertGreaterEqual(x, float(r["left"]) - 0.1, k)
                self.assertGreaterEqual(y, float(r["bottom"]) - 0.1, k)
                self.assertLessEqual(x + w, width - float(r["right"]) + 0.1, k)
                self.assertLessEqual(y + h, height - float(r["top"]) + 0.1, k)
                active = k["motion"] not in ("locked", "disabled")
                self.assertEqual((float(k["scale"]), float(k["down"])), (0.96, -3) if active else (1, 0))
            if r["page"] == "Floor":
                self.assertNotIn("Batch", group)
                self.assertEqual(r["wallet"], "Chip")
                pos = [[group[k][v] for v in ("x", "y", "width", "height")] for k in bottom]
                self.assertEqual(layouts.setdefault(size, pos), pos)
            if size in ("1136x640", "2622x1206"):
                data = (ROOT / "tray" / (size + "-" + r["case"] + ".webp")).read_bytes()
                self.assertEqual(hashlib.sha256(data).hexdigest(), r["webpSha256"])
            journeys.setdefault(size, {})[step] = r

        self.assertEqual(len(layouts), 12)
        for size, journey in journeys.items():
            self.assertEqual(len(journey), 17)
            self.assertEqual(cases[size, "tray-recipes"]["Batch"]["motion"], "button")
            self.assertEqual(cases[size, "tray-amount"]["Quantity 3"]["chosen"], "1")
            self.assertEqual(cases[size, "tray-long"]["Recipes"]["motion"], "held")
            self.assertEqual(cases[size, "tray-size"]["Quantity 3"]["state"], "off")
            self.assertEqual(cases[size, "tray-resume"]["Quantity 1"]["chosen"], "1")
            self.assertEqual(journey["plan"]["recipe"], "직접 · 3개 / 치즈빵")
            self.assertEqual(journey["plan"]["cue"], "크루아상 · 자동 2개")
            self.assertEqual(journey["debit"]["recipe"], "직접 · 1개 / 치즈빵")
            self.assertEqual([journey[k]["cash"] for k in ("plan", "mixing", "timer", "held", "bill", "debit")],
                             ["35", "21", "21", "40", "40", "35"])
        for r in table("tray/before.tsv"):
            data = (ROOT / "baking" / (r["size"] + "-" + r["case"] + ".webp")).read_bytes()
            self.assertEqual(hashlib.sha256(data).hexdigest(), r["webpSha256"])

    def test_hand_sized_tray_uses_the_same_counts_and_prices_as_the_till(self):
        slips = {r["case"]: r["lines"].split(" | ") for r in table("trays/read.tsv")}
        self.assertEqual(len(slips), 62)
        self.assertEqual(slips["enter"][4], "치즈빵 3개 · 개당 10골드")
        self.assertIn("첫 판 -15", slips["enter"])
        self.assertEqual(slips["one"][4], "치즈빵 1개 · 재료비 5골드")
        self.assertIn("재료 담기", slips["one"])
        self.assertNotIn("자동 켜기", slips["one"])
        self.assertEqual(slips["earned"][4], "예상 구매 1명 · 재료비 7골드")
        self.assertEqual(slips["next-qty"][-1], "추천 1개 · 판매가 18골드 · 예상 구매 1명")
        self.assertEqual(slips["fresh"][-1], "추천 3개 · 판매가 10골드 · 예상 구매 3명")
        self.assertEqual(slips["fresh-one"][4], "치즈빵 1개 · 재료비 4골드")
        self.assertEqual(slips["funds-4"][3], "무료")
        for gold in (4, 7, 10):
            self.assertEqual(slips[f"short-{gold}"][:-1], slips[f"funds-{gold}"][:-1])
            self.assertIn(f"{15 - gold}골드가 더 필요", slips[f"short-{gold}"][-1])
        for loaf, cost, limit in (("Cheese", 5, 3), ("Croissant", 7, 3), ("Pudding", 7, 3), ("Cake", 29, 5)):
            row = slips["howmany-" + loaf]
            for count in range(1, limit + 1):
                self.assertEqual(row[count * 2: count * 2 + 2], [f"{count}개", f"{count * cost}골드"])
            self.assertIn(f"-{cost}골드", slips["bill-" + loaf])
        self.assertIn("-145골드", slips["bill-five"])
        self.assertIn("달걀 하나를 빼면", slips["conflict"][1])
        self.assertEqual(slips["corrected"][2:8], slips["batch"][2:8])
        trail = capture("trays/tray")
        shop_trace.verify_tray(trail)
        self.assertEqual([slips[s][2] for s in ("one", "full", "paid", "earned")],
                         [str(trail[i]["cash"]) for i in (0, 1, 2, 5)])
        self.assertEqual(trail[-1]["cash"], 56)
        seconds = {r["event"]: float(r["gameWallSeconds"]) for r in table("trays/journey.tsv")}
        stages = [seconds[r["event"]] for r in trail]
        self.assertTrue(all(x < y for x, y in zip(stages, stages[1:])))

    def test_tray_choice_and_locked_counts_have_equal_meaning_on_each_screen(self):
        sizes = {r["screen"]: r for r in table("totals/sizes.tsv")}
        screens = table("trays/screens.tsv")
        cases = {r["case"] for r in table("trays/read.tsv")}
        self.assertEqual({(r["size"], r["case"]) for r in screens},
                         {(s, c) for s in sizes for c in cases})
        self.assertEqual(len(screens), 12 * 62)
        self.assertEqual(sum(int(r["controls"]) for r in screens), 12 * 661)
        media = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in (ROOT / "trays").glob("*.webp")}
        self.assertEqual(len(media), 2 * 24)
        afford = {"funds-4": 1, "funds-7": 1, "funds-10": 2, "funds-15": 3,
                  "funds-999999999": 3, "conflict": 0, "corrected": 3, "batch": 3,
                  "max-0": 0, "max-1": 1, "max-5": 5}
        states = {}
        for r in screens:
            size, case = r["size"], r["case"]
            self.assertGreaterEqual(float(r["touch"]), 56)
            self.assertGreaterEqual(float(r["contrast"]), 4.5)
            self.assertEqual([float(r[k]) for k in ("left", "bottom", "right", "top")],
                             list(map(float, sizes[size]["safe"].split("/"))))
            state = int(r["enabled"]), int(r["selected"])
            self.assertEqual(states.setdefault(case, state), state)
            if case in afford:
                self.assertEqual(state, (afford[case], afford[case]))
            name = f"{size}-{case}.webp"
            if name in media:
                self.assertEqual(media.pop(name), r["webpSha256"])
        self.assertEqual(media, {})
        coords = {}
        style = {}
        present = {}
        for r in table("trays/controls.tsv"):
            size, case, key = r["size"], r["case"], r["key"]
            group = ("bowl" if case in ("conflict", "corrected") else
                     "cake" if case.startswith("max-") else "plain")
            rect = tuple(float(r[k]) for k in ("x", "y", "width", "height"))
            self.assertEqual(coords.setdefault((size, group, key), rect), rect, (size, case, key))
            self.assertGreaterEqual(min(rect[2:]) / float(sizes[size]["density"]), 55.999)
            paint = tuple(r[k] for k in ("state", "role", "chosen", "fill", "edge", "motion", "scale"))
            self.assertEqual(style.setdefault((case, key), paint), paint, (size, case, key))
            present.setdefault((case, key), set()).add(size)
            if key.startswith("Quantity "):
                index = int(key.split()[1])
                enabled, marked = states[case]
                self.assertEqual(r["role"], "Card")
                self.assertEqual(r["state"], "on" if index <= enabled else "off")
                self.assertEqual(r["chosen"], "1" if index == marked else "0")
                if index > enabled:
                    self.assertEqual(paint[-2:], ("disabled", "1.000"))
                elif not case.startswith("short-"):
                    self.assertEqual(paint[-2:], ("button", "0.960"))
        self.assertEqual(style["conflict", "Remove Egg"][0], "on")
        self.assertEqual(style["corrected", "Remove Egg"][0], "off")
        for case, count in afford.items():
            limit = 5 if case.startswith("max-") else 3
            for i in range(1, limit + 1):
                self.assertEqual(present[case, f"Quantity {i}"], set(sizes))

    def test_calendar_distinguishes_purchase_shortfall_and_the_next_loaf(self):
        sizes = {row["screen"] for row in table("totals/sizes.tsv")}
        frames = table("reserve/screens.tsv")
        keys = table("reserve/keys.tsv")
        self.assertEqual(len(frames), 12 * 29)
        self.assertEqual(len(keys), 12 * 342)
        by_frame = {(r["size"], r["case"]): r for r in frames}
        self.assertEqual(len(by_frame), len(frames))
        media = {p.name: hashlib.sha256(p.read_bytes()).hexdigest()
                 for p in (ROOT / "reserve").glob("*.webp")}
        self.assertEqual(len(media), 62)
        for r in table("reserve/before.tsv"):
            self.assertIn("원가 주의", r["lines"])
            self.assertEqual(media.pop(f"{r['size']}-old-{r['case']}.webp"), r["webpSha256"])
        by_width = {}
        for k in keys:
            frame = by_frame[k["size"], k["case"]]
            w, h = map(int, k["size"].split("x"))
            x, y, width, height = (float(k[v]) for v in ("x", "y", "width", "height"))
            self.assertGreaterEqual(min(width, height) / float(frame["density"]), 55.999)
            self.assertGreaterEqual(min(x-float(frame["left"]), y-float(frame["bottom"]),
                                        w-float(frame["right"])-x-width, h-float(frame["top"])-y-height), -.01)
            if k["key"] == "Calendar":
                self.assertEqual((k["role"], k["chosen"], k["fill"]), ("Secondary", "0", frame["fill"]))
                self.assertEqual((k["state"], float(k["scale"]), float(k["down"])), ("on", .96, -3))
                self.assertEqual(by_width.setdefault(k["size"], (x, y, width, height)), (x, y, width, height))
        self.assertEqual(set(by_width), sizes)
        for r in frames:
            self.assertGreaterEqual(float(r["touch"]), 56)
            self.assertGreaterEqual(float(r["contrast"]), 4.5)
            if r["size"] in ("1136x640", "2622x1206"):
                self.assertEqual(media.pop(f"{r['size']}-{r['case']}.webp"), r["webpSha256"])
        self.assertFalse(media)
        for size in sizes:
            def scene(case):
                return by_frame[size, "money-" + case]

            for cash in (0, 20, 21, 27, 29, 30, 32, 34, 35, 36, 999999999):
                r = scene(f"p{cash}")
                self.assertEqual(r["cash"], f"{cash:,}")
                self.assertEqual(r["fill"], "Mint500" if cash >= 35 else "Cream100")
                self.assertEqual("사면 원가" in r["calendar"], 30 <= cash < 35)
                if 30 <= cash < 35:
                    self.assertIn(f"사면 원가 {35 - cash} 부족", r["calendar"])
                price = f"{30 - cash}골드 더" if 21 <= cash < 30 else "30골드"
                self.assertIn("테이블 " + price, r["calendar"])
            for day in (9, 10, 99, 100, 1905, 9999, 10000, 10000000):
                r = scene(f"day{day}")
                self.assertIn(f"{day:,}일", r["calendar"])
                self.assertIn("사면 원가", r["calendar"])
                self.assertIn("부족 테이블 30골드", r["calendar"])
            for i, item in enumerate(("보조 화덕 280", "꽃집 창가 650", "오후 다과실 850", "영업 현황")):
                r = scene(f"max{i}")
                self.assertIn("10,000,000일", r["calendar"])
                self.assertIn(item, r["calendar"])
                self.assertEqual("사면 원가 5 부족" in r["calendar"], i < 3)
            self.assertIn("사면 원가 3 부족", scene("loaf")["calendar"])
            self.assertIn("판매 먼저", scene("sell")["calendar"])
            self.assertIn("구매 후 4골드 · 크루아상 1개에 7골드", scene("budget")["lines"])
            self.assertIn("3골드 부족 · 지금 팔면 +10골드", scene("budget")["lines"])
            self.assertEqual((scene("sell")["cash"], scene("sold")["cash"]), ("34", "44"))
            self.assertEqual(scene("sold")["fill"], "Mint500")
            self.assertNotIn("부족", scene("sold")["calendar"])

    def test_price_choices_read_as_previews_then_apply_once_at_every_width(self):
        sizes = {r["screen"] for r in table("totals/sizes.tsv")}
        names = "first higher fine prior return custom both restore demand result".split()
        expected = {("price-" + n, s) for n in names for s in sizes}
        shots = table("quotes/screens.tsv")
        self.assertEqual(len(shots), 120)
        self.assertEqual({(r["case"], r["size"]) for r in shots}, expected)
        buttons = table("quotes/keys.tsv")
        self.assertEqual(len(buttons), 924)
        chosen = {"first": "Price 0", "higher": "Price 1", "prior": "Try prior",
                  "restore": "Try prior", "demand": "Try demand", "result": "Price 0"}
        media = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in (ROOT / "quotes").glob("*.webp")}
        common = {}
        for r in shots:
            size, case = r["size"], r["case"]
            name = case.removeprefix("price-")
            self.assertGreaterEqual(float(r["touch"]), 56)
            self.assertGreaterEqual(float(r["contrast"]), 4.5)
            w, h = map(float, size.split("x"))
            keys = [k for k in buttons if (k["case"], k["size"]) == (case, size)]
            self.assertEqual(len(keys), int(r["controls"]))
            self.assertEqual(len({k["key"] for k in keys}), len(keys))
            selected = [k["key"] for k in keys if k["chosen"] == "1"]
            self.assertEqual(selected, [chosen[name]] if name in chosen else [])
            self.assertEqual(r["chosen"], chosen.get(name, "–"))
            for k in keys:
                x, y, width, height = (float(k[v]) for v in ("x", "y", "width", "height"))
                self.assertGreaterEqual(min(width, height) / float(r["density"]), 55.999)
                self.assertGreaterEqual(min(x-float(r["left"]), y-float(r["bottom"]),
                                            w-float(r["right"])-x-width, h-float(r["top"])-y-height), -.01)
                appearance = tuple(k[v] for v in ("role", "chosen", "fill", "edge", "state", "motion"))
                self.assertEqual(common.setdefault((case, k["key"]), appearance), appearance)
                if k["key"] in ("Try demand", "Try prior"):
                    self.assertEqual((k["role"], k["fill"], k["state"]), ("Secondary", "Cream100", "on"))
                    self.assertEqual((float(k["scale"]), float(k["down"])), (.96, -3))
            if r["page"] == "Price":
                self.assertIn(" | 이 빵 | ", r["lines"])
                self.assertIn(" | 가게 | ", r["lines"])
                if name in ("first", "result"):
                    self.assertIn("매출 30   ·   이익 +15 | 가게 | 추천 시 이익 26→29 (+3)", r["lines"])
            else:
                self.assertEqual(r["page"], "Tags")
                self.assertEqual(r["previous"], "10골드 / 되돌리기" if name in ("restore", "prior")
                                 else "직전 가격 / 10골드 보기")
                if name in ("both", "restore", "demand"):
                    self.assertEqual(r["demand"], "12골드 / 되돌리기" if name == "demand" else "수요 1명 / 12골드 보기")
                target = {"restore": 10, "prior": 10, "demand": 12}.get(name)
                self.assertEqual(r["apply"], f"{target}골드로 바꾸기" if target else "변경 없음")
                confirm = next(k for k in keys if k["key"] == "Apply price")
                self.assertEqual(confirm["state"], "on" if target else "off")
            if size in ("1136x640", "2622x1206"):
                self.assertEqual(media.pop(f"{size}-{case}.webp"), r["webpSha256"])
        for r in table("quotes/before.tsv"):
            self.assertEqual(media.pop(f"{r['size']}-old-{r['case']}.webp"), r["webpSha256"])
        self.assertFalse(media)

    def test_price_preview_explains_the_first_limiting_factor(self):
        slips = {r["case"]: r["lines"].split(" | ") for r in table("prices/read.tsv")}
        self.assertEqual(len(slips), 44)
        self.assertEqual(slips["tags"], slips["reset"])
        self.assertEqual(slips["reduce"], slips["unreduced"])
        self.assertEqual(slips["tags"][9:13], ["어제 예산", "12골드 보기", "수요 3명", "10골드 보기"])
        self.assertEqual(slips["trial"][9:11], ["13골드로", "되돌리기"])
        self.assertEqual(slips["afford"][11:13], ["13골드로", "되돌리기"])
        self.assertEqual(slips["afford"][4:8], ["구매 의향", "3/5명", "보충 시 이익", "18골드"])
        self.assertEqual(slips["afford"][8], "준비 2개 · 1개 더 필요 · 예산 초과 2명")
        self.assertEqual(slips["auto-paid"][4:8], ["판매 최대", "3/5명", "보충 시 이익", "18골드"])
        self.assertEqual(slips["auto-zero"][4:8], ["판매 최대", "2/5명", "원가 뺀 이익", "12골드"])
        self.assertEqual(slips["reserve"][6:8], ["원가 뺀 이익", "18골드"])
        self.assertEqual(slips["reduced"][8], "매출 +2 · 재료비 +5 · 이익 -3골드")
        for case, explanation in {
            "last-coins": "재료비 4골드 부족", "auto-full": "진열 자리 없음",
            "sample": "무료 반죽 1개 직접 요청", "auto-empty": "무료 반죽 1개 직접 요청",
            "auto-met": "목표 2개 · 판매 후 보충", "auto-one": "목표까지 1개",
            "lower": "잔액으로 1개 가능", "balance": "잔액으로 2개 가능",
            "one-open": "빈자리 1개", "two-open": "빈자리 2개", "oven-cap": "한 판 최대 3개",
            "cake-low": "재료비 24골드 부족", "empty-basket": "재료비 25골드 부족",
            "next-cake": "잔액으로 1개 가능", "auto-cake": "목표까지 2개",
        }.items():
            with self.subTest(case=case):
                self.assertEqual("보충 시 이익", slips[case][6])
                self.assertIn(explanation, slips[case][8])

    def test_price_controls_stay_put_between_a_trial_and_a_return(self):
        sizes = {r["screen"]: r for r in table("totals/sizes.tsv")}
        screens = table("prices/screens.tsv")
        cases = {r["case"] for r in table("prices/read.tsv")}
        self.assertEqual({(r["size"], r["case"]) for r in screens},
                         {(s, c) for s in sizes for c in cases})
        self.assertEqual(len(screens), 12 * 44)
        self.assertEqual(sum(int(r["controls"]) for r in screens), 12 * 332)
        media = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in (ROOT / "prices").glob("*.webp")}
        self.assertEqual(len(media), 48)
        for r in screens:
            size = r["size"]
            self.assertGreaterEqual(float(r["touch"]), 56)
            self.assertGreaterEqual(float(r["contrast"]), 4.5)
            self.assertEqual([float(r[k]) for k in ("left", "bottom", "right", "top")],
                             list(map(float, sizes[size]["safe"].split("/"))))
            name = f'{size}-{r["case"]}.webp'
            if name in media:
                self.assertEqual(media.pop(name), r["webpSha256"])
        self.assertEqual(media, {})
        coords = {}
        printed = {}
        for r in table("prices/controls.tsv"):
            size, case, name = r["size"], r["case"], r["key"]
            rect = tuple(float(r[k]) for k in ("x", "y", "width", "height"))
            self.assertEqual(coords.setdefault((size, name), rect), rect, (size, name))
            self.assertGreaterEqual(min(rect[2:]) / float(sizes[size]["density"]), 55.999)
            style = tuple(r[k] for k in ("state", "role", "chosen", "fill", "edge", "motion", "scale"))
            self.assertEqual(printed.setdefault((case, name), style), style)
            if name.startswith("Try "):
                self.assertEqual("Secondary", r["role"])
                self.assertEqual("0.960", r["scale"])
        # Reset is the first frame of the tap. The price is already back at
        # its original value while the finger still has visual feedback.
        for name in ("Try budget", "Try demand", "Apply price"):
            rested = printed["tags", name]
            motion = "held" if name == "Try demand" else rested[5]
            self.assertEqual(printed["reset", name], (*rested[:5], motion, rested[6]))
        self.assertEqual(printed["trial", "Try budget"][5], "held")
        self.assertEqual(printed["afford", "Try demand"][5], "held")
        self.assertEqual(printed["tags", "Apply price"][0], "off")
        self.assertEqual(printed["afford", "Apply price"][0], "on")

    def test_yesterdays_receipt_shows_real_charges_and_the_last_missed_loaf(self):
        cases = {r["case"]: r for r in table("review/read.tsv")}
        sizes = {r["screen"]: r["safe"] for r in table("totals/sizes.tsv")}
        views = table("review/screens.tsv")
        self.assertEqual((len(cases), len(sizes), len(views)), (84, 12, 1008))
        self.assertEqual({(r["size"], r["case"]) for r in views},
                         {(s, c) for s in sizes for c in cases})
        for r in views:
            case, size = r["case"], r["size"]
            with self.subTest(case=case, size=size):
                self.assertEqual(r["page"], cases[case]["page"])
                self.assertEqual(r["focus"], cases[case]["focus"])
                self.assertEqual([float(r[k]) for k in ("left", "bottom", "right", "top")],
                                 list(map(float, sizes[size].split("/"))))
                self.assertGreaterEqual(float(r["touch"]), 56)
                self.assertGreaterEqual(float(r["contrast"]), 4.5)
                if size in ("1136x640", "2622x1206"):
                    data = (ROOT / "review" / f"{size}-{case}.webp").read_bytes()
                    self.assertEqual(hashlib.sha256(data).hexdigest(), r["webpSha256"])
        self.assertEqual(sum(int(r["controls"]) for r in views), 401*12)
        self.assertEqual(cases["misses"]["lines"], cases["cancel-price"]["lines"])
        self.assertEqual(cases["repriced"]["lines"], cases["cancel-goal"]["lines"])
        self.assertEqual(cases["profit"]["lines"], cases["close"]["lines"])
        self.assertIn("빵값 13골드 · 예산 12골드", cases["restored"]["lines"])
        self.assertIn("오늘 12골드 · 구매 의향 0/5명", cases["restored"]["lines"])
        self.assertIn("원인별 마지막 주문", cases["misses"]["lines"])
        self.assertIn("준비 1개 · 보충 목표 2개", cases["paid-dough"]["lines"])
        self.assertIn("이전 장부에는 빵 이름이 없어요", cases["old"]["lines"])
        self.assertIn("빵 이름이 남아 있지 않아요", cases["missing-price"]["lines"])
        self.assertNotIn("가격 비교", cases["missing-price"]["lines"])
        self.assertNotIn("보충 목표 보기", cases["missing-stock"]["lines"])
        self.assertEqual(cases["automatic"]["focus"], "Review stock")
        self.assertEqual(cases["unfunded"]["focus"], "Review price")
        self.assertEqual(cases["off-menu"]["focus"], "Review price")
        self.assertIn("오늘 메뉴에 없음", cases["off-menu"]["lines"])
        for key in ("single-stock", "rivals", "cake"):
            self.assertEqual(cases[key]["focus"], "-")
        for key, amount in (("statement", "+43"), ("transfer", "+34"), ("loss-bill", "-2,148,483,847"),
                            ("surplus-bill", "+2,148,483,647"), ("transferred-bill", "-1,000,200")):
            self.assertIn(f"어제 이익  {amount}골드", cases[key]["lines"])
        for item in ("82골드", "39골드", "재료비 32골드", "급여 7골드", "팁 1골드 포함",
                     "우유 2잔 · 8골드 포함", "투자 30골드는 별도예요."):
            self.assertIn(item, cases["statement"]["lines"])
        self.assertIn("이관 조정 -9골드", cases["transfer"]["lines"])
        self.assertIn("판매 없음", cases["negative"]["lines"])
        self.assertIn("빵 재료비는 반죽을 시작한 날에 내요.", cases["negative"]["lines"])
        self.assertIn("오늘로 넘긴 빵 없음", cases["empty"]["lines"])
        self.assertIn("급여 7골드", cases["wages"]["lines"])
        self.assertIn("급여는 영업일이 바뀔 때 정산해요.", cases["wages"]["lines"])
        self.assertIn("어제 매출이 모두 이익으로 남았어요.", cases["sales"]["lines"])
        self.assertIn("어제는 매출과 영업 비용이 없었어요.", cases["nothing"]["lines"])
        self.assertIn("우유 1잔 · 4골드 포함", cases["tea"]["lines"])
        self.assertIn("팁 1골드 포함", cases["bonus"]["lines"])
        self.assertIn("직접 서빙 1명", cases["bonus"]["lines"])
        bills = [row for row in cases.values() if row["lines"].startswith("어제 이익  ")]
        self.assertEqual(len(bills), 18)
        for row in bills:
            self.assertIn("오늘로 넘긴 빵", row["lines"])
            for zero in ("팁 0골드 포함", "우유 0잔 · 0골드 포함", "급여 0골드", "직접 서빙 0명"):
                self.assertNotIn(zero, row["lines"].split(" | "))

    def test_demand_preview_and_stock_share_the_same_touch_grid(self):
        lines = {r["case"]: r["lines"].split(" | ") for r in table("review/read.tsv")}
        self.assertEqual(lines["tags"], lines["reset"])
        self.assertEqual(lines["tags"][-2:], ["돌아가기", "변경 없음"])
        self.assertEqual(lines["trial"][-2:], ["취소", "12골드로 바꾸기"])
        self.assertEqual(lines["afford"][5:8], ["3/5명", "원가 뺀 이익", "18골드"])
        self.assertEqual(lines["afford"][-1], "10골드로 바꾸기")
        self.assertIn("보유 30골드   ·   3개 구우면 15골드 필요", lines["trial-goal"])
        self.assertEqual(lines["trial-goal"][-2:], ["취소", "목표 3개로 변경"])
        self.assertEqual(lines["lower"][5:8], ["13/17명", "원가 뺀 이익", "1,532골드"])
        self.assertEqual(lines["next-cake"][5], "3/16명")
        for stop in range(10):
            amount = 84 + 12*stop
            self.assertIn("판매가 192골드" if stop == 9 else f"192 → {amount}골드", lines[f"cake-{stop}"][1])
        self.assertEqual(lines["reduce"], lines["unreduced"])
        self.assertIn("어제 예산 14골드면 1개 더 팔아도 이익은 3골드 줄어요", lines["reduce"])
        self.assertIn("매출 +2 · 재료비 +5 · 이익 -3골드", lines["reduced"])
        self.assertIn("되돌리기", lines["reduced"])
        self.assertEqual(lines["reduced"][-1], "14골드로 바꾸기")
        keys = {}
        for r in table("review/actions.tsv"):
            group = keys.setdefault((r["size"], r["case"]), {})
            self.assertNotIn(r["key"], group)
            group[r["key"]] = (r["state"], *(float(r[k]) for k in ("x", "y", "width", "height")))
        prices = ("Cheaper", "Dearer", "Selling price", "Undo price", "Apply price", "Close page")
        goals = ("Fewer loaves", "More loaves", "Target stock", "Keep target", "Set target", "Close page")
        self.assertEqual(len(keys), 12*10)
        for size in (r["screen"] for r in table("totals/sizes.tsv")):
            with self.subTest(size=size):
                self.assertEqual(keys[size, "tags"], keys[size, "reset"])
                self.assertEqual(keys[size, "cake-0"]["Cheaper"][0], "off")
                self.assertEqual(keys[size, "cake-9"]["Dearer"][0], "off")
                self.assertEqual(keys[size, "afford"]["Apply price"][0], "on")
                self.assertEqual(keys[size, "high"]["Apply price"][0], "off")
                for price, goal, enabled in (("tags", "goal", "off"), ("trial", "trial-goal", "on")):
                    for p, g in zip(prices, goals):
                        self.assertEqual(keys[size, price][p], keys[size, goal][g])
                    self.assertEqual(keys[size, price]["Apply price"][0], enabled)

    def test_the_last_customer_budget_may_not_clear_todays_orders(self):
        for mode, lower in (("historical", False), ("affordable", True)):
            sale = capture(f"review/{mode}")
            shop_trace.verify_receipt_choice(sale, lower)
            with self.assertRaises(RuntimeError):
                shop_trace.verify_receipt_choice(sale, not lower)
            self.assertEqual(sale[-1]["opening"], 66 if lower else 48)
            self.assertEqual(sale[3]["previous"]["refusedLimit"], 12)
            self.assertEqual(sale[10]["sold"][1], 3 if lower else 0)
            for event, patch in (("no-payment", {"sales": 10, "cash": 32}),
                                 ("posted", {"previous": sale[-1]["previous"]}),
                                 ("sold-today", {"completed": 6}),
                                 ("next-receipt", {"yesterdayWages": 7}),
                                 ("result", {"cash": 116, "opening": 116})):
                altered = [dict(r, **patch) if r["event"] == event else r for r in sale]
                with self.subTest(mode=mode, event=event), self.assertRaises(RuntimeError):
                    shop_trace.verify_receipt_choice(altered, lower)

    def test_full_session_markers_locate_preview_choice_and_next_receipt(self):
        for pair, keys in (
            (("historical", "affordable"), ("proposed", "posted", "first-outcome", "result")),
            (("steady", "reduce"), ("read-volume", "fewer-earnings", "chosen", "statement")),
            (("holdzero", "restock"), ("both-causes", "no-cost", "chosen", "third-profit")),
        ):
            for route in pair:
                with self.subTest(route=route):
                    timing = table(f"review/{route}-time.tsv")
                    self.assertEqual(timing[0]["event"], "ready")
                    start = float(timing[0]["videoSeconds"])
                    events = []
                    previous = -1
                    for mark in timing:
                        elapsed = float(mark["gameWallSeconds"])
                        self.assertGreaterEqual(elapsed, previous)
                        self.assertAlmostEqual(float(mark["videoSeconds"]), start+elapsed, delta=.002)
                        previous = elapsed
                        if mark["event"] in keys:
                            events.append(mark["event"])
                    self.assertEqual(tuple(events), keys)

    def test_one_extra_sale_leaves_less_bread_even_with_more_cash(self):
        lines = {r["case"]: r["lines"].split(" | ") for r in table("review/read.tsv")}
        net = []
        for mode, case, lower in (("steady", "kept", False), ("reduce", "cut", True)):
            sale = capture(f"review/{mode}")
            shop_trace.verify_margin(sale, lower)
            with self.assertRaises(RuntimeError):
                shop_trace.verify_margin(sale, not lower)
            closed = sale[-1]
            inventory = sum(closed["stock"]) + closed["count"]
            paid = closed["yesterdayMaterials"]
            earned = closed["yesterdaySales"] - paid
            self.assertEqual(lines[case][0], f"어제 이익  +{earned}골드")
            self.assertIn(f"재료비 {paid}골드", lines[case])
            self.assertEqual(lines[case][-3:-1], [f"오늘로 넘긴 빵 {inventory}개", "작업 중인 빵 포함"])
            self.assertEqual(closed["cash"], 108 if lower else 98)
            # Price the remaining inventory at day two's rates, only for
            # this pair. Both shops started with the same two of each loaf.
            self.assertEqual(closed["batch"], 2)
            saved = 4*closed["stock"][1] + 5*(closed["stock"][2]+closed["count"])
            net.append(earned+saved)
            for event, patch in (("opening", {"regulars": 0}),
                                 ("fewer-earnings", {"sales": 14, "cash": 58}),
                                 ("unchanged", {"price": [0]*len(closed["price"])}),
                                 ("guest-4", {"report": sale[8]["report"]}),
                                 ("guest-8", {"count": -1}),
                                 ("closed", {"yesterdayMaterials": paid+1}),
                                 ("readback", {"count": 0, "batch": 0})):
                altered = [dict(r, **patch) if r["event"] == event else r for r in sale]
                with self.subTest(mode=mode, event=event), self.assertRaises(RuntimeError):
                    shop_trace.verify_margin(altered, lower)
        self.assertEqual(net[1]-net[0], -3)

    def test_stock_decision_changes_only_the_next_day_and_never_refunds_paid_dough(self):
        for name, change in (("holdzero", False), ("restock", True)):
            sales = capture(f"review/{name}-sales")
            review = capture(f"review/{name}")
            till = sales[-1]
            shop_trace.verify_supply(sales, False)
            shop_trace.verify_stock_review(review, change, till)
            with self.assertRaises(RuntimeError):
                shop_trace.verify_stock_review(review, not change, till)
            self.assertEqual(review[0]["opening"], 69)
            self.assertEqual(review[-1]["yesterdaySales"], 82 if change else 40)
            self.assertEqual(review[-1]["previous"]["empty"], 0 if change else 3)
            for event, patch in (
                ("day-three", {"count": 0}),
                ("day-three", {"yesterdayMaterials": 12, "opening": 73, "cash": 73}),
                ("no-cost", {"sales": 10, "cash": 79}),
                ("chosen", {"materials": 4, "cash": 65}),
                ("chosen", {"targets": [0]*len(review[0]["targets"])}),
                ("after-first", {"price": [0]*len(review[0]["price"])}),
                ("after-first", {"sold": [0]*len(review[0]["sold"])}),
                ("day-four", {"yesterdayMaterials": review[-1]["yesterdayMaterials"]+4}),
                ("day-four", {"count": review[-2]["count"]+1}),
                ("recorded", {"yesterdayWages": 7}),
                ("recorded", {"missionGold": 8}),
            ):
                altered = [dict(r, **patch) if r["event"] == event else r for r in review]
                with self.subTest(change=change, at=event, patch=patch), self.assertRaises(RuntimeError):
                    shop_trace.verify_stock_review(altered, change, till)

    def test_each_ledger_card_matches_sales_while_turning_pages(self):
        rows = table("ledger/runs.tsv")
        by_size = {r["screen"] for r in table("totals/sizes.tsv")}
        keys = {r["case"] for r in rows}
        self.assertEqual(len(keys), 14)
        self.assertEqual(len(rows), len(keys)*len(by_size))
        self.assertEqual({(r["screen"], r["case"]) for r in rows}, {(s, k) for s in by_size for k in keys})
        shown, loaves = table("ledger/cards.tsv"), table("ledger/sales.tsv")
        self.assertEqual(len(shown), sum(int(row["cards"]) for row in rows))
        for row in rows:
            size, case = row["screen"], row["case"]
            with self.subTest(size=size, case=case):
                self.assertGreaterEqual(float(row["touch"]), 56)
                self.assertGreaterEqual(float(row["contrast"]), 4.5)
                self.assertLess(abs(float(row["centerPx"])), 1)
                items = [r for r in loaves if r["case"] == case]
                self.assertEqual(int(row["known"]), len(items))
                self.assertEqual(sum(int(i["receipts"]) for i in items)+int(row["prior"]), int(row["sales"]))
                self.assertEqual(int(row["prior"]), 545 if case == "import" else 0)
                self.assertEqual(sum(int(i["sold"]) for i in items), int(row["sold"]))
                self.assertEqual(sum(int(i["shipped"]) for i in items), int(row["shipped"]))
                self.assertEqual(int(row["served"]) - int(row["missed"]) + int(row["shipped"]), int(row["sold"]))
                for sale in items:
                    self.assertEqual(int(sale["sold"]), int(sale["counter"])+int(sale["shipped"]))

                cards = [r for r in shown if r["screen"] == size and r["case"] == case]
                start = 3*(int(row["page"]) - 1)
                self.assertEqual([c["bread"] for c in cards], [i["bread"] for i in items[start:start+3]])
                for entry, card in zip(items[start:], cards):
                    for field in ("price", "counter", "shipped", "stock", "orders", "receipts"):
                        self.assertEqual(entry[field], card[field])
                    self.assertGreaterEqual(float(card["mainPt"]), 16)
                    expected = (f"판매 {entry['counter']}개" if entry["shipped"] == "0" else
                                f"매장 {entry['counter']}   납품 {entry['shipped']}")
                    status = (f"매출 {int(entry['receipts']):,}" if row["served"] == row["visitors"]
                              else f"남은 주문 {entry['orders']}")
                    self.assertEqual(card["amount"], expected)
                    self.assertEqual(card["status"], f"진열 {entry['stock']}   {status}")
                if size in ("1136x640", "2622x1206"):
                    data = (ROOT / "ledger" / f"{size}-{case}.webp").read_bytes()
                    self.assertEqual(hashlib.sha256(data).hexdigest(), row["webpSha256"])

    def test_day_two_stock_changes_orders_without_changing_the_guest_count(self):
        sales = table("ledger/play.tsv")
        self.assertEqual([s["target"] for s in sales], ["0", "2"])
        for sale, net, empty in zip(sales, (28, 50), (3, 0)):
            a = {k: int(v) for k, v in sale.items()}
            self.assertEqual((a["opening"], a["finished"], a["empty"], a["budget"]), (45, 8, empty, 1))
            self.assertEqual(a["cash"] - a["opening"], net)
            self.assertEqual(a["revenue"] - a["costs"], net)
            self.assertEqual(10*a["cheese"] + 14*a["croissant"], a["revenue"])
            self.assertEqual(a["cheese"] + a["croissant"] + a["empty"] + a["budget"], a["finished"])
            self.assertEqual(a["bakedCheese"] - a["cheese"], a["leftCheese"])
            self.assertEqual(a["bakedCroissant"] - a["croissant"], a["leftCroissant"])

    def test_sale_buttons_show_the_whole_bill_across_every_menu(self):
        sizes = {r["screen"]: r for r in table("totals/sizes.tsv")}
        self.assertEqual({r["screen"] for r in table("counter/matrix.tsv")}, set(sizes))
        original = {"-".join(r[k] for k in ("menu", "action", "floor")): r
                    for r in table("counter/receipts.tsv")}
        data = table("totals/bills.tsv")
        self.assertEqual(12 * 52, len(data))
        for size, row in sizes.items():
            paid = {r["case"]: r for r in data if r["screen"] == size}
            self.assertEqual(set(original), set(paid))
            self.assertEqual(len(paid), int(row["payments"]))
            for prefix in ("", "detail", "price"):
                self.assertGreaterEqual(float(row[prefix + ("Touch" if prefix else "touch")]), 56)
                self.assertGreaterEqual(float(row[prefix + ("Contrast" if prefix else "contrast")]), 4.5)
            for name, ticket in paid.items():
                with self.subTest(size=size, order=name):
                    terms = original[name]
                    self.assertEqual(terms["sales"], ticket["sale"])
                    self.assertEqual(terms["sales"] + "골드", ticket["amount"])
                    self.assertEqual(terms["tag"], ticket["nextPrice"])
                    self.assertEqual(terms["delta"], ticket["cashIncrease"])
                    self.assertEqual("할인해 팔기" if terms["action"] == "high" else "세트 건네기",
                                     ticket["button"])
                    self.assertGreaterEqual(float(ticket["toLedger"]), 5)

    def test_receipt_readback_distinguishes_income_drink_cost_and_next_price(self):
        details = table("totals/detail.tsv")
        self.assertEqual(60, len(details))
        for m in table("totals/sizes.tsv"):
            seq = [r for r in details if r["screen"] == m["screen"]]
            self.assertEqual(int(m["holds"]), len(seq))
            cake, paid, tip, bread, paid2 = seq
            self.assertIn("156골드", cake["button"])
            self.assertEqual("딸기 케이크 120골드 · 우유 36골드", cake["pressed"])
            self.assertIn("192", paid["receipt"])
            self.assertEqual("매출 156 · 우유 원가 -3 · 잔액 +153", paid["pressed"])
            self.assertIn("158골드", tip["button"])
            self.assertIn("우유 36 · 팁 2", tip["pressed"])
            self.assertEqual("세트 건네기 / 14골드", bread["button"])
            self.assertEqual("치즈빵 10골드 · 우유 4골드", bread["pressed"])
            self.assertEqual("매출 14 · 우유 원가 -3 · 잔액 +11", paid2["pressed"])

    def test_specials_show_the_effect_on_both_menu_items_and_respect_stock(self):
        data = table("totals/signs.tsv")
        self.assertEqual(144, len(data))
        for m in table("totals/sizes.tsv"):
            scenarios = {r["case"]: r for r in data if r["screen"] == m["screen"]}
            self.assertEqual(int(m["signs"]), len(scenarios))
            for mode, expected in (("hand", [3, -9, 0, 1, 179, -11]), ("auto", [3, -9, 0, 0, -12, -22])):
                for index, change in enumerate(expected):
                    row = scenarios[f"{mode}-{index}"]
                    self.assertEqual(change, int(row["change"]))
                    self.assertEqual(change, int(row["after"]) - int(row["before"]))
                    restricted = mode == "auto" and index >= 3
                    self.assertEqual(str(restricted), row["limited"])
                    self.assertIn("재고·보충 이익" if restricted else "전체 이익", row["forecast"])
                    self.assertEqual(index in (1, 4, 5), "대신 추천" in row["forecast"])
                    self.assertEqual(str(int(index in (0, 1, 4))), row["checked"])
                    self.assertIn(f"({change:+d})" if change else "유지", row["forecast"])
                    outcome = "유지" if not change else f"{abs(change)}골드 " + ("증가" if change > 0 else "감소")
                    self.assertIn(outcome, row["result"])

    def test_investment_uses_free_cash_and_does_not_spend_on_hold(self):
        sizes = {m["screen"]: m for m in table("totals/calendar.tsv")}
        self.assertEqual({m["screen"] for m in table("totals/sizes.tsv")}, set(sizes))
        plans, holds = table("totals/plan.tsv"), table("totals/hold.tsv")
        self.assertEqual((156, 60), (len(plans), len(holds)))
        for size, actual in sizes.items():
            self.assertEqual("42", actual["frames"])
            self.assertGreaterEqual(float(actual["touch"]), 56)
            self.assertGreaterEqual(float(actual["contrast"]), 4.5)
            offers = {int(r["cash"]): r for r in plans if r["screen"] == size}
            self.assertEqual({9, 19, 21, 28, 30, 31, 34, 35, 37, 40, 50, 5000, 999999999}, set(offers))
            for cash, row in offers.items():
                # The next loaf costs five. A warning is not a ban on buying the table.
                self.assertEqual(str(cash >= 30), row["buy"])
                self.assertEqual("Mint500" if cash >= 35 else "Cream100", row["colour"])
                self.assertEqual(30 <= cash < 35, "원가 주의" in row["calendar"])
                if cash < 30:
                    self.assertIn(f"{30 - cash}골드 더 필요", row["explanation"])
                elif cash < 35:
                    self.assertIn(f"원가 {35 - cash}골드 부족", row["explanation"])
                else:
                    self.assertIn(f"구매 후 {cash - 30:,}골드", row["explanation"])
            start, before, after, lift, maximum = [h for h in holds if h["screen"] == size]
            self.assertEqual("40", start["wallet"])
            self.assertEqual(("28", "테이블 30골드 · 2골드 더 필요"), (before["wallet"], before["hint"]))
            self.assertEqual("테이블 30골드 · 구매 후 8골드", after["hint"])
            for row in (after, lift):
                self.assertEqual(("38", "+10골드", "분당 +10"), (row["wallet"], row["sale"], row["pace"]))
                self.assertEqual("1일 · 투자 보기 / 테이블 30골드", row["calendar"])
            self.assertEqual("–", lift["hint"])
            self.assertEqual("999,999,999", maximum["wallet"])

    def test_restore_and_clear_are_both_relative_to_keeping_the_sign(self):
        changes = {(r["screen"], r["case"]): r for r in table("totals/signs.tsv")}
        decisions = table("totals/choices.tsv")
        self.assertEqual(72, len(decisions))
        self.assertEqual({k for k in changes if k[1][-1] in "145"},
                         {(d["screen"], d["case"]) for d in decisions})
        for d in decisions:
            trial = changes[d["screen"], d["case"]]
            self.assertEqual((trial["after"], trial["before"]), (d["keep"], d["restore"]))
            for side, name, buyers, served in (("left", "restore", "buyers", "served"),
                                               ("right", "clear", "plain", "plainServed")):
                target = int(d[name])
                gain = target - int(d["keep"])
                change = f"{gain:+,}" if gain else "유지"
                self.assertIn(f"{target:,}골드 ({change})", d[side])
                due, ready = int(d[buyers]), int(d[served])
                self.assertTrue(0 <= ready <= due)
                if d["case"].startswith("auto"):
                    what = f"최대 {ready}명 판매"
                else:
                    what = f"{due - ready}개 더 굽기" if due > ready else "준비 완료" if due else "가격 확인"
                self.assertEqual(f"수요 {due}명 · {what}", d[side + "Action"])
            if d["case"] == "hand-1":
                self.assertEqual(("29", "38", "26"), (d["keep"], d["restore"], d["clear"]))
                self.assertEqual("크루아상 복원 · 예상 이익 +9골드", d["result"])

    def test_the_title_and_picture_stay_a_pair_on_both_sides(self):
        rows = table("totals/headings.tsv")
        self.assertEqual(288, len(rows))
        columns = {}
        for row in rows:
            gap, offset, width = (float(row[x]) for x in ("gapPx", "offsetPx", "picturePx"))
            self.assertGreater(gap, 0)
            self.assertLessEqual(gap, .8 * width)
            self.assertLessEqual(abs(offset), .3 * width)
            columns.setdefault(row["screen"], {}).setdefault(row["scene"], []).append(row["caption"])
        self.assertEqual(set(columns), {r["screen"] for r in table("totals/sizes.tsv")})
        for values in columns.values():
            self.assertEqual(12, len(values))
            self.assertEqual(values, columns["1136x640"])
            for scene, titles in values.items():
                self.assertEqual(2, len(titles))
                current = [n for n, label in enumerate(titles) if label.startswith("지금 · ")]
                expected = [0] if scene in ("clerk", "rest") else [1] if scene in ("digits", "default") else []
                self.assertEqual(expected, current, scene)

    def test_till_clock_excludes_prior_wages_but_keeps_the_fractional_interval(self):
        data = table("totals/wages.tsv")
        cases = {"displace", "return", "clock", "refill", "partial", "seconds",
                 "tied", "reassign", "last", "fresh"}
        self.assertEqual(120, len(data))
        for panel in table("totals/sizes.tsv"):
            parsed = {r["case"]: r for r in data if r["screen"] == panel["screen"]}
            self.assertEqual(cases, set(parsed))
            self.assertEqual("계산 이익 +7골드 · 2분 20초 급여와 같아요", parsed["clock"]["ribbon"])
            self.assertEqual("계산 이익 +7골드 · 2분 3초 급여와 같아요", parsed["partial"]["ribbon"])
            self.assertEqual("계산 이익 +7골드 · 2분 1초 급여와 같아요", parsed["seconds"]["ribbon"])
            for r in parsed.values():
                self.assertGreaterEqual(float(r["touch"]), 56)
                self.assertGreaterEqual(float(r["contrast"]), 4.5)
                working = r["next"] == "Rest"
                self.assertEqual("쿠키 · 휴식" if working else "쿠키 · 계산", r["assigned"])
                left, right = (int(r[k].split()[-1][:-2]) for k in ("left", "right"))
                gain, due, pay, time = (int(r[k]) for k in ("change", "nextWageMs", "maxWages", "thresholdMs"))
                self.assertEqual(gain, left - right if working else right - left)
                self.assertTrue(1 <= due <= 20000)
                if r["duty"] == "Pantry":
                    self.assertEqual((0, -1), (pay, time))
                    self.assertIn("급여 단가 동일", r["ribbon"])
                elif gain > pay:
                    self.assertEqual(-1, time)
                    self.assertIn(f"추가 급여 최대 {pay}골드", r["ribbon"])
                elif gain > 0:
                    self.assertEqual(due + (gain - 1) * 20000, time)
                elif gain == 0:
                    self.assertIn("같아요", r["ribbon"])
                else:
                    self.assertIn("추가 급여 없음" if working else "급여도 나가요", r["ribbon"])

    def test_fair_comparisons_leave_progress_and_profit_tradeoffs_unranked(self):
        scenes = table("totals/fair.tsv")
        stats = table("totals/fair_sizes.tsv")
        self.assertEqual({r["screen"] for r in table("totals/sizes.tsv")}, {r["screen"] for r in stats})
        self.assertEqual(12 * 13, len(scenes))
        expected = {"choice": "Change", "dear": "Change", "low": "Change",
                    "return": "Keep", "half": "Keep"}
        neutral = {"gain": "바꾸면 1개 부족 · 이익 +5골드",
                   "lose": "바꾸면 목표 가능 · 이익 -7골드",
                   "more": "부족 2→3개 · 이익 +11골드", "less": "부족 3→2개 · 이익 -25골드"}
        baseline = {}
        for size in stats:
            self.assertGreaterEqual(float(size["touch"]), 56)
            self.assertGreaterEqual(float(size["contrast"]), 4.5)
            self.assertEqual((27, 42, 13), tuple(int(size[k]) for k in ("states", "titles", "fair")))
            batch = {r["example"]: r for r in scenes if r["screen"] == size["screen"]}
            self.assertEqual(expected.keys() | neutral.keys() | {"manual", "cost", "full", "room"}, batch.keys())
            for case, row in batch.items():
                with self.subTest(screen=size["screen"], case=case):
                    copy = tuple(row[k] for k in ("current", "keep", "alternative", "change", "advice"))
                    self.assertEqual(baseline.setdefault(case, copy), copy)
                    self.assertTrue(row["current"].startswith("지금 · "))
                    self.assertTrue(row["alternative"].startswith("변경 · "))
                    self.assertEqual(expected.get(case, "Neither"), row["focus"])
                    self.assertEqual("Primary" if case in ("return", "half") else "Secondary", row["left"])
                    self.assertEqual("Primary" if case in ("choice", "dear", "low") else "Secondary", row["right"])
                    if case in neutral:
                        self.assertEqual(neutral[case], row["advice"])
                    if case == "return":
                        self.assertEqual(("전체 예상 이익 +35골드", "전체 예상 이익 +33골드",
                                          "둘 다 목표 가능 · 바꾸면 이익 -2골드"), (copy[1], copy[3], copy[4]))
        headings = table("totals/fair_titles.tsv")
        self.assertEqual(12 * 42, len(headings))
        for r in headings:
            self.assertGreater(float(r["gapPx"]), 0)
            self.assertLessEqual(float(r["gapPx"]), .8 * float(r["picturePx"]))
            self.assertLessEqual(abs(float(r["offsetPx"])), .3 * float(r["picturePx"]))

    def test_price_and_menu_recommendations_agree_with_the_replayed_orders(self):
        # Use actual sales and earnings from two runs of the same shop. The
        # present customer's payment cancels out of the discount comparison.
        for label, sales, count, distribution, conflicts in (
                ("quote", "buyers", 960, (272, 418, 270), 80),
                ("discount", "sold", 403, (83, 287, 33), 6)):
            runs = table("../../../balance/" + label + "s.tsv")
            decisions = table("../../../balance/" + label + "_choices.tsv")
            self.assertEqual((count, 2 * count), (len(decisions), len(runs)))
            highlighted = {"Keep": 0, "Change": 0, "Neither": 0}
            tradeoffs = 0
            for i, (hint, keep, change) in enumerate(zip(decisions, runs[::2], runs[1::2]), 1):
                self.assertEqual({str(i)}, {r["pair"] for r in (hint, keep, change)})
                buyers = int(change[sales]) - int(keep[sales])
                margin = int(change["realMargin"]) - int(keep["realMargin"])
                self.assertEqual((buyers, margin), (int(hint["volume"]), int(hint["margin"])))
                if buyers * margin < 0 or (buyers == 0 and margin == 0):
                    choice = "Neither"
                    tradeoffs += buyers * margin < 0
                else:
                    choice = "Change" if max(buyers, margin) > 0 else "Keep"
                self.assertEqual(choice, hint["highlight"], (label, i))
                highlighted[choice] += 1
            self.assertEqual(distribution, tuple(highlighted.values()))
            self.assertEqual(conflicts, tradeoffs)

    def test_opening_button_matches_the_batch_and_the_current_mode(self):
        matrix = table("totals/opening_sizes.tsv")
        rows = table("totals/opening.tsv")
        self.assertEqual({s["screen"] for s in table("totals/sizes.tsv")}, {s["screen"] for s in matrix})
        self.assertEqual((12, 108), (len(matrix), len(rows)))
        cases = {"seats", "lower-5", "lower-11", "lower-41", "price-80", "price-90",
                 "price-100", "started", "ready"}
        for size in matrix:
            self.assertEqual("12", size["states"])
            self.assertGreaterEqual(float(size["touch"]), 56)
            self.assertGreaterEqual(float(size["contrast"]), 4.5)
            group = {r["example"]: r for r in rows if r["screen"] == size["screen"]}
            self.assertEqual(cases, group.keys())
            for key, row in group.items():
                with self.subTest(screen=size["screen"], example=key):
                    self.assertEqual("자동 운영" if key == "started" else "직접 운영", row["mode"])
                    self.assertGreaterEqual(float(row["sizePt"]), 16)
                    if key == "started":
                        expected = ("영업 현황", "-", "-")
                    elif key == "ready":
                        expected = ("빵 건네기", "10골드", "-")
                    else:
                        count = {"lower-5": 1, "lower-11": 2}.get(key, 3)
                        price = int(key[6:]) // 10 if key.startswith("price-") else 10
                        # The trace stores a wrapped line as ' / '. On a wide
                        # header the item and unit price share a single line.
                        inline = size["screen"] in {"852x393", "1920x1080", "2360x1640"}
                        space = " · " if inline else " / "
                        expected = ("자동 켜기", f"첫 판 -{5 * count}", f"치즈빵 {count}개{space}개당 {price}골드")
                    self.assertEqual(expected, (row["action"], row["amount"], row["preview"]))

    def test_each_action_sits_under_its_own_option_even_when_neither_stands_out(self):
        sizes = table("totals/compare_sizes.tsv")
        rows = table("totals/comparison.tsv")
        self.assertEqual({s["screen"] for s in table("totals/sizes.tsv")}, {s["screen"] for s in sizes})
        self.assertEqual((12, 120), (len(sizes), len(rows)))
        decisions = {"compare-price": "Change", "compare-tomorrow": "Change",
                     "compare-none": "Neither", "compare-menu": "Change", "compare-short": "Keep",
                     "compare-filled": "Change", "discount-only": "Neither", "discount-repeat": "Change",
                     "discount-follow": "Neither", "discount-tomorrow": "Change"}
        first = {}
        for size in sizes:
            screen = size["screen"]
            self.assertEqual(("18", "10", "20"), tuple(size[k] for k in ("states", "decisions", "titles")))
            self.assertGreaterEqual(float(size["touch"]), 56)
            self.assertGreaterEqual(float(size["contrast"]), 4.5)
            g = {r["example"]: r for r in rows if r["screen"] == screen}
            self.assertEqual(decisions.keys(), g.keys())
            for k, row in g.items():
                with self.subTest(screen=screen, scene=k):
                    focus = decisions[k]
                    self.assertEqual(focus, row["focus"])
                    self.assertEqual("1" if k.startswith("compare") else "0", row["checked"])
                    self.assertGreater(float(row["gap"]), 0)
                    self.assertEqual("Primary" if focus == "Keep" else "Secondary", row["left"])
                    self.assertEqual("Primary" if focus == "Change" else "Secondary", row["right"])
                    buttons = (row["labelA"], row["labelB"])
                    self.assertEqual(first.setdefault(k, buttons), buttons)
                    if row["page"] == "Deal":
                        self.assertEqual(("이번만 깎기", "바꿔서 팔기"), buttons)
                    else:
                        self.assertIn("유지", buttons[0])
                        if k == "compare-menu":
                            self.assertEqual("치즈빵 다시 올리기", buttons[1])
                        elif k in ("compare-short", "compare-filled"):
                            self.assertEqual("기본 메뉴로 복구", buttons[1])
                        else:
                            self.assertIn("복구", buttons[1])
        titles = table("totals/compare_titles.tsv")
        self.assertEqual(240, len(titles))
        for title in titles:
            self.assertLessEqual(float(title["relativeOffset"]), .30)
            self.assertTrue(0 < float(title["relativeGap"]) <= .80)

    def test_each_daily_card_keeps_its_picture_amount_and_unit_at_every_size(self):
        pages = table("totals/daily.tsv")
        readings = table("totals/daily_type.tsv")
        self.assertEqual((48, 144), (len(pages), len(readings)))
        sizes = {s["screen"] for s in table("totals/sizes.tsv")}
        stages = {"shortcut", "accepted", "prize", "paid"}
        self.assertEqual({(s, p) for s in sizes for p in stages},
                         {(r["screen"], r["example"]) for r in pages})
        sample = {}
        for page in pages:
            key = page["example"]
            columns = tuple(page[k] for k in ("shelf", "amount", "sold", "orders", "revenue", "total"))
            self.assertEqual(sample.setdefault(key, columns), columns)
            self.assertEqual(("진열한 빵", "판매한 빵", "매출"), columns[::2])
            self.assertGreaterEqual(int(page["illustrations"]), 6)
            self.assertGreaterEqual(float(page["touch"]), 56)
            self.assertGreaterEqual(float(page["contrast"]), 4.5)
            labels = [v for v in readings if (v["screen"], v["example"]) == (page["screen"], key)]
            self.assertEqual(["1", "2", "3"], [r["position"] for r in labels])
            for i, (name, value, end) in enumerate(zip(columns[::2], columns[1::2],
                                                        (" / 12개", " / 10개", " / 210골드"))):
                label = labels[i]
                self.assertEqual((name, value), (label["name"], label["amount"]))
                self.assertTrue(value.endswith(end))
                self.assertGreaterEqual(min(float(label[k]) for k in ("labelPt", "valuePt")), 16)
        self.assertEqual(sample["prize"], sample["paid"])

    def test_navigation_is_never_mistaken_for_a_selected_pill(self):
        rows = table("totals/links.tsv")
        sizes = ("1136x640", "2622x1206")
        self.assertEqual(set(sizes), {r["screen"] for r in rows})
        common = {}
        for screen in sizes:
            entries = [r for r in rows if r["screen"] == screen]
            self.assertEqual((182, 140, 25, 7, 3, 3),
                             (len(entries), len({r["id"] for r in entries}), len({r["key"] for r in entries}),
                              sum(r["role"] == "Primary" for r in entries),
                              sum(r["state"] == "locked" for r in entries),
                              sum(r["state"] == "disabled" for r in entries)))
            controls = {}
            for r in entries:
                pair = r["id"], r["key"]
                self.assertNotIn(pair, controls)
                controls[pair] = {k: v for k, v in r.items() if k not in ("screen", "touch")}
                self.assertGreaterEqual(float(r["touch"]), 56)
                self.assertEqual("Tab", r["oldRole"])
                self.assertIn(r["state"], ("button", "disabled", "locked"))
                on = r["state"] == "button"
                apply = on and r["key"] in ("Post menu", "Post goals")
                self.assertEqual("Primary" if apply else "Secondary", r["role"])
                # Ready receipts may keep a mint reminder, including their
                # original selection rim. No choice is inferred from width.
                mint = r["previous"] == "Mint500"
                self.assertEqual("Mint500" if mint else "Cheese400" if apply else "Cream100", r["fill"])
                if r["selected"] == "1":
                    self.assertTrue(mint)
                    self.assertIn(r["key"], ("Orders 0", "Orders 1", "Today"))
                if on:
                    self.assertEqual("0.960", r["scale"])
                    self.assertNotEqual(r["colour"], r["down"])
                else:
                    self.assertEqual("1.000", r["scale"])
                    self.assertEqual(r["colour"], r["down"])
                    self.assertEqual("Training" if r["state"] == "locked" else "Post menu", r["key"])
            if not common:
                common = controls
            self.assertEqual(common, controls)

    def test_weekly_prize_stays_with_the_product_and_can_only_be_claimed_once(self):
        weekly = table("totals/weekly.tsv")
        stages = {"shortcut", "accepted", "prize", "paid"}
        devices = {r["screen"] for r in table("totals/sizes.tsv")}
        self.assertEqual(len(devices) * len(stages), len(weekly))
        self.assertEqual({(s, p) for s in devices for p in stages},
                         {(r["screen"], r["example"]) for r in weekly})
        for r in weekly:
            stage = r["example"]
            self.assertIn("하루 목표 0/3", r["day"])
            self.assertIn("7골드", r["day"])
            self.assertIn("크루아상 " + ("4" if stage in ("prize", "paid") else "0") + "/4개", r["week"])
            self.assertEqual({"prize": "장터 5골드 받기", "paid": "빵 준비"}.get(stage, "장터 메뉴 비교"), r["action"])
            self.assertIn("보상 받음" if stage == "paid" else "5골드", r["prize"])
            width = float(r["iconWidthPx"])
            self.assertGreater(width, 0)
            for key, offset in (("gapRatio", "gapPx"), ("offsetRatio", "offsetPx")):
                self.assertAlmostEqual(abs(float(r[offset])) / width, float(r[key]), places=4)
            self.assertGreater(float(r["gapPx"]), 0)
            self.assertLess(float(r["gapRatio"]), .8)
            self.assertLess(float(r["offsetRatio"]), .3)

    def test_undo_names_the_single_changed_bread_even_on_a_pressed_button(self):
        listing = table("totals/listing.tsv")
        names = dict(Cheese="치즈빵", Croissant="크루아상", Melon="멜론빵", Loaf="식빵", Cookie="바삭 쿠키",
                     Cake="딸기 케이크", Pudding="우유 푸딩", Baguette="바게트", Donut="초코 도넛")
        screens = ("568x320", "1136x640", "2622x1206")
        cases = {(s, p, k, v) for s in screens for p in ("Compare", "Reaction")
                 for k in names for v in ("True", "False")}
        self.assertEqual(len(cases), len(listing))
        self.assertEqual(cases, {(r["screen"], r["page"], r["item"], r["restore"]) for r in listing})
        for r in listing:
            name = names[r["item"]]
            self.assertEqual(name, r["bread"])
            self.assertEqual(name + (" 다시 올리기" if r["restore"] == "True" else " 메뉴에서 빼기"), r["action"])
            self.assertAlmostEqual(float(r["pressedPt"]), .96 * int(r["px"]) / float(r["density"]), places=3)
            self.assertGreaterEqual(float(r["pressedPt"]), 16)
            self.assertGreaterEqual(float(r["touch"]), 56)
            self.assertGreaterEqual(float(r["contrast"]), 4.5)

    def test_both_phones_keep_all_controls_and_mark_the_current_offer(self):
        previous = table("scenes.tsv")
        stats = table("totals/review.tsv")
        self.assertEqual([row["screen"] for row in stats], ["1136x640", "2622x1206"])
        states = table("totals/states.tsv")
        wallet = table("totals/bar.tsv")
        receipts = table("totals/counter.tsv")
        self.assertEqual((len(states), len(wallet), len(receipts)), (902, 196, 118))
        aligned = []
        for summary in stats:
            size = summary["screen"]
            frames = [r for r in states if r["screen"] == size]
            self.assertEqual(len(frames), len(previous))
            self.assertEqual([int(summary[k]) for k in ("states", "pages", "roles", "targets", "selected", "wallets")],
                             [451, 56, 3427, 3213, 171, 98])
            self.assertEqual(len({r["page"] for r in frames}), int(summary["pages"]))
            for key in ("targets", "roles", "selected", "wallets"):
                self.assertEqual(sum(int(r[key]) for r in frames), int(summary[key]))
            for key, floor in (("touch", 56), ("contrast", 4.5)):
                self.assertEqual(min(float(r[key]) for r in frames), float(summary[key]))
                self.assertGreaterEqual(float(summary[key]), floor)

            for row, old in zip(frames, previous):
                self.assertEqual((row["id"], row["source"], row["page"], row["targets"]),
                                 (old["번호"], old["파일"], old["화면"], old["조작수"]))
                self.assertRegex(row["sha256"], r"^[a-f0-9]{64}$")
                self.assertEqual(int(row["wallets"]), int(old["잔액_종류"] == "Chip"))
                self.assertEqual(int(row["selected"]), int(old["선택수"]) +
                                 int(row["page"] in ("Compare", "Till", "Fair")))
            aligned.append([tuple(r[k] for k in ("source", "page", "roles", "targets", "selected", "wallets"))
                            for r in frames])

            bar = [r for r in wallet if r["screen"] == size]
            self.assertEqual([r["id"] for r in bar], [r["id"] for r in frames if r["wallets"] == "1"])
            self.assertEqual(sum(r["label"] == "Task" for r in bar), 86)
            for r in bar:
                if r["label"] == "Task":
                    self.assertLess(abs(float(r["shiftNowPx"])), .21)
                else:
                    self.assertEqual((r["label"], r["shiftNowPx"]), ("Baking", "-"))
            old_orders = {int(r["id"]): r for r in table("counter/orders.tsv") if r["screen"] == size}
            rows = [r for r in receipts if r["screen"] == size]
            self.assertEqual([int(r["id"]) for r in rows], sorted(old_orders))
            self.assertEqual(sum(r["key"] != r["oldKey"] or r["receipt"] != old_orders[int(r["id"])]["current"]
                                 for r in rows), int(summary["copy"]))
            nearby = [(float(r["gapBefore"]), float(r["gapNow"])) for r in rows if r["gapNow"] != "-"]
            self.assertEqual(len(nearby), int(summary["near"]))
            self.assertTrue(all(second >= first >= 0 for first, second in nearby))
            self.assertEqual(sum(first < second for first, second in nearby), int(summary["widened"]))
            self.assertEqual(min(second for _, second in nearby), float(summary["gap"]))
        self.assertEqual(*aligned)

    def test_total_examples_have_full_frames_for_both_phones(self):
        # Check the actual encoded frame, so a scaled contact sheet or a
        # duplicate phone column cannot silently replace a full viewport.
        root = ROOT / "totals"
        pages = ("before after release start on two reserve milk net switch impact alternatives auto "
                 "salary refill fair gain less price short filled discount prize daily paid menu").split()
        live = ("sparse", "stocked", "current-role", "work-preview", "next-charge")
        article = (root / "README.md").read_text(encoding="utf-8")
        photos = set()
        for screen, actions, size in (("1136x640", pages, (1136, 640)),
                                      ("2622x1206", pages, (2622, 1206)),
                                      ("x11", live, (852, 393))):
            for action in actions:
                name = f"{screen}-{action}.webp"
                with self.subTest(file=name):
                    encoded = (root / name).read_bytes()
                    self.assertIn(f"]({name})", article)
                    self.assertEqual(encoded[:4] + encoded[8:16], b"RIFFWEBPVP8 ")
                    self.assertEqual(int.from_bytes(encoded[4:8], "little") + 8, len(encoded))
                    self.assertEqual(encoded[23:26], b"\x9d\x01\x2a")
                    self.assertEqual(tuple(int.from_bytes(encoded[p:p + 2], "little") & 0x3fff
                                           for p in (26, 28)), size)
                    photos.add(hashlib.sha256(encoded).digest())
        self.assertEqual(len(photos), 2 * len(pages) + len(live))

    def test_till_comparison_only_charges_after_the_next_customer(self):
        rows = capture("totals/register")
        shop_trace.verify_register(rows)
        paused = {r["event"]: r for r in rows[11:-1]}
        for event, patch in [
                ("current-role", {"cash": 0}), ("no-change", {"savedUtc": rows[-1]["savedUtc"]}),
                ("worker-rest", {"completed": 0}), ("work-preview", {"clerkSales": 0}),
                ("till-back", {"team": paused["worker-rest"]["team"]})]:
            with self.subTest(event=event), self.assertRaises(RuntimeError):
                shop_trace.verify_register([dict(r, **patch) if r["event"] == event else r for r in rows])
        for bad in [rows[:-1], rows[:-1] + [dict(rows[-2], event="next-charge")]]:
            with self.assertRaises(RuntimeError):
                shop_trace.verify_register(bad)

    def test_two_new_shops_reach_the_same_orders_with_different_stock(self):
        sparse, stocked = (capture("totals/" + slug) for slug in ("sparse", "stocked"))
        for fill, history in ((False, sparse), (True, stocked)):
            shop_trace.verify_supply(history, fill)
            with self.assertRaises(RuntimeError):
                shop_trace.verify_supply(history, not fill)
            by_event = {r["event"]: r for r in history}
            last = history[-1]
            for event, patch in [
                    ("cancelled", {"targets": [0] * 10}), ("restored", {"change": by_event["closing"]["change"]}),
                    ("next-2", {"cash": 0}), ("next-5", {"stock": [-1] * 10}),
                    ("total", {"change": dict(last["change"], receipts=last["sales"])})]:
                with self.subTest(fill=fill, event=event), self.assertRaises(RuntimeError):
                    shop_trace.verify_supply([dict(r, **patch) if r["event"] == event else r for r in history], fill)

        # Compare actual receipts, not the estimate for tomorrow or the first four guests.
        few, many = ({r["event"]: r for r in history} for history in (sparse, stocked))
        for event in ("first-1", "first-2", "first-3", "first-4", "first-5", "closing", "cancelled"):
            shop_trace.same(few[event], many[event], "day", "price", "targets", "completed", "sales",
                            "sold", "stock", "report", "change")
        shop_trace.same(few["second"], many["second"], "day", "opening", "price", "completed", "sales")
        for j in range(1, 9):
            left, right = few[f"next-{j}"], many[f"next-{j}"]
            self.assertEqual(left["sold"][1], right["sold"][1])
            self.assertEqual(left["report"]["empty"], right["sold"][2])
            self.assertEqual(left["report"]["tooDear"], right["report"]["tooDear"])
            self.assertEqual(right["sales"] - left["sales"], 14 * right["sold"][2])
        self.assertEqual(42, stocked[-1]["sales"] - sparse[-1]["sales"])
        self.assertEqual(14, stocked[-1]["change"]["receipts"] - sparse[-1]["change"]["receipts"])

    def test_first_batch_and_table_purchase_only_commit_on_release(self):
        history = capture("totals/opening")
        shop_trace.verify_opening(history)
        for index, patch in ((1, {"cash": 10, "purchases": 30}), (2, {"automatic": True}),
                             (3, {"cash": 10, "materials": 30}), (4, {"sales": 20}),
                             (5, {"completed": 3}), (6, {"tables": True}), (7, {"purchases": 60}),
                             (7, {"stock": [-1]}), (7, {"missionGold": 5})):
            altered = list(history)
            altered[index] = dict(altered[index], **patch)
            with self.subTest(index=index, patch=patch), self.assertRaises(RuntimeError):
                shop_trace.verify_opening(altered)


    def test_table_allows_either_checkout_order_but_never_an_extra_sale(self):
        sold = capture("totals/opening")
        before = sold[6]
        # Use the pre-purchase ticket and stock. The next snapshot must then
        # account for the one missing loaf as well as the ten gold.
        pending = list(sold)
        pending[7] = dict(before, event="expanded", purchases=30, tables=True, cash=before["cash"] - 30)
        shop_trace.verify_opening(pending)
        for idx, patch in ((7, {"sales": 38, "cash": before["cash"] - 20}),
                           (8, {"cash": 4, "sales": 28, "completed": 2}),
                           (8, {"completed": 4, "sales": 48, "cash": 24}),
                           (8, {"stock": before["stock"]}), (8, {"made": [0] * 9}),
                           (8, {"sold": before["sold"]}), (8, {"purchases": 60})):
            altered = list(pending)
            altered[idx] = dict(altered[idx], **patch)
            with self.subTest(index=idx, patch=patch), self.assertRaises(RuntimeError):
                shop_trace.verify_opening(altered)

    def test_counter_hold_drag_and_repeat_pay_once(self):
        rows = capture("counter/counter")
        shop_trace.verify_counter(rows)
        times = {e["event"]: float(e["gameWallSeconds"]) for e in table("counter/counter.tsv")}
        for action in ("read", "drag"):
            self.assertLess(times[action + "-down"] + .42, times[action + "-held"])
            self.assertLess(times[action + "-held"], times[action + "-up"])
            self.assertLess(times[action + "-up"], times[action + "-released"])
        self.assertLess(times["sell-at-limit-up"], times["second-contact-down"])
        self.assertLess(times["second-contact-up"], times["price-kept"])
        self.assertLess(times["price-kept"], times["next-payment"])
        self.assertEqual([0, 0, 0, 0, 0, 10, 28], [r["sales"] for r in rows])
        self.assertEqual((25, 11, 21, 39), tuple(rows[i]["cash"] for i in (0, 4, 5, 6)))

    def test_counter_rejects_early_cash_lost_tags_and_unpaid_bread(self):
        def check(index, field, value):
            row = capture("counter/counter")
            row[index][field] = value
            with self.subTest(at=index, field=field), self.assertRaises(RuntimeError):
                shop_trace.verify_counter(row)
        check(1, "sales", 10)
        check(3, "stock", [0, 2, 0] + [0] * 7)
        check(3, "made", [0, 3, 0])
        check(2, "stock", [0, 3, -1] + [0] * 7)
        check(4, "menu", 1)
        check(5, "tags", [0, 100] + [0] * 8)
        check(5, "completed", 2)
        check(6, "cash", 49)
        rows = capture("counter/counter")
        rows[1]["made"][2] = rows[1]["stock"][2] = 2
        self.assertEqual(15, rows[1]["materials"])
        with self.assertRaisesRegex(RuntimeError, "Unpaid batch"):
            shop_trace.verify_counter(rows)

    def test_payment_replay_allows_the_cook_to_charge_during_the_tap(self):
        rows = capture("counter/counter")
        for row in rows[:5]:
            self.assertEqual(0, row["made"][2])
            row.update(cash=25, materials=15)
        # Cash falls by four even though a loaf just sold for ten.
        shop_trace.verify_counter(rows)
        self.assertEqual(-4, rows[5]["cash"] - rows[4]["cash"])
        rows[2].update(cash=11, materials=29)
        with self.assertRaisesRegex(RuntimeError, "Unexpected batch"):
            shop_trace.verify_counter(rows)

    def test_a_single_discount_and_repricing_affect_different_guests(self):
        once, lower = (capture("counter/" + key) for key in ("once", "reprice"))
        for data, change in ((once, False), (lower, True)):
            shop_trace.verify_discount(data, change)
            with self.assertRaises(RuntimeError):
                shop_trace.verify_discount(data, not change)
        for i in (4, 5):
            shop_trace.same(once[i], lower[i], "cash", "sales", "sold", "made", "stock", "materials")
        self.assertEqual([10, -7, 17], [lower[-1][k] - once[-1][k] for k in ("sales", "materials", "cash")])
        self.assertEqual([1, 0], [r[-1]["report"]["tooDear"] for r in (once, lower)])
        for key in ("once", "reprice"):
            log = {r["event"]: float(r["gameWallSeconds"]) for r in table("counter/" + key + ".tsv")}
            stamps = [log[k] for k in ("quote", "same-guest", "paid", "roll", "third", "actual")]
            self.assertEqual(stamps, sorted(set(stamps)))

    def test_lifting_at_the_hold_boundary_suppresses_only_that_press(self):
        data = table("counter/touch.tsv")
        self.assertEqual(48, len(data))
        self.assertEqual(48, len({(r["test"], r["screen"], r["floor"], r["ready"]) for r in data}))
        for r in data:
            ready = r["ready"] == "1"
            previous = r["test"] == "previous"
            fail = r["test"] == "edge" or (previous and r["screen"] == "2622x1206")
            self.assertEqual(int(fail), int(r["eligible"]))
            if r["test"] in ("read", "previous"):
                self.assertEqual(str(int(not fail)), r["hint"])
                if not ready:
                    self.assertEqual(str(int(not previous)), r["clock"])
            if fail:
                self.assertEqual("Floor" if ready else "Customer", r["page"])
                self.assertEqual(10 if ready else 0, int(r["sales"]))
            else:
                self.assertEqual(("Floor", "0", "0"), (r["page"], r["completed"], r["sales"]))
                self.assertEqual(2 if ready else 0, int(r["stock"]))
                self.assertEqual("Floor" if ready else "Customer", r["tapPage"])
                self.assertEqual(10 if ready else 0, int(r["tapSales"]))
                self.assertEqual(int(ready), int(r["tapCompleted"]))
                self.assertEqual(int(ready), int(r["tapStock"]))

    def test_counter_widths_keep_budget_time_and_milk_receipt(self):
        matrix = table("counter/matrix.tsv")
        sizes = {r["screen"] for r in matrix}
        self.assertEqual(12, len(sizes))
        self.assertEqual(1080, len(matrix))
        names = {r["case"] for r in matrix}
        self.assertEqual(90, len(names))
        for size in sizes:
            rows = {r["case"]: r for r in matrix if r["screen"] == size}
            self.assertEqual(names, set(rows))
            for r in rows.values():
                self.assertGreaterEqual(float(r["touch"]), 56)
                self.assertGreaterEqual(float(r["contrast"]), 4.5)
                if "-wait-" in r["case"]:
                    self.assertIn("30초", r["order"])
                    self.assertIn("2명", r["order"])
                if "-high-" in r["case"] and not r["case"].endswith("paid"):
                    self.assertIn("예산", r["order"])
                    self.assertIn("14초", r["order"])
            for floor in "012":
                name = "cake-high-" + floor
                self.assertIn("120", rows[name]["order"])
                self.assertEqual("딸기 케이크 120골드 · 우유 36골드", rows[name + "-held"]["hint"])
                self.assertEqual(rows[name]["order"], rows[name + "-held"]["order"])
                for value in ("156", "192"):
                    self.assertIn(value, rows[name + "-paid"]["order"])

    def test_discount_receipts_match_one_bread_and_one_drink(self):
        rows = table("counter/receipts.tsv")
        self.assertEqual(52, len(rows))
        self.assertEqual(9, len({r["menu"] for r in rows}))
        keys = {(r["menu"], r["floor"], r["action"]): r for r in rows}
        self.assertEqual(len(rows), len(keys))
        for r in rows:
            self.assertEqual(1, int(r["completed"]))
            self.assertEqual(int(r["sales"]), int(r["charge"]) + int(r["milk"]))
            if r["action"] == "high":
                pair = keys[r["menu"], r["floor"], "set"]
                self.assertEqual(r["sales"], pair["sales"])
                self.assertGreater(int(r["tag"]), int(r["charge"]))
                self.assertEqual(int(r["sales"]) - 3, int(r["delta"]))

    def test_two_screen_comparisons_include_all_order_cards(self):
        scenes = {int(r["번호"]): r for r in table("scenes.tsv")}
        data = table("counter/orders.tsv")
        self.assertEqual(118, len(data))
        before = None
        for size in ("1136x640", "2622x1206"):
            by_id = {int(r["id"]): r for r in data if r["screen"] == size}
            self.assertEqual(59, len(by_id))
            self.assertIn("치즈빵", by_id[14]["current"])
            self.assertIn("2명 대기", by_id[14]["current"])
            self.assertIn("예산 8골드", by_id[15]["current"])
            self.assertIn("이번만 8", by_id[15]["added"])
            self.assertIn("16", by_id[294]["current"])
            self.assertIn("10", by_id[296]["current"].split("/")[-1])
            if before:
                self.assertEqual(before, set(by_id))
            before = set(by_id)
            for number, r in by_id.items():
                self.assertEqual(r["file"], scenes[number]["파일"])
                self.assertEqual(r["controls"], scenes[number]["조작수"])
                self.assertRegex(r["original"], "^[a-f0-9]{64}$")
                self.assertGreaterEqual(float(r["contrast"]), 4.5)
                self.assertGreaterEqual(float(r["touch"]), 56)
        photos = table("counter/photos.tsv")
        self.assertTrue({"014.webp", "015.webp", "294.webp", "296.webp",
                         "set.webp", "checkout.webp"} <= {r["file"] for r in photos})
        for row in photos:
            self.assertEqual(row["sha256"], hashlib.sha256((ROOT / "counter" / row["file"]).read_bytes()).hexdigest())

    def test_store_history_still_obeys_the_player_rules(self):
        checks = {
            "ladder": shop_trace.verify_ladder,
            "market": shop_trace.verify_market,
            "signs": shop_trace.verify_signs,
            "reopening": shop_trace.verify_returns,
            "recovery": shop_trace.verify_recovery,
            "shelf": shop_trace.verify_display,
            "waiting": shop_trace.verify_waiting,
        }
        movies = table("play.tsv")
        self.assertEqual(set(checks), {r["기록"] for r in movies})
        self.assertEqual(len(movies), len({r["원본_MP4_SHA256"] for r in movies}))
        for name, verify in checks.items():
            with self.subTest(record=name):
                data = capture(name)
                verify(data["events"] if name == "reopening" else data)
                sources = [r for r in movies if r["기록"] == name]
                self.assertEqual(5 if name == "reopening" else 1, len(sources))
                for clip in sources:
                    self.assertGreater(float(clip["마지막초"]), float(clip["첫초"]))
                    self.assertRegex(clip["원본_MP4_SHA256"], r"^[a-f0-9]{64}$")

    def test_visible_investment_amounts_and_timestamps_match_saves(self):
        snapshots, rows = capture("ladder"), table("ladder.tsv")
        self.assertEqual([r["event"] for r in snapshots], [r["장면"] for r in rows])
        costs = {name + "-bought": str(price) for name, _, price in shop_trace.LADDER}
        previous = -1
        start = float(rows[0]["영상_초"]) - float(rows[0]["HUD부터_초"])
        for snapshot, row in zip(snapshots, rows):
            with self.subTest(event=row["장면"]):
                for label, field in (("일차", "day"), ("잔액", "cash"), ("매출", "sales"),
                                     ("누적구매", "purchases"), ("누적재료비", "materials"),
                                     ("자동계산", "clerkSales"), ("지점수", "branches"),
                                     ("역_납품", "station"), ("공원_납품", "park")):
                    self.assertEqual(snapshot[field], int(row[label]))
                self.assertEqual(costs.get(row["장면"], "-"), row["이때_구매가"])
                now = float(row["HUD부터_초"])
                self.assertGreater(now, previous)
                self.assertAlmostEqual(start, float(row["영상_초"]) - now, delta=.003)
                previous = now

    def test_play_sheets_and_full_plate_digests(self):
        plates = {}
        for row in table("stills.tsv"):
            name = row["합본"]
            if name not in plates:
                plates[name] = hashlib.sha256((ROOT / name).read_bytes()).hexdigest()
            self.assertRegex(row["원본_PNG_SHA256"], r"^[a-f0-9]{64}$")
            self.assertEqual(plates[name], row["합본_WEBP_SHA256"])
        self.assertEqual(set(plates), {"expansion.webp", "branches.webp", "windows.webp",
                                      "restart.webp", "decision.webp", "restore-price.webp"})

    def test_wallet_shapes_match_for_every_balance_and_viewport(self):
        variants = {}
        for row in table("wallet.tsv"):
            screen = row["해상도"]
            case = row["묶음"]
            variants.setdefault(screen, {})
            self.assertNotIn(case, variants[screen])
            variants[screen][case] = row["잔액"], row["수익"], row["날짜"]
            self.assertEqual("Chip", row["잔액_모양"])
            self.assertEqual("Secondary", row["날짜_모양"])
            self.assertGreaterEqual(float(row["잔액_최소대비"]), 4.5)
        self.assertEqual(9, len(variants))
        self.assertEqual(14, len(variants["1136x640"]))
        self.assertIn("2622x1206", variants)
        for screen, samples in variants.items():
            self.assertEqual(variants["1136x640"], samples, screen)

    def test_gallery_keeps_the_capture_order_and_covers_every_screen(self):
        scenes = table("scenes.tsv")
        expected = [r["파일"] + "\t" + r["화면"] for r in scenes]
        at = expected.index("interface/ui-trade-mill.png\tAdvice") + 1
        counter = [f'interface/ui-shift-{r["case"]}.png\t{r["page"]}'
                   for r in table("alternatives/screens.tsv") if r["size"] == "1136x640"]
        self.assertEqual(len(counter), 58)
        expected[at:at] = counter
        # The archived price screenshot shows the old two-step route. At
        # the same point in the walk, the player now edits the goal directly.
        self.assertEqual(expected[37], "continuous/growth-loaf.png\tPrice")
        expected[37] = "continuous/growth-loaf.png\tTarget"
        cursor = expected.index("interface/ui-trade-refill-till.png\tTill") + 1
        prices = [f'interface/ui-shift-{r["scene"]}.png\t{r["page"]}'
                  for r in table("menu-pricing/screens.tsv") if r["size"] == "1136x640"
                  and r["scene"].startswith("menu-")]
        self.assertEqual(len(prices), 10)
        expected[cursor:cursor] = prices
        self.assertEqual(ui_review.capture_list(), expected)
        sheets = table("sheets.tsv")
        self.assertEqual(len(sheets), len({r["번호"] for r in sheets}))
        self.assertEqual({r["화면"] for r in scenes}, {scenes[int(s["번호"])-1]["화면"] for s in sheets})
        for i, scene in enumerate(scenes, start=1):
            self.assertEqual(str(i), scene["번호"])
            for device in ("작은", "큰"):
                self.assertGreaterEqual(float(scene[device + "_최소터치pt"]), 56)
                self.assertGreaterEqual(float(scene[device + "_대비"]), 4.5)
                gap = scene[device + "_터치사이"]
                if gap != "-":
                    self.assertGreaterEqual(float(gap), 16)
                self.assertRegex(scene[device + "_PNG_SHA256"], r"^[0-9a-f]{64}$")
        for sheet in sheets:
            scene = scenes[int(sheet["번호"]) - 1]
            self.assertEqual(sheet["파일"], scene["파일"])
            path = ROOT / f"{int(sheet['번호']):03d}.webp"
            self.assertEqual(sheet["전후비교표"], path.name)
            self.assertEqual(sheet["합본"], hashlib.sha256(path.read_bytes()).hexdigest())
        changed = {r["파일"] for r in scenes if r["작은_문구수"] != r["큰_문구수"]
                   or r["작은_그림수"] != r["큰_그림수"]}
        self.assertEqual(changed, {r["파일"] for r in table("aspects.tsv")})

    def test_wallet_price_cards_selection_and_visible_feedback_on_both_devices(self):
        groups = {}
        for row in table("buttons.tsv"):
            entries = groups.setdefault(row["파일"], {})
            self.assertNotIn(row["내부이름"], entries)
            entries[row["내부이름"]] = row
        scenes = table("scenes.tsv")
        self.assertEqual({s["파일"] for s in scenes}, set(groups))
        self.assertTrue(any("Balance" in g for g in groups.values()))
        self.assertTrue(any("Price 0" in g for g in groups.values()))
        prices = {"Price -1", "Price 0", "Price 1"}
        for scene in scenes:
            with self.subTest(file=scene["파일"]):
                items = groups[scene["파일"]]
                rows = list(items.values())
                self.assertEqual({scene["번호"]}, {r["번호"] for r in rows})
                self.assertEqual(int(scene["조작수"]), sum(r["상태"] != "표시 전용" for r in rows))
                self.assertEqual(int(scene["선택수"]), sum("선택됨" in r["상태"] for r in rows))
                self.assertLessEqual(sum(r["바탕과_기준선"].startswith("Cheese400 /")
                                         and r["반응유형"] != "knob" for r in rows), 1)
                if "Balance" in items:
                    wallet = items["Balance"]
                    self.assertEqual("Chip", scene["잔액_종류"])
                    self.assertEqual(("캡슐", "표시 전용", "Cream100 / Cream100"),
                                     (wallet["역할"], wallet["상태"], wallet["바탕과_기준선"]))
                else:
                    self.assertEqual("-", scene["잔액_종류"])
                if prices.intersection(items):
                    self.assertTrue(prices.issubset(items))
                    self.assertLessEqual(sum("선택됨" in items[k]["상태"] for k in prices), 1)
                    for key in prices:
                        self.assertEqual("카드", items[key]["역할"])
                        self.assertTrue(items[key]["바탕과_기준선"].startswith("Cream100 /"))
                for row in rows:
                    if row["반응유형"] in {"button", "knob"}:
                        self.assertNotEqual(row["누르기전"], row["누른뒤"])
                        for size in ("작은", "큰"):
                            self.assertTrue(row[size + "_터치pt와_눌림배율"].endswith("눌림 0.960"))

    def test_tiny_slips_on_either_side_of_each_jar(self):
        edges = {("Flour", "오른쪽"), ("Milk", "왼쪽"), ("Milk", "오른쪽"), ("Egg", "왼쪽")}
        expected = {(size, str(step), jar, edge, gesture)
                    for size in ("568x320", "852x393", "1136x640", "2622x1206")
                    for step in range(3) for jar, edge in edges for gesture in ("탭", "길게", "취소")}
        groups = {"변경 전": set(), "변경 후": set()}
        for item in table("edge-inputs.tsv"):
            sample = tuple(item[col] for col in ("해상도", "증축", "누른_재료", "방향", "동작"))
            group = groups[item["빌드"]]
            self.assertNotIn(sample, group)
            group.add(sample)
            with self.subTest(sample=sample, version=item["빌드"]):
                size, step, jar, side, gesture = sample
                drift = float(item["놓음X"]) - float(item["누름X"])
                self.assertAlmostEqual(drift, 4 if side == "오른쪽" else -4, delta=.02)
                self.assertEqual(item["누름Y"], item["놓음Y"])
                count = int(gesture == "탭" or (gesture == "길게" and jar != "Egg"))
                self.assertEqual(count, int(item["기대량"]))
                correct = int(item["접수량"]) == count and (not count or item["접수한_재료"] == jar)
                self.assertEqual("일치" if correct else "다름", item["판정"])
                if item["빌드"] == "변경 후":
                    self.assertTrue(correct)
        for group in groups.values():
            self.assertEqual(expected, group)

    def test_response_times_include_slow_presses_and_releases(self):
        # Keep historical misses visible. This checks the published measurement, not a new device.
        groups, fast = {}, {}
        for item in table("input-race.tsv"):
            version = item["빌드"]
            label = item["화면"]
            n = int(item["입력"])
            values = groups.setdefault((version, item["스레드"], item["회차"], label), [])
            self.assertEqual(len(values) + 1, n)
            self.assertGreaterEqual(int(item["바뀐_픽셀"]), 560)
            self.assertEqual(int(n == {"영업": 27, "설정": 18}[label]), int(item["떼서_실행"]))
            elapsed = float(item["표시까지_ms"])
            self.assertTrue(0 < elapsed < float("inf"))
            values.append(elapsed)
            pair = version, label
            fast[pair] = fast.get(pair, 0) + (elapsed < 100)
        self.assertEqual({(version, threads, run, label): count
                          for version in ("변경 전", "변경 후") for threads in ("2", "4")
                          for run in ("1", "2", "3") for label, count in (("영업", 27), ("설정", 18))},
                         {key: len(values) for key, values in groups.items()})
        self.assertEqual({("변경 전", "영업"): 151, ("변경 전", "설정"): 108,
                          ("변경 후", "영업"): 158, ("변경 후", "설정"): 108}, fast)

    def test_volume_changes_and_the_tour_cover_the_same_recording(self):
        report = capture("settings-audio")
        times = table("settings.tsv")
        sound = report["levels"]
        self.assertEqual(list(journey_settings.PHASES),
                         [r["event"] for r in times if r["event"] in sound])
        self.assertEqual(set(journey_settings.PHASES), set(sound))
        self.assertGreaterEqual(min(sound["turn-up"], sound["unmute"]) - sound["listen"], 6)
        for phase, level in sound.items():
            if phase in journey_settings.QUIET:
                self.assertLessEqual(level, -90)
            else:
                self.assertGreaterEqual(level, -67)
        stamps = {r["event"]: float(r["videoSeconds"]) for r in times}
        self.assertAlmostEqual(report["walk"]["seconds"], stamps["map-again"] - stamps["map"] + 1.2,
                               delta=.002)
        self.assertLess(report["walk"]["longestZeroFrames"], 48000 * .005)
        self.assertLess(stamps["back-to-shop"], stamps["reopen"])
        self.assertLess(stamps["reopen"], stamps["continue"])

    def test_switches_track_user_preference_while_preview_is_silent(self):
        devices = {}
        for row in table("switches.tsv"):
            subset = devices.setdefault(row["해상도"], {})
            state = row["상태"]
            self.assertNotIn(state, subset)
            subset[state] = tuple(row[key] for key in ("순서", "볼륨", "마을_음악", "전체_소리",
                                                         "미리_듣기", "표면", "누를_수_있음", "안내"))
            self.assertGreaterEqual(float(row["최소_터치pt"]), 56)
            self.assertGreaterEqual(float(row["대비"]), 4.5)
            self.assertGreaterEqual(float(row["줄_사이"]), 16)
            self.assertTrue(row["안내"].strip())
        self.assertEqual({"1136x640", "2622x1206", "568x320", "852x393", "1920x1080", "2360x1640"},
                         set(devices))
        expected = devices["1136x640"]
        self.assertEqual(13, len(expected))
        for screen, checks in devices.items():
            self.assertEqual(expected, checks, screen)
        for state in ("preview", "play-again"):
            self.assertEqual(("30%", "켜짐", "켜짐", "듣기 중지", "Mint500", "on"), expected[state][1:-1])
        for state, village, all_audio, level in (("interrupt", "꺼짐", "켜짐", "30%"),
                                                   ("no-sound", "켜짐", "꺼짐", "30%"),
                                                   ("no-both", "꺼짐", "꺼짐", "30%"),
                                                   ("no-all", "꺼짐", "꺼짐", "0%"),
                                                   ("zero", "켜짐", "켜짐", "0%")):
            self.assertEqual((level, village, all_audio, "듣기 취소", "Cream100", "on"), expected[state][1:-1])
            self.assertIn("이어", expected[state][-1])
        self.assertEqual(expected["volume-0"][1:], expected["cleared"][1:])
        self.assertEqual(("30%", "켜짐", "켜짐", "미리 듣기", "Cheese400", "on"), expected["returned"][1:-1])
