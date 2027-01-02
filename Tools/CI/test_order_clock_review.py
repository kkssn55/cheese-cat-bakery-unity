"""Check the order of the printed queue, including held and released frames."""
import re
import unittest

from handheld_evidence import HandheldEvidence, ROOT, rows


class OrderClockReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "order-clock"
    totals = (26, 328)
    required_pair = ("before", "wait-15")
    metrics = ("page", "keys", "primary", "selected", "toast", "art")

    def test_status_first_then_people_and_seconds_together(self):
        for size, shots in self.shots.items():
            for n in range(1, 27):
                name = f"wait-{n:02}"
                shot = shots[name]
                if n == 5:
                    self.assertEqual(shot["page"], "Customer")
                    self.assertNotIn("Order", self.contacts[size, name])
                    continue
                self.assertEqual(shot["page"], "Floor")
                self.assertEqual(self.contacts[size, name]["Order"]["role"], "Card")
                line = shot["order"]
                if n in (10, 14, 24):
                    # Budget with stock has no queue count. The bread
                    # and time still belong to this guest.
                    for part in ("예산", "120", "30초"):
                        self.assertIn(part, line)
                    self.assertNotIn("2명", line)
                    continue
                wait = (29 if n in (3, 4, 6, 17, 18) else 10 if n in (8, 12, 19, 20)
                        else 9 if n in (21, 22, 26) else 1 if n == 25 else 30)
                state = ("품절" if n in (7, 11, 15, 16, 17, 18, 25)
                         else "잔액 부족" if n in (8, 12, 19, 20, 21, 22) else "예산 초과")
                self.assertRegex(line, rf"{re.escape(state)} [/·] 2명( 대기( ·)?)? {wait}초$")
                self.assertLessEqual(line.count(" / "), 1)
                if n in (2, 3, 16, 17, 20, 21):
                    self.assertTrue(shot["toast"].endswith(f"{state} · 2명 대기 · {wait}초"))
                else:
                    self.assertEqual(shot["toast"], "")

    def test_a_held_clock_keeps_counting_without_taking_an_order(self):
        for size, shots in self.shots.items():
            for n, left in ((1, 30), (15, 30), (19, 10)):
                frames = [f"wait-{i:02}" for i in range(n, n+4)]
                keys = [self.contacts[size, frame]["Order"] for frame in frames]
                self.assertEqual([k["motion"] for k in keys], ["button", "held", "held", "button"])
                self.assertEqual(keys[1]["idle"], keys[0]["pressed"])
                self.assertNotEqual(keys[1]["idle"], keys[0]["idle"])
                for field in ("x", "y", "width", "height", "role"):
                    self.assertEqual(len({k[field] for k in keys}), 1)
                lines = [shots[f]["order"] for f in frames]
                self.assertEqual(lines[0], lines[1])
                self.assertEqual(lines[1].replace(f"{left}초", f"{left-1}초"), lines[2])
                self.assertEqual(lines[2], lines[3])
                for frame in frames[1:3]:
                    self.assertTrue(all(k["motion"] == "locked" for id_, k in
                                        self.contacts[size, frame].items() if id_ != "Order"))
            self.assertEqual(shots["wait-04"]["order"], shots["wait-06"]["order"])

    def test_hold_and_handoff_have_uncropped_proof(self):
        index = rows(self.proof / "frames.tsv")
        self.assertEqual(len(index), 52)
        self.assertEqual({r["scene"] for r in index if r["stage"] == "before"},
                         {f"wait-{n:02}" for n in (1, 15, 17, 19, 21, 23)})
