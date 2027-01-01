"""Check expansion, invoice and input records captured from the Unity player."""
import csv
import hashlib
import unittest
from collections import defaultdict
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2] / "docs/renders/interface/handheld"
PROOF = ROOT / "growth"


def rows(path):
    with path.open(encoding="utf-8-sig", newline="") as handle:
        return list(csv.DictReader(handle, delimiter="\t"))


class GrowthReview(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.sizes = {r["screen"]: r for r in rows(ROOT / "totals/sizes.tsv")}
        cls.shots = {size: {} for size in cls.sizes}
        cls.contacts = defaultdict(dict)
        for r in rows(PROOF / "screens.tsv"):
            group = cls.shots[r["size"]]
            if r["scene"] in group:
                raise ValueError("Repeated scene " + str(r))
            group[r["scene"]] = r
        for r in rows(PROOF / "keys.tsv"):
            group = cls.contacts[r["size"], r["scene"]]
            if r["key"] in group:
                raise ValueError("Repeated key " + str(r))
            group[r["key"]] = r

    def test_two_phones_and_ten_more_frames_keep_the_same_choices(self):
        base = self.shots["1136x640"]
        self.assertEqual((len(self.shots), len(base)), (12, 102))
        self.assertEqual(set(self.contacts), {(s, n) for s in self.shots for n in base})
        states = ("state", "role", "chosen", "fill", "edge", "motion",
                  "scale", "down", "drop", "idle", "pressed", "shadow")
        for size, shots in self.shots.items():
            width, height = map(int, size.split("x"))
            scale = float(self.sizes[size]["density"])
            left, bottom, right, top = map(float, self.sizes[size]["safe"].split("/"))
            self.assertEqual(shots.keys(), base.keys())
            self.assertEqual(sum(int(r["keys"]) for r in shots.values()), 480)
            for scene, shot in shots.items():
                with self.subTest(size=size, scene=scene):
                    for metric in ("page", "keys", "primary", "selected", "wallet", "day",
                                   "account", "toast", "track", "requires", "payment", "state"):
                        self.assertEqual(shot[metric], base[scene][metric], metric)
                    self.assertGreaterEqual(float(shot["touch"]), 56)
                    self.assertGreaterEqual(float(shot["contrast"]), 4.5)
                    self.assertGreaterEqual(float(shot["gap"]), 15.99)
                    keys = self.contacts[size, scene]
                    first = self.contacts["1136x640", scene]
                    self.assertEqual(keys.keys(), first.keys())
                    self.assertEqual(len(keys), int(shot["keys"]))
                    for name, key in keys.items():
                        self.assertEqual([key[v] for v in states], [first[name][v] for v in states], name)
                        x, y, w, h = (float(key[k]) for k in ("x", "y", "width", "height"))
                        self.assertGreaterEqual(min(x-left, y-bottom, width-right-x-w, height-top-y-h), -.1, name)
                        self.assertGreaterEqual(min(w, h)/scale, 55.999, name)
                        if key["motion"] == "button":
                            self.assertNotEqual(key["idle"], key["pressed"])
                            self.assertEqual((float(key["scale"]), float(key["down"])), (.96, -3))
                        if key["state"] == "off":
                            self.assertEqual((key["motion"], float(key["drop"])), ("disabled", 0))
                            if name == shot["payment"]:
                                self.assertEqual((key["role"], key["edge"]), ("Secondary", "Cocoa300"))
                        if shot["page"] == "Growth" and name.startswith("Grow "):
                            for link in ("Team", "Dispatch"):
                                footer = keys[link]
                                # Unity records contacts in pixels, design gutters in canvas units.
                                pixels = y-float(footer["y"])-float(footer["height"])
                                self.assertGreaterEqual(pixels + .02, 16 * float(shot["canvas"]))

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

    def test_uncropped_exports_have_a_pair_and_match_the_index(self):
        all_frames = rows(PROOF / "frames.tsv")
        pairs = defaultdict(set)
        names = set()
        for r in all_frames:
            prefix = "" if r["stage"] == "after" else r["stage"] + "-"
            name = r["size"]+"-"+prefix+r["scene"]+".webp"
            data = (PROOF / name).read_bytes()
            self.assertEqual(hashlib.sha256(data).hexdigest(), r["webpSha256"], name)
            self.assertRegex(r["sha256"], r"^[0-9a-f]{64}$")
            self.assertEqual(data[8:16], b"WEBPVP8 ")
            self.assertEqual(tuple(int.from_bytes(data[i:i+2], "little") & 0x3fff for i in (26, 28)),
                             tuple(map(int, r["size"].split("x"))), name)
            self.assertNotIn(name, names)
            names.add(name)
            if r["size"] != "640x360":
                pairs[r["stage"], r["scene"]].add(r["size"])
        self.assertEqual(names, {p.name for p in PROOF.glob("*.webp")})
        self.assertIn(("after", "gain-ticket"), pairs)
        for pair in pairs.values():
            self.assertEqual(pair, {"1136x640", "2622x1206"})
