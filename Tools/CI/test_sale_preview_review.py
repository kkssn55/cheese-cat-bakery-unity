"""The same ticket can be read repeatedly without taking an answer."""
import unittest

from handheld_evidence import HandheldEvidence, ROOT, rows


class SalePreviewReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "sale-preview"
    totals = (17, 86)
    required_pair = ("before", "till-01")
    metrics = ("page", "keys", "primary", "selected", "state", "main", "title", "offer", "art")

    def test_a_hold_neither_rearranges_the_keys_nor_confirms_an_answer(self):
        for size, shots in self.shots.items():
            for base, held, pressed in (
                    (1, 2, "Offer"), (1, 3, "Match budget"), (1, 4, "Goodbye"),
                    (7, 8, "Offer"), (10, 11, "Compare discount"), (10, 12, "Offer"),
                    (14, 15, "Goodbye"), (14, 16, "Close page")):
                a, b = f"till-{base:02}", f"till-{held:02}"
                row = shots[b]
                self.assertEqual(row["page"], "Customer")
                self.assertNotIn("주세요", row["speech"])
                self.assertIn(" / ", row["speech"])
                for field in ("offer", "main", "title", "order", "keys"):
                    self.assertEqual(shots[a][field], row[field])
                keys, down = self.contacts[size, a], self.contacts[size, b]
                self.assertEqual(keys.keys(), down.keys())
                for name, key in down.items():
                    for field in ("x", "y", "width", "height", "role", "fill"):
                        self.assertEqual(key[field], keys[name][field])
                    if name == pressed:
                        self.assertEqual((key["motion"], float(key["scale"]), float(key["down"])),
                                         ("held", .96, -3))
                        self.assertEqual(key["idle"], keys[name]["pressed"])
                        self.assertNotEqual(key["idle"], keys[name]["idle"])
                    else:
                        self.assertEqual(key["motion"], "locked")
            for field in (*self.metrics, "speech"):
                self.assertEqual(shots["till-01"][field], shots["till-05"][field])
            passive = {(n, k) for (s, n), group in self.contacts.items() if size == s
                       for k, v in group.items() if v["state"] == "pass"}
            self.assertEqual(passive, {("till-06", "Calendar")})

    def test_compare_discount_and_close_never_claim_a_sale(self):
        for size, shots in self.shots.items():
            self.assertEqual(shots["till-02"]["state"], "대신 판매 · 10골드")
            self.assertIn("치즈빵 판매 후 품절", shots["till-02"]["speech"])
            self.assertIn("손님 2명", shots["till-02"]["speech"])
            self.assertIn("손님 4명", shots["till-03"]["speech"])
            self.assertIn("진열한 빵은 그대로", shots["till-04"]["speech"])
            self.assertEqual(shots["till-06"]["order"], "+10골드")
            self.assertIn("초코 도넛 판매 후 품절", shots["till-08"]["speech"])
            self.assertIn("손님은 없어요", shots["till-08"]["speech"])
            self.assertEqual(shots["till-09"]["order"], "+113골드")
            self.assertIn("아직 결제하지", shots["till-11"]["speech"])
            self.assertEqual(shots["till-13"]["page"], "Deal")
            self.assertIn("주문은 그대로", shots["till-16"]["speech"])
            self.assertEqual(shots["till-17"]["page"], "Floor")
            self.assertIn("Order", self.contacts[size, "till-17"])
            # The HUD may wrap the time and queue on separate lines or
            # include the loaf name next to the same picture.
            self.assertIn(shots["till-17"]["order"], {
                "예산 초과 / 2명 대기 30초", "예산 초과 / 2명 대기 · 30초",
                "예산 초과 / 30초 / 2명", "딸기 케이크 예산 초과 · 2명 대기 · 30초"})
            for name, row in shots.items():
                if name != "till-17":
                    self.assertEqual(row["order"], self.shots["1136x640"][name]["order"])

    def test_only_actual_sale_keys_prompt_for_a_stock_preview(self):
        for name, shot in self.shots["1136x640"].items():
            self.assertEqual("꾹 누르면 판매 후 재고가 보여요" in shot["example"],
                             name in ("till-01", "till-05", "till-07", "till-10"))
        before = [r for r in rows(self.proof / "frames.tsv") if r["stage"] == "before"]
        self.assertEqual(len(before), 8)
        self.assertEqual({r["scene"] for r in before}, {"till-01", "till-07", "till-10", "till-14"})
