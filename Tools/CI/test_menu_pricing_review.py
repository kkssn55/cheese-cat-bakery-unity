"""Check the real menu, refill and receipt captures and their matching trading runs."""
import statistics
import unittest

from handheld_evidence import HandheldEvidence, ROOT, rows


class MenuPricingReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "menu-pricing"
    totals = (39, 353)
    required_pair = ("after", "menu-together")

    def test_one_style_for_price_comparisons_and_independent_refill_selection(self):
        for size, screens in self.shots.items():
            for name in ("high", "trial", "reset", "manual", "together", "back", "reopened"):
                scene = "menu-" + name
                keys = self.contacts[size, scene]
                button = keys["Try menu price"]
                active = name in ("trial", "manual", "together", "back")
                self.assertEqual((button["role"], button["chosen"], button["fill"]),
                                 ("Secondary", str(int(active)), "Cream100"))
                self.assertEqual(screens[scene]["track"], "144골드 / 되돌리기" if active else "수요 4명 / 144골드 보기")
                self.assertEqual(keys["Recipe Cake"]["chosen"], "0" if name == "manual" else "1")
                action = "Post goals" if name in ("manual", "together") else "Post menu"
                self.assertEqual(keys[action]["role"], "Primary")
            self.assertEqual(screens["menu-manual"]["account"], "가격 적용")
            self.assertEqual(screens["menu-together"]["account"], "함께 적용")
            self.assertEqual(screens["menu-applied"]["toast"], "딸기 케이크 144골드 · 목표 1개")
            self.assertEqual(screens["bid-rows-priced"]["toast"], "딸기 케이크 144골드 · 목표 10개")
            self.assertNotIn("Try menu price", self.contacts[size, "bid-edge-added"])
            self.assertEqual(self.contacts[size, "bid-edge-cleared"]["Try menu price"]["chosen"], "0")

    def test_no_profit_promise_without_a_way_to_bake(self):
        for size, screens in self.shots.items():
            for name, reason in (
                ("menu-high", "192골드 수요 0명"), ("menu-trial", "목표 0개"),
                ("menu-cash", "재료비 26골드 부족"), ("menu-room", "진열 공간 필요"),
                ("bid-edge-gap", "재료비 26골드 부족"), ("bid-edge-sample", "무료 반죽으로 시작"),
                ("bid-edge-space", "진열 공간 필요"), ("bid-edge-stock", "목표 0개"),
                ("bid-edge-manual", "직접 4개 굽기"), ("bid-edge-closing", "내일 192→144골드"),
                ("menu-manual", "빵을 눌러 보충"),
            ):
                word = screens[name]["day"]
                self.assertIn(reason, word, (size, name))
                self.assertNotIn("이익", word, (size, name))
            self.assertIn("판매 이익 +472", screens["menu-together"]["day"])

    def test_price_trials_use_the_same_start_and_balance_the_books(self):
        sample = [{k: int(v) if k != "bread" else v for k, v in row.items()}
                  for row in rows(self.proof / "board.tsv")]
        self.assertEqual(len(sample), 1080)
        matched = []
        for original, offer in zip(sample[::2], sample[1::2]):
            for field in ("bread", "day", "floor", "cash", "bill", "goal", "guests"):
                self.assertEqual(original[field], offer[field])
            self.assertEqual((original["tag"], original["buyers"], original["sold"]), (160, 0, 0))
            self.assertLess(offer["tag"], original["tag"])
            self.assertGreater(offer["buyers"], 0)
            for case in (original, offer):
                self.assertEqual(case["sales"] - case["materials"], case["net"])
                self.assertGreaterEqual(case["cash"] + case["net"], 0)
                self.assertGreaterEqual(case["reserved"], 0)
            if offer["goal"] > 0 and offer["cash"] >= offer["bill"]:
                self.assertEqual(offer["sold"], offer["buyers"])
                self.assertGreater(offer["firstMs"], 0)
                matched.append(offer)
            else:
                self.assertEqual((offer["sold"], offer["firstMs"], offer["net"]), (0, 0, 0))
        self.assertEqual(len(matched), 216)
        self.assertEqual(sum(case["sold"] for case in matched), 612)
        self.assertEqual(sum(case["net"] for case in matched), 24257)
        self.assertEqual(statistics.median(case["firstMs"] for case in matched), 53250)
