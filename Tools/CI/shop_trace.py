"""Read the Linux player's private test save and check its economic history.

Only the player ever writes PlayerPrefs. These checks run on the captured
timeline as well as during a live replay. No X server or Unity needed here.
"""
import base64
import hashlib
import json
from xml.etree import ElementTree

SAVE = "cheesecat.bakery.business.v1"


def read_both(profile):
    """A file may be mid-flush. Wait for two identical, readable copies."""
    paths = list(profile.rglob("prefs"))
    if len(paths) != 1:
        return None
    try:
        prefs = ElementTree.parse(paths[0])
        copies = [prefs.findall(f"pref[@name='{k}']") for k in (SAVE, SAVE + ".backup")]
        if not all(len(group) == 1 for group in copies):
            return None
        primary, backup = (group[0].text for group in copies)
        if not primary or primary != backup:
            return None
        data = json.loads(base64.b64decode(primary, validate=True))
        if isinstance(data, dict) and isinstance(data.get("book"), dict) and "revision" in data:
            return data
    except (ValueError, OSError, ElementTree.ParseError):
        return None
    return None


def check(condition, reason):
    if not condition:
        raise RuntimeError(reason)


def same(before, after, *fields):
    for key in fields:
        check(before[key] == after[key], f"{key} changed from {before[key]} to {after[key]}")


def verify_payout(paid, current):
    """No upgrades, other rewards or wages during this new-shop scenario."""
    same(paid, current, "missionId")
    delta = current["day"] - paid["day"]
    check(delta in (0, 1), "Unexpected date after restart")
    if not delta:
        same(paid, current, "opening", "missionGold")
    else:
        # The daily report resets. The new opening balance already contains the award.
        check(current["opening"] == paid["cash"] and current["missionGold"] == 0, "Reward carry-over")
    balance = current["opening"] + current["sales"] + current["missionGold"] - current["materials"]
    check(current["cash"] == balance, "Unexpected cash after restart")


def verify_receipt_frames(frames):
    """Compare unmodified full X11 screenshots before and after reopening."""
    check(len(frames) == 3, "Expected both frames and the reopened receipt")
    hashes = []
    for frame in frames:
        data = frame.read_bytes()
        check(data[:8] == b"\x89PNG\r\n\x1a\n" and
              int.from_bytes(data[16:20], "big") == 852 and int.from_bytes(data[20:24], "big") == 393,
              "Not a full receipt frame")
        hashes.append(hashlib.sha256(data).hexdigest())
    check(len(set(hashes)) == 1, "Receipt changed on screen")
    return hashes[0]


def verify_returns(rows):
    """Check both reopens, including the first *new* sale after a repeated tap."""
    events = ["automatic-off", "one-closed", "off-return", "cooking", "two-closed",
              "first-receipt", "three-closed", "receipt-reopened", "dismissed"]
    events.extend(f"sale-{i}" for i in range(1, 10))
    events.extend(("before-reward", "reward", "four-closed", "reward-restored",
                   "no-double-claim", "next-sale", "five-closed"))
    check([row["label"] for row in rows] == events, "Incomplete or reordered visits")
    at = dict(zip(events, rows))
    for prev, row in zip(rows, rows[1:]):
        check(row["revision"] >= prev["revision"] and row["savedUtc"] >= prev["savedUtc"],
              "Old save at " + row["label"])
        if row["revision"] == prev["revision"]:
            same(prev, row, *(k for k in prev if k not in ("observedUtc", "label")))
    for row in rows:
        check(row["cash"] == row["opening"] + row["sales"] + row["missionGold"] - row["materials"],
              "Unexplained cash at " + row["label"])

    off = at["off-return"]
    same(at["one-closed"], off, "cash", "materials", "sales", "stock", "completed", "day")
    same(at["automatic-off"], off, "day", "cash", "sales", "materials", "missionProgress")
    slip = off["slip"]
    check(not off["automatic"] and slip["mode"] == 1 and slip["elapsed"] >= 30 and
          not any(slip[k] for k in ("sold", "displayed", "revenue", "costs")), "Manual shop traded")

    paid, first = at["two-closed"], at["first-receipt"]
    check(paid["automatic"] and paid["cash"] == 25 and paid["materials"] == 15 and
          paid["count"] == 3 and paid["step"] in (3, 4), "Missing prepaid batch")
    slip = first["slip"]
    check(slip["mode"] == 2 and 180 <= slip["elapsed"] < 210 and slip["sold"] == 1 and
          slip["displayed"] == 3 and slip["revenue"] == 10 and slip["costs"] == 0 and
          first["cash"] == paid["cash"] + 10 and first["sales"] == 10 and first["completed"] == 1 and
          first["step"] == first["count"] == 0 and first["stock"][1] == 2 and
          sum(first["stock"]) == 2, "Unexpected settlement")
    same(paid, first, "day", "materials", "missionId", "missionProgress", "missionGold")
    for label in ("three-closed", "receipt-reopened"):
        same(first, at[label], "slip", "cash", "stock", "materials", "sales", "day", "completed",
             "missionId", "missionProgress", "missionGold")
    check(at["receipt-reopened"]["revision"] > at["three-closed"]["revision"], "Missing fourth launch")
    check(not any(at["dismissed"]["slip"].values()), "Receipt not cleared")
    same(first, at["dismissed"], "cash", "sales", "stock", "completed", "materials", "missionProgress")
    for i in range(1, 10):
        sale = at[f"sale-{i}"]
        check(sale["missionId"] == 0 and sale["missionProgress"] == i and sale["missionGold"] == 0,
              "Incorrect live progress")

    before, reward = at["before-reward"], at["reward"]
    same(before, reward, "opening", "day", "materials", "stock", "sales")
    check(before["missionId"] == 0 and before["missionProgress"] == 9 and before["missionGold"] == 0 and
          reward["missionId"] == 1 and reward["missionProgress"] == 0 and reward["missionGold"] == 8 and
          reward["cash"] == before["cash"] + 8, "Unexpected mission reward")
    for row in rows[events.index("four-closed"):]:
        verify_payout(reward, row)
        check(row["slip"]["elapsed"] == 0, "Receipt reappeared after collection")
    check(at["reward-restored"]["revision"] > at["four-closed"]["revision"], "Missing fifth launch")
    last, sale = at["no-double-claim"], at["next-sale"]
    check(sale["revision"] > last["revision"] and sale["sales"] > last["sales"],
          "No fresh sale after returning from the goal card")


def verify_recovery(rows):
    """Reprice a fresh bakery, allowing the recovered sale to land after rollover."""
    expected = ["target-one", "price-croissant", "price-cheese", "before-baking",
                "guest-1", "guest-2", "guest-3", "guest-4", "reverted", "recovered"]
    check([r["event"] for r in rows] == expected, "Missing step in repricing")
    for row in rows[:4]:
        check(not row["automatic"] and row["step"] == 0 and row["materials"] == row["sales"] == 0
              and row["cash"] == 40 and row["targets"][1:3] == [3, 1], "Debit or target drift before baking")
    check(rows[1]["tags"][1:3] == [0, 130], "Incorrect croissant price")
    skipped = int(rows[3]["change"]["skipTicket"])
    for i, row in enumerate(rows[3:8]):
        check(row["tags"][1:3] == [130, 130] and row["day"] == 1 and row["targets"][1:3] == [3, 1],
              "Tag or goal changed during service")
        c = row["change"]
        # A skipped cheese ticket means this four-guest sample starts
        # with a croissant. Only the two cheese requests count as refusals.
        expected = (i + 1 - skipped) // 2
        check(c["bread"] == 1 and c["before"] == 100 and c["after"] == 130 and c["guests"] == i
              and row["completed"] == (i + skipped if i else 0) and c["orders"] == c["tooDear"] == expected
              and not c["receipts"] and not row["sales"],
              "Unexpected unmet demand")
    before, undo, sale = rows[-3:]
    check(before["stock"][1:3] == [3, 1] and before["cash"] == 18 and before["materials"] == 22,
          "Expected two unsold trays")
    same(before, undo, "day", "cash", "sales", "materials", "stock", "targets", "completed", "automatic")
    check(undo["tags"][1:3] == [0, 130] and undo["change"]["before"] == 130 and
          undo["change"]["after"] == 100 and not undo["change"]["guests"], "Undo changed the wrong price")
    same(undo, sale, "tags", "targets", "automatic")
    # A ticket already on the counter is skipped when we change the tag.
    # In that case the four observed guests end the day. The next receipt
    # must open on the carried balance, with the 22 already spent yesterday.
    bought = sale["materials"] - undo["materials"]
    if sale["day"] != undo["day"]:
        check(undo["completed"] == 5 and sale["day"] == undo["day"] + 1
              and sale["completed"] == 1 and sale.get("opening") == undo["cash"]
              and sale.get("yesterdaySales") == 0 and sale.get("yesterdayMaterials") == undo["materials"],
              "Unexpected carryover on repricing")
        bought = sale["materials"]
    else:
        check(sale["completed"] == undo["completed"] + 1, "Skipped a customer on repricing")
    check(sale["automatic"] and sale["sales"] == 10 and bought in (0, 5)
          and sale["cash"] + bought == undo["cash"] + 10 and sale["stock"][1:3] == [2, 1]
          and sale["change"]["receipts"] == 10 and sale["change"]["bought"] == 1,
          "Expected a single first sale")


