"""Check restoring an automatic target from the counter and replaying the same waiting ticket."""
from collections import Counter
from itertools import product
import unittest

from handheld_evidence import HandheldEvidence, ROOT, rows


class DiscountRefillReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "discount-refill"
    totals = (36, 184)
    required_pair = ("before", "goal-10")
    metrics = ("page", "keys", "primary", "selected", "art", "title", "paymentNow", "extras", "context",
               "first", "second", "note", "back", "commit", "accent")

    def test_open_cancel_save_repeated_tap_and_undo_keep_the_ticket_in_place(self):
        for size, shots in self.shots.items():
            for start in (1, 10, 19, 28):
                names = [f"goal-{j:02}" for j in range(start, start+9)]
                a, one, off, three, changed, blocked, edit, undo, back = (shots[n] for n in names)
                for field in ("title", "paymentNow", "extras"):
                    for shot in (changed, blocked, back):
                        self.assertEqual(shot[field], a[field])
                self.assertIn("목표 0개", a["context"])
                self.assertIn("목표 0개 → 1개", changed["context"])
                self.assertIn("결제 전", changed["context"])
                self.assertEqual(blocked["context"], "한 번 더 눌러 확인해요")
                self.assertIn("목표 1개 → 0개", back["context"])
                for field in ("first", "second", "note", "accent"):
                    self.assertEqual((a[field], changed[field]), (back[field], blocked[field]))
                for slot, shot, n, active in ((1, one, 1, True), (2, off, 0, False), (3, three, 3, True),
                                             (6, edit, 1, False), (7, undo, 0, True)):
                    self.assertEqual(shot["page"], "Target")
                    self.assertIn(f"새 목표 {n}개", shot["context"])
                    self.assertEqual(shot["commit"], f"목표만 {n}개로" if active else "변경 없음")
                    self.assertEqual(shot["back"], "취소" if active else "돌아가기")
                    keys = self.contacts[size, names[slot]]
                    self.assertEqual(keys["Set target"]["state"], "on" if active else "off")
                    self.assertEqual(keys["Fewer loaves"]["state"], "on" if n else "off")
                    self.assertEqual(keys["Target stock"]["motion"], "knob")
                for indices in ((0, 4, 5, 8), (1, 2, 3, 6, 7)):
                    before = self.contacts[size, names[indices[0]]]
                    for index in indices[1:]:
                        after = self.contacts[size, names[index]]
                        self.assertEqual(after.keys(), before.keys())
                        for key in before:
                            for axis in ("x", "y", "width", "height"):
                                self.assertEqual(before[key][axis], after[key][axis])

    def test_the_order_and_tomorrow_are_separate_from_the_refill(self):
        scenes = self.shots["1136x640"]
        self.assertEqual(scenes["goal-02"]["second"], "판매 후 한 판 1개 · 재료비 5 · 예상 잔액 40골드")
        self.assertEqual(scenes["goal-13"]["second"], "판매 후 한 판 1개 · 재료비 5 · 예상 잔액 170골드")
        self.assertIn("내일 이익", scenes["goal-20"]["first"])
        self.assertIn("변경 16골드", scenes["goal-20"]["first"])
        self.assertIn("내일", scenes["goal-23"]["context"])
        self.assertEqual(scenes["goal-28"]["extras"], "빵 120 · 우유 36 · 팁 2")
        self.assertEqual(scenes["goal-32"]["paymentNow"], "결제 158골드")
        self.assertIn("1,053골드", scenes["goal-29"]["first"])
        self.assertIn("1,053골드", scenes["goal-32"]["second"])

    def test_refill_cost_matches_the_simulation_and_changes_the_selected_price(self):
        table = rows(ROOT.parents[2] / "balance/discount_targets.tsv")
        self.assertEqual(len(table), 728)
        runs = {(int(r["pair"]), int(r["target"]), int(r["change"])): r for r in table}
        ids = {p for p, _, _ in runs}
        self.assertEqual(len(ids), 91)
        self.assertEqual(set(runs), set(product(ids, (0, 1, 3, 6), (0, 1))))
        self.assertEqual(Counter(int(r["quotedDay"])-int(r["day"]) for r in table), {0: 536, 1: 192})
        for (pair, target, change), r in runs.items():
            self.assertEqual((r["covered"], r["margin"]), (r["sold"], r["realMargin"]))
            self.assertEqual(int(r["requests"]), sum(int(r[k]) for k in ("sold", "refused", "empty")))
            self.assertEqual(r["payment"], runs[pair, 0, 0]["payment"])
            self.assertEqual(r["highlight"], runs[pair, target, 0]["highlight"])
            self.assertEqual(r["afterBill"], runs[pair, target, 0]["afterBill"])
            self.assertGreaterEqual(min(int(r[k]) for k in ("afterBill", "bill", "left", "cash")), 0)
            self.assertLessEqual(int(r["batch"]), max(0, target-int(r["ready"])-int(r["making"])))
            if not target:
                self.assertEqual((r["batch"], r["bill"]), ("0", "0"))
        switches = Counter((runs[i, 0, 0]["highlight"], runs[i, 1, 0]["highlight"]) for i in ids)
        self.assertEqual(switches["Keep", "Change"], 68)
        scenes = self.shots["1136x640"]
        for n, target, key in ((10, 0, "Sell once"), (14, 1, "Change tag and sell"), (18, 0, "Sell once")):
            shot = scenes[f"goal-{n}"]
            self.assertEqual(shot["accent"], key)
            for k, edit in (("first", 0), ("second", 1)):
                self.assertEqual(shot[k], "예상 이익 "+runs[4, target, edit]["realMargin"]+"골드")
        self.assertEqual([(r["cash"], r["left"], r["durationMs"]) for r in (runs[4, t, 1] for t in (0, 1, 3, 6))],
                         [("195", "0", "80500"), ("200", "0", "41350"), ("190", "2", "34500"), ("175", "5", "34500")])
