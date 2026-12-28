"""Audit a single discounted order against a tag edit on the same waiting guest."""
from collections import Counter
import csv
from pathlib import Path
import sys


def check(root):
    pairs = {}
    with (root / "discounts.tsv").open(encoding="utf-8") as stream:
        for raw in csv.DictReader(stream, delimiter="\t"):
            r = {k: v if k == "bread" else int(v) for k, v in raw.items()}
            i, change = r["pair"], r["change"]
            assert change in (0, 1) and 1 <= i <= 403 and (i, change) not in pairs
            pairs[i, change] = r
            assert r["bread"] in ("Cheese", "Croissant")
            assert r["menu"] in (0, 2 if r["bread"] == "Cheese" else 4)
            base = 10 if r["bread"] == "Cheese" else 18
            assert r["match"] < r["old"] and r["tag"] == (r["match"] if change else r["old"])
            assert r["payment"] >= (base * r["match"] + 50) // 100
            assert r["old"] in (110, 120, 130, 140, 160) and r["match"] in (80, 100, 120, 130)
            assert r["clerk"] in (0, 1) and r["day"] in (1, 4, 12) and r["target"] in (0, 1, 3)
            assert r["quotedDay"] in (r["day"], r["day"] + 1)
            assert 1 <= r["stock"] <= 3 and 0 <= r["left"] <= 6
            assert min(r[k] for k in ("cash", "opening", "done", "sold", "refused", "empty", "receipts")) >= 0
            assert r["requests"] == r["sold"] + r["refused"] + r["empty"]
            assert r["requests"] >= r["buyers"] >= r["covered"] == r["sold"]
            assert r["margin"] == r["realMargin"] <= r["receipts"]
            assert 0 < r["durationMs"] <= 900000 and not r["durationMs"] % 50

    stats = Counter()
    for i in range(1, 404):
        left, right = pairs[i, 0], pairs[i, 1]
        for k in ("day", "done", "bread", "menu", "clerk", "target", "stock", "old", "match",
                  "payment", "quotedDay", "requests", "opening"):
            assert left[k] == right[k], (i, k)
        assert right["buyers"] >= left["buyers"] and right["sold"] >= left["sold"]
        for k in ("sold", "realMargin", "cash"):
            stats[k, (right[k] > left[k]) - (right[k] < left[k])] += 1
        stats["tomorrow"] += left["quotedDay"] > left["day"]
        stats["more_for_less"] += right["sold"] > left["sold"] and right["realMargin"] < left["realMargin"]
    assert len(pairs) == 806 and stats["tomorrow"] == 117
    for k in ("sold", "realMargin", "cash"):
        print(k, "higher / tied / lower", *(stats[k, c] for c in (1, 0, -1)))
    assert stats["more_for_less"] == 6
    print("tomorrow", stats["tomorrow"], "more loaves for less profit", stats["more_for_less"])


if __name__ == "__main__":
    check(Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent)