def verify_kitchen(rows):
    """Follow the same bowl through a cancelled proposal, a switch and the first tray."""
    events = ["flour-and-milk", "still-croissant", "only-cheese", "on-board", "dough",
              "bake", "ring", "carrying", "manual-sale"]
    check([r["event"] for r in rows] == events, "Incomplete manual bake")
    steps = (0, 0, 0, 1, 2, 3, 4, 5, 0)
    for i, r in enumerate(rows):
        check(not r["automatic"], "Automatic production during manual bake")
        expected_flour = 2 if i < 2 else int(i == 2)
        check(r["bowl"] == {"flour": expected_flour, "milk": int(i < 3), "egg": 0}, "Unexpected bowl")
        if i < 3:
            check(r["pinned"] == (2 if i < 2 else 1) and r["portions"] == (2 if i < 2 else 3),
                  "Wrong recipe or portions after choice")
        # A slow first prefs flush can include the end of kneading.
        check(r["step"] == steps[i] or (i == 3 and r["step"] == 2), "Unexpected baking step")
        on_tray = 3 <= i < 8
        check((r["batch"], r["count"]) == ((1, 3) if on_tray else (0, 0)), "Lost or duplicated batch")
        sold = int(i == 8)
        check(r["materials"] == (15 if i >= 3 else 0) and r["sales"] == 10 * sold
              and r["cash"] == 40 - r["materials"] + r["sales"], "Incorrect charge or sale")
        check(r["stock"] == [0, 2 * sold] + [0] * 8 and r["missionProgress"] == sold, "Extra stock or credit")


def verify_hiring(rows, end=()):
    """Use the paused quote, not the earlier live HUD, as the purchase baseline."""
    events = ["two-sales", "tables-estimate", "tables-built", "waiting-for-floor",
              "can-expand", "floor-estimate", "floor-built", "can-hire", "hire-estimate",
              "hire-built", "clerk-sale", *end]
    check([r["event"] for r in rows] == events, "Incomplete staffing journey")
    at = dict(zip(events, rows))
    tables = floor = staff = False
    for i, r in enumerate(rows):
        tables |= r["event"] == "tables-built"
        floor |= r["event"] == "floor-built"
        staff |= r["event"] == "hire-built"
        check(r["automatic"] and r["missionId"] == r["missionGold"] == 0
              and r["cash"] == r["opening"] + r["sales"] - r["purchases"] - r["materials"]
              and r["cash"] >= 0, "Unexpected funding at " + r["event"])
        check(r["dining"]["moreTables"] == tables and r["floor"] == int(floor)
              and r["staff"] == int(staff), "Upgrade changed at the wrong time")
        if i:
            check(r["day"] >= rows[i-1]["day"] and r["savedUtc"] >= rows[i-1]["savedUtc"], "Stale record")
    for name, cost in (("tables", 30), ("floor", 120), ("hire", 100)):
        quote, bought = at[name + "-estimate"], at[name + "-built"]
        same(quote, bought, "day", "opening")
        check(bought["purchases"] - quote["purchases"] == cost, "Unexpected charge for " + name)
    check(at["floor-built"]["expanded"] and at["hire-built"]["expanded"]
          and at["hire-built"]["day"] > at["floor-built"]["day"], "Two expansions on the same day")

    # The shop clock keeps running on the duty board. A second customer can
    # check out before the last snapshot, but a job switch cannot mint stamps.
    hire, first = rows[9:11]
    check(not hire["clerkSales"] and first["clerkSales"] > 0 and
          (first["day"] > hire["day"] or first["sales"] > hire["sales"]), "Missing first checkout")
    for r, duty in zip(rows[9:], (1, 1, 3, 1)):
        worker = r["team"][0]
        check(worker["duty"] == duty, "Wrong duty after hire, drag or tap")
        if r["day"] == hire["day"]:
            check(worker["practice"]["register"] == 2 * r["clerkSales"],
                  "Register practice without a matching checkout")


def verify_register(rows):
    """A paused role comparison must not simulate, pay, serve or change a guest."""
    verify_hiring(rows[:11])
    edits = rows[11:-1]
    check([r["event"] for r in edits] == ["paused-pantry", "paused-till", "current-role", "no-change",
                                            "worker-rest", "work-preview", "till-back"], "Missing till comparison")
    base = edits[0]
    check(base["clerkSales"] > 0 and base["day"] == rows[10]["day"] and
          base["savedUtc"] >= rows[10]["savedUtc"], "No paused baseline after first charge")
    for r, duty in zip(edits, (4, 1, 1, 1, 5, 5, 1)):
        same(base, r, "day", "cash", "sales", "opening", "materials", "purchases", "completed", "automatic",
             "clerkSales", "dining", "stock", "missionGold", "visitGold", "missed", "step", "visitTime", "ticket",
             "price", "tags", "sold", "targets", "staff", "delivery", "batch", "remaining", "deliveries", "made",
             "count", "pinned", "bowl", "helperReturn", "missionId", "floor", "expanded")
        same(base["team"][0], r["team"][0], "worked", "fatigue", "breaks", "tasks", "practice")
        check(r["team"][0]["duty"] == duty, "Comparison changed a duty")
    same(edits[1], edits[2], "savedUtc")
    same(edits[1], edits[3], "savedUtc")
    same(edits[4], edits[5], "savedUtc")
    next_sale = rows[-1]
    check(next_sale["event"] == "next-charge" and next_sale["team"][0]["duty"] == 1
          and next_sale["clerkSales"] > 0 and next_sale["sales"] > 0
          and (next_sale["day"] > base["day"] or next_sale["clerkSales"] > base["clerkSales"]
               and next_sale["sales"] > base["sales"]), "No sale after return")
    check(next_sale["cash"] == next_sale["opening"] + next_sale["sales"] - next_sale["purchases"]
          - next_sale["materials"] and next_sale["visitGold"] == next_sale["missionGold"] == 0,
          "Unexpected end balance")


def verify_staffing(rows):
    verify_hiring(rows, ("baker", "register"))


def verify_carry(rows):
    """Follow a previously paid tray and one hand-mixed tray through the same till."""
    events = ["last-auto", "paid", "shelf-duty", "first-bell", "first-tray", "first-shelf",
              "next-ticket", "first-ingredients", "own-board", "own-dough", "own-oven",
              "own-bell", "own-tray", "own-shelf", "fresh-checkout"]
    check([r["event"] for r in rows[11:]] == events, "Incomplete pickup journey")
    verify_hiring(rows[:11])
    got = dict(zip(events, rows[11:]))
    first = got["last-auto"]
    for prev, r in zip(rows[10:], rows[11:]):
        event = r["event"]
        check(prev["savedUtc"] <= r["savedUtc"], "Out of order " + event)
        same(prev, r, "day", "opening", "floor", "purchases", "staff", "clerkSales")
        check(r["automatic"] == (event == "last-auto"), "Unexpected refill at " + event)
        check(r["cash"] == r["opening"] + r["sales"] - r["materials"] - r["purchases"]
              and r["cash"] >= 0 and r["missionGold"] == r["missionId"] == 0,
              "Missing cost or extra income at " + event)
        worker = r["team"][0]
        check(worker["duty"] == (1 if event in ("last-auto", "paid") else 2), "Wrong pickup duty")
        check(worker["tasks"] == r["clerkSales"] + r["deliveries"] and
              worker["practice"]["shelf"] == r["deliveries"] and
              worker["practice"]["register"] == 2*r["clerkSales"], "Extra worker credit at " + event)
        check(all(m >= s >= 0 and m-s == n for m, s, n in zip(r["made"], r["sold"], r["stock"])),
              "Lost or duplicated stock at " + event)
        check(r["sales"] >= prev["sales"] and r["completed"] >= prev["completed"], "Stale sale")
    for name in ("paid", "shelf-duty"):
        same(first, got[name], "batch", "count", "materials", "stock", "sales", "made")
        check(got[name]["step"] == first["step"] == 3, "Lost the paid batch on reassignment")
    check(first["day"] == 4 and first["batch"] == 2 and not first["deliveries"],
          "Expected first croissant delivery on day four")

    def verify_tray(label, oven, number):
        bell, transit, shelf = (got[label + suffix] for suffix in ("-bell", "-tray", "-shelf"))
        check(bell["step"] == 4 and transit["step"] == shelf["step"] == 0,
              "Skipped the pickup window")
        same(oven, bell, "batch", "count", "materials", "stock", "sold", "made")
        same(bell, transit, "materials", "stock", "sold", "made")
        same(transit, shelf, "materials", "sold")
        loaf, pieces = bell["batch"], bell["count"]
        carry = transit["delivery"]
        check(pieces > 0 and carry["bread"] == loaf and carry["count"] == pieces
              and 0 < carry["left"] <= carry["duration"] == 2200, "Wrong tray in transit")
        check(bell["deliveries"] == transit["deliveries"] == number - 1 and
              shelf["deliveries"] == number and not shelf["delivery"]["count"] and
              0 < shelf["helperReturn"] <= 1500, "A task must finish at the shelf")
        expected = list(transit["stock"])
        expected[loaf] += pieces
        check(shelf["stock"] == expected, "Wrong shelf deposit")

    verify_tray("first", first, 1)
    ticket, bowl, board = (got[k] for k in ("next-ticket", "first-ingredients", "own-board"))
    loaf, pieces = board["batch"], board["count"]
    check(ticket["visitTime"] >= 0 and bowl["visitTime"] >= 3000 and not any(ticket["stock"]) and
          ticket["completed"] > got["first-shelf"]["completed"], "No new empty-shelf order")
    check(bowl["step"] == 0 and bowl["pinned"] == loaf and loaf in (1, 2) and
          bowl["bowl"] == dict(flour=loaf, milk=1, egg=0), "Wrong ingredients for the order")
    same(ticket, bowl, "completed", "materials", "stock", "sold", "sales")
    check(pieces > 0 and board["materials"]-bowl["materials"] == (3+2*loaf)*pieces,
          "Wrong charge for the handmade batch")
    for step, name in enumerate(("own-board", "own-dough", "own-oven"), 1):
        check(got[name]["step"] == step, "Wrong manual station")
        same(board, got[name], "batch", "count", "materials")
        same(ticket, got[name], "completed", "sold", "sales", "stock")
    verify_tray("own", got["own-oven"], 2)
    shelf, paid = got["own-shelf"], got["fresh-checkout"]
    remaining = list(shelf["stock"])
    remaining[loaf] -= 1
    same(shelf, paid, "made", "deliveries")
    check(paid["completed"] == shelf["completed"] + 1 and paid["stock"] == remaining and
          paid["sales"] > shelf["sales"], "No new sale of the handmade bread")


