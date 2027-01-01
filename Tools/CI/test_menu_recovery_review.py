"""Check the two ways out of a blocked board, the menu hand-off and the sales ledger."""
import statistics
import unittest

from ui_review import tap_probes
from handheld_evidence import HandheldEvidence, ROOT, rows


class MenuRecoveryReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "menu-recovery"
    totals = (73, 674)
    required_pair = ("before", "quick-twice")

    def test_press_feedback_measurements(self):
        for size in ("1136x640", "2622x1206"):
            readings = tap_probes(self.proof / f"response-{size}.tsv", current=True)
            self.assertEqual(len(readings), 72)
            for button, callback, capture, changed, area, frame in readings:
                self.assertLess(float(callback), 100, (size, button))
                self.assertLess(float(frame), 100, (size, button))
                self.assertGreater(int(changed)/int(area), .8, (size, button))

    def test_same_place_is_not_a_confirmation(self):
        for size, shots in self.shots.items():
            start = self.contacts[size, "quick-view"]["Post menu"]
            center = [float(start[at]) + float(start[span])/2 for at, span in (("x", "width"), ("y", "height"))]
            for scene in ("quick-open", "quick-twice", "quick-third", "quick-target"):
                review = shots[scene]
                keys = self.contacts[size, scene]
                confirm = keys["Post goals"]
                self.assertEqual(review["page"], "Supply")
                self.assertEqual(confirm["role"], "Primary")
                self.assertEqual(review["account"], "보충 적용" if scene == "quick-target" else "목표 유지")
                self.assertEqual(keys["Recipe Croissant"]["chosen"], "1" if scene == "quick-target" else "0")
                for (at, span), point in zip((("x", "width"), ("y", "height")), center):
                    self.assertLessEqual(float(confirm[at]), point)
                    self.assertLessEqual(point, float(confirm[at]) + float(confirm[span]))
                if scene in ("quick-twice", "quick-third"):
                    self.assertEqual(review["toast"], "보충할 빵을 확인해요")
            self.assertEqual(shots["quick-sent"]["page"], "Advice")
            self.assertEqual(shots["quick-sent"]["toast"], "1종 · 목표 1개씩")

    def test_both_choice_buttons_protect_the_listed_price(self):
        for size, shots in self.shots.items():
            for name in ("normal", "full", "gap", "space", "menu", "first", "keep"):
                original = "aid-" + name
                first = shots[original]
                trial = shots[original + "-view"]
                reset = shots[original + "-undo"]
                for item in ("day", "account", "track", "requires", "keys", "selected"):
                    self.assertEqual(first[item], reset[item], (size, name, item))
                for prefix in ("", "-view", "-undo"):
                    keys = self.contacts[size, original + prefix]
                    key = keys["Compare bread"]
                    chosen = prefix == "-view"
                    self.assertEqual((key["role"], key["chosen"], key["fill"]),
                                     ("Secondary", str(int(chosen)), "Cream100"))
                    self.assertEqual("Try menu price" in keys, name in ("gap", "space", "menu") and not chosen)
                    if "Try menu price" in keys:
                        self.assertEqual(keys["Try menu price"]["chosen"], "1")
                        self.assertEqual(shots[original + prefix]["track"], "144골드 / 되돌리기")
                    bread = "Croissant" if name == "first" else "Cake"
                    self.assertEqual(keys["Recipe " + bread]["chosen"], "0" if chosen else "1")
                old = "크루아상" if name == "first" else "딸기 케이크"
                self.assertEqual(trial["requires"], old + " / 되돌리기")
            for scene in ("aid-busy", "aid-under", "aid-late-cash", "aid-another"):
                self.assertNotIn("Compare bread", self.contacts[size, scene])
            self.assertNotIn("Try menu price", self.contacts[size, "aid-another"])

    def test_prepaid_and_manual_work_take_distinct_routes(self):
        for size, shots in self.shots.items():
            for name in ("normal", "gap", "first"):
                self.assertEqual(shots["aid-" + name]["requires"], "무료 반죽 / 치즈빵")
                self.assertEqual(shots["aid-" + name + "-view"]["account"], "반죽 시작")
                self.assertEqual(shots["aid-" + name + "-sent"]["page"], "Floor")
                self.assertEqual(shots["aid-" + name + "-sent"]["toast"], "치즈빵 메뉴 · 무료 반죽 1개")
            self.assertIn("목표 0개", shots["aid-manual-sent"]["toast"])
            self.assertIn("직접 굽기", shots["aid-manual-view"]["day"])
            self.assertEqual(shots["aid-keep-view"]["account"], "메뉴 유지")
            self.assertEqual(shots["aid-keep-sent"]["toast"], "")
            for name, words in (("full", "진열 10개"), ("space", "진열 10개"),
                                ("oven", "준비 중 1개"), ("late", "내일 치즈빵 메뉴")):
                self.assertIn(words, shots["aid-" + name + "-view"]["day"])
            for name in ("pantry", "live", "cashier"):
                self.assertEqual(shots["aid-" + name]["requires"], "원가 18 / 초코 도넛")
                self.assertIn("한 개 원가 18골드", shots["aid-" + name + "-view"]["day"])
                for ending, checked in (("-offer", "0"), ("-refill", "1")):
                    key = self.contacts[size, "aid-" + name + ending]["Recipe Donut"]
                    self.assertEqual(key["chosen"], checked)
                self.assertEqual(shots["aid-" + name + "-sent"]["toast"], "초코 도넛 메뉴 · 목표 1개")
            self.assertEqual(shots["aid-pantry-back"]["requires"], "딸기 케이크 / 되돌리기")
            self.assertIn("판매 최대 0→9명", shots["aid-pantry-refill"]["day"])

    def test_comparison_charges_only_ingredients_that_reach_the_bowl(self):
        runs = [{k: v if k in ("blocked", "mode", "listed") else int(v) for k, v in r.items()}
                for r in rows(self.proof / "recovery.tsv")]
        self.assertEqual(len(runs), 400)
        origins = set()
        for no, yes in zip(runs[::2], runs[1::2]):
            for field in ("blocked", "mode", "day", "floor", "stock", "cash", "guests"):
                self.assertEqual(no[field], yes[field])
            self.assertEqual((no["swap"], yes["swap"]), (0, 1))
            origins.add((yes["blocked"], yes["day"], yes["floor"], yes["mode"]))
            self.assertEqual(no["listed"], no["blocked"])
            self.assertNotEqual(yes["listed"], yes["blocked"])
            for field in ("sold", "sales", "materials", "net", "firstMs"):
                self.assertEqual(no[field], 0)
            self.assertGreater(yes["sold"], 0)
            self.assertLessEqual(yes["sold"], yes["buyers"])
            self.assertLessEqual(yes["buyers"], yes["guests"])
            self.assertEqual(yes["net"], yes["sales"] - yes["materials"])
            self.assertEqual(yes["sales"], yes["sold"] * yes["price"])
            self.assertTrue(0 < yes["firstMs"] < yes["elapsedMs"])
            self.assertTrue(0 <= yes["left"] <= (10 if yes["floor"] else 6))
            self.assertLessEqual(yes["bill"], yes["cash"])
            self.assertEqual(yes["mill"], int(yes["mode"] == "empty"))
            if yes["stock"]:
                self.assertEqual((yes["bill"], yes["listed"], yes["firstMs"]), (0, "Cheese", 3000))
        self.assertEqual(len(origins), 200)
        self.assertEqual([sum(r[k] for r in runs[1::2]) for k in ("sold", "sales", "materials", "net")],
                         [1350, 20826, 7366, 13460])
        self.assertEqual(statistics.median(r["firstMs"] for r in runs[1::2]), 11400)
