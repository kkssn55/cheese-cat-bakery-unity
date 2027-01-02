"""Match each proposed sale to a real Unity control and a restored shop."""
import unittest
from collections import defaultdict

from handheld_evidence import HandheldEvidence, ROOT, rows


class RefillChoiceReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "refill-choice"
    totals = (72, 480)
    required_pair = ("before", "bid-rows-both")
    metrics = ("page", "keys", "primary", "selected", "title", "action", "toast", "tip",
               "price", "alternative", "menu", "apply", "chosen", "period", "unpaid", "paid",
               "before", "after", "without", "with")

    def test_return_is_an_action_and_each_selected_loaf_is_still_marked(self):
        for size, shots in self.shots.items():
            for name, shot in shots.items():
                keys = self.contacts[size, name]
                for trial in ("Try menu price", "Compare bread"):
                    if trial in keys:
                        key = keys[trial]
                        self.assertEqual((key["role"], key["chosen"], key["fill"]),
                                         ("Secondary", "0", "Cream100"))
                if shot["page"] not in ("Menu", "Supply"):
                    continue
                checked = sorted(k for k, v in keys.items() if v["chosen"] == "1")
                self.assertTrue(all(k.startswith("Recipe ") for k in checked))
                self.assertEqual("|".join(checked), shot["chosen"])
                self.assertEqual(len(checked), int(shot["selected"]))
                if shot["page"] == "Supply":
                    self.assertEqual(shot["action"], "Post goals")
                    recipes = [k for k in keys if k.startswith("Recipe ")]
                    self.assertEqual(len(recipes) == 1, bool(shot["period"]))
                    if len(recipes) == 1:
                        card = keys[recipes[0]]
                        self.assertLess(float(card["x"])+float(card["width"]), int(size.split("x")[0])/2)
            self.assertEqual(shots["bid-rows-quote"]["chosen"], "Recipe Cake")
            self.assertEqual(shots["bid-rows-quote"]["price"], "192골드로 / 되돌리기")
            self.assertEqual(shots["bid-rows-revert"]["price"], shots["bid-rows-pick"]["price"])
            self.assertIn("144골드 보기", shots["bid-rows-cancel"]["price"])
            for name in ("aid-normal", "aid-normal-full"):
                self.assertEqual(shots[name + "-preview"]["alternative"], "딸기 케이크 / 되돌리기")
                self.assertEqual(shots[name + "-preview"]["chosen"], "Recipe Cheese")
                for field in ("alternative", "chosen", "tip"):
                    self.assertEqual(shots[name][field], shots[name + "-undo"][field])

    def test_one_unsupplied_line_uses_menu_totals_and_the_right_day(self):
        for shots in self.shots.values():
            for name in ("normal", "tight", "empty", "full", "sample", "stock", "later", "mixed", "short", "both"):
                opened, picked, cleared = (shots["solo-" + name + "-" + suffix]
                                           for suffix in ("open", "marked", "cleared"))
                for field in self.metrics:
                    self.assertEqual(opened[field], cleared[field])
                self.assertEqual((opened["selected"], picked["selected"], cleared["selected"]), ("0", "1", "0"))
                for field in ("period", "before", "after", "unpaid", "paid", "without", "with"):
                    self.assertEqual(opened[field], picked[field])
            for name, reason in (("tight", "1골드 더"), ("empty", "26골드 더"),
                                 ("full", "한 칸 비워야"), ("sample", "직접 구워요")):
                blocked = shots["solo-" + name + "-marked"]
                self.assertEqual((blocked["after"], blocked["with"], blocked["apply"]), ("보류", "보류", "목표 저장"))
                self.assertIn(reason, blocked["tip"])
            stock = shots["solo-stock-marked"]
            self.assertEqual((stock["paid"], stock["before"], stock["after"]), ("준비됨", "1명", "7명"))
            mixed = shots["solo-mixed-marked"]
            self.assertEqual((mixed["before"], mixed["after"], mixed["without"], mixed["with"]),
                             ("6명", "9명", "72골드", "354골드"))
            self.assertEqual(shots["solo-later-marked"]["period"], "내일 기준")
            self.assertEqual(shots["solo-short-marked"]["paid"], "26골드")

    def test_only_the_quoted_combination_serves_the_cake_buyers(self):
        table = rows(self.proof / "refill.tsv")
        cases = defaultdict(dict)
        for row in table:
            scenario = tuple(row[k] for k in ("bread", "day", "gear", "cash"))
            variant = tuple(row[k] == "True" for k in ("change", "refill"))
            self.assertNotIn(variant, cases[scenario])
            cases[scenario][variant] = row
            n = {k: int(row[k]) for k in ("cash", "bill", "firstCost", "missing", "buyers", "maximum",
                                          "margin", "sold", "sales", "materials", "net", "reserved", "firstMs")}
            blocked = n["cash"] < n["bill"]
            self.assertEqual(blocked, row["blocked"] == "True")
            self.assertEqual(n["firstCost"], 0 if row["sample"] == "True" else n["bill"])
            self.assertEqual(n["missing"], max(n["bill"]-n["cash"], 0))
            self.assertLessEqual(n["sold"], n["maximum"])
            self.assertLessEqual(n["maximum"], n["buyers"])
            self.assertEqual(n["sales"]-n["materials"], n["net"])
            self.assertLessEqual(n["net"], n["margin"])
            self.assertEqual(n["materials"], (n["sold"] + n["reserved"]) * n["bill"])
            self.assertEqual(n["sold"]>0, all(variant) and not blocked)
            self.assertEqual(n["sold"]>0, n["firstMs"]>0)
            if not variant[1] or blocked:
                self.assertEqual(n["materials"], 0)
        self.assertEqual((len(cases), len(table)), (300, 1200))
        self.assertTrue(all(len(sample) == 4 for sample in cases.values()))
        cake = cases["Cake", "12", "7", "120"]
        for shots in self.shots.values():
            manual, automatic = shots["bid-rows-only"], shots["bid-rows-both"]
            self.assertEqual((manual["apply"], manual["chosen"]), ("가격 적용", ""))
            self.assertEqual((automatic["apply"], automatic["chosen"]), ("함께 적용", "Recipe Cake"))
            self.assertEqual(shots["bid-rows-confirmed"]["toast"], "딸기 케이크 144골드 · 목표 1개")
            self.assertIn("살 손님 0명", shots["bid-rows-1-marked"]["tip"])
            self.assertIn("26골드가 들어요", shots["bid-rows-1-marked"]["tip"])
            for trial, scene in ((False, "bid-rows-1-marked"), (True, "bid-rows-both")):
                shot = shots[scene]
                for refill, count, profit in ((False, "before", "without"), (True, "after", "with")):
                    price = cake[trial, refill]
                    self.assertEqual(shot[count], price["sold"]+"명")
                    self.assertEqual(shot[profit], price["margin"]+"골드")
                    self.assertEqual(shot["paid"], price["firstCost"]+"골드")
        self.assertEqual(cake[False, True]["net"], "-26")
        self.assertEqual((cake[True, True]["margin"], cake[True, True]["net"]), ("472", "446"))
