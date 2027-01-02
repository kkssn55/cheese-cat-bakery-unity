"""Common checks for full-screen UI evidence from the Unity player."""
import csv
import hashlib
from collections import defaultdict
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2] / "docs/renders/interface/handheld"


def rows(path):
    with path.open(encoding="utf-8-sig", newline="") as handle:
        return list(csv.DictReader(handle, delimiter="\t"))


class HandheldEvidence:
    """Each review supplies the directory, scene and contact totals and one required pair."""

    proof: Path
    totals: tuple
    required_pair: tuple
    metrics = ("page", "keys", "primary", "selected", "wallet", "day",
               "account", "toast", "track", "requires", "payment", "state")

    @classmethod
    def setUpClass(cls):
        cls.sizes = {r["screen"]: r for r in rows(ROOT / "totals/sizes.tsv")}
        cls.shots = {size: {} for size in cls.sizes}
        cls.contacts = defaultdict(dict)
        for r in rows(cls.proof / "screens.tsv"):
            group = cls.shots[r["size"]]
            if r["scene"] in group:
                raise ValueError("Repeated scene " + str(r))
            group[r["scene"]] = r
        for r in rows(cls.proof / "keys.tsv"):
            group = cls.contacts[r["size"], r["scene"]]
            if r["key"] in group:
                raise ValueError("Repeated key " + str(r))
            group[r["key"]] = r

    def test_two_phones_and_ten_more_frames_keep_the_same_choices(self):
        base = self.shots["1136x640"]
        self.assertEqual((len(self.shots), len(base)), (12, self.totals[0]))
        self.assertEqual(set(self.contacts), {(s, n) for s in self.shots for n in base})
        states = ("state", "role", "chosen", "fill", "edge", "motion",
                  "scale", "down", "drop", "idle", "pressed", "shadow")
        for size, shots in self.shots.items():
            width, height = map(int, size.split("x"))
            scale = float(self.sizes[size]["density"])
            left, bottom, right, top = map(float, self.sizes[size]["safe"].split("/"))
            self.assertEqual(shots.keys(), base.keys())
            self.assertEqual(sum(int(r["keys"]) for r in shots.values()), self.totals[1])
            for scene, shot in shots.items():
                with self.subTest(size=size, scene=scene):
                    for metric in self.metrics:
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
                            if name == shot.get("payment"):
                                self.assertEqual((key["role"], key["edge"]), ("Secondary", "Cocoa300"))
                        if shot["page"] == "Growth" and name.startswith("Grow "):
                            for link in ("Team", "Dispatch"):
                                footer = keys[link]
                                # Unity records contacts in pixels, design gutters in canvas units.
                                pixels = y-float(footer["y"])-float(footer["height"])
                                self.assertGreaterEqual(pixels + .02, 16 * float(shot["canvas"]))

    def test_uncropped_exports_have_a_pair_and_match_the_index(self):
        all_frames = rows(self.proof / "frames.tsv")
        pairs = defaultdict(set)
        names = set()
        for r in all_frames:
            prefix = "" if r["stage"] == "after" else r["stage"] + "-"
            name = r["size"]+"-"+prefix+r["scene"]+".webp"
            data = (self.proof / name).read_bytes()
            self.assertEqual(hashlib.sha256(data).hexdigest(), r["webpSha256"], name)
            self.assertRegex(r["sha256"], r"^[0-9a-f]{64}$")
            self.assertEqual(data[8:16], b"WEBPVP8 ")
            self.assertEqual(tuple(int.from_bytes(data[i:i+2], "little") & 0x3fff for i in (26, 28)),
                             tuple(map(int, r["size"].split("x"))), name)
            self.assertNotIn(name, names)
            names.add(name)
            if r["size"] != "640x360":
                pairs[r["stage"], r["scene"]].add(r["size"])
        self.assertEqual(names, {p.name for p in self.proof.glob("*.webp")})
        self.assertIn(self.required_pair, pairs)
        for pair in pairs.values():
            self.assertEqual(pair, {"1136x640", "2622x1206"})
