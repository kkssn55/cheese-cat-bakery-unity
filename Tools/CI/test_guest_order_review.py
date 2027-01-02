"""Reconcile each counter answer, the displayed receipt and the same later queue."""
import unittest
from collections import defaultdict

from handheld_evidence import HandheldEvidence, ROOT, rows


class GuestOrderReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "guest-order"
    totals = (14, 80)
    required_pair = ("before", "guest-04")
    metrics = ("page", "keys", "primary", "selected", "state", "main", "title", "offer", "order", "art")

    def test_requested_loaf_and_replacement_do_not_share_a_price(self):
        for size, screens in self.shots.items():
            for name, shot in screens.items():
                keys = self.contacts[size, name]
                if shot["page"] != "Customer":
                    continue
                with self.subTest(size=size, name=name):
                    self.assertLessEqual(len(keys), 4)  # includes Close
                    self.assertEqual(shot["primary"], "1")
                    self.assertEqual(keys[shot["main"]]["role"], "Primary")
                    self.assertEqual(keys["Goodbye"]["role"], "Secondary")
                    self.assertEqual(keys["Close page"]["role"], "Icon")
                    self.assertEqual("Offer" in keys, bool(shot["offer"]))
                    speech = " ".join(shot["speech"].split())
                    cake = name[-2:] in ("01", "02", "10", "12", "13")
                    self.assertEqual(speech, "딸기 케이크 주세요. / 예산 120골드 · 판매가 192골드" if cake
                                     else "크루아상 주세요. / 예산 14골드 · 판매가 18골드")
                    if shot["offer"]:
                        self.assertEqual(shot["offer"], "초코 도넛 113골드 / 대신 팔기" if cake
                                         else "치즈빵 10골드 / 대신 팔기")
                        self.assertEqual(keys["Offer"]["role"], "Primary" if name[-2:] in ("01", "02")
                                         else "Secondary")
                    if name[-2:] in ("04", "05"):
                        self.assertEqual((shot["state"], shot["main"], shot["title"]),
                                         ("손님 · 4골드 초과", "Match budget", "크루아상 14골드 / 가격표 바꿔 팔기"))
                    elif name.endswith("10"):
                        self.assertEqual((shot["state"], shot["main"], shot["title"]),
                                         ("손님 · 72골드 초과", "Compare discount", "딸기 케이크 120골드 / 할인 방법 비교"))
                        self.assertEqual(screens["guest-11"]["page"], "Deal")
                    else:
                        self.assertEqual(shot["state"], "손님 · 품절")
            self.assertEqual([screens["guest-"+n]["order"] for n in ("03", "06", "09", "14")],
                             ["+113골드", "+14골드", "+10골드", ""])

    def test_pressed_key_keeps_its_hit_box_and_blocks_the_other_answers(self):
        for size in self.shots:
            for resting, held in ((1, "Offer"), (4, "Match budget"), (7, "Offer"), (12, "Goodbye")):
                before = self.contacts[size, f"guest-{resting:02}"]
                after = self.contacts[size, f"guest-{resting+1:02}"]
                self.assertEqual(before.keys(), after.keys())
                for name, touch in after.items():
                    self.assertEqual(touch["motion"], "held" if name == held else "locked")
                    for key in ("x", "y", "width", "height", "role", "fill"):
                        self.assertEqual(touch[key], before[name][key])
                    if name == held:
                        self.assertEqual((float(touch["scale"]), float(touch["down"])), (.96, -3))
                        self.assertEqual(touch["idle"], before[name]["pressed"])
                        self.assertNotEqual(touch["idle"], before[name]["idle"])
            passive = {(n, k) for (s, n), group in self.contacts.items() if size == s
                       for k, v in group.items() if v["state"] == "pass"}
            self.assertEqual(passive, {("guest-06", "Calendar"), ("guest-09", "Calendar")})

    def test_an_immediate_sale_is_not_necessarily_extra_income(self):
        grouped = defaultdict(dict)
        for r in rows(self.proof / "sales.tsv"):
            book = tuple(r[k] for k in ("service", "day", "order", "stock", "alternative", "otherStock", "otherTag"))
            self.assertNotIn(r["decision"], grouped[book])
            grouped[book][r["decision"]] = r
            self.assertEqual(int(r["otherSold"])+int(r["orderSold"])+int(r["left"]),
                             int(r["stock"])+int(r["otherStock"]))
        self.assertEqual(len(grouped), 5)
        for group in grouped.values():
            offer = group["shelf"]
            self.assertEqual(offer["first"], offer["otherPrice"])
            extra = int(offer["otherStock"]) > int(offer["otherDemand"])
            self.assertEqual(int(offer["receipts"])-int(group["leave"]["receipts"]),
                             int(offer["first"]) if extra else 0)
            self.assertEqual(group["tag"]["endTag"], offer["budget"])
            if "once" in group:
                self.assertEqual(group["once"]["first"], group["tag"]["first"])
                self.assertEqual(group["once"]["endTag"], group["leave"]["endTag"])
        groups = rows(self.proof / "groups.tsv")
        self.assertEqual(sum(int(r["n"]) for r in groups), 1134)
        self.assertEqual(sum((3 if r["service"] == "shift" else 4)*int(r["n"]) for r in groups), 4482)
        for r in groups:
            self.assertEqual(int(r["wins"])+int(r["equal"])+int(r["losses"]), int(r["n"]))
            self.assertEqual(int(r["extra"]) == 0, r["scarce"] == "1")
