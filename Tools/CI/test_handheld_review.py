"""Replay committed Unity evidence without a display, image library or player."""
import csv
import hashlib
import json
from pathlib import Path
import unittest

import journey_settings
import shop_trace
import ui_review


ROOT = Path(__file__).resolve().parents[2] / "docs" / "renders" / "interface" / "handheld"


def table(name):
    with (ROOT / name).open(encoding="utf-8-sig", newline="") as source:
        return list(csv.DictReader(source, delimiter="\t"))


def capture(name):
    return json.loads((ROOT / (name + ".json")).read_text(encoding="utf-8-sig"))


class HandheldReview(unittest.TestCase):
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
        self.assertEqual(ui_review.capture_list(), [r["파일"] + "\t" + r["화면"] for r in scenes])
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
