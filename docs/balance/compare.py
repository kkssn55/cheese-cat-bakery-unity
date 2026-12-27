#!/usr/bin/env python3
"""Regenerate the key figures used by docs/trading.md from a trading run."""
import csv
import pathlib
import statistics
import sys

root = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else pathlib.Path(__file__).resolve().parent

def rows(name, key):
    source = root / (name + ".tsv")
    with source.open(encoding="utf-8-sig", newline="") as f:
        items = {}
        for row in csv.DictReader(f, delimiter="\t"):
            label = tuple(row[column] for column in key.split())
            if label in items:
                raise ValueError(f"{source.name}: duplicate {label}")
            items[label] = row
        print(source.name, len(items))
        return items


def differences(items, when, other_key, column):
    delta = [int(row[column]) - int(items[other_key(key)][column]) for key, row in items.items() if when(key)]
    return dict(count=len(delta), min=min(delta), median=statistics.median(delta), max=max(delta),
                gains=sum(d > 0 for d in delta), losses=sum(d < 0 for d in delta))


def run():
    ladder = rows("ladder", "profile checkMs item level")
    openings = [float(v["timeSec"]) for k, v in ladder.items() if k[2] == "Tables"]
    print("Opening", len(openings), min(openings), max(openings))
    print("Longest wait", max(float(x["gapSec"]) for x in ladder.values()))
    sample = [r for k, r in ladder.items() if k[:2] == ("auto+sign+post", "5000")]
    print("All facilities", sum(int(r["cost"]) for r in sample))
    for r in sample:
        print(r["item"], r["level"], r["cost"], r["timeSec"], r["gapSec"], r["after"])

    prices = rows("responses", "tag promotion staff")
    for tag, sign in [("70", "0"), ("100", "0"), ("100", "2"), ("120", "0"), ("130", "0")]:
        r = prices[tag, sign, "0"]
        print(tag, sign, *(r[k] for k in ("served", "priceLosses", "empty", "tips", "net")))

    hands = rows("counter", "fair tag staffed help")
    for k, r in hands.items():
        if k[1] in ("100", "120"):
            print(*k, *(r[col] for col in ("handoffs", "deals", "clerk", "served", "net", "dailySec", "fairSec")))

    sales = rows("operations", "board tables side role letters sets")
    print("Seats", differences(sales, lambda k: k[1] == "True" and k[5] == "False",
                               lambda k: (k[0], "False", *k[2:]), "net"))
    print("Milk", differences(sales, lambda k: k[5] == "True", lambda k: (*k[:5], "False"), "net"))
    for k, r in sales.items():
        if k[1:] == ("True", "True", "Register", "True", "True"):
            print(r["board"], r["net"])

    orders = rows("contracts", "menu heat rail park adopt")
    for field in ("outletSales", "net"):
        print(field, differences(orders, lambda k: k[-1] == "True", lambda k: (*k[:-1], "False"), field))
    print("Both sites received bread", sum(min(int(r["commute"]), int(r["picnic"])) > 0
                                            for k, r in orders.items() if k[-1] == "True"))

    rooms = rows("interiors", "menu tag milk style")
    for style in ("FlowerShop", "TeaRoom"):
        print(style, differences(rooms, lambda k: k[-1] == style, lambda k: (*k[:-1], "Original"), "net"))
    for k, r in rooms.items():
        if k[:2] == ("2", "100"):
            print(k[2], k[3], *(r[col] for col in ("served", "cups", "tips", "net")))
    finish = [float(v["timeSec"]) for k, v in ladder.items() if k[2] == "TeaRoom"]
    print("Both rooms", len(finish), min(finish), max(finish))

    school = rows("training", "menu tag swap wear")
    for col in ("clerkSlowMs", "runnerSlowMs", "wages", "net"):
        print("Uniform", col, differences(school, lambda k: k[-1] == "True", lambda k: (*k[:-1], "False"), col))
    for col in ("registerMs", "registerGoldMs", "shelfMs", "shelfGoldMs"):
        for swap in ("False", "True"):
            times = [int(row[col])/1000 for k, row in school.items()
                     if k[2:] == (swap, "True") and int(row[col])]
            print(col, swap, "unlocked", len(times), min(times, default=None), max(times, default=None))

    stock = rows("leftovers", "bread day price choice")
    for option in ("wait", "relist", "next", "next+deal"):
        sample = [r for k, r in stock.items() if k[-1] == option]
        first = [float(r["firstSec"]) for r in sample if int(r["oldSales"]) > 0]
        fair = [r for r in sample if r["price"] == "100"]
        print(option, len(first), "of", len(sample), min(first, default=None), max(first, default=None),
              *(statistics.mean(int(r[c]) for r in fair) for c in ("cashChange", "oldSales")))


if __name__ == "__main__":
    run()
