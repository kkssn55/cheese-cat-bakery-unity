"""Cross-check the six pressed buttons and layer update counts on two phones."""
from collections import defaultdict
import hashlib
import unittest

from handheld_evidence import ROOT, rows


class PressResponseReview(unittest.TestCase):
    proof = ROOT / "press-response"
    sizes = {"1136x640", "2622x1206"}
    buttons = {"Options", "Close page", "Recipes", "Batch", "Recipe Croissant", "Quantity 1"}

    def test_the_original_pressed_pixels_match_at_both_sizes(self):
        group = defaultdict(dict)
        for r in rows(self.proof / "frames.tsv"):
            size, key, stage = r["size"], r["key"], r["stage"]
            self.assertIn(key, self.buttons)
            self.assertIn(size, self.sizes)
            self.assertNotIn(stage, group[size, key])
            group[size, key][stage] = r["patchHash"]
            self.assertRegex(r["patchHash"], r"^[0-9a-f]{64}$")
            self.assertRegex(r["original"], r"^[0-9a-f]{64}$")
            self.assertEqual(r["file"], f"{size}-{stage}-{key.replace(' ', '-')}.webp")
            data = (self.proof / r["file"]).read_bytes()
            self.assertEqual(hashlib.sha256(data).hexdigest(), r["webpSha256"])
            self.assertEqual(data[8:16], b"WEBPVP8 ")
            self.assertEqual(tuple(int.from_bytes(data[i:i+2], "little") & 0x3fff for i in (26, 28)),
                             tuple(map(int, size.split("x"))))
            self.assertGreaterEqual(int(r["patchWidth"]), 80)
        self.assertEqual(len(group), 12)
        for patches in group.values():
            self.assertEqual(set(patches), {"before", "after"})
            self.assertEqual(patches["before"], patches["after"])

    def test_raised_state_shade_and_hit_box_stay_in_sync(self):
        buttons = {(r["size"], r["stage"], r["key"]): r for r in rows(self.proof / "keys.tsv")}
        self.assertEqual(len(buttons), 24)
        geometry = ("x", "y", "width", "height", "density")
        colours = ("role", "selected", "fill", "edge", "idle", "pressed", "scale", "down")
        for size in self.sizes:
            for key in self.buttons:
                a = buttons[size, "before", key]
                b = buttons[size, "after", key]
                for field in geometry + colours:
                    self.assertEqual(a[field], b[field])
                for field in colours:
                    self.assertEqual(b[field], buttons["1136x640", "after", key][field])
                self.assertGreaterEqual(min(float(b["width"]), float(b["height"]))/float(b["density"]), 56)
                self.assertNotEqual(b["idle"], b["pressed"])
                self.assertEqual((float(b["scale"]), float(b["down"])), (.96, -3))
        screens = rows(self.proof / "screens.tsv")
        self.assertEqual(len(screens), 8)
        for r in screens:
            self.assertGreaterEqual(float(r["touch"]), 56)
            self.assertGreaterEqual(float(r["contrast"]), 4.5)
            self.assertEqual(int(r["selected"]), int(r["page"] in ("Prepare", "Portions")))

    def test_border_and_shadow_requests_are_removed_from_opaque_keys(self):
        runs = defaultdict(dict)
        for r in rows(self.proof / "layers.tsv"):
            key, stage = r["key"], r["stage"]
            counts = tuple(int(r[k]) for k in ("border", "fill", "shadow"))
            self.assertIn(key, self.buttons)
            self.assertEqual((r["pressBytes"], r["cancelBytes"]), ("0", "0"))
            if stage == "after":
                self.assertEqual(counts, (12, 12, 12) if key in ("Recipes", "Options") else (0, 12, 0))
            group = runs[r["size"], stage, r["run"]]
            self.assertNotIn(key, group)
            group[key] = sum(counts)
        self.assertEqual(len(runs), 10)
        for (_, stage, _), changed in runs.items():
            self.assertEqual(set(changed), self.buttons)
            self.assertEqual(sum(changed.values()), 480 if stage == "before" else 120)

    def test_time_to_handle_and_time_to_read_pixels_are_separate(self):
        trials = defaultdict(set)
        for r in rows(self.proof / "time.tsv"):
            bucket = trials[r["size"], r["stage"], r["run"], r["key"]]
            self.assertNotIn(int(r["trial"]), bucket)
            bucket.add(int(r["trial"]))
            cpu, frame, read = (float(r[k]) for k in ("callbackMs", "endOfFrameMs", "readbackMs"))
            self.assertLessEqual(cpu, frame)
            self.assertLessEqual(frame, read)
            self.assertGreaterEqual(10*int(r["changed"]), int(r["pixels"]))
            if r["stage"] == "after":
                self.assertLessEqual(frame, 100)
        self.assertEqual(len(trials), 36)
        self.assertTrue(all(group == set(range(1, 13)) for group in trials.values()))
