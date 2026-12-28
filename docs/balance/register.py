"""Check every register preview against two independent till and payroll ledgers."""
import csv
from collections import Counter
from pathlib import Path
import sys

rows = {}
for item in csv.DictReader((Path(sys.argv[1]) / "register.tsv").open(encoding="utf-8"), delimiter="\t"):
    r = {key: value if key in ("bread", "duty") else int(value) for key, value in item.items()}
    group = rows.setdefault(r["pair"], {})
    assert r["duty"] not in group
    group[r["duty"]] = r
    assert 0 <= r["sold"] == r["covered"] <= r["demand"] <= r["orders"]
    assert r["orders"] == r["sold"] + r["empty"] + r["refused"]
    assert 0 <= r["realMargin"] == r["margin"] <= r["receipts"] == r["quote"]
    assert r["closing"] == r["opening"] + r["receipts"] - r["restock"] - r["wages"] >= 0
    assert 0 < r["ms"] <= 900000
    if r["duty"] == "Rest":
        assert r["paid"] == r["wages"] == 0
    else:
        assert r["duty"] == "Register" and r["paid"] == r["sold"]
        assert r["wages"] == r["ms"] // 20000
    if not r["goal"]:
        assert r["sold"] <= r["ready"]
    assert r["day"] in (1, 2, 5) and r["bread"] in ("Cheese", "Croissant")
    assert r["tag"] in (80, 100, 110, 120, 130, 160) and r["seats"] in (2, 4)
    assert r["goal"] in (0, 2) and r["ready"] in (0, 1, 3) and r["fatigue"] in (0, 80)

def outcome(x):
    return "higher" if x > 0 else "lower" if x < 0 else "same"

conditions = set()
scores = Counter()
for pair in range(1, 865):
    a, b = rows[pair]["Register"], rows[pair]["Rest"]
    same = ("day", "bread", "tag", "seats", "goal", "ready", "fatigue", "orders", "matches", "opening")
    assert all(a[k] == b[k] for k in same)
    conditions.add(tuple(a[k] for k in same[:7]))
    assert a["matches"] == a["demand"] - b["demand"] >= a["sold"] - b["sold"] >= 0
    before = a["realMargin"] - b["realMargin"]
    after = before - a["wages"]
    scores["sales", outcome(a["sold"] - b["sold"])] += 1
    scores["margin", outcome(before)] += 1
    scores["payroll", outcome(after)] += 1
    scores["matched"] += a["matches"] > 0
    scores["displaced"] += before < 0 and a["sold"] == b["sold"]
    scores["wage reversal"] += before > 0 and after < 0
    scores["stocked"] += a["goal"] == 2 and before > 0
    scores["no refill"] += a["goal"] == 0 and before < 0
assert len(rows) == len(conditions) == 864
print("pairs", len(rows), dict(scores))
