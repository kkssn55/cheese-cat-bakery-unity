"""Replay committed Unity evidence without a display, image library or player."""
import csv
import hashlib
import json
from pathlib import Path
import unittest

import shop_trace
import ui_review


ROOT = Path(__file__).resolve().parents[2] / "docs" / "renders" / "interface" / "handheld"


def table(name):
    with (ROOT / name).open(encoding="utf-8-sig", newline="") as source:
        return list(csv.DictReader(source, delimiter="\t"))


def capture(name):
    return json.loads((ROOT / (name + ".json")).read_text(encoding="utf-8-sig"))


class HandheldReview(unittest.TestCase):
    def test_store_history_still_obeys_the_player_rules(self):
        checks = {
            "ladder": shop_trace.verify_ladder,
            "market": shop_trace.verify_market,
            "signs": shop_trace.verify_signs,
            "reopening": shop_trace.verify_returns,
            "recovery": shop_trace.verify_recovery,
            "shelf": shop_trace.verify_display,
            "waiting": shop_trace.verify_waiting,
        }
        movies = table("play.tsv")
        self.assertEqual(set(checks), {r["기록"] for r in movies})
        self.assertEqual(len(movies), len({r["원본_MP4_SHA256"] for r in movies}))
        for name, verify in checks.items():
            with self.subTest(record=name):
                data = capture(name)
                verify(data["events"] if name == "reopening" else data)
                sources = [r for r in movies if r["기록"] == name]
                self.assertEqual(5 if name == "reopening" else 1, len(sources))
                for clip in sources:
                    self.assertGreater(float(clip["마지막초"]), float(clip["첫초"]))
                    self.assertRegex(clip["원본_MP4_SHA256"], r"^[a-f0-9]{64}$")

    def test_visible_investment_amounts_and_timestamps_match_saves(self):
        snapshots, rows = capture("ladder"), table("ladder.tsv")
        self.assertEqual([r["event"] for r in snapshots], [r["장면"] for r in rows])
        costs = {name + "-bought": str(price) for name, _, price in shop_trace.LADDER}
        previous = -1
        start = float(rows[0]["영상_초"]) - float(rows[0]["HUD부터_초"])
        for snapshot, row in zip(snapshots, rows):
            with self.subTest(event=row["장면"]):
                for label, field in (("일차", "day"), ("잔액", "cash"), ("매출", "sales"),
                                     ("누적구매", "purchases"), ("누적재료비", "materials"),
                                     ("자동계산", "clerkSales"), ("지점수", "branches"),
                                     ("역_납품", "station"), ("공원_납품", "park")):
                    self.assertEqual(snapshot[field], int(row[label]))
                self.assertEqual(costs.get(row["장면"], "-"), row["이때_구매가"])
                now = float(row["HUD부터_초"])
                self.assertGreater(now, previous)
                self.assertAlmostEqual(start, float(row["영상_초"]) - now, delta=.003)
                previous = now

    def test_play_sheets_and_full_plate_digests(self):
        plates = {}
        for row in table("stills.tsv"):
            name = row["합본"]
            if name not in plates:
                plates[name] = hashlib.sha256((ROOT / name).read_bytes()).hexdigest()
            self.assertRegex(row["원본_PNG_SHA256"], r"^[a-f0-9]{64}$")
            self.assertEqual(plates[name], row["합본_WEBP_SHA256"])
        self.assertEqual(set(plates), {"expansion.webp", "branches.webp", "windows.webp",
                                      "restart.webp", "decision.webp", "restore-price.webp"})

    def test_wallet_shapes_match_for_every_balance_and_viewport(self):
        variants = {}
        for row in table("wallet.tsv"):
            screen = row["해상도"]
            case = row["묶음"]
            variants.setdefault(screen, {})
            self.assertNotIn(case, variants[screen])
            variants[screen][case] = row["잔액"], row["수익"], row["날짜"]
            self.assertEqual("Chip", row["잔액_모양"])
            self.assertEqual("Secondary", row["날짜_모양"])
            self.assertGreaterEqual(float(row["잔액_최소대비"]), 4.5)
        self.assertEqual(9, len(variants))
        self.assertEqual(14, len(variants["1136x640"]))
        self.assertIn("2622x1206", variants)
        for screen, samples in variants.items():
            self.assertEqual(variants["1136x640"], samples, screen)
