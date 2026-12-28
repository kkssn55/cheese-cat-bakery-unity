#!/usr/bin/env python3
"""Check matching 5-minute runs and summarize the intervention in each pair."""
import csv
import itertools
import pathlib
import statistics
import sys


def read(path, axes):
    # One complete run per condition. Reject both missing and duplicate rows.
    rows = {}
    with path.open(encoding="utf-8-sig", newline="") as stream:
        for line, row in enumerate(csv.DictReader(stream, delimiter="\t"), 2):
            if None in row or None in row.values():
                raise ValueError(f"{path}:{line}: malformed row")
            row = {k: v if k in ("last", "policy", "bread") else int(v) for k, v in row.items()}
            key = tuple(row[k] for k in axes.split())
            if key in rows:
                raise ValueError(f"{path}:{line}: duplicate {key}")
            if (row["missed"] != row["empty"] + row["over"] or
                    (row["first"] == -1) != (row["paid"] == 0) or
                    not 0 <= row["fundsMs"] <= 300000):
                raise ValueError(f"{path}:{line}: inconsistent order counts")
            cost = 30 if row.get("purchase", -1) >= 0 else 0
            if row["cash"] != 40 + row["net"] - cost or row["cash"] < 0:
                raise ValueError(f"{path}:{line}: unreconciled cash")
            rows[key] = row
    return rows


def diff(label, pairs, column="net", unit=1):
    changes = [(b[column] - a[column]) / unit for a, b in pairs]
    print(label, len(changes), "higher", sum(v > 0 for v in changes),
          "equal", changes.count(0), "lower", sum(v < 0 for v in changes),
          "mean delta", round(statistics.mean(changes), 4))


def menus():
    for board in [0, 2, 4]:
        for g1 in [3] if board == 4 else range(1, 5):
            for g2 in [2] if board == 2 else range(1, 5):
                yield board, g1, g2


def tables(root):
    rows = read(root / "timing.tsv", "board g1 g2 tag help cadence policy")
    prices = [70, 80, 90, 100, 110, 120, 130, 160]
    count, bought, risk = 0, 0, []
    for menu, tag, help_, interval in itertools.product(menus(), prices, [0, 1], [1000, 5000, 10000]):
        key = (*menu, tag, help_, interval)
        start, a, b, reserve, minute, skip = (rows[(*key, p)] for p in
            ("Start", "Sale", "Quote", "Seven", "Minute", "Skip"))
        count += 1
        if (start["purchase"] != 0 or skip["purchase"] != -1 or
                (reserve["purchase"] >= 0 and reserve["after"] < 7) or
                (minute["purchase"] >= 0 and minute["purchase"] < 60000) or
                a["first"] != b["first"] or a["first"] != skip["first"]):
            raise ValueError(f"{key}: policy mismatch")
        for row in (a, b):
            if row["purchase"] >= 0 and (row["first"] < 0 or row["purchase"] < row["first"]
                                        or row["purchase"] % interval):
                raise ValueError(f"{key}: impossible purchase")
        if b["purchase"] >= 0 and (b["after"] < b["needed"] or b["purchase"] < a["purchase"]):
            raise ValueError(f"{key}: did not reserve the displayed cost")
        if a["purchase"] >= 0:
            bought += 1
            if a["after"] < a["needed"]:
                risk.append((a, b))
                continue
        # Waiting for zero extra money should have no effect on any field.
        if dict(a, policy="Quote") != b:
            raise ValueError(f"{key}: spurious delay")
    if count * 6 != len(rows):
        raise ValueError("Unexpected timing rows")
    paired = [(a, b) for a, b in risk if b["purchase"] >= 0]
    print("Timing", len(rows), "paths", count, "purchased", bought,
          "short", len(risk), "still waiting", len(risk) - len(paired))
    diff("Operating profit", paired)
    diff("Extra wait (s)", paired, "purchase", 1000)
    diff("Funds blocked (s)", paired, "fundsMs", 1000)
    for board in [0, 2, 4]:
        diff(f"Menu {board}", [p for p in paired if p[0]["board"] == board])


def prices(root):
    rows = read(root / "recovery.tsv", "board g1 g2 tag last undo")
    paired, high = [], []
    for menu, tag, last in itertools.product(menus(), range(110, 161, 10), ["Cheese", "Croissant"]):
        if menu[0] == 2 and last == "Croissant" or menu[0] == 4 and last == "Cheese":
            continue
        key = (*menu, tag, last)
        a, b = (rows[(*key, undo)] for undo in [0, 1])
        if any(a[k] != b[k] for k in ("seen", "orders", "bought", "pricedOut", "outOfStock")):
            raise ValueError(f"{key}: different first four guests")
        if a["reverted"] != -1 or b["reverted"] != (b["seen"] if b["pricedOut"] else -1):
            raise ValueError(f"{key}: reverted the wrong tag")
        if not b["pricedOut"] and dict(a, undo=1) != b:
            raise ValueError(f"{key}: changed without a rejection")
        paired.append((a, b))
        if tag >= 130:
            high.append((a, b))
    if len(paired) * 2 != len(rows):
        raise ValueError("Unexpected price rows")
    diff("Repricing", paired)
    print("130–160% without undo / with undo")
    for name, group in zip(["keep", "undo"], zip(*high)):
        print(name, len(group), "no sale", sum(r["paid"] == 0 for r in group),
              "mean sales", statistics.mean(r["paid"] for r in group),
              "mean net", statistics.mean(r["net"] for r in group))


if __name__ == "__main__":
    folder = pathlib.Path(sys.argv[1])
    tables(folder)
    prices(folder)
