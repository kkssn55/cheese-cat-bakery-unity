"""Compare what the owner actually does with a runner, a clerk, or both."""
import csv
from itertools import product
from pathlib import Path
from statistics import median
import sys

MENUS = (0, 2, 8, 10)
PRICES = (80, 100, 120, 130)
ROLES = ("None", "Serving", "Pantry", "Baking")
MODES = ("Watch", "Counter", "Kitchen", "Both")


def read(root):
    values = {}
    with (root / "service.tsv").open(encoding="utf-8", newline="") as source:
        for row in csv.DictReader(source, delimiter="\t"):
            clerk = row.pop("clerk")
            assert clerk in ("True", "False")
            clerk = clerk == "True"
            key = menu, tag, mode, clerk, role = (int(row.pop("menu")), int(row.pop("percent")),
                                                 row.pop("mode"), clerk, row.pop("partner"))
            assert key not in values
            n = {k: int(v) for k, v in row.items()}
            assert all(v >= 0 for k, v in n.items() if k != "net")
            assert n["guests"] == n["served"] + n["empty"] + n["dear"]
            assert n["net"] == n["sales"] - n["materials"] - n["wages"]
            assert n["actions"] == sum(n[k] for k in ("prep", "oven", "carry", "assist", "deal"))
            assert n["low"] <= min(420, 420+n["net"]+n["wages"])
            assert (n["wages"] > 0) == (clerk or role != "None")
            assert (n["checks"] > 0) == clerk
            assert (n["trays"] > 0) == (role == "Serving")
            assert n["checks"] + n["assist"] + n["deal"] <= n["served"]
            if clerk:
                assert n["assist"] == 0 and (tag > 120 or n["deal"] == 0)
            if mode in ("Watch", "Kitchen"):
                assert n["assist"] == n["deal"] == 0
            if mode in ("Kitchen", "Both"):
                assert n["oven"] and 0 <= n["prep"] - 2*n["oven"] <= 2
                if role == "Serving":
                    assert n["carry"] == 0 and 0 <= n["oven"] - n["trays"] <= 1
                else:
                    assert 0 <= 2*n["oven"] - n["carry"] <= 2
            else:
                assert n["prep"] == n["oven"] == n["carry"] == 0
            values[key] = n
    assert set(values) == set(product(MENUS, PRICES, MODES, (False, True), ROLES))
    return values


def compare(root):
    d = read(root)
    print("Ten minutes per run,", len(d), "stores, lowest till", min(r["low"] for r in d.values()))
    for mode in ("Kitchen", "Both"):
        for clerk, add in ((False, False), (True, False), (False, True)):
            before, after = [], []
            for m, p in product(MENUS, PRICES):
                before.append(d[m, p, mode, clerk, "None"])
                after.append(d[m, p, mode, clerk or add, "Serving"])
            saved = [a["actions"]-b["actions"] for a, b in zip(before, after)]
            delta = [b["net"]-a["net"] for a, b in zip(before, after)]
            if not add or mode == "Both":
                assert min(saved) > 0
            print(mode, "clerk", clerk, "add clerk", add, "fewer commands", span(saved),
                  "net change", span(delta), "gain in", sum(i > 0 for i in delta))
    winners = {r: 0 for r in ROLES}
    for m, p in product(MENUS, PRICES):
        profit = {r: d[m, p, "Both", False, r]["net"] for r in ROLES}
        for r in ROLES:
            winners[r] += profit[r] == max(profit.values())
    print("Top net without clerk when helping at both stations", winners)
    for mode in ("Counter", "Both"):
        for m in MENUS:
            assert d[m, 130, mode, True, "None"]["deal"] > 0


def span(data):
    return f"{min(data)}..{max(data)} (median {median(data):g})"


if __name__ == "__main__":
    compare(Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent)
