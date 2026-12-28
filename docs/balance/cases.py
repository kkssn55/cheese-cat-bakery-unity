"""Compare the same store with no changes, smaller goals, or a new display case.

Only the fourth path requests one existing sample by hand, at 3 seconds.
A visit in these runs may end in a sale, an empty shelf, or a price refusal.
"""
import csv
from collections import Counter
from itertools import product
from pathlib import Path
import sys


def read(root):
    rows = {}
    with (root / "cases.tsv").open(encoding="utf-8") as stream:
        for raw in csv.DictReader(stream, delimiter="\t"):
            r = {k: v if k == "choice" else int(v) for k, v in raw.items()}
            i, action = r["id"], r["choice"]
            key = (i, action)
            assert key not in rows and 1 <= i <= 576, key
            rows[key] = r
            buy = action in ("Buy", "Mill")
            assert action in ("Keep", "Trim", "Buy") or (action == "Mill" and r["start"] == 45)
            size = 10 if buy else 6
            assert r["needed"] == r["g1"] + r["g2"] == 10 - r["upgradedSpace"], key
            assert 1 <= r["goal1"] <= r["g1"] <= 6 and 1 <= r["goal2"] <= r["g2"] <= 6
            final = r["goal1"] + r["goal2"]
            assert size - final == r["free"]
            if action == "Trim":
                assert final == min(r["needed"], 6) and r["goal1"] >= min(3, r["g1"])
                assert r["edits"] == (r["goal1"] != r["g1"]) + (r["goal2"] != r["g2"])
            else:
                assert r["edits"] == 0 and final == r["needed"]
            assert r["paid"] == (45 if buy else 0)
            assert r["net"] == r["sales"] - r["costs"]
            assert r["cash"] == r["start"] - r["paid"] + r["net"], key
            assert min(r[k] for k in ("served", "empty", "over", "sales", "cash", "costs",
                                       "cheeseLeft", "rollLeft")) >= 0
            assert r["cheeseLeft"] + r["rollLeft"] <= r["peak"] <= size
            for k in ("firstSaleMs", "fullMs", "fundsMs"):
                assert 0 <= r[k] <= 600000 and r[k] % 50 == 0
            assert (r["firstSaleMs"] > 0) == (r["served"] > 0) == (r["sales"] > 0)
    return rows


def signature(r):
    return tuple(r[k] for k in ("board", "start", "tag", "g1", "g2", "help"))


def compare(rows):
    profiles = set(product((0, 6), (45, 52, 70, 120), (80, 100, 110, 120),
                           ((3, 2), (3, 3), (6, 1), (1, 6), (3, 4), (4, 5), (6, 4), (4, 6), (6, 6)),
                           (0, 1)))
    sales = Counter()
    results = Counter()
    for i in range(1, 577):
        keep, trim, buy = (rows[i, a] for a in ("Keep", "Trim", "Buy"))
        assert signature(keep) == signature(trim) == signature(buy)
        board, start, tag, a, b, help_sales = signature(keep)
        profiles.remove((board, start, tag, (a, b), help_sales))
        if a + b <= 6:
            assert dict(trim, choice="Keep") == keep
        if start == 45:
            assert buy["cash"] == buy["served"] == buy["peak"] == 0
            assert buy["fundsMs"] == 600000
            mill = rows[i, "Mill"]
            assert signature(mill) == signature(buy)
            assert mill["served"] and mill["cash"] > 0 and mill["paid"] == buy["paid"]
            sales[mill["firstSaleMs"]] += 1
        else:
            assert (i, "Mill") not in rows and min(r["served"] for r in (keep, trim, buy)) > 0
            for other in (keep, trim):
                for field in ("net", "cash"):
                    diff = buy[field] - other[field]
                    sign = (diff > 0) - (diff < 0)
                    results[other["choice"], field, sign] += 1
    assert not profiles and len(rows) == 1872
    assert sales == {21000: 72, 21250: 36, 127500: 36}, sales
    for choice, field in product(("Keep", "Trim"), ("net", "cash")):
        counts = tuple(results[choice, field, s] for s in (1, 0, -1))
        assert sum(counts) == 432 and counts[0] > 0 and counts[2] > 0, counts
        print("Buy vs", choice, field, "higher / tied / lower", counts)
    print("first sale after a single request for a sample (ms)", dict(sorted(sales.items())))


if __name__ == "__main__":
    compare(read(Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent))
