"""Compare real checkout frames, pointer feedback and both futures of the same sale."""
from collections import Counter, defaultdict
import re
import unittest

from handheld_evidence import HandheldEvidence, ROOT, rows


class DiscountChoiceReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "discount-choice"
    totals = (30, 90)
    required_pair = ("before", "deal-13")
    metrics = ("page", "keys", "primary", "selected", "title", "paymentNow", "extras", "period",
               "keepProfit", "keepTag", "keepDemand", "changeProfit", "changeTag", "changeDemand",
               "note", "holding", "art")
    choices = ("Sell once", "Change tag and sell")

    def test_holding_either_option_changes_only_the_hint_and_the_feedback(self):
        for size, shots in self.shots.items():
            for n in range(1, 31, 3):
                scene = f"deal-{n:02}"
                base = shots[scene]
                first = self.contacts[size, scene]
                self.assertEqual(set(first), {"Close page", *self.choices})
                self.assertEqual((base["page"], base["selected"], base["holding"]), ("Deal", "0", ""))
                self.assertTrue(all(k["motion"] == "button" and k["chosen"] == "0" for k in first.values()))
                self.assertIn("꾹 눌러 매출과 재료비 보기", base["period"])
                left, right = (first[k] for k in self.choices)
                self.assertLess(float(left["x"]), float(right["x"]))
                for axis in ("width", "height", "y"):
                    self.assertAlmostEqual(float(left[axis]), float(right[axis]), delta=.1)
                for i, key in enumerate(self.choices):
                    reading = f"deal-{n+i+1:02}"
                    shot = shots[reading]
                    self.assertEqual(shot["holding"], key)
                    for field in self.metrics:
                        if field not in ("holding", "note"):
                            self.assertEqual(shot[field], base[field], (size, reading, field))
                    label, profit = (("유지", "keepProfit"), ("변경", "changeProfit"))[i]
                    match = re.fullmatch(label + r"  ·  매출 (\d+) · 재료비 (\d+) · 이익 (-?\d+)골드", shot["note"])
                    self.assertIsNotNone(match, shot["note"])
                    gross, costs, net = map(int, match.groups())
                    self.assertEqual(gross-costs, net)
                    self.assertEqual(shot[profit], f"예상 이익 {net}골드")
                    controls = self.contacts[size, reading]
                    self.assertEqual(first.keys(), controls.keys())
                    for name, b in controls.items():
                        for field in ("x", "y", "width", "height", "role", "chosen", "fill", "edge"):
                            self.assertEqual(b[field], first[name][field])
                        self.assertEqual(b["motion"], "held" if name == key else "locked")
                    self.assertEqual(float(controls[key]["scale"]), .96)
                    self.assertNotEqual(first[key]["idle"], controls[key]["idle"])
                    self.assertEqual(first[key]["pressed"], controls[key]["idle"])

    def test_this_guest_pays_once_tomorrow_and_the_tip_stay_separate(self):
        shots = self.shots["1136x640"]
        self.assertTrue(shots["deal-07"]["period"].startswith("내일 같은 빵 주문 7건"))
        self.assertEqual(shots["deal-07"]["paymentNow"], "결제 12골드")
        self.assertEqual(shots["deal-07"]["changeProfit"], "예상 이익 8골드")
        self.assertIn("1개 더 팔아도 이익은 1골드 줄어요", shots["deal-13"]["note"])
        self.assertEqual(shots["deal-16"]["changeDemand"], "수요 3명 · 최대 2개")
        for n, tip in ((25, 0), (28, 2)):
            shot = shots[f"deal-{n}"]
            self.assertEqual(shot["extras"], "빵 120 · 우유 36" + (" · 팁 2" if tip else ""))
            self.assertEqual(shot["paymentNow"], f"결제 {156+tip}골드")
            self.assertEqual(shot["changeProfit"], "예상 이익 479골드")
            self.assertIn("매출 588 · 재료비 109", shots[f"deal-{n+2}"]["note"])

    def test_same_sale_two_prices_explain_the_highlight_in_the_player(self):
        pairs = defaultdict(dict)
        played = rows(self.proof / "discounts.tsv")
        policy = rows(self.proof / "discount_choices.tsv")
        self.assertEqual((len(played), len(policy)), (806, 403))
        for r in played:
            self.assertEqual((r["sold"], r["realMargin"]), (r["covered"], r["margin"]))
            self.assertLessEqual(int(r["sold"]), int(r["buyers"]))
            self.assertEqual(int(r["requests"]), sum(int(r[k]) for k in ("sold", "refused", "empty")))
            self.assertGreaterEqual(min(int(r[k]) for k in ("cash", "left")), 0)
            pairs[int(r["pair"])][int(r["change"])] = r
        self.assertEqual(set(pairs), set(range(1, 404)))
        self.assertEqual(Counter(int(r["quotedDay"])-int(r["day"]) for r in played), {0: 572, 1: 234})
        self.assertEqual(sum(int(r["buyers"]) > int(r["sold"]) for r in played), 138)
        self.assertEqual({int(c["pair"]) for c in policy}, set(pairs))
        self.assertEqual(Counter(c["highlight"] for c in policy), {"Keep": 83, "Change": 287, "Neither": 33})
        scene_for_pair = {87: 13, 4: 16, 1: 19}
        for c in policy:
            pair = int(c["pair"])
            keep, change = pairs[pair][0], pairs[pair][1]
            for field in ("bread", "day", "done", "payment", "quotedDay", "requests"):
                self.assertEqual(keep[field], change[field])
            volume, gain = (int(change[k])-int(keep[k]) for k in ("sold", "realMargin"))
            self.assertEqual((volume, gain), (int(c["volume"]), int(c["margin"])))
            label = "Neither"
            if volume or gain:
                if min(volume, gain) >= 0:
                    label = "Change"
                elif max(volume, gain) <= 0:
                    label = "Keep"
            self.assertEqual(label, c["highlight"])
            if pair not in scene_for_pair:
                continue
            n = scene_for_pair[pair]
            scene = f"deal-{n}"
            shot = self.shots["1136x640"][scene]
            controls = self.contacts["1136x640", scene]
            primary = [k for k, b in controls.items() if b["role"] == "Primary"]
            self.assertEqual(primary, [] if label == "Neither" else [self.choices[int(label == "Change")]])
            self.assertEqual(shot["paymentNow"], f'결제 {keep["payment"]}골드')
            for i, (name, r) in enumerate((("keep", keep), ("change", change))):
                self.assertEqual(shot[name+"Profit"], f'예상 이익 {r["realMargin"]}골드')
                self.assertEqual(shot[name+"Demand"], f'수요 {r["buyers"]}명 · 최대 {r["sold"]}개')
                detail = self.shots["1136x640"][f"deal-{n+1+i}"]["note"]
                self.assertIn(f'매출 {r["receipts"]} ·', detail)
