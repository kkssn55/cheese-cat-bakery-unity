"""Compare the same fair, same policy and same waiting guest with two menus."""
from collections import Counter
import csv
from itertools import product
from pathlib import Path
import sys


def check(root):
    fields = ("bread", "day", "clerk", "before", "goal", "tag", "ticket")
    inputs = product(("Croissant", "Cheese"), (1, 12), (0, 1), (0, 2, 4), (0, 1, 3),
                     (80, 100, 120, 130), (0, 1))
    pairs = {}
    with (root / "markets.tsv").open(encoding="utf-8") as stream:
        for index, raw in enumerate(csv.DictReader(stream, delimiter="\t")):
            r = {k: v if k == "bread" else int(v) for k, v in raw.items()}
            i, change = r["pair"], r["change"]
            assert (i, change) == (index // 2 + 1, index % 2) and i <= 576
            pairs[i, change] = r
            weekly = 2 if r["bread"] == "Cheese" else 4
            alternate = 0 if r["before"] == weekly else weekly
            assert r["menu"] == (alternate if change else r["before"])
            guests = (5 if r["day"] == 1 else 11) + 2*r["clerk"]
            assert guests >= r["orders"] >= r["buyers"] >= r["fairMax"] == r["fairSold"] >= 0
            assert guests >= r["allMax"] == r["allSold"] >= r["fairSold"]
            assert r["marginMax"] == r["margin"] <= r["gross"]
            if r["goal"] == 0:
                assert r["fairMax"] == r["weeklySales"] == 0
            if r["menu"] == weekly:
                assert guests - r["ticket"] <= r["orders"] <= guests
            assert r["opening"] == (40 if r["day"] == 1 else 180)
            assert 0 <= r["weeklySales"] <= r["units"] <= r["receipts"]
            assert r["cash"] == r["opening"] + r["tradeCash"] + r["daily"] + r["prize"]
            assert r["tradeCash"] <= r["receipts"] and r["cash"] >= 0
            assert 0 < r["endMs"] <= 900000 and not r["endMs"] % 50
            for key in ("firstMs", "rewardMs"):
                assert 0 <= r[key] <= 300000 and not r[key] % 50
            if r["endMs"] <= 300000:
                assert r["weeklySales"] >= r["fairSold"] and r["receipts"] >= r["gross"]
            assert bool(r["firstMs"]) == (r["weeklySales"] > 0)
            assert bool(r["rewardMs"]) == (r["weeklySales"] >= 4)
            if r["rewardMs"]:
                assert r["firstMs"] < r["rewardMs"] and r["prize"] == 5 and r["daily"] in (0, 7)
            else:
                assert r["prize"] == r["daily"] == 0

    # Derive the two-button treatment independently, from the actual
    # closing sales and margins, before adding any weekly or daily prizes.
    with (root / "market_choices.tsv").open(encoding="utf-8") as stream:
        hints = list(csv.DictReader(stream, delimiter="\t"))
    assert len(hints) == 576
    emphasis, conflicts = Counter(), 0
    more, faster, won = Counter(), Counter(), Counter()
    for i, values in enumerate(inputs, 1):
        a, b = pairs[i, 0], pairs[i, 1]
        assert all(tuple(r[k] for k in fields) == values for r in (a, b))
        hint = hints[i - 1]
        assert int(hint["pair"]) == i and int(hint["need"]) == 4
        now, other = (max(0, 4 - r["fairSold"]) for r in (a, b))
        progress, gain = now - other, b["margin"] - a["margin"]
        assert (now, other) == (int(hint["remainingNow"]), int(hint["remainingOther"]))
        assert (progress, gain) == (int(hint["progressChange"]), int(hint["marginChange"]))
        assert hint["supplyBlocked"] == "0"  # All fixtures begin with room and cash.
        choice = "Neither"
        if b["goal"] and b["buyers"] and (progress or gain):
            if progress >= 0 and gain >= 0:
                choice = "Change"
            if progress <= 0 and gain <= 0:
                choice = "Keep"
        conflicts += progress * gain < 0
        assert choice == hint["highlight"], i
        emphasis[choice] += 1
        diff = b["tradeCash"] - a["tradeCash"]
        sign = (diff > 0) - (diff < 0)
        more[sign] += 1
        won[bool(a["rewardMs"]), bool(b["rewardMs"])] += 1
        if 0 < b["rewardMs"] < (a["rewardMs"] or 300001):
            faster[sign] += 1
    assert emphasis == {"Keep": 68, "Change": 136, "Neither": 372}
    assert conflicts == 156
    print(f"Current orders, no prize. Highlights {dict(emphasis)}, trade-offs {conflicts}")
    assert more == {-1: 357, 0: 1, 1: 218} and faster[-1] == 153
    assert won == {(False, False): 240, (False, True): 112, (True, True): 224}
    print(f"576 pairs. Cash before awards {dict(more)}, earlier finish {dict(faster)}, paid {dict(won)}")


if __name__ == "__main__":
    check(Path(sys.argv[1]) if len(sys.argv) == 2 else Path(__file__).parent)
