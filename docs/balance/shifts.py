"""Compare optional shifts against the same 24 ordinary investment paths."""
import csv
import itertools
from pathlib import Path
from statistics import median
import sys


def rows(path):
    with path.open(encoding="utf-8", newline="") as source:
        yield from csv.DictReader(source, delimiter="\t")


def paths():
    for base, sign, post, period in itertools.product(
            ("auto", "help"), ("", "+sign"), ("", "+post"), (1000, 5000, 10000)):
        yield base + sign + post, period


def read(root):
    keys = set(paths())
    end = {}
    for row in rows(root / "ladder.tsv"):
        if row["item"] != "TeaRoom":
            continue
        key = row["profile"], int(row["checkMs"])
        assert key not in end and int(row["after"]) >= 7
        end[key] = round(float(row["timeSec"]) * 1000)
    assert set(end) == keys
    plans = {"Keep": {}, "FullRest": {}, "CoverTill": {}}
    for row in rows(root / "shifts.tsv"):
        policy = row.pop("policy")
        key = row.pop("profile"), int(row.pop("checkMs"))
        assert key in end and key not in plans[policy]
        n = {k: int(v) for k, v in row.items()}
        assert min(n.values()) >= 0
        assert n["breaks"] - n["returns"] in (0, 1)
        assert n["breaks"] + n["returns"] <= n["alerts"]
        assert n["priced"] <= n["missed"] < n["served"]
        assert 0 < n["offerGapMs"] <= n["maxGapMs"] <= n["endMs"]
        assert n["delegations"] > 0 and n["offerGapMs"] <= 120000
        assert n["endMs"] % key[1] == 0 and n["endMs"] > 1200000
        assert n["wages"] < n["revenue"] and n["profit10"] and n["profit20"]
        assert ("+post" in key[0]) == (n["tips"] > 0)
        if "+post" in key[0]:
            assert n["maxGapMs"] <= 120000
        if policy == "Keep":
            assert n["breaks"] == 0 and n["endMs"] == end[key]
        else:
            assert n["returns"] > 0
        plans[policy][key] = n
    assert all(set(entries) == keys for entries in plans.values())
    return plans


def describe(x):
    return f"{min(x)}..{max(x)}, median={median(x):g}, increases/ties/decreases=" + "/".join(
        str(sum((a > 0) - (a < 0) == sign for a in x)) for sign in (1, 0, -1))


def compare(plans):
    keep = plans["Keep"]
    for name, plan in plans.items():
        print(name, len(plan))
        for field in ("breaks", "maxGapMs", "offerGapMs"):
            data = [row[field] for row in plan.values()]
            extra = f" over120s={sum(v > 120000 for v in data)}" if field.endswith("Ms") else ""
            print(f"  {field}={min(data)}..{max(data)}{extra}")
        if name == "Keep":
            continue
        for field in ("endMs", "wages", "priced", "profit10", "profit20"):
            delta = [row[field] - keep[key][field] for key, row in plan.items()]
            print(f"  change vs Keep {field}: {describe(delta)}")


if __name__ == "__main__":
    compare(read(Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parent))
