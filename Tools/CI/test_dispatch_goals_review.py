"""A suggested transfer quantity is a quote. Only the yellow button edits the goal."""
import unittest
from collections import defaultdict

from handheld_evidence import HandheldEvidence, ROOT, rows


class DispatchGoalReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "dispatch-goals"
    totals = (114, 951)
    required_pair = ("before", "cargo-counter-open")
    metrics = ("page", "keys", "primary", "selected", "title", "action", "toast", "tip",
               "preview", "apply", "cancel", "switch0", "switch1", "target0", "target1", "send0", "send1")

    def test_branch_suggestions_do_not_mark_an_action_as_a_selected_card(self):
        quotes = dict(station=1, dear=1, counter=2, two=2, both=2, own=2, other=2,
                      oven=3, bakery=5, pocket=5, just=2, space=2, full=2, lean=3)
        for size, group in self.shots.items():
            for name, quantity in quotes.items():
                prefix = "cargo-" + name
                with self.subTest(size=size, route=name):
                    prior = group[prefix]
                    trial = group[prefix + "-trial"]
                    self.assertEqual(group[prefix + "-open"]["preview"], f"{quantity}개 보기")
                    self.assertEqual((trial["page"], trial["preview"], trial["cancel"]), ("Target", "되돌리기", "취소"))
                    self.assertIn(f"{quantity}개", trial["apply"])
                    self.assertEqual(trial["action"], "Set target")
                    button = self.contacts[size, prefix + "-trial"]["Try dispatch goal"]
                    self.assertEqual((button["role"], button["chosen"]), ("Secondary", "0"))
                    self.assertEqual((group[prefix + "-undo"]["cancel"], group[prefix + "-undo"]["apply"]),
                                     ("돌아가기", "변경 없음"))
                    for field in ("title", "tip", "switch0", "switch1", "target0", "target1", "send0", "send1"):
                        self.assertEqual(prior[field], group[prefix + "-cancel"][field])
                    saved = group[prefix + "-set"]
                    self.assertEqual(saved["page"], "Dispatch")
                    self.assertTrue(saved["toast"].endswith(f"→{quantity}개"))
                    self.assertTrue(any(saved[k].endswith(f"목표 {quantity}개") for k in ("target0", "target1")))
            for name in ("counter", "bakery"):
                restored = group[f"cargo-{name}-restore"]
                self.assertEqual(restored["apply"], "목표 1개로 변경")
                self.assertEqual(restored["preview"], group[f"cargo-{name}-open"]["preview"])
            for name in ("off", "manual", "ready", "manual-ready", "working", "reserve", "wallet"):
                self.assertNotIn("Try dispatch goal", self.contacts[size, f"cargo-{name}-open"])

    def test_a_blocked_delivery_keeps_an_actionable_reason_after_saving(self):
        shots = self.shots["1136x640"]
        for name in ("pocket", "space", "full"):
            scene = "cargo-" + name
            for suffix in ("-trial", "-set"):
                self.assertEqual(shots[scene + suffix]["tip"], shots[scene]["tip"])
        self.assertIn("10골드 더 필요", shots["cargo-pocket-set"]["tip"])
        self.assertEqual(shots["cargo-pocket-trial"]["apply"], "목표만 5개로")
        self.assertIn("3칸 부족", shots["cargo-space-set"]["tip"])
        self.assertIn("가득 찼어요", shots["cargo-full-set"]["tip"])
        self.assertIn("4골드 더 필요", shots["cargo-lean-trial"]["tip"])
        self.assertIn("1개만 가능", shots["cargo-just-trial"]["tip"])
        self.assertIn("1명 중 0명", shots["cargo-dear-trial"]["tip"])
        self.assertIn("본점 주문 2개", shots["cargo-counter-trial"]["tip"])
        self.assertIn("재료비 20", shots["cargo-counter-trial"]["example"])
        self.assertIn("재료비 10", shots["cargo-own-trial"]["example"])
        self.assertIn("이미 준비한 빵", shots["cargo-other-trial"]["example"])
        self.assertIn("지갑이 가득", shots["cargo-wallet"]["tip"])
        self.assertIn("자동 보충을 켜세요", shots["cargo-manual"]["tip"])
        self.assertNotIn("직접 보내", shots["cargo-manual"]["tip"])
        self.assertIn("직접 보내", shots["cargo-manual-ready"]["tip"])
        self.assertIn("자동 납품을 켜세요", shots["cargo-off"]["tip"])
        for name in ("manual-pair", "pair-price"):
            self.assertIn("공원점은 개당 1골드 더", shots["cargo-" + name]["tip"])

    def test_fixed_and_suggested_goals_use_identical_starting_books(self):
        runs = rows(self.proof / "dispatch-quotes.tsv")
        families = defaultdict(dict)
        for row in runs:
            sample = tuple(row[k] for k in ("day", "sideOven", "site", "offer", "single", "gear", "opening", "percent"))
            family = families[sample]
            n = {k: int(row[k]) for k in ("goal", "demand", "gear", "advice", "gross", "materials", "wages", "net",
                                         "shipped", "served", "branch", "firstMs", "stock")}
            self.assertNotIn(n["goal"], family)
            family[n["goal"]] = n
            if row["single"] == "True":
                self.assertEqual(n["advice"], 5 if n["gear"] else 3)
            else:
                self.assertEqual(n["advice"], 2 if n["demand"] else 1)
            self.assertEqual(n["net"], n["gross"] - n["materials"] - n["wages"])
            self.assertEqual(n["shipped"] > 0, n["firstMs"] > 0)
            self.assertLessEqual(n["shipped"], n["served"])
            self.assertLessEqual(n["branch"], n["gross"])
            self.assertGreaterEqual(n["stock"], 0)
            self.assertLessEqual(n["stock"], 10 if n["gear"] else 6)
        self.assertEqual((len(runs), len(families)), (7680, 2304))
        for states in families.values():
            self.assertEqual(len({r["demand"] for r in states.values()}), 1)
            self.assertEqual(len({r["advice"] for r in states.values()}), 1)
        mixed = [f for k, f in families.items() if k[4] == "False"]
        self.assertEqual(sum(f[1]["shipped"] > 0 for f in mixed), 529)
        self.assertEqual(sum(f[f[1]["advice"]]["shipped"] > 0 for f in mixed), 1152)
        self.assertEqual(sum(f[f[1]["advice"]]["net"] - f[1]["net"] for f in mixed), 23412)
        trials = [(f[1], f[f[1]["advice"]]) for f in families.values()]
        self.assertEqual(sum(suggestion["net"] < first["net"] for first, suggestion in trials), 69)
        self.assertEqual(sum(not suggestion["shipped"] for _, suggestion in trials), 42)
