from collections import Counter
from csv import DictReader
from pathlib import Path
import sys

p = Path(sys.argv[1]) / "signs.tsv"
rows = [{k: v if k in {"special", "choice"} else int(v) for k, v in r.items()}
        for r in DictReader(p.open(encoding="utf-8"), delimiter="\t")]
assert len(rows) == 2592
by_pair = {}
for r in rows:
    assert r["choice"] not in by_pair.setdefault(r["pair"], {})
    by_pair[r["pair"]][r["choice"]] = r
    assert r["orders"] == r["sold"] + r["refused"] + r["empty"]
    assert 0 <= r["sold"] <= r["covered"] <= r["buyers"] <= r["orders"]
    assert 0 <= r["realMargin"] <= r["ceiling"] <= r["margin"]
    assert r["closing"] == r["opening"] + r["receipts"] - r["restock"]
    assert r["receipts"] >= r["realMargin"]
    assert r["choice"] == "keep" or r["tips"] == 0
    assert r["tips"] <= r["sold"]
    if r["sold"] == r["covered"]:
        assert r["realMargin"] == r["ceiling"]
    if r["sold"] == r["buyers"]:
        assert r["realMargin"] == r["margin"]

conditions = set()
picked = Counter()
for pair in range(1, 865):
    options = by_pair[pair]
    a, b, c = [options[k] for k in ("keep", "plain", "restore")]
    assert len(options) == 3
    common = ("day", "staff", "special", "tag", "otherTag", "goal", "otherGoal", "locked", "opening", "orders")
    assert all(a[k] == b[k] == c[k] for k in common)
    conditions.add(tuple(a[k] for k in common[:8]))
    assert a["tag"] in (80, 100, 120, 130)
    assert a["otherTag"] in (80, 100, 120)
    assert a["goal"] in (0, 1, 3) and a["otherGoal"] in (1, 2)
    assert a["day"] in (1, 2, 5) and a["staff"] in (0, 1) and a["locked"] in (0, 1)
    # The first floor also unlocks the loaf. Day five rotates through three choices there.
    slot = (a["day"] - 1) % (3 if a["staff"] else 2)
    assert a["special"] == ("Cheese", "Croissant", "Loaf")[slot]
    for metric in ["realMargin", "ceiling", "sold", "closing"]:
        best = max(x[metric] for x in (a, b, c))
        winners = tuple(k for k, opt in options.items() if opt[metric] == best)
        picked[metric, winners] += 1

assert len(conditions) == 864
# These are comparison fixtures with sufficient cash and no labour changes
# in service. Under those conditions every reachable buyer must be served.
assert all(r["realMargin"] == r["ceiling"] for r in rows)
assert all(r["sold"] == r["covered"] for r in rows)
for metric in ["realMargin", "ceiling", "sold", "closing"]:
    print(metric, {"/".join(k): v for (m, k), v in picked.items() if m == metric})
print("forecast agrees with realized margin", sum(r["ceiling"] == r["realMargin"] for r in rows))
print("full demand met", sum(r["sold"] == r["buyers"] for r in rows))
print("more after restoring", sum(x["restore"]["realMargin"] > x["keep"]["realMargin"] for x in by_pair.values()))
print("fewer after restoring", sum(x["restore"]["realMargin"] < x["keep"]["realMargin"] for x in by_pair.values()))
print("zero tips", sum(x["keep"]["tips"] == 0 for x in by_pair.values()))
print("trials", len(by_pair), "paths", len(rows))
