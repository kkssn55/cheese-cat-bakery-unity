"""Check expansion and invoice records captured from the Unity player."""
import unittest

from handheld_evidence import HandheldEvidence, ROOT


class GrowthReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "growth"
    totals = (102, 480)
    required_pair = ("after", "gain-ticket")

    def test_wallet_and_receipt_agree_on_press_and_after_dismissal(self):
        costs = {"000": 120, "100": 100, "110": 240, "111": 260, "211": 200, "221": 440, "gear": 45}
        for screen in self.shots.values():
            for scene in ("000-120", "100-250", "110-1000", "111-2000", "211-200",
                          "221-440", "221-1487", "gear-70", "gear-999999999"):
                tier, cash = scene.split("-")
                price = costs[tier]
                self.assertEqual(screen[scene]["wallet"], f"보유 {int(cash):,}골드")
                for step in ("paid", "paying", "next"):
                    shot = screen[scene+"-"+step]
                    self.assertEqual(shot["wallet"], f"보유 {int(cash)-price:,}골드")
                    if step == "next":
                        self.assertFalse(shot["toast"])
                    else:
                        self.assertTrue(shot["toast"].endswith(f"-{price}골드"))
                    if tier != "gear":
                        self.assertEqual(shot["day"], "두 지점 모두 영업 중" if tier == "221" else "오늘은 확장을 마쳤어요")

    def test_follow_first_reachable_estimate_and_compare_money_without_buying(self):
        phone = self.shots["1136x640"]
        for stage in ("000", "100", "110", "111", "211"):
            start = "lock-"+stage+"-"
            needed = "채용 견적" if stage in ("100", "211") else "증축 견적"
            self.assertEqual(phone[start+"ask"]["requires"], needed)
            self.assertEqual(phone[start+"step"]["track"], "달력에 표시")
            self.assertEqual(phone[start+"track"]["track"], "목표 해제")
            self.assertEqual(phone[start+"step"]["account"], phone[start+"track"]["account"])
            self.assertEqual(phone[start+"back"]["requires"], needed)
        for coins in (20, 45):
            start = f"check-{coins}-"
            self.assertEqual(phone[start+"swap"]["track"], "목표 변경")
            self.assertEqual(phone[start+"swapped"]["track"], "목표 해제")
            hold = phone[start+"lock"]
            self.assertEqual((hold["toast"], hold["state"]), ("", "off"))
            self.assertIn(f"{120-coins}골드 더 모아 주세요.", hold["example"])
            self.assertEqual(hold["example"].count("매장 증축"), 2)
        for kind, label in (("open", "오늘 4개 팔면 예상 이익 +26골드"), ("auto", "예상 이익 +26골드"),
                            ("zero", "치즈빵 보충 목표"), ("dear", "손님 예산에 맞춰"),
                            ("ticket", "지금 팔면 +10골드"), ("tomorrow", "내일 5개 팔면 예상 이익 +44골드"),
                            ("later", "다음 영업일에 확장"), ("cheap", "오늘 5개 팔면 예상 이익 +18골드")):
            self.assertIn(label, phone["gain-"+kind]["example"])