def verify_break(rows):
    """Replay a voluntary break, including a possible end of the trading day."""
    events = ["tired", "till-open", "rest", "rest-done", "duty-back", "new-charge"]
    check([r["event"] for r in rows[-len(events):]] == events, "Incomplete return to work")
    verify_staffing(rows[:-len(events)])
    tired, till, pause, ready, back, sale = rows[-len(events):]

    def worker(row):
        return row["team"][0]

    for prev, row, duty in zip(rows[-len(events)-1:], rows[-len(events):], (1, 1, 5, 5, 1, 1)):
        check(prev["savedUtc"] <= row["savedUtc"] and prev["day"] <= row["day"], "Stale shift")
        check(row["staff"] == row["floor"] == 1 and row["automatic"] and row["dining"]["moreTables"],
              "Changed store while switching duties")
        check(row["cash"] == row["opening"] + row["sales"] - row["materials"] - row["purchases"]
              and row["cash"] >= 0 and row["missionGold"] == row["missionId"] == 0, "Unexpected shift income")
        check(worker(row)["duty"] == duty, "Wrong employee duty")
        if prev["day"] == row["day"]:
            same(prev, row, "opening", "purchases")
        else:
            check(not row["purchases"], "Unplanned purchase")
    check(worker(tired)["fatigue"] >= 80*4000 and worker(tired)["practice"]["favourite"] == 0,
          "No tired cashier")
    check(worker(pause)["fatigue"] > 0 and worker(ready)["fatigue"] == 0, "Break did not clear fatigue")
    check(worker(pause)["practice"] == worker(ready)["practice"], "Extra practice on break")
    check(pause["day"] < ready["day"] or ready["completed"] > pause["completed"], "Service paused for break")
    if pause["day"] == ready["day"]:
        same(pause, ready, "clerkSales")
        same(worker(pause), worker(ready), "worked", "tasks")
        elapsed = worker(ready)["breaks"] - worker(pause)["breaks"]
        check(elapsed*8 >= worker(pause)["fatigue"], "Early return")
    else:
        check(not ready["clerkSales"] and not worker(ready)["worked"], "Worked through rollover")
    check(sale["clerkSales"] > 0 and (sale["day"] > back["day"] or
          sale["clerkSales"] > back["clerkSales"] and sale["sales"] > back["sales"]), "No new checkout")
    check(worker(sale)["practice"]["register"] > worker(back)["practice"]["register"] or
          worker(sale)["practice"]["register"] == 48, "Missing register practice")


