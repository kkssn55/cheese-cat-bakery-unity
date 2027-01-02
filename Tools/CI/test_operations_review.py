"""Keep the shop shortcuts and the first baking bill legible on every screen."""
import unittest
from collections import defaultdict

from handheld_evidence import HandheldEvidence, ROOT, rows


class OperationReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "operations"
    totals = (81, 351)
    required_pair = ("after", "extra-sent")

    def test_each_checked_card_is_a_working_shortcut(self):
        for size, shots in self.shots.items():
            for scene, sold in (("all", "0/8"), ("extra-sent", "3/8"), ("extra-park-changed", "3/7")):
                self.assertEqual(shots[scene]["selected"], "3")
                for key in ("Grow Floor", "Grow Staff", "Grow Branch"):
                    card = self.contacts[size, scene][key]
                    self.assertEqual((card["state"], card["chosen"], card["motion"]), ("on", "1", "button"))
                if size == "1136x640":
                    self.assertIn("납품 "+sold+"개", shots[scene]["example"])
            self.assertEqual(shots["extra-sent"]["wallet"], "보유 1,378골드")
            self.assertEqual(shots["extra-sent"]["wallet"], shots["extra-park-changed"]["wallet"])
        phone = self.shots["1136x640"]
        for word in ("메뉴판 편집", "업무 배치", "급여와 피로", "빵 보내기", "공원점 계약"):
            self.assertIn(word, phone["extra-sent"]["example"])
        self.assertIn("계산 · 재료", phone["team"]["example"])
        self.assertIn("기본 메뉴", phone["extra-cancel"]["example"])
        self.assertIn("메뉴 1/7종", phone["extra-confirmed"]["example"])

    def test_goal_preview_does_not_change_price_or_select_a_neighbour(self):
        self.assertIn("192 · 목표 10개", self.shots["1136x640"]["rows-pick"]["example"])
        for size, shots in self.shots.items():
            for count in (1, 2, 3, 4, 6, 7):
                for action, selected in (("open", "0"), ("marked", "1")):
                    scene = f"rows-{count}-{action}"
                    shot = shots[scene]
                    self.assertEqual((shot["page"], int(shot["keys"]), shot["selected"]), ("Supply", count+2, selected))
                    self.assertEqual(self.contacts[size, scene]["Recipe Cake"]["chosen"], selected)
                    if size == "1136x640":
                        self.assertIn("192 · 목표 "+selected+"개", shot["example"])

    def test_can_pay_and_can_bake_are_different_questions(self):
        phone = self.shots["1136x640"]
        for coins, active, role in ((299, "off", "Secondary"), (300, "on", "Secondary"),
                                     (310, "on", "Secondary"), (311, "on", "Primary")):
            before = self.contacts["1136x640", f"melon-{coins}"]["Learn"]
            held = self.contacts["1136x640", f"melon-{coins}-hold"]["Learn"]
            self.assertEqual((before["state"], before["role"]), (active, role))
            self.assertEqual(held["motion"], "disabled" if active == "off" else "held")
            self.assertNotEqual(before["idle"], held["idle"])
            for metric in ("x", "y", "width", "height", "role"):
                self.assertEqual(held[metric], before[metric])
        for scene, words in (("melon-299", "1골드 부족"), ("melon-299-hold", "첫 빵 재료비로 11골드"),
                             ("melon-300", "첫 빵 재료비 11골드 부족"), ("melon-310", "첫 빵 재료비 1골드 부족"),
                             ("melon-311", "16개 팔면"), ("extra-closing-0", "15개 팔면"),
                             ("extra-closing-1", "급여 후 0골드"), ("price-Cake-funded", "수업료 회수 132개"),
                             ("check-20-invest", "오늘 4개 팔면 예상 이익 +26골드")):
            self.assertIn(words, phone[scene]["example"])
        self.assertEqual(phone["check-455-block"]["toast"], "보유 455골드 · 다른 창가와 비교해요.")

    def test_lesson_days_reconcile_and_count_all_price_and_cash_cases(self):
        trials = defaultdict(list)
        for row in rows(self.proof / "lessons.tsv"):
            q = {k: int(v) for k, v in row.items() if k != "bread"}
            margin = q["base"] - q["cost"]
            self.assertEqual(q["pieces"], (q["fee"]+margin-1)//margin)
            self.assertEqual(q["cash"], q["reserve"]+q["sales"]-q["materials"])
            self.assertEqual(q["gap"], max(0, q["firstBill"]-q["reserve"]))
            self.assertLessEqual(q["sold"], q["visits"])
            self.assertEqual(q["sold"] > 0, q["firstMs"] > 0)
            self.assertLessEqual(q["breakEvenMs"], q["elapsedMs"])
            if q["reserve"] == 0:
                self.assertEqual((q["sold"], q["cash"], q["materials"]), (0, 0, 0))
            key = (row["bread"], q["day"], q["floor"], q["reserve"], q["goal"], q["tag"])
            trials[key].append(q)
        self.assertEqual(len(trials), 960)
        for trial in trials.values():
            self.assertEqual([x["days"] for x in trial], [1, 2, 3])
            self.assertLess(trial[0]["elapsedMs"], trial[1]["elapsedMs"])
            self.assertLess(trial[1]["elapsedMs"], trial[2]["elapsedMs"])
        bank = [v[-1] for v in trials.values() if v[-1]["gap"] == 0]
        self.assertEqual(len(bank), 576)
        for price, count in ((80, 4188), (100, 3180), (120, 1512), (160, 0)):
            self.assertEqual(sum(q["sold"] for q in bank if q["tag"] == price), count)
