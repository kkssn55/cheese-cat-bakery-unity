"""Check a pair against the same remaining orders, with no manual replenishment."""
import csv
from collections import Counter
from itertools import product
from pathlib import Path
import sys


def read(root):
    rows = {}
    with (root / "quotes.tsv").open(encoding="utf-8") as stream:
        for row in csv.DictReader(stream, delimiter="\t"):
            q = {k: v if k in ("kind", "bread", "firstMissing") else int(v) for k, v in row.items()}
            key = q["pair"], q["undo"]
            assert key not in rows and 0 < key[0] <= 960 and key[1] in (0, 1), key
            assert min(q["cash"], q["sales"], q["buyers"], q["empty"], q["over"]) >= 0
            assert q["orders"] == q["buyers"] + q["empty"] + q["over"]
            assert q["buyers"] <= q["covered"] <= q["forecast"] <= q["orders"]
            assert (q["covered"] == q["forecast"]) == (q["firstMissing"] == "None")
            # These profiles have time, room and ingredients. This equality
            # does not extend to a shop with a jammed shelf or empty purse.
            assert q["buyers"] == q["covered"] and q["realMargin"] == q["planMargin"], key
            assert q["quotedDay"] == q["day"] + int(q["done"] > 4) and q["done"] >= 4
            assert q["tag"] in (80, 110, 120, 130, 160)
            assert 0 < q["elapsedMs"] <= 900000 and not q["elapsedMs"] % 50
            assert q["tables"] == int(q["day"] > 1)
            if q["kind"] == "Price":
                assert q["bread"] in ("Cheese", "Croissant") and q["old"] == 100 and q["current"] == q["tag"]
            else:
                assert q["kind"] == "Menu" and q["bread"] == "None"
                assert q["old"] == 0 and q["current"] in (2, 4)
            rows[key] = q
    assert len(rows) == 1920
    return rows


def compare_refills(root, rows):
    # Same in-progress stock, same guest at the counter. Do not compare
    # against a different shop that had its goal set earlier in the day.
    missing = {pair for (pair, _), r in rows.items() if r["firstMissing"] != "None"}
    assert len(missing) == 310
    trials = {}
    with (root / "refills.tsv").open(encoding="utf-8") as stream:
        for entry in csv.DictReader(stream, delimiter="\t"):
            r = {k: int(v) for k, v in entry.items()}
            pair, goal, undo = key = r["pair"], r["goal"], r["undo"]
            assert key not in trials and pair in missing and 1 <= goal <= 6 and undo in (0, 1), key
            q = rows[pair, undo]
            assert q["roll"] == 0 and r["batch"] == min(3, goal, r["space"])
            unit = {1: 7, 2: 5, 4: 7, 5: 5, 12: 6, 13: 7}[q["quotedDay"]]
            assert r["bill"] == unit * r["batch"] and r["afterTray"] >= 0
            assert min(r["cheeseLeft"], r["rollLeft"], r["sales"], r["cash"], r["empty"], r["over"]) >= 0
            assert r["cheeseLeft"] + r["rollLeft"] <= 6 and r["elapsedMs"] > 0
            assert r["buyers"] + r["empty"] + r["over"] == q["orders"]
            # These particular runs have room for a first tray and enough cash.
            assert r["buyers"] == r["covered"] == q["forecast"], key
            assert r["realMargin"] == r["planMargin"] == q["margin"], key
            trials[key] = r
    assert set(trials) == set(product(missing, range(1, 7), (0, 1)))
    summary = Counter()
    for (pair, goal, undo), r in trials.items():
        single = trials[pair, 1, undo]
        assert single["sales"] == r["sales"] and single["remaining"] + 1 == r["remaining"] + goal
        assert single["afterTray"] + single["bill"] == r["afterTray"] + r["bill"]
        assert r["remaining"] == trials[pair, goal, 1 - undo]["remaining"]
        delta = r["cash"] - single["cash"]
        summary[goal, "short"] += r["remaining"] < 0
        summary[goal, "less"] += delta < 0
        summary[goal, "more"] += delta > 0
        summary[goal, "improved"] += r["realMargin"] > rows[pair, undo]["realMargin"]
        if undo:
            before = rows[pair, 1]["realMargin"] - rows[pair, 0]["realMargin"]
            after = r["realMargin"] - trials[pair, goal, 0]["realMargin"]
            summary[goal, "reverse"] += before * after < 0
    for goal in range(1, 7):
        print("goal", goal, *(f"{key}={summary[goal, key]}" for key in (
            "short", "less", "more", "improved", "reverse")))


def compare(root):
    rows = read(root)
    compare_refills(root, rows)
    tally = Counter()
    profiles = set()
    fields = ("kind", "bread", "old", "current", "tag", "day", "done", "cash", "cheese",
              "roll", "clerk", "tables", "quotedDay", "orders")
    for i in range(1, 961):
        keep, back = rows[i, 0], rows[i, 1]
        assert all(keep[k] == back[k] for k in fields), i
        group = keep["kind"], keep["day"] != keep["quotedDay"]
        key = tuple(keep[k] for k in ("kind", "bread", "current", "tag", "day", "clerk", "cheese", "roll", "quotedDay"))
        assert key not in profiles and keep["day"] in (1, 4, 12) and keep["clerk"] in (0, 1)
        assert keep["cheese"] in (1, 3) and keep["roll"] in (0, 2)
        profiles.add(key)
        tally[group] += 1
        demand = back["margin"] - keep["margin"]
        realistic = back["realMargin"] - keep["realMargin"]
        tally[group, "reversed"] += demand * realistic < 0
        tally[group, "vanished"] += demand != 0 and realistic == 0
        tally[group, "no orders"] += keep["orders"] == 0
        tally[group, "no change"] += demand == realistic
        for row in (keep, back):
            tally[group, "optimistic"] += row["forecast"] > row["buyers"]
            for k in ("forecast", "buyers", "empty", "over", "realMargin"):
                tally[group, k] += row[k]
    for group in product(("Price", "Menu"), (False, True)):
        assert tally[group] == 240
        print(*group, *(f"{k}={tally[group, k]}" for k in (
            "optimistic", "reversed", "vanished", "no orders", "no change",
            "forecast", "buyers", "empty", "over", "realMargin")))


if __name__ == "__main__":
    compare(Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent)