def verify_market(rows):
    """Follow the live week, including the guest who arrived before the new board."""
    events = ["choices", "lowered", "unchanged", "accepted", "safe"]
    events += [f"market-{i}" for i in range(1, 5)] + ["available", "festival-paid", "no-repeat"]
    check([r["event"] for r in rows] == events, "Market events missing")
    date = rows[0]["visits"]["date"]
    bread = 2 if ((date+2)//7+1) % 2 else 1
    for i, row in enumerate(rows):
        v, c = row["visits"], row["change"]
        count = min(max(i-4, 0), 4)
        first = int(bread == 2 and count > 0)
        gross = 10*first + count*(8 if bread == 1 else 14)
        reward = 5 if i >= 10 else 0
        check(row["day"] == 1 and row["automatic"] and v["date"] == date > 0 and
              row["targets"][1:3] == [3, 2] and row["missionGold"] == row["purchases"] == 0,
              "Different calendar or new shop")
        check(row["menu"] == (1 << bread if i >= 3 else 0) and not any(row["tags"]) and
              row["price"][bread] == -int(i > 0) and row["price"][3-bread] == 0 and not any(row["price"][3:]),
              "Changed another recipe or applied the trial")
        if i >= 3:
            check(c["kind"] == 2 and c["after"] == 1 << bread and c["before"] == 0 and
                  c["skipTicket"] == (count == 0) and c["guests"] == c["bought"] == max(count+first-1, 0),
                  "First ticket was not protected")
        check(v["festival"] == row["sold"][bread] == count and
              row["completed"] == v["sold"] == sum(row["sold"]) == count + first,
              "Weekly quantity must count actual sales")
        check(row["sales"] == v["revenue"] == gross and row["visitGold"] == reward and
              v["festivalPaid"] == bool(reward) and not v["collected"] and
              row["cash"] == 40 + gross + reward - row["materials"], "Incorrect reward or balance")
    for trial in rows[1:5]:
        same(rows[0], trial, "completed", "sales", "cash", "targets", "batch", "step", "count", "stock", "materials")
    same(rows[-3], rows[-2], "materials", "sales", "completed", "stock", "menu", "price")
    same(rows[-2], rows[-1], "cash", "visitGold", "visits", "materials", "sales", "completed", "stock")


def verify_counter(rows):
    """Two ways out of a price hint, followed by a single discounted sale."""
    events = ["at-till", "read-held", "read-released", "drag-held", "drag-released",
              "price-kept", "next-payment"]
    check([r["event"] for r in rows] == events, "Counter event order")
    for i, r in enumerate(rows):
        done = max(i - 4, 0)
        for key in ("stock", "sold", "made", "targets", "tags", "price"):
            check(len(r[key]) == 10 and r[key][0] == 0 and min(r[key]) >= 0, "Invalid " + key)
        check(r["day"] == 1 and r["automatic"] and not r["menu"] and
              r["targets"] == [0, 3, 2] + [0] * 7, "Wrong visit")
        check(r["tags"][1] == 130 and r["price"][1] == 1 and not any(r["tags"][2:] + r["price"][2:]),
              "One-off discount changed the tag")
        check(r["completed"] == done and r["sales"] == (0, 10, 28)[done], "Unintended checkout")
        check(not any((r["substituted"], r["purchases"], r["missionGold"], r["report"]["tooDear"],
                       r["report"]["empty"])) and r["cash"] == 40 - r["materials"] + r["sales"],
              "Unexpected debit, missed order or reward")
        check(r["made"][1] == 3 and r["made"][2] in (0, 2) and not any(r["made"][3:]) and
              5 * r["made"][1] + 7 * r["made"][2] <= r["materials"], "Unpaid batch")
        check(r["sold"][1:3] == [int(done > 0), int(done > 1)] and not any(r["sold"][3:]) and
              all(m == s + n for m, s, n in zip(r["made"], r["stock"], r["sold"])), "Counter inventory")
        if not done:
            check(r["stock"][1] == 3 and r["visitTime"] >= 3000 and r["change"]["skipTicket"],
                  "Reading consumed or replaced the waiting loaf")
    same(rows[0], rows[4], "tags", "change", "report", "sold")
    # The cook may pay for the next two croissants during the hold.
    # Separate that 14-gold debit from the price paid for one cheese loaf.
    materials = [r["materials"] for r in rows]
    check(materials == sorted(materials) and set(materials) <= {15, 29} and materials[-1] == 29,
          "Unexpected batch or refund")
    check(rows[5]["stock"][1] == 2 and rows[5]["cash"] - rows[4]["cash"] ==
          10 - (materials[5] - materials[4]), "Unexpected first receipt")


def verify_discount(rows, change_tag):
    """The first guest pays the same, the third responds to the chosen tag."""
    events = ["changed", "customer", "quote", "same-guest", "paid", "roll", "third", "actual"]
    check([r["event"] for r in rows] == events, "Discount history")
    for i, r in enumerate(rows):
        done = min(max(i - 3, 0), 3)
        sales = (0, 10, 28, 38 if change_tag else 28)[done]
        check(r["automatic"] and not r["menu"] and r["day"] == 1 and r["targets"][1:3] == [3, 2],
              "Different store in price comparison")
        check(r["purchases"] == r["substituted"] == r["missionGold"] == 0 and r["completed"] == done and
              r["sales"] == sales and r["cash"] == 40 - r["materials"] + sales, "Unexpected order or payment")
        switched = bool(done and change_tag)
        check(r["price"][1] == int(not switched) and not any(r["price"][2:] + r["tags"][2:]) and
              r["tags"][1] == (0 if switched else 130),
              "Sale changed the wrong price")
        c = r["change"]
        check(c["kind"] == c["bread"] == 1 and c["skipTicket"] == (done == 0) and
              (c["before"], c["after"]) == ((130, 100) if switched else (100, 130)), "Wrong price sample")
        check(c["guests"] == max(0, done - 1) and c["orders"] == int(done == 3) and c["cheaper"] == 0 and
              c["bought"] == int(done == 3 and switched) and c["receipts"] == 10 * c["bought"] and
              c["tooDear"] == int(done == 3 and not switched) and r["report"]["tooDear"] == c["tooDear"],
              "The old ticket was sampled or the next visitor reacted incorrectly")
        check(r["sold"][1:3] == [int(done >= 1) + c["bought"], int(done >= 2)] and
              r["made"][1:3] == [a + b for a, b in zip(r["stock"][1:3], r["sold"][1:3])],
              "Unexpected stock after checkout")
    same(rows[2], rows[3], *[k for k in rows[2] if k != "event"])
    check(rows[2]["stock"][1] == 3 and rows[2]["materials"] == 15 and rows[4]["stock"][1] == 2,
          "Preview consumed a loaf")
    same(rows[-2], rows[-1], "sales", "change", "report", "completed", "sold")


def verify_display(rows):
    """A price quote and a target preview must not buy any equipment."""
    order = ["rolls", "nine", "on", "kept", "six", "sale", "second"]
    check([r["event"] for r in rows] == order, "Shelf sequence")
    for i, r in enumerate(rows):
        check(r["day"] == 1 and r["menu"] == 0 and not any(r["price"] + r["tags"]), "Different menu")
        check(r["automatic"] == (i >= 2) and not r["missionGold"], "Automatic operation or rewards changed")
        check(r["targets"][1:3] == [3 if i == 0 else 4, 5 if i < 4 else 2] and not any(r["targets"][3:]),
              "Wrong target after cancelling or accepting")
        check(not r["equipment"] and not r["purchases"], "Unintended upgrade")
        check(not r["substituted"], "Unexpected substitute order")
        sold = [int(i >= 5), int(i == 6)]
        check(r["completed"] == sum(sold) == sum(r["sold"]) and r["sold"][1:3] == sold, "Wrong buyers")
        check(r["sales"] == 10 * sold[0] + 18 * sold[1] and r["cash"] == 40 + r["sales"] - r["materials"],
              "Shelf accounting")
        if i < 3:
            check(not r["materials"] and not r["count"], "Preview started work")
        elif i < 5:
            check(r["batch"] == 1 and r["count"] == 3 and r["materials"] == 15, "Paid dough changed")
    same(rows[3], rows[4], "batch", "count", "step", "stock", "made", "sold", "report")
    last = rows[-1]
    check(last["made"][1:3] == [3, 2] and last["stock"][1:3] == [2, 1] and last["materials"] == 29 and
          last["cash"] == 39, "Stock or cost after editing")


def verify_substitute(rows):
    """Replay the fourth customer's purchase after an early investment."""
    steps = ["tag-roll", "tag-cheese"]
    for guest in range(1, 4):
        steps += [f"order-{guest}-{phase}" for phase in ("selected", "picked", "dough", "ready", "carried", "sold")]
    steps += ["shortfall", "roll-wanted", "only-one", "oven", "displayed", "substitute-sale"]
    check([r["event"] for r in rows] == steps, "Missing order or repeated action")
    for i, r in enumerate(rows):
        sale = sum(i >= limit for limit in (7, 13, 19, 25))
        revenue = (0, 7, 20, 27, 34)[sale]
        bought = 45 if i >= 20 else 0
        spent = sum(price for limit, price in ((4, 5), (10, 7), (16, 5), (22, 5)) if i >= limit)
        check((r["day"], r["completed"], r["sales"], r["materials"], r["cash"], r["purchases"]) ==
              (1, sale, revenue, spent, 40 + revenue - bought - spent, bought), "Unbalanced " + r["event"])
        check(r["substituted"] == int(i == 25) and r["sold"][1:3] == [sale - int(sale >= 2), int(sale >= 2)]
              and sum(r["sold"]) == sale, "Wrong customer or bread")
        check(r["tags"][1:3] == [70 if i else 0, 70] and r["targets"][1:3] == [3, 2] and
              not r["automatic"] and not r["menu"] and not r["missionGold"], "Changed a policy")
        check(sum(r["stock"]) == r["stock"][1] == int(i == 24), "Missing or extra stock")
        if i in (22, 23):
            check(r["batch"] == 1 and r["count"] == 1, "Commissioned the wrong tray")
    check(rows[23]["step"] == 3 and rows[25]["step"] == 0 and rows[25]["made"] == rows[25]["sold"],
          "Did not finish the single loaf")


def verify_first_table(rows):
    """Inspect purchases, the bowl and the sale independently of the pressed labels."""
    names = ("compare", "picked", "quoted-again", "bought", "locked", "smaller", "kneaded", "paid")
    check(tuple(row["event"] for row in rows) == names, "Missing or repeated table action")
    for i, r in enumerate(rows):
        bought, baked, sold = i >= 3, i >= 6, i == 7
        check(r["day"] == 1 and r["completed"] == int(sold) and not r["automatic"] and
              r["targets"][1:3] == [3, 2] and not r["menu"] and not any(r["price"] + r["tags"]),
              "An investment changed the automatic plan")
        check(r["step"] == (2 if i == 6 else 0) and
              (r["batch"], r["count"]) == ((1, 2) if i == 6 else (0, 0)), "Unexpected oven")
        check(r["purchases"] == 30 * bought and r["materials"] == 10 * baked and
              r["sales"] == 10 * sold and not r["missionGold"] and
              r["cash"] == 40-r["purchases"]-r["materials"]+r["sales"], "Unexpected second payment")
        scoop = int(1 <= i <= 5)
        check(r["bowl"] == dict(flour=scoop, milk=scoop, egg=0), "Changed pickups")
        check(i >= 6 or r["portions"] == (2 if i == 5 else 3), "Silently resized a tray")
        for field, count in (("made", 2), ("sold", 1), ("stock", 1)):
            check(r[field] == [0, count*int(sold)] + [0]*8, "Unexpected inventory on " + names[i])


def verify_tray(rows):
    """Two manual orders, debited once each at the board, with unchanged refill policy."""
    stages = ("selected", "picked", "dough", "ready", "carried", "sold")
    expected = [name + "-" + stage for name in ("cheese", "croissant") for stage in stages]
    check([r["event"] for r in rows] == expected, "Missing or repeated manual stage")
    for i, r in enumerate(rows):
        previous, stage = divmod(i, len(stages))
        bread = previous + 1
        paid = stage >= 2
        delivered = stage == 5
        check(r["day"] == 1 and not r["automatic"] and not r["menu"] and
              not any(r["price"] + r["tags"]) and not r["substituted"] and
              r["targets"][1:3] == [3, 2] and not any(r["targets"][3:]), "Changed automatic policy or menu")
        check(r["step"] == (0, 0, 2, 4, 5, 0)[stage], "Wrong manual step")
        check((r["batch"], r["count"]) == ((bread, 1) if paid and not delivered else (0, 0)) and
              (stage > 2 or r["portions"] == 1), "Wrong bread or number of loaves")
        check(r["bowl"] == {"flour": bread if stage == 1 else 0, "milk": int(stage == 1), "egg": 0},
              "Wrong ingredients for manual tray")
        spent = previous * 5 + int(paid) * (5, 7)[previous]
        revenue = previous * 10 + int(delivered) * (10, 18)[previous]
        check(r["materials"] == spent and r["sales"] == revenue and r["cash"] == 40 + revenue - spent and
              not r["purchases"] and not r["missionGold"], "Unexpected manual charge, sale or reward")
        guests = previous + int(delivered)
        check(r["completed"] == guests and not any(r["stock"]) and r["made"] == r["sold"] and
              r["sold"][1:3] == [int(guests >= 1), int(guests == 2)] and sum(r["sold"]) == guests,
              "Wrong guest, sale or stock")


def verify_mill(rows):
    """Buy a case with the last 45 gold. One free loaf at the mill, no free money."""
    order = ["small", "single", "ready-dough", "baked", "carrying", "first", "no-funds",
             "gift", "supported", "on", "restock", "back-in-business"]
    check([r["event"] for r in rows] == order, "Mill sequence")
    stages = [(0,), (0,), (2,), (4,), (5,), (0,), (0,), (1, 2), (2,), (2, 3), (0,), (0,)]
    for i, r in enumerate(rows):
        check(r["day"] == 1 and not r["menu"] and not any(r["price"] + r["tags"]) and not r["missionGold"],
              "Different menu or reward")
        check(r["automatic"] == (i >= 9) and r["targets"][1:3] == [3, 2] and not any(r["targets"][3:]),
              "Automatic operation or goals changed")
        check(r["equipment"] == int(i >= 6) and r["purchases"] == 45 * int(i >= 6), "Wrong case payment")
        paid = int(i >= 2)
        made = int(i >= 5) + int(i >= 10)
        sold = int(i >= 5) + int(i == 11)
        check(r["materials"] == 5 * paid and r["sales"] == 10 * sold and
              r["cash"] == 40 + r["sales"] - r["materials"] - r["purchases"], "Unexpected mill payment")
        working = 2 <= i <= 4 or 7 <= i <= 9
        check(r["step"] in stages[i], "Wrong kitchen step")
        check(r["batch"] == r["count"] == int(working), "Wrong tray")
        check(r["made"][1] == sum(r["made"]) == made and r["sold"][1] == sum(r["sold"]) == sold and
              r["stock"][1] == sum(r["stock"]) == made - sold and r["completed"] == sold, "Wrong loaf or guest")
    check(rows[1]["portions"] == 1 and rows[-1]["cash"] == 10, "Missing manual sale or recovery")
    check([r["substituted"] for r in rows] == [0] * 11 + [1], "Missing substitute order")


def verify_waiting(rows):
    """One currently waiting customer and one single refill with no sale on editing."""
    events = ["stopped", "auto", "preview", "cancelled", "one", "charged", "baking", "sale"]
    check([r["event"] for r in rows] == events, "Missing or repeated handoff")
    for i, r in enumerate(rows):
        check(r["day"] == 1 and r["menu"] == 0 and not any(r["price"] + r["tags"]),
              "Changed a price or re-opened a different shop")
        check(r["automatic"] == (i > 0) and r["targets"][1:3] == [int(i >= 4), 0] and
              not any(r["targets"][3:]), "Wrong order goal")
        paid, sold = int(i >= 5), int(i == 7)
        check(r["completed"] == sold and r["sales"] == 10 * sold and r["materials"] == 5 * paid and
              r["cash"] == 40 - 5 * paid + 10 * sold and r["purchases"] == r["missionGold"] == 0,
              "Wrong timing or amount of gold")
        check(r["sold"][1] == sold and sum(r["sold"]) == sold and
              not any(r["stock"]) and r["made"][1] == sold and sum(r["made"]) == sold, "Wrong customer or duplicate batch")
        check(r["step"] == (1 if i == 5 else 3 if i == 6 else 0) and
              r["count"] == paid - sold and (not r["count"] or r["batch"] == 1), "Wrong tray")
        q = r["report"]
        check(q["empty"] == q["tooDear"] == q["assists"] == q["neighbour"] == q["cups"] == 0,
              "Order abandoned or sold by hand")
    for r in rows[2:4]:
        same(rows[1], r, *(field for field in r if field != "event"))


def verify_supply(rows, fill):
    """A day with only cheese, then the default menu with one replenishment rule changed."""
    events = ["terms", "board", "first-batch"] + [f"first-{i}" for i in range(1, 6)]
    events += ["closing", "forecast", "trial", "cancelled"]
    if fill:
        events.append("applied")
    events += ["restored", "second"]
    for j in range(1, 9):
        if j in (3, 5, 7):
            events.append(f"roll-{j}")
        events.append(f"next-{j}")
    events += ["closing-two", "total"]
    check([r["event"] for r in rows] == events, "Not every guest was accounted for")
    at = dict(zip(events, rows))
    restore = events.index("restored")
    for i, r in enumerate(rows):
        event = r["event"]
        check(r["day"] == (1 if i <= restore else 2) and r["menu"] == (2 if 1 <= i < restore else 0),
              "Wrong day or menu at " + event)
        check(r["automatic"] == (i >= 2) and r["targets"][1:3] == [3, 2 if fill and i >= restore - 1 else 0]
              and r["price"][1:3] == [0, -1] and not any(r["tags"]), "Not the same bread prices or targets")
        c = r["change"]
        terms = (1, 2, 100, 80) if i == 0 else (2, 0, 0, 2) if i < restore else (2, 0, 2, 0)
        check((c["kind"], c["bread"], c["before"], c["after"]) == terms, "Lost price or menu history")
        check(r["cash"] == r["opening"] + r["sales"] - r["materials"] >= 0 and
              r["missionGold"] == r["purchases"] == 0, "Gold outside service")
        check(0 <= sum(r["stock"]) <= 6 and min(r["stock"] + r["sold"]) >= 0 and
              all(m - n == left for m, n, left in zip(r["made"], r["sold"], r["stock"])),
              "Missing loaves or overstock")
        check(sum(r["sold"][3:]) == sum(r["stock"][3:]) == 0 and r["sales"] == 10 * r["sold"][1] + 14 * r["sold"][2], "Wrong price")
        q = r["report"]
        check(q["assists"] == q["tips"] == q["neighbour"] == q["cups"] == q["drinks"] == q["bouquets"] == q["teas"] == 0 and
              sum(r["sold"]) + q["empty"] + q["tooDear"] == r["completed"], "Missing checkout")
        if r["day"] == 1 or not fill:
            check(r["stock"][2] == r["made"][2] == r["sold"][2] == 0, "Unordered production")
    for j in range(1, 6):
        r = at[f"first-{j}"]
        check(r["completed"] == j and r["sold"][1] == j - int(j >= 4) and r["change"]["guests"] == j - 1,
              "Lost the original cheese ticket or counted it twice")
    before = at["closing"]
    check(before["cash"] == 50 and before["sales"] == 40 and before["completed"] == 5
          and before["stock"][1] == 2 and before["change"]["guests"] == 4, "Different opening day")
    stable = ("cash", "completed", "sales", "materials", "stock", "sold", "report", "step")
    same(at["first-5"], before, "cash", "completed", "sales", "stock", "sold", "report", "change")
    for event in events[events.index("forecast"):restore]:
        same(before, at[event], *stable, "change", "menu", "price", "tags", "made")
    same(before, at["cancelled"], "targets")
    if fill:
        target = before["targets"].copy()
        target[2] = 2
        check(at["applied"]["targets"] == target, "Replenished unrelated bread")
    same(before, at["restored"], *stable)
    check(at["restored"]["change"]["guests"] == 0, "Old results reused")
    check(at["second"]["opening"] == 45 and at["second"]["sales"] == at["second"]["completed"] == 0, "Day two was already traded")
    for j in range(1, 9):
        if j in (3, 5, 7):
            same(at[f"next-{j - 1}"], at[f"roll-{j}"], "completed", "sold", "report", "sales")
        row = at[f"next-{j}"]
        check(row["completed"] == j and row["sold"][1] == sum(k <= j for k in (1, 4, 6, 8))
              and row["sold"][2] == (sum(k <= j for k in (3, 5, 7)) if fill else 0),
              "The guests got different bread")
    last = at["total"]
    # The oven can advance between the last sale and the pause tap.
    same(at["next-8"], last, "completed", "sales", "sold", "report", "change")
    same(at["closing-two"], last, *stable, "change")
    check(last["report"]["empty"] == (0 if fill else 3) and last["report"]["tooDear"] == 1 and
          last["change"]["receipts"] == (34 if fill else 20), "Did not distinguish the first four orders")
    check(last["change"]["guests"] == last["change"]["orders"] == 4 and
          last["change"]["bought"] == (3 if fill else 2) and last["change"]["tooDear"] == 1 and
          last["change"]["empty"] == (0 if fill else 1), "Mixed the last guests into the short sample")
    check(last["sales"] == (82 if fill else 40) and
          last["sales"] - 4 * last["sold"][1] - 5 * last["sold"][2] == (51 if fill else 24),
          "Realized replacement margin disagrees with preview")


def verify_stock_review(rows, change, till):
    """The user's target must be the sole policy change on the third morning."""
    check([r["event"] for r in rows] == ["day-three", "both-causes", "no-cost", "chosen",
                                          "after-first", "day-four", "recorded"], "Missing review step")
    first, opened, cancelled, chosen, sale, closed, receipt = rows
    # The ledger pauses while the last guest is leaving. When it closes
    # a final refill can still enter the oven at yesterday's expense.
    check(till["event"] == "total" and till["day"] == 2 and till["completed"] == 8 and
          till["opening"] == 45 and till["sales"] == 40 and till["cash"] == 45 + 40 - till["materials"],
          "Different day-two ledger")
    same(till, first, "targets", "stock", "price", "tags", "change")
    check(first["previous"] == till["report"] and first["yesterdaySales"] == till["sales"],
          "The final ticket changed after the ledger")
    paid = first["yesterdayMaterials"] - till["materials"]
    check(paid in (0, 4) and first["opening"] == till["cash"] - paid and
          first["stock"][1:3] == [2, 0] and first["batch"] == first["count"] == 1 and
          first["sales"] == first["materials"] == first["yesterdayPurchases"] ==
          first["yesterdayAdjustment"] == first["yesterdayWages"] == 0,
          "Lost or double-charged the overnight dough")
    check(first["day"] == 3 and first["opening"] == 69 and first["previous"]["empty"] == 3 and
          first["previous"]["tooDear"] == 1 and first["previous"]["stockMiss"] == 2 and
          first["previous"]["priceMiss"] == 1 and first["yesterdaySales"] == 40 and
          first["yesterdayMaterials"] == 16 and first["completed"] == 0, "Different first two days")
    for r in rows:
        check(r["automatic"] and r["menu"] == 0 and r["price"][1:3] == [0, -1] and
              not any(r["tags"]) and not r["purchases"] and not r["missionGold"], "Another policy changed")
        check(r["cash"] == r["opening"] + r["sales"] - r["materials"] >= 0 and
              sum(r["stock"]) + r["count"] <= 6 and min(r["stock"]) >= 0 and r["count"] >= 0, "Inventory or cash drifted")
        check(len(r["made"]) == len(r["sold"]) == len(r["stock"]) and
              all(made - sold == left and sold >= 0 for made, sold, left in zip(r["made"], r["sold"], r["stock"])) and
              sum(r["sold"]) == sum(r["sold"][1:3]) and sum(r["stock"]) == sum(r["stock"][1:3]) and
              ((r["count"] == 0 and r["batch"] == 0) or (r["count"] > 0 and r["batch"] in (1, 2))),
              "Unknown product or missing loaf")
        check(r["sales"] == 10*r["sold"][1] + 14*r["sold"][2] and
              sum(r["sold"]) + r["report"]["empty"] + r["report"]["tooDear"] == r["completed"],
              "Missing or extra sale")
    for r in (opened, cancelled, chosen):
        same(opened, r, "day", "completed", "cash", "stock", "materials", "opening", "batch", "count",
             "sales", "sold", "made", "report", "previous", "change")
        same(first, r, "day", "opening", "previous", "yesterdaySales", "yesterdayMaterials",
             "yesterdayPurchases", "yesterdayAdjustment", "yesterdayWages")
    same(first, opened, "targets")
    same(first, cancelled, "targets")
    target = first["targets"].copy()
    check(target[1:3] == [3, 0], "Wrong starting goal")
    if change:
        target[2] = 2
    for r in (chosen, sale, closed, receipt):
        check(r["targets"] == target, "Changed the wrong loaf or the target was lost")
    check(sale["day"] == 3 and sale["completed"] > 0 and sale["previous"] == first["previous"],
          "Sale rewrote day two")
    same(closed, receipt, "previous", "yesterdaySales", "yesterdayMaterials", "opening", "yesterdayAdjustment",
         "yesterdayWages", "yesterdayPurchases", "sales", "cash", "materials", "completed", "report")
    check(not any(closed[k] for k in ("sales", "materials", "completed")) and
          closed["cash"] == closed["opening"], "Sale before the first day-four order")
    # Both runs have the same visitors and no negotiations. Only three
    # croissants should change hands. Every paid ingredient must still be
    # visible in a sale, the case or the batch in progress.
    sold = (4, 3 if change else 0)
    check(closed["previous"]["empty"] == (0 if change else 3) and
          closed["previous"]["tooDear"] == 1 and
          closed["yesterdaySales"] == 10*sold[0] + 14*sold[1], "Different sales after the decision")

    def owned(row, bread):
        return row["stock"][bread] + (row["count"] if row["batch"] == bread else 0)

    used = [sold[b - 1] + owned(closed, b) - owned(first, b) for b in (1, 2)]
    # On day two flour is on offer (4 and 5). On day three it is milk
    # (4 and 6). The incoming dough was already paid for on day two.
    check(min(used) >= 0 and closed["materials"] == 0 and
          4*used[0] + 6*used[1] == closed["yesterdayMaterials"],
          "Ingredients do not agree with the opening and closing trays")
    check(closed["day"] == receipt["day"] == 4 and closed["completed"] == 0 and
          closed["opening"] == first["opening"] + closed["yesterdaySales"] - closed["yesterdayMaterials"]
          and not any(closed[k] for k in ("yesterdayAdjustment", "yesterdayPurchases", "yesterdayWages")),
          "Posted the result more than once")


def verify_invitation(rows, other):
    """Fresh 40-gold shop. Distinguish accepting mail from checkout.

    An order may finish between releasing the choice button and reading
    PlayerPrefs. Compute the tip from sold quantities since the paused offer.
    """
    events = ["tracked", "ingredients", "sale", "second", "new-post", "offers", "accepted",
              "tipped", "saved-up", "quote", "bought"]
    check([r["event"] for r in rows] == events, "Incomplete letter journey")
    at = dict(zip(events, rows))
    start, offer, final = at["tracked"], at["offers"], at["bought"]
    check(start["cash"] == start["opening"] == 40 and start["sales"] == start["materials"] == 0
          and not start["automatic"], "Tracking a cabinet charged the till")
    check(at["ingredients"]["materials"] == 15 and at["sale"]["sales"] == 10, "Wrong first batch")
    check(offer["day"] == 2 and offer["sold"][1:3] == [1, 0], "Missed the first invitation")
    for r in (at["new-post"], offer):
        check(r["post"]["elapsed"] == 90000, "Letter did not wait for the player")
    same(at["new-post"], offer, "post", "cash", "sold", "day", "sales", "stock", "completed")
    bread, tip = (2, 3) if other else (1, 2)
    for i, r in enumerate(rows):
        name, p, sold = r["event"], r["post"], r["sold"]
        check(r["automatic"] == (i > 0) and r["day"] == (1 if i < 4 else 2)
              and r["missionGold"] == 0 and not r["tables"], "Unexpected shop policy or date")
        check(r["cash"] == r["opening"] + r["sales"] - r["materials"] - r["purchases"]
              and r["cash"] >= 0, "Unbalanced till at " + name)
        bought = name == "bought"
        check(r["investment"] == int(not bought) and r["equipment"] == int(bought)
              and r["purchases"] == (45 if bought else 0), "Wrong cabinet cost or target")
        check(min(r["stock"]) >= 0 and sum(r["stock"]) <= (10 if bought else 6), "Stock outside cabinet")
        check(min(sold) >= 0 and sum(sold) == sold[1] + sold[2] and
              sum(sold) + r["report"]["tooDear"] + r["report"]["empty"] == r["completed"],
              "Order count mismatch at " + name)
        if i:
            prior = rows[i - 1]
            if r["day"] == prior["day"]:
                check(all(a <= b for a, b in zip(prior["sold"], sold)), "Stale sale")
        active = i >= 6
        left = 4 - (sum(sold) - sum(offer["sold"])) if active else 0
        check(0 <= left <= 4 and p["issue"] == int(active) and p["left"] == left,
              "Extra letter or wrong number of checkouts")
        check((p["bread"], p["tip"]) == ((bread, tip) if left else (0, 0)), "Wrong offer or expired tip")
        bonus = (sold[bread] - offer["sold"][bread]) * tip if active else 0
        check(r["report"]["neighbour"] == bonus and
              r["sales"] == 10 * sold[1] + 18 * sold[2] + bonus, "Tip without a matching sale")
    check(at["tipped"]["report"]["neighbour"] > 0 and at["saved-up"]["post"]["left"] == 0
          and final["sold"][1:3] == [3, 2], "Missing four checkouts")
    same(at["quote"], final, "day", "opening", "sold", "stock", "sales", "materials")
    check(at["quote"]["cash"] - final["cash"] == 45, "Cabinet charged twice")


# Items in the long no-gift playthrough. Keep costs and saved ids here so
# that recording a changed economy requires reviewing the old receipts.
LADDER = (
    ("tables", 7, 30), ("floor", 4, 120), ("cookie", 5, 100),
    ("case", 1, 45), ("oven", 3, 150), ("side", 8, 280),
    ("mixer", 2, 90), ("station", 6, 240), ("bigger", 4, 260),
    ("pepper", 5, 200), ("park", 6, 440), ("florist", 0, 650),
    ("tea", 0, 850), ("return", 0, 0),
)


def verify_margin(rows, lower):
    """Compare one price change. Separate sold-bread margin and money paid into inventory."""
    events = "twenty baking first-day opening offer fewer-earnings unchanged chosen".split()
    events += [f"guest-{i}" for i in range(1, 9)] + ["closed", "readback"]
    check([r["event"] for r in rows] == events, "Missing customer or margin trial")
    start, active, day_one, opening, offer, trial, undo, choice = rows[:8]
    check(start["cash"] == 40 and not start["automatic"] and not start["materials"] and
          not sum(start["stock"]) and start["regulars"] == 0, "Different opening")
    check(active["automatic"] and day_one["day"] == 1 and day_one["completed"] == 5 and
          opening["day"] == 2 and opening["previous"] == day_one["report"] and
          opening["previous"]["priceMiss"] == 2 and opening["previous"]["refusedLimit"] == 14 and
          opening["regulars"] == 1 and opening["yesterdaySales"] == 50 and opening["yesterdayMaterials"] == 46 and
          opening["opening"] == opening["cash"] == 44 and opening["sales"] == opening["completed"] == 0,
          "Wrong budget or missing regular")
    for r in (trial, undo, choice):
        same(offer, r, "day", "completed", "sales", "cash", "opening", "materials", "stock",
             "made", "sold", "batch", "count", "previous", "report")
    for r in (offer, trial, undo):
        same(opening, r, "tags", "price", "change", "previous")
    for i, r in enumerate(rows):
        # 110% keeps a custom tag and a legacy high band. Exactly 80%
        # uses only the low band. Never infer the exact tag from the band.
        accepted = lower and i >= 7
        check((r["tags"][2], r["price"][2]) == ((0, -1) if accepted else (110, 1)) and
              r["automatic"] == (i > 0), "Wrong croissant posted")
        check(r["menu"] == r["missionGold"] == r["purchases"] == r["visitGold"] == 0 and
              r["targets"][1:3] == [3, 2] and not r["price"][1] and not r["tags"][1],
              "Changed another policy")
        check(r["cash"] == r["opening"] + r["sales"] - r["materials"] >= 0, "Money drift")
        check(r["count"] >= 0 and ((r["count"] == 0 and r["batch"] == 0) or
              (r["count"] > 0 and r["batch"] in (1, 2))) and
              sum(r["stock"]) + r["count"] <= 6 and min(r["sold"] + r["stock"]) >= 0 and
              all(m - s == left for m, s, left in zip(r["made"], r["sold"], r["stock"])),
              "Missing stock or overfilled oven")
    if lower:
        c = choice["change"]
        check((c["bread"], c["before"], c["after"], c["guests"]) == (2, 110, 80, 0), "Wrong sample")
    else:
        same(undo, choice, "change")
    for i, r in enumerate(rows[8:16], 1):
        cheese = sum(n <= i for n in (1, 4, 6, 8))
        rolls = sum(n <= i for n in ((3, 5, 7) if lower else (3, 5)))
        check(r["day"] == 2 and r["regulars"] == 1 and r["completed"] == i and
              r["sold"][1:3] == [cheese, rolls] and r["report"]["empty"] == 0 and
              cheese + rolls + r["report"]["tooDear"] == i and
              r["report"]["premium"] == (0 if lower else 2*rolls) and
              r["report"]["discounted"] == (4*rolls if lower else 0) and
              r["sales"] == 10*cheese + (14 if lower else 20)*rolls, "Wrong receipt")
    total, final, reopened = rows[-3:]
    check(final["previous"] == total["report"] and final["yesterdaySales"] == total["sales"] and
          final["day"] == 3 and final["completed"] == 0 and final["cash"] == final["opening"] ==
          opening["opening"] + total["sales"] - final["yesterdayMaterials"] and
          not any(final[k] for k in ("yesterdayPurchases", "yesterdayAdjustment", "yesterdayWages")),
          "Different day-two trade")

    def goods(r):
        return [r["stock"][b] + (r["count"] if r["batch"] == b else 0) for b in (1, 2)]
    paid = [s + end - begin for s, end, begin in zip(total["sold"][1:3], goods(final), goods(opening))]
    check(goods(opening) == [2, 2] and goods(final) == ([0, 1] if lower else [2, 2]) and
          goods(reopened) == goods(final) and min(paid) >= 0 and
          4*paid[0] + 5*paid[1] == final["yesterdayMaterials"], "Cost differs from paid inventory")
    same(final, reopened, "previous", "yesterdaySales", "yesterdayMaterials", "opening", "cash", "completed",
         "yesterdayAdjustment", "yesterdayPurchases", "yesterdayWages")


def verify_receipt_choice(rows, lower):
    """Two independent shops. Compare the same receipt, then pay the actual costs."""
    names = ("expensive first-refusal last-order new-day last-budget no-payment restored proposed "
             "posted first-outcome sold-today next-receipt result")
    check([r["event"] for r in rows] == names.split(), "Incomplete price comparison")
    start, lost, last, open_shop, receipt, trial, undo, choice, posted, first, totals, closed, result = rows
    for b in rows:
        check(b["automatic"] and b["menu"] == 0 and b["targets"][1:3] == [3, 2], "Different menu")
        check(b["cash"] == b["opening"] + b["sales"] - b["materials"], "Unexplained cash")
        check(not (b["purchases"] or b["missionGold"] or b["visitGold"]), "Extra payment")
    check(start["day"] == 1 and start["opening"] == 40 and start["completed"] == start["sales"] == 0
          and start["tags"][1] == 130, "Not a fresh shop")
    check(lost["day"] == 1 and lost["report"]["tooDear"] > 0 and lost["sold"][1] == 0, "No refusal")
    check(last["day"] == 1 and last["completed"] == 5 and last["sales"] == 18 and last["cash"] == 22
          and last["sold"][1:3] == [0, 1], "Different first day")
    previous = open_shop["previous"]
    check(previous == last["report"] and previous["priceMiss"] == 1 and previous["refusedTag"] == 130
          and previous["refusedLimit"] == 12 and previous["tooDear"] == 4, "Wrong lost order")
    check(open_shop["day"] == 2 and open_shop["completed"] == 0 and open_shop["yesterdaySales"] == 18
          and open_shop["cash"] == 22 and open_shop["stock"][1:3] == [3, 2] and open_shop["tags"][1] == 130,
          "Wrong opening stock or balance")
    for b in (receipt, trial, undo, choice, posted):
        same(open_shop, b, "day", "completed", "stock", "made", "sold", "cash", "sales", "materials",
             "opening", "previous", "report", "batch", "count", "yesterdaySales", "yesterdayMaterials")
        if b is not posted:
            same(open_shop, b, "tags", "price", "change")
    after = 100 if lower else 120
    for b in (posted, first, totals, closed, result):
        change = b["change"]
        check(change["before"] == 130 and change["after"] == after and change["bread"] == 1
              and not change["skipTicket"] and b["tags"][1] == 0 and 100 + 20*b["price"][1] == after,
              "Wrong published price or skipped guest")
    check(posted["change"]["guests"] == posted["change"]["receipts"] == 0, "Preview counted a sale")
    check(first["day"] == 2 and first["completed"] == first["change"]["guests"] == 1
          and first["sales"] == (10 if lower else 0) and first["report"]["tooDear"] == int(not lower),
          "Wrong first reaction")
    check(totals["day"] == 2 and totals["completed"] == 7 and totals["opening"] == 22 and
          totals["sold"][1:3] == ([3, 2] if lower else [0, 2]) and totals["sales"] == (66 if lower else 36)
          and totals["previous"] == previous, "Wrong number of sales")
    for b in (closed, result):
        check(b["previous"] == totals["report"] and b["yesterdaySales"] == totals["sales"],
              "Second receipt disagrees with the last customer")
        check(b["day"] == 3 and b["completed"] == 0 and b["yesterdaySales"] == (66 if lower else 36)
              and b["yesterdayMaterials"] == (22 if lower else 10) and b["previous"]["tooDear"] == (2 if lower else 5)
              and not any(b[k] for k in ("yesterdayPurchases", "yesterdayWages", "yesterdayAdjustment")),
              "Another day's trade or missing cost")
        # A fully paid roll can still be in the oven when the day rolls.
        reserved = [b["stock"][i] + (b["count"] if b["batch"] == i else 0) for i in (1, 2)]
        check(b["previous"]["empty"] == 0 and reserved == [3, 2] and b["cash"] == b["opening"]
              == 22 + b["yesterdaySales"] - b["yesterdayMaterials"], "Different final stock or earnings")
    same(closed, result, "previous", "cash", "sales", "change")


def verify_opening(rows):
    """The third customer may pay automatically as the shop reopens after the purchase."""
    names = ("new-shop", "project-hold", "project-release", "first-batch", "first-sale",
             "two-sales", "quote", "expanded", "served")
    check(tuple(r["event"] for r in rows) == names, "Different opening sequence")
    visitors = ((0,), (0,), (0,), (0,), (1,), (2,), (2,), (2, 3), (3,))
    for n, row in enumerate(rows):
        check(row["day"] == 1 and row["opening"] == 40 and not row["missionGold"] and not row["visitGold"],
              "Unexpected gift or save")
        check(row["tables"] == (n >= 7) and row["purchases"] == (30 if n >= 7 else 0),
              "Early or duplicate purchase")
        check(row["automatic"] == (n >= 3), "Unexpected start")
        done = row["completed"]
        check(done in visitors[n], "Different guest count")
        check(row["sales"] == (0, 10, 28, 38)[done], "Missing sale")
        check(row["cash"] == 40 + row["sales"] - row["purchases"] - row["materials"] >= 0,
              "Unexplained money")
        made, sold, stock = row["made"], row["sold"], row["stock"]
        check(len(made) == len(sold) == len(stock) == 10 and
              all(m == s + v and v >= 0 for m, s, v in zip(made, sold, stock)), "Counter inventory")
        check(sold == [0, int(done >= 1) + int(done == 3), int(done >= 2)] + [0] * 7,
              "Unexpected order")
        check(made[0] == 0 and not any(made[3:]) and 5 * made[1] + 7 * made[2] <= row["materials"],
              "Unfunded baking")
    for row in rows[1:3]:
        same(rows[0], row, "cash", "purchases", "materials", "stock")
    check(rows[3]["cash"] == 25 and rows[3]["materials"] == 15, "Missing first batch")
    same(rows[5], rows[6], "purchases", "sales", "completed", "tables")
    check(rows[6]["cash"] >= 30 and all(b["materials"] >= a["materials"] for a, b in zip(rows, rows[1:])),
          "Investment was not funded")
    for before, after in zip(rows, rows[1:]):
        check(all(p <= q for p, q in zip(before["made"], after["made"])), "Baking total went backwards")


def verify_signs(rows):
    """Editing a public sign must not change orders, the owner's recipe or cash."""
    steps = [("original", 2, 0, 0), ("signed", 1, 1, 2), ("both-exits", 1, 1, 2),
             ("unchanged", 1, 1, 2), ("restored-roll", 2, 0, 0), ("second-look", 1, 1, 2),
             ("just-cheese", 1, 0, 0), ("first-ticket", 1, 0, 0)]
    check([(r["event"], r["featured"], r["special"], r["previous"]) for r in rows] == steps,
          "Different recommendation history")
    for row in rows:
        check(row["day"] == 1 and row["opening"] == 40 and not row["menu"] and
              row["targets"][1:3] == [3, 2] and row["price"] == rows[0]["price"] and
              row["tags"] == rows[0]["tags"], "Sign changed policy")
        check(row["missed"] == row["purchases"] == row["tips"] == row["missionGold"] == row["visitGold"] == 0
              and row["cash"] == 40 + row["sales"] - row["materials"], "Unexpected balance")
        if row["event"] == "first-ticket":
            check(row["automatic"] and row["sales"] == 10 and row["completed"] == 1 and
                  row["sold"][1] == sum(row["sold"]) == 1, "Lost the first ticket")
        else:
            check(not row["automatic"] and row["completed"] == row["materials"] == row["sales"] == 0
                  and row["ticket"] == 1 and row["pinned"] == 2 and not any(row["stock"]) and
                  all(row[k] == rows[0][k] for k in ("visitTime", "step", "bowl", "portions")),
                  "Applied a recipe, waited out a guest or changed an order")


def verify_ticket(rows):
    """At 25 gold, serve a guest instead of buying. Buy separately after the next sale."""
    events = ["bread-ready", "one-order", "same-budget", "same-quote", "only-sale",
              "next-order", "real-cost", "four-seats"]
    check([r["event"] for r in rows] == events, "Incomplete investment journey")
    for i, row in enumerate(rows):
        sold = 0 if i < 4 else 1 if i == 4 else 2
        cost = 30 if i == 7 else 0
        check(row["automatic"] and row["day"] == 1 and row["opening"] == 40 and
              row["targets"][1:3] == [3, 2] and not row["menu"] and row["investment"] == 0,
              "Different opening policy")
        check(row["sales"] == (0, 10, 28)[sold] and row["completed"] == sold and
              row["sold"][1:3] == [int(sold > 0), int(sold > 1)] and sum(row["sold"]) == sold and
              row["missed"] == row["substituted"] == row["visitGold"] == row["missionGold"] == 0,
              "Unexpected settlement")
        check(row["tags"][1] == 130 and row["price"][1] == 1 and row["change"]["after"] == 130 and
              row["change"]["skipTicket"] == (not sold), "One sale reset the price")
        check(row["purchases"] == cost and row["tables"] == bool(cost),
              "Buying and selling must be different actions")
        check(row["cash"] == 40 + row["sales"] - cost - row["materials"] >= 0 and
              min(row["stock"]) >= 0, "Cash or stock mismatch")
        if i < 5:
            check(row["materials"] == 15 and row["made"][1:3] == [3, 0] and row["stock"][1:3] == [3 - sold, 0],
                  "Cheese budget mismatch")
        else:
            check(row["materials"] >= 29 and row["made"][2] == 2 and row["stock"][2] == 1,
                  "Roll missing from second order")
    for before, after in ((1, 2), (2, 3)):
        same(rows[before], rows[after], "cash", "materials", "sales", "report", "change", "stock", "tags")
    check(rows[6]["cash"] >= 30 and rows[7]["materials"] >= rows[6]["materials"],
          "Stale estimate funded the purchase")


def verify_payment(rows):
    """Only the final, separate confirmation may spend the opening 40 gold."""
    order = ["wallet", "quick-protected", "held-protected", "read-price", "one-table", "still-one"]
    check([r["event"] for r in rows] == order, "Missing or repeated table taps")
    first = rows[0]
    for i, row in enumerate(rows):
        same(first, row, "day", "opening", "sales", "materials", "automatic", "completed",
             "missionGold", "visitGold", "staff", "stock", "equipment", "branches")
        check(row["day"] == 1 and row["opening"] == 40 and not row["automatic"] and
              not any(row[k] for k in ("sales", "materials", "missionGold", "visitGold", "completed")),
              "Not the new, unassisted bakery")
        cost = 30 if i >= 4 else 0
        check(row["cash"] == 40 - cost and row["purchases"] == cost and row["moreTables"] == (cost > 0),
              "Incorrect debit or table at " + order[i])


def verify_purchase(before, bought, cost):
    # The sheet pauses the till until the player confirms. A last customer
    # may finish exiting before both save copies reach disk.
    days = bought["day"] - before["day"]
    expected = before["purchases"] + cost
    if days == 0:
        check(bought["purchases"] == expected, "Unexpected investment cost")
    else:
        check(days == 1 and bought["yesterdayPurchases"] == expected and bought["purchases"] == 0,
              "Investment posted in the wrong shift")


def verify_ladder(rows):
    """Check one normal player session, from the first 40 gold to a free refit."""
    at = {r["event"]: r for r in rows}
    check(len(at) == len(rows) and rows and rows[0]["event"] == "first-sale", "Missing or repeated visit")
    first = rows[0]
    check(first["opening"] == 40 and first["day"] == 1 and first["sales"] > 0 and
          not first["purchases"] and not first["equipment"], "Not a new shop")
    path = ["first-sale"]
    def get(name):
        check(name in at, "Missing " + name)
        return at[name]

    level = {"floor": 0, "staff": 0, "branches": 0, "equipment": 0}
    dining = {"moreTables": False, "sideOven": False, "flowers": False, "tea": False, "style": 0}

    def owned(r):
        check(all(r[k] == v for k, v in level.items()) and all(r["dining"][k] == v for k, v in dining.items()),
              "Unexpected property at " + r["event"])

    owned(first)
    for name, pin, cost in LADDER:
        ready, paid = name+"-ready", name+"-bought"
        check(ready in at and paid in at, "Missing milestone " + name)
        path.append(ready)
        owned(at[ready])
        check(at[ready]["cash"] >= cost + 7, "Missing reserve")
        for attempt in range(8):
            event = (name if not attempt else f"{name}-{attempt}") + "-before"
            if event not in at:
                break
            path.append(event)
            quote = at[event]
            owned(quote)
            check(quote["investment"] == pin, "Wrong quote")
        check(path[-1] != ready, "No quotation")
        check(quote["cash"] >= cost + 7 and (pin not in (4, 5, 6) or not quote["expanded"]) and
              (pin not in (1, 2, 3) or quote["step"] == 0), "Purchase blocked at confirmation")
        verify_purchase(quote, at[paid], cost)
        path.append(paid)
        if pin in (1, 2, 3):
            level["equipment"] |= 1 << (pin-1)
        elif pin in (4, 5, 6):
            level[("floor", "staff", "branches")[pin-4]] += 1
        elif pin in (7, 8):
            dining["moreTables" if pin == 7 else "sideOven"] = True
        elif name == "florist":
            dining.update(flowers=True, style=1)
        elif name == "tea":
            dining.update(tea=True, style=2)
        else:
            dining["style"] = 1
        owned(at[paid])
        if name == "cookie":
            path.append("clerk")
            clerk = get("clerk")
            check(clerk["clerkSales"] > 0 and clerk["team"][0]["duty"] == 1, "No clerk sale")
        if name == "side":
            path.append("both-ovens")
            oven = get("both-ovens")
            side = oven["dining"]["batch"]
            check(oven["step"] == 3 and oven["count"] > 0 and side["count"] > 0 and side["left"] > 0
                  and {side["bread"], oven["batch"]} == {1, 2}, "Ovens did not bake different items together")
        if name in ("station", "park"):
            path.extend(name+"-"+step for step in ("signed", "enabled", "supplied"))
            signed, enabled, receipt = (get(k) for k in path[-3:])
            path.append(name+"-checked")
            read = get(path[-1])
            same(receipt, read, "day", "cash", "sales", "sold", "completed", "station", "park", "lastPrice",
                 "stock", "automaticBranches", "railOrder", "parkOrder")
            # Opening the sheet need not force a new save.
            check(receipt["visitTime"] <= read["visitTime"] < 0 and receipt["lastPrice"] > 0 and
                  read["lastSale"] in (1, 2), "Expected a live ticket and a paused guest")
            bit, order = (1, "railOrder") if name == "station" else (2, "parkOrder")
            same(signed, enabled, "cash", "opening", "day", "sales", "stock", "sold", "materials", "station", "park")
            check(signed["automaticBranches"] == bit-1 and not signed[name] and
                  enabled["automaticBranches"] == receipt["automaticBranches"] == bit*2-1,
                  "Contract committed or lost the switch")
            check(all(r[order] == {"current": 1, "next": 1} for r in (signed, enabled, receipt)),
                  "Wrong branch contract")
            check(0 < receipt[name] <= (3 if bit == 1 else 4) and receipt["sold"][bit] >= receipt[name] and
                  receipt["takings"][bit] >= receipt[name]*(11 if bit == 1 else 18), "No outlet receipt")
        if name in ("florist", "tea"):
            path.append(name+"-tip")
            tip = get(path[-1])
            owned(tip)
            check(tip["report"]["bouquets" if name == "florist" else "teas"] > 0, "No tip in this window")
    path.append("finished")
    check(path == list(at), "Incomplete or unordered visits")
    owned(rows[-1])
    day, wages, timestamp = 1, False, 0
    for r in rows:
        check(day <= r["day"] and timestamp <= r["savedUtc"] and r["automatic"], "Clock or automation changed")
        timestamp = r["savedUtc"]
        day, wages = r["day"], wages or r["yesterdayWages"] > 0
        check(not (r["missionId"] or r["missionGold"] or r["visitGold"] or r["transferredGold"]), "Extra award")
        check(r["sales"] == sum(r["takings"]), "Receipt and revenue disagree")
        check(r["cash"] >= 0 and r["cash"] == r["opening"] + r["sales"] - r["purchases"] - r["materials"],
              "Unexplained cash")
        check(len(r["stock"]) == len(r["sold"]) == len(r["made"]) == 10 and
              all(m == s+n and min(s, n) >= 0 for m, s, n in zip(r["made"], r["stock"], r["sold"])),
              "Unexplained stock")
        taken = sum(r["stock"]) + r["count"] + r["dining"]["batch"]["count"] + r["delivery"]["count"]
        check(0 <= taken <= (10 if r["equipment"] & 1 else 6), "Overfilled showcase")
    last = rows[-1]
    check(wages and last["automaticBranches"] == 3 and last["railOrder"]["current"] ==
          last["parkOrder"]["current"] == 1, "Unstaffed or missing routes")
