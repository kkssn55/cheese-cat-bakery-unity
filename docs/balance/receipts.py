"""Reconcile the last refusal with today's prices and actual sales."""
from collections import Counter
import csv
from pathlib import Path
import sys


def check(root):
    rows, conditions, stats = {}, set(), Counter()
    with (root / "receipts.tsv").open(encoding="utf-8") as source:
        for raw in csv.DictReader(source, delimiter="\t"):
            row = {k: v if k in ("bread", "decision") else int(v) for k, v in raw.items()}
            pair, action = row["pair"], row["decision"]
            assert 1 <= pair <= 346 and action in ("keep", "budget", "first")
            assert (pair, action) not in rows
            rows[pair, action] = row
            base = {"Cheese": 10, "Croissant": 18}[row["bread"]]
            assert row["day"] in (2, 5, 13) and row["goal"] in (1, 2, 3) and row["clerk"] in (0, 1)
            assert row["menu"] in (0, 2 if base == 10 else 4)
            assert 110 <= row["old"] <= 160 and row["old"] % 10 == 0
            assert 70 <= row["tag"] <= 160 and row["tag"] % 10 == 0
            assert row["price"] == (base * row["tag"] + 50) // 100
            assert row["budget"] in {(base * tag + 50) // 100 for tag in (80, 100, 120, 130, 140, 150)}
            assert 1 <= row["orders"] <= 17 and row["orders"] == row["sold"] + row["refused"] + row["empty"]
            assert row["orders"] >= row["buyers"] == row["sold"]
            assert row["receipts"] >= row["realMargin"] == row["margin"]
            assert row["receipts"] >= row["sold"] and bool(row["receipts"]) == bool(row["sold"])
            assert 0 <= row["stock"] <= row["goal"] and 0 <= row["left"] <= row["goal"]
            assert min(row[k] for k in ("opening", "closing", "refused", "empty", "buyers")) >= 0
            assert 0 < row["ms"] <= 900000 and row["ms"] % 50 == 0

    same = ("bread", "day", "menu", "clerk", "goal", "old", "budget", "orders", "stock", "opening")
    for pair in range(1, 347):
        keep, match = rows[pair, "keep"], rows[pair, "budget"]
        signature = tuple(keep[k] for k in same[:6])
        assert signature not in conditions
        conditions.add(signature)
        assert all(keep[k] == match[k] for k in same)
        assert keep["tag"] == keep["old"] and keep["price"] > match["price"] == keep["budget"]
        assert match["sold"] >= keep["sold"]
        for k in ("sold", "realMargin", "closing"):
            stats[k, (match[k] > keep[k]) - (match[k] < keep[k])] += 1
        stats["tradeoff"] += match["sold"] > keep["sold"] and match["realMargin"] < keep["realMargin"]
        lower = rows.get((pair, "first"))
        assert (lower is not None) == (match["buyers"] == 0)
        if lower is not None:
            assert all(keep[k] == lower[k] for k in same)
            assert lower["day"] == 2 and lower["bread"] == "Cheese" and lower["tag"] == 100
            assert lower["buyers"] == 3 and lower["receipts"] == 30 and lower["realMargin"] == 18
            stats["nobody"] += 1
    assert len(rows) == 704 and stats["nobody"] == 12 and stats["tradeoff"] == 37
    for k in ("sold", "realMargin", "closing"):
        print(k, "higher / equal / lower", *(stats[k, c] for c in (1, 0, -1)))
    print("still unaffordable", stats["nobody"], "more buyers, less profit", stats["tradeoff"])


if __name__ == "__main__":
    check(Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent)
