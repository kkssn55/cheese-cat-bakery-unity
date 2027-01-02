"""Check the opening investment, a hand-sized tray and the same till three minutes later."""
from collections import Counter
from itertools import product
import json
import unittest

from shop_trace import verify_first_table
from handheld_evidence import HandheldEvidence, ROOT, rows


class FirstTableReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "first-table"
    totals = (60, 562)
    required_pair = ("before", "seat-01-4")
    metrics = ("page", "keys", "primary", "selected", "art", "wallet", "task",
               "toast", "detail", "choice", "buy", "accent", "source")

    def test_three_piece_quote_and_two_surviving_purchases(self):
        for size, shots in self.shots.items():
            for trial, cash in enumerate((40, 35, 44, 45, 34, 30, 29, 40, 40), start=1):
                code = f"seat-{trial:02}-"
                day, hold, advice, plan = [shots[code+str(n)] for n in range(1, 5)]
                with self.subTest(size=size, cash=cash, trial=trial):
                    self.assertEqual((day["wallet"], hold["wallet"]), (str(cash), str(cash)))
                    self.assertEqual(day["calendar"], hold["calendar"])
                    self.assertEqual(self.contacts[size, code+"1"]["Calendar"]["fill"],
                                     "Mint500" if trial in (4, 9) else "Cream100")
                    self.assertEqual((advice["page"], plan["page"]), ("Advice", "Plan"))
                    self.assertEqual(self.contacts[size, code+"4"]["Invest now"]["state"],
                                     "on" if cash >= 30 else "off")
                    if trial in (1, 2, 3, 8):
                        available = (cash-30)//5
                        self.assertEqual(plan["accent"], "Prepare before tables")
                        self.assertEqual((plan["choice"], plan["buy"]),
                                         ("3개 재료 담기", "테이블 사기 · 30골드"))
                        self.assertIn(f"구매 후 {cash-30}골드", hold["toast"])
                        if trial == 8:
                            self.assertIn("5골드 부족", advice["detail"])
                            self.assertIn("선택한 3개 유지", plan["cards"])
                        else:
                            self.assertIn(f"첫 판 3개 → {available}개", advice["detail"])
                            self.assertIn(f"첫 판 3개 → {available}개", hold["toast"])
                        self.assertEqual(plan["cards"].split(" / ")[:8], [
                            "빵 먼저", "치즈빵 3개", "반죽할 때 15골드", f"반죽 후 {cash-15}골드",
                            "테이블 먼저", f"치즈빵 {available}개 가능", "테이블 30골드", f"구매 후 {cash-30}골드"])
                        self.assertIn(str(45-cash)+"골드", plan["cards"].split(" / ")[-1])
                    else:
                        self.assertNotIn("Prepare before tables", self.contacts[size, code+"4"])
                        self.assertEqual(plan["accent"], "Invest now" if trial in (4, 9) else "")
                    if cash < 30:
                        self.assertNotIn(code+"5", shots)
                        continue
                    spent = shots[code+"5"]
                    self.assertEqual(spent["wallet"], str(cash-30))
                    self.assertEqual(spent["toast"], "테이블 완성 · 30골드 사용")
                    expected = min(2 if trial == 9 else 3, (cash-30)//5)
                    self.assertEqual(spent["task"], "수량 조절" if trial == 8 else "무료 반죽" if not expected
                                     else f"자동 켜기 · 첫 판 -{expected*5}")

    def test_fast_repeat_pickup_and_an_unpaid_mix_keep_the_correct_balance(self):
        for size, shots in self.shots.items():
            for name in ("seat-01-", "seat-08-"):
                repeat = shots[name+"8"]
                self.assertEqual(repeat["toast"], "한 번 더 눌러 확인해요")
                self.assertEqual(repeat["cards"], shots[name+"4"]["cards"])
                self.assertEqual(self.contacts[size, name+"8"], {
                    key: dict(item, scene=name+"8") for key, item in self.contacts[size, name+"4"].items()})
                for step in (9, 10):
                    pending = shots[name+str(step)]
                    self.assertIn("사면 5 부족", pending["calendar"])
                    self.assertEqual(pending["wallet"], "40")
                    self.assertEqual(self.contacts[size, name+str(step)]["Calendar"]["fill"], "Cream100")
                self.assertEqual(shots[name+"10"]["task"], "반죽하기 · -15골드")
                self.assertEqual(shots[name+"11"]["wallet"], "25")
            self.assertEqual(shots["cross-02"]["choice"], "빵 계속 만들기")
            self.assertNotIn("Prepare before tables", self.contacts[size, "cross-02"])
            self.assertIn("잔액 부족", shots["cross-03"]["ticket"])
            self.assertIn("2명 대기 · 29초", shots["cross-03"]["ticket"])
            self.assertEqual(shots["cross-03"]["task"], "수량 조절")
            self.assertEqual(shots["cross-05"]["task"], "반죽하기 · -10골드")
            self.assertEqual([shots[f"cross-0{n}"]["wallet"] for n in (1, 3, 5, 6)], ["40", "10", "10", "0"])

    def test_blocked_amount_is_a_lock_not_a_selection(self):
        for size, shots in self.shots.items():
            for name in ("seat-08-6", "cross-04"):
                amounts = shots[name]
                self.assertEqual(amounts["page"], "Portions")
                self.assertIn("치즈빵 3개 선택", amounts["detail"])
                self.assertIn("2개까지", amounts["detail"])
                self.assertEqual(amounts["cards"].split(" / "), [
                    "1개 · 5골드 · 5골드 남음", "2개 · 10골드 · 0골드 남음", "3개 · 15골드 · 5골드 부족"])
                buttons = self.contacts[size, name]
                choices = [buttons[f"Quantity {i}"] for i in (1, 2, 3)]
                self.assertEqual([b["state"] for b in choices], ["on", "on", "off"])
                self.assertEqual({(b["role"], b["chosen"]) for b in choices}, {("Card", "0")})
                self.assertEqual(len({(b["y"], b["height"]) for b in choices}), 1)
                if name == "cross-04":
                    self.assertIn("하나씩 빼요", amounts["detail"])
                    self.assertEqual([buttons["Remove "+k]["state"] for k in ("Flour", "Milk", "Egg")],
                                     ["on", "on", "off"])
                else:
                    self.assertNotIn("Clear bowl", buttons)
            self.assertEqual(shots["seat-08-7"]["task"], "재료 담기")

    def test_recording_keeps_unpaid_ingredients_and_rejects_duplicate_charges(self):
        samples = json.loads((self.proof / "play.json").read_text(encoding="utf-8"))
        verify_first_table(samples)
        trail = rows(self.proof / "play.tsv")
        events = [v["event"] for v in trail]
        names = ["compare", "picked", "quoted-again", "buy-window-up", "bought", "locked-three-down",
                 "locked", "accept-two-up", "smaller", "knead-up", "kneaded", "put-on-shelf-up", "paid"]
        self.assertEqual([k for k in events if k in names], names)
        for k in ["gameWallSeconds", "videoSeconds"]:
            stamps = [float(v[k]) for v in trail]
            self.assertEqual(stamps, sorted(stamps))
        for i, value in ((2, {"cash": 10}), (3, {"purchases": 60}), (4, {"portions": 2}),
                         (4, {"bowl": dict(flour=0, milk=1, egg=0)}), (5, {"materials": 10}),
                         (6, {"count": 3}), (7, {"cash": 20, "sales": 20})):
            with self.subTest(event=samples[i]["event"], change=value), self.assertRaises(RuntimeError):
                verify_first_table(samples[:i] + [dict(samples[i], **value)] + samples[i+1:])

    def test_two_orders_of_payment_on_the_same_saved_opening(self):
        table = ROOT.parents[2] / "balance" / "opening_tables.tsv"
        runs = {}
        for row in rows(table):
            v = {k: int(i) for k, i in row.items()}
            key = tuple(v[k] for k in ("cash", "goal", "tag", "pinned", "help", "tablesFirst"))
            self.assertNotIn(key, runs)
            runs[key] = v
            cash, goal, _, _, _, first = key
            self.assertEqual((v["before"], v["after"], v["gap"]), (goal, (cash-30)//5, 30+goal*5-cash))
            self.assertEqual(v["batch"], v["after"] if first else goal)
            self.assertEqual(v["bill"], 5*v["batch"])
            self.assertEqual(v["balance"], cash-v["bill"]-30*first)
            self.assertEqual(v["tables"], 4)
            self.assertGreater(v["firstSale"], v["paidAt"])
            self.assertGreater(v["paidAt"], 0)
            self.assertGreaterEqual(v["sales180"], v["sales60"])
            self.assertGreaterEqual(min(v.values()), 0)
            if first:
                self.assertEqual(v["boughtAt"], 0)
            else:
                self.assertGreaterEqual(v["boughtAt"], v["firstSale"])
        outcomes = Counter()
        openings = [(cash, n) for cash in (35, 39, 40, 44) for n in (2, 3) if 30+n*5 > cash]
        for (cash, goal), tag, pin, help_ in product(openings, (90, 100), (0, 1), (0, 1)):
            pair = [runs[cash, goal, tag, pin, help_, i] for i in (0, 1)]
            for i, v in enumerate(pair):
                self.assertEqual(v, dict(runs[cash, goal, tag, 0, help_, i], pinned=pin))
            diff = pair[0]["cash180"] - pair[1]["cash180"]
            outcomes[(diff > 0) - (diff < 0)] += 1
        self.assertEqual(len(runs), 96)
        self.assertEqual(outcomes, {1: 34, 0: 6, -1: 8})
