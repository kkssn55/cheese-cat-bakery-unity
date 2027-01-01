"""Check the two village stops and the same decisions on all measured devices."""
import unittest
from collections import defaultdict
from statistics import median

from handheld_evidence import HandheldEvidence, ROOT, rows


class VillageShopsReview(HandheldEvidence, unittest.TestCase):
    proof = ROOT / "village-shops"
    totals = (65, 458)
    required_pair = ("before", "lane-start")
    metrics = ("page", "keys", "primary", "selected", "sign", "action", "toast",
               "rail", "park", "switch0", "switch1", "target0", "target1")

    def test_map_names_current_contracts_locked_projects_and_transferred_income(self):
        for size, shots in self.shots.items():
            with self.subTest(size=size):
                self.assertEqual(shots["lane-start"]["sign"], "치즈 마을")
                self.assertEqual(shots["lane-prior"]["sign"], "지점 매출 1,149골드")
                self.assertEqual(shots["lane-three"]["sign"], "지점 매출 886골드")
                self.assertEqual(shots["lane-some"]["sign"], "지점 매출 35골드")
                self.assertEqual(shots["lane-full"]["sign"], "지점 매출 93골드")
                for scene, shot in shots.items():
                    if shot["page"] != "Street":
                        continue
                    self.assertTrue(shot["rail"].startswith("역 앞점 / "))
                    self.assertTrue(shot["park"].startswith("공원점 / "))
                    controls = self.contacts[size, scene]
                    for name in ("Head office", "Visit 0", "Visit 1"):
                        button = controls[name]
                        self.assertEqual((button["role"], button["fill"], button["edge"]),
                                         ("Secondary", "Cream100", "Cocoa300"))
                for stage, text in (("start", "증축 필요"), ("staff", "알바 채용"), ("ready", "240골드"),
                                    ("short", "10골드 부족"), ("later", "내일 출점")):
                    self.assertEqual(shots["lane-" + stage]["rail"], "역 앞점 / " + text)
                for stage in ("start", "staff", "ready", "short", "next", "debt", "hiring", "open"):
                    self.assertEqual(shots["lane-" + stage + "-next"]["page"], "Contract", stage)
                self.assertEqual(shots["lane-debt"]["park"], "공원점 / 440골드 부족")
                self.assertEqual(shots["lane-park"]["park"], "공원점 / 역 앞점 먼저")
                self.assertEqual(shots["lane-mixed"]["park"], "공원점 / 대기 0/4")
                self.assertEqual(shots["lane-full"]["park"], "공원점 / 완료 5/5")
                self.assertEqual(shots["lane-pending"]["park"], "공원점 / 대기 0/2")

    def test_a_deliberate_toggle_changes_the_switch_and_an_accidental_one_does_not(self):
        for size, shots in self.shots.items():
            for case, site in (("pending", "1"), ("active", "1"), ("quiet", "0"), ("owed", "0")):
                prefix = "lane-" + case + "-"
                with self.subTest(size=size, stop=case):
                    state = "switch" + site
                    status = "자동 켜짐" if case == "active" else "자동 대기"
                    for action in ("next", "off", "repeat", "on"):
                        scene = prefix + action
                        shot = shots[scene]
                        self.assertEqual(shot[state], status if action in ("next", "on") else "자동 꺼짐")
                        control = self.contacts[size, scene]["Auto ship " + site]
                        self.assertEqual((control["role"], control["motion"], control["idle"],
                                          control["pressed"], float(control["drop"])),
                                         ("Chip", "button", "hidden", "FFE3B3FF", 0))
                    self.assertEqual(shots[prefix + "repeat"]["toast"], "자동 납품을 확인해요")

    def test_one_step_edit_keeps_focus_and_explicit_shipments_still_work(self):
        for size, shots in self.shots.items():
            with self.subTest(size=size):
                for case, site, action, bread in (("pending", "1", "Cheese goal", "멜론빵"),
                                                  ("owed", "0", "Loaf goal", "식빵")):
                    prefix = "lane-" + case + "-"
                    self.assertEqual(shots[prefix + "next"]["action"], action)
                    self.assertEqual(shots[prefix + "preview"]["page"], "Target")
                    before, after = shots[prefix + "cancel"], shots[prefix + "saved"]
                    self.assertEqual((before["page"], after["page"]), ("Dispatch", "Dispatch"))
                    self.assertEqual(before["target" + site], bread + " 목표 0개")
                    self.assertEqual(after["target" + site], bread + " 목표 1개")
                    self.assertEqual(after["switch" + site], "자동 켜짐")
                    self.assertEqual(after["toast"], bread + " 목표 0→1개")
                self.assertEqual(shots["lane-mixed-next"]["target0"], "크루아상 목표 2개")
                self.assertEqual(shots["lane-mixed-next"]["target1"], "")
                self.assertEqual(shots["lane-some-sent"]["toast"], "역 앞점 · 치즈빵 한 개 +11골드")
        self.assertIn("지점 매출 57골드", self.shots["1136x640"]["lane-some-sent"]["example"])

    def test_three_minute_sales_reconcile_across_target_levels(self):
        runs = rows(self.proof / "branch-goals.tsv")
        groups = defaultdict(dict)
        for row in runs:
            def n(key):
                return int(row[key])

            group = groups[row["day"], row["sideOven"], row["site"], row["offer"], row["single"]]
            key = (row["on"], n("goal"))
            self.assertNotIn(key, group)
            group[key] = row
            self.assertEqual(n("gross") - n("materials") - n("wages"), n("net"))
            self.assertLessEqual(n("branch"), n("gross"))
            self.assertLessEqual(n("shipped"), n("served"))
            self.assertEqual(n("firstMs") > 0, n("shipped") > 0)
            if row["on"] == "False" or n("goal") == 0:
                self.assertEqual(n("shipped"), 0)
        self.assertEqual((len(runs), len(groups)), (672, 96))
        for single, target, count, first, total in (("True", 5, 48, 14800, 14188),
                                                    ("False", 1, 12, 64250, 3826),
                                                    ("False", 2, 48, None, 5113)):
            samples = [v["True", target] for k, v in groups.items() if k[-1] == single]
            arrived = [int(r["firstMs"]) for r in samples if int(r["shipped"])]
            self.assertEqual(len(arrived), count)
            self.assertEqual(sum(int(r["net"]) for r in samples), total)
            if first:
                self.assertEqual(median(arrived), first)
