"""Check a ten-minute matrix. Change exactly one decision in each comparison."""
import csv
import itertools
from pathlib import Path
import statistics
import sys


COST = {"Leave": 0, "Seats": 30, "Shelf": 45, "SeatsFirst": 75, "ShelfFirst": 75}
REPLIES = ("None", "Popular", "Other", "Estimate", "Budget")
GOALS = {
    0: [(1, 1), (3, 2), (5, 4), (6, 1), (1, 6)],
    2: [(n, 2) for n in (1, 2, 3, 4, 6)],
    4: [(3, n) for n in (1, 2, 3, 4, 6)]
}


def policies():
    for board, goals in GOALS.items():
        for tag, (g1, g2), help_ in itertools.product((80, 100, 110, 120), goals, (0, 1)):
            yield board, tag, g1, g2, help_


def check(row):
    order, reply = row["order"], row["reply"]
    if (row["paid"] != COST[order] or row["net"] != row["sales"] - row["costs"]
            or row["cash"] != 40 + row["net"] - row["paid"] or row["cash"] < 0
            or row["missed"] != row["empty"] + row["over"]):
        raise ValueError("cash or guest count")
    first, second = row["firstMs"], row["secondMs"]
    if (any(n % 1000 or not 0 <= n <= 600000 for n in (first, second))
            or (first > 0) != (order != "Leave")
            or (second > 0) != (row["paid"] == 75) or (second and second <= first)):
        raise ValueError("investment time")
    if (not 0 < row["peak"] <= (6 if order in ("Leave", "Seats") else 10)
            or any(not 0 <= row[k] <= 600000 or row[k] % 50 for k in ("fullMs", "fundsMs"))
            or not 0 <= row["cups"] <= row["served"]
            or order in ("Leave", "Shelf") and row["cups"]):
        raise ValueError("stock, time or set sale")
    n = row["letters"]
    if (n != (0 if reply == "None" else 6) or not 0 <= row["other"] <= n
            or reply not in ("Estimate", "Budget") and row["other"] != (n if reply == "Other" else 0)
            or not 0 <= row["tips"] <= 3 * min(4 * n, row["served"])):
        raise ValueError("letter replies or tips")


def read(root):
    data = {}
    keys = ("board", "tag", "g1", "g2", "help", "order", "reply")
    with (root / "projects.tsv").open(encoding="utf-8-sig", newline="") as f:
        for number, row in enumerate(csv.DictReader(f, delimiter="\t"), 2):
            if None in row or None in row.values():
                raise ValueError(f"malformed row {number}")
            r = {k: v if k in ("order", "reply") else int(v) for k, v in row.items()}
            key = tuple(r[k] for k in keys)
            if key in data:
                raise ValueError(f"duplicate {key}")
            check(r)
            data[key] = r
    expected = {(*p, order, reply) for p, order, reply in itertools.product(policies(), COST, REPLIES)}
    if data.keys() != expected:
        raise ValueError(f"missing {len(expected-data.keys())} extra {len(data.keys()-expected)}")
    return data


def compare(data, before, after, col="net", board=None):
    diffs = []
    for p in policies():
        if board is not None and p[0] != board:
            continue
        if before in COST:
            pairs = [(data[p + (before, r)], data[p + (after, r)]) for r in REPLIES]
        else:
            pairs = [(data[p + (o, before)], data[p + (o, after)]) for o in COST]
        diffs.extend(b[col]-a[col] for a, b in pairs)
    print(board if board is not None else "all", before, "->", after, col, len(diffs),
          "higher", sum(x > 0 for x in diffs), "equal", diffs.count(0), "lower", sum(x < 0 for x in diffs),
          "delta", min(diffs), round(statistics.mean(diffs), 3), max(diffs))


def main(root):
    data = read(root)
    print(len(data), "checked")
    for a, b in (("Shelf", "Seats"), ("ShelfFirst", "SeatsFirst"), ("Other", "Popular"),
                 ("Popular", "Estimate"), ("None", "Estimate"), ("Estimate", "Budget"), ("None", "Budget")):
        compare(data, a, b)
    for board in GOALS:
        compare(data, "ShelfFirst", "SeatsFirst", board=board)
        compare(data, "Other", "Popular", board=board)
        compare(data, "Estimate", "Budget", board=board)
    for order in COST:
        for reply in REPLIES:
            row = data[0, 100, 3, 2, 0, order, reply]
            print(order, reply, *(f"{k}={row[k]}" for k in
                                ("firstMs", "secondMs", "cups", "served", "tips", "net", "cash")))


if __name__ == "__main__":
    main(Path(sys.argv[1]))
