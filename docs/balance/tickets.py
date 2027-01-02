"""Compare the first live funding quote with the store two seconds later."""
from collections import Counter
import csv
from itertools import product
from pathlib import Path
from statistics import median
import sys


def check(root):
    fields = ("board", "tag", "g1", "g2", "project")
    tracked = set()
    policies = set()
    for board in (0, 2, 4):
        cheese = (3,) if board == 4 else (1, 2, 3, 5)
        roll = (2,) if board == 2 else (1, 2, 3, 5)
        policies.update(product([board], range(70, 161, 10), cheese, roll, ("Tables", "Showcase")))
    runs = {}
    with (root / "tickets.tsv").open(encoding="utf-8", newline="") as source:
        for raw in csv.DictReader(source, delimiter="\t"):
            r = {k: v if k in ("project", "choice", "bread") else int(v) for k, v in raw.items()}
            path = runs.setdefault(r["id"], {})
            assert r["choice"] not in path
            path[r["choice"]] = r
            assert r["paid"] >= 0 and r["cash"] >= 0 and 0 <= r["fundsMs"] <= 180000
            assert r["missed"] >= r["empty"] + r["over"] >= 0
            if r["ms"] == -1:
                assert r["choice"] == "None" and r["net"] == 0 and r["purchase"] == -1
                continue
            assert r["choice"] in ("Wait", "Sell") and 0 < r["ms"] <= 120000 and r["ms"] % 500 == 0
            assert r["price"] == (30 if r["project"] == "Tables" else 45)
            assert r["start"] >= 0 and r["net"] > 0 and r["day"] >= 1 and r["guest"] >= 0
            assert r["discount"] in (0, 1) and r["bread"] in ("Cheese", "Croissant")
            assert r["missing"] > 0 or r["price"] > r["start"]
            assert r["short"] == max(0, r["price"] - r["start"] - r["net"])
            assert r["reserve"] >= 0 and not (r["reserve"] and r["short"])
            assert r["due"] == max(0, r["price"] - r["revisit"])
            assert r["low"] >= 0 and not (r["low"] and r["due"])
            if r["choice"] == "Sell":
                assert r["soldByRevisit"] == 1 and r["revisit"] == r["start"] + r["net"]
                assert (r["due"], r["low"]) == (r["short"], r["reserve"])
            if r["purchase"] < 0:
                assert r["purchase"] == r["after"] == -1
            else:
                assert r["ms"] + 2000 <= r["purchase"] <= 180000
                assert r["after"] >= r["needed"] >= 0
                if r["purchase"] == r["ms"] + 2000:
                    assert r["after"] + r["price"] == r["revisit"] and r["low"] == 0

    def net(r):
        return r["cash"] + (r["price"] if r["purchase"] >= 0 else 0) - 40

    stats = {0: Counter(), 1: Counter()}
    earlier = {0: [], 1: []}
    quote = Counter()
    assert set(runs) == set(range(1, len(policies) + 1))
    for pair in runs.values():
        first = next(iter(pair.values()))
        policy = tuple(first[k] for k in fields)
        assert policy in policies and policy not in tracked
        tracked.add(policy)
        if "None" in pair:
            assert len(pair) == 1
            quote["none"] += 1
            continue
        assert set(pair) == {"Sell", "Wait"}
        s, w = pair["Sell"], pair["Wait"]
        same = fields + ("ms", "day", "guest", "bread", "discount", "start", "price", "missing",
                         "net", "short", "reserve", "tomorrow")
        assert all(s[k] == w[k] for k in same)
        quote["short" if s["short"] else "ingredients" if s["reserve"] else "covered"] += 1
        if not s["short"] and not s["reserve"]:
            assert s["purchase"] == s["ms"] + 2000
        kind = s["discount"]
        counts = stats[kind]
        counts["pairs"] += 1
        counts["more orders"] += s["paid"] > w["paid"]
        counts["higher"] += net(s) > net(w)
        counts["equal"] += net(s) == net(w)
        counts["lower"] += net(s) < net(w)
        if w["purchase"] < 0:
            counts["sell only" if s["purchase"] >= 0 else "neither"] += 1
        elif 0 <= s["purchase"] < w["purchase"]:
            earlier[kind].append(w["purchase"] - s["purchase"])
        elif w["purchase"] == s["purchase"]:
            counts["same time"] += 1
        else:
            counts["wait earlier"] += 1
    print("First eligible order within 120s", dict(quote))
    for kind, deltas in earlier.items():
        print("Discount" if kind else "Full price", dict(stats[kind]),
              "earlier for both", len(deltas), "median ms", median(deltas) if deltas else "-")


if __name__ == "__main__":
    check(Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent)
