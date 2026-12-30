"""Drive one new bakery through both outlets without changing the clock or save."""
import json
import time

from shop_input import CALENDAR, MINT, POLICY, SHEET_EXIT, YELLOW
from shop_trace import LADDER, verify_ladder, verify_purchase

# Position on the 852 x 393 comparison sheet and proof of ownership.
PLANS = {
    "tables": ((426, 165), lambda b: b["dining"]["moreTables"]),
    "floor": ((244, 242), lambda b: b["floor"] == 1),
    "cookie": ((426, 242), lambda b: b["staff"] == 1),
    "case": ((608, 165), lambda b: b["equipment"] & 1),
    "oven": ((426, 319), lambda b: b["equipment"] & 4),
    "side": ((608, 319), lambda b: b["dining"]["sideOven"]),
    "mixer": ((244, 319), lambda b: b["equipment"] & 2),
    "station": ((608, 242), lambda b: b["branches"] == 1),
    "bigger": ((244, 242), lambda b: b["floor"] == 2),
    "pepper": ((426, 242), lambda b: b["staff"] == 2),
    "park": ((608, 242), lambda b: b["branches"] == 2),
}
FIELDS = ("cash", "sales", "opening", "purchases", "materials", "day", "completed", "automatic",
          "stock", "equipment", "step", "targets", "ticket", "sold", "made", "batch", "count", "delivery",
          "clerkSales", "team", "deliveries", "floor", "branches", "staff", "report", "expanded",
          "dining", "railOrder", "parkOrder", "station", "park", "automaticBranches", "investment",
          "missionGold", "visitGold", "transferredGold", "yesterdayWages", "yesterdaySales", "yesterdayPurchases", "regulars",
          "savedUtc", "missionId", "takings", "missed", "visits", "lastSale", "lastPrice", "visitTime")


def play(scene, home):
    tap = scene.tap
    # Sample the bare paper inside each sheet, away from the changing
    # recommendation, project badge, current price and cashier shortcut.
    paper = (255, 249, 239)
    card = (255, 241, 214)

    advice = scene.advice_visible
    choices = scene.projects_visible
    quote = scene.quote_visible

    samples = []
    trace = scene.out / "ladder.json"

    def record(event, test=lambda b: True, seconds=12, *, wait_for_paint=0):
        b = scene.book_after(home, test, event, seconds)
        row = {"event": event, **{k: b[k] for k in FIELDS}}
        row["dining"] = {k: b["dining"][k] for k in ("moreTables", "sideOven", "flowers", "tea", "style", "batch")}
        row["visits"] = {k: b["visits"][k] for k in ("date", "stamps", "festival")}
        row["report"] = {k: b["report"][k] for k in ("bouquets", "teas", "cups", "tooDear", "empty")}
        row["team"] = [{k: member[k] for k in ("duty", "tasks", "worked")} for member in b["team"]]
        samples.append(row)
        lines = (json.dumps(s, separators=(",", ":")) for s in samples)
        trace.write_text("[\n" + ",\n".join(lines) + "\n]\n", encoding="utf-8")
        if b["cash"] != b["opening"] + b["sales"] - b["purchases"] - b["materials"]:
            raise RuntimeError("Unexpected money at " + event)
        if wait_for_paint:
            time.sleep(wait_for_paint)
        scene.save(event)
        print(event, round(time.monotonic() - scene.start, 1), b["day"], b["completed"],
              b["cash"], b["investment"], b["step"], b["station"], b["park"], flush=True)
        return b

    # A stalled software renderer can consume both edges of a brief tap
    # together. Only retry navigation from the *same* page, never a purchase
    # or a toggle. The dispatch key overlaps Profit on the preceding sheet.
    ivory = (255, 227, 179)

    def policy():
        return scene.colour(415, 221, YELLOW) and scene.colour(582, 107, ivory)

    def growth():
        # A second branch adds a yellow target at this same position on
        # Dispatch. Only Growth has bare paper instead of a village link.
        return (scene.colour(625, 302, YELLOW) and scene.colour(555, 103, paper)
                and scene.colour(587, 61, paper))

    def dispatch():
        return scene.colour(587, 61, ivory) and scene.colour(397, 137, card)

    def open_outlet(spot):
        tap(spot + "-book", POLICY, ready=policy)
        tap(spot + "-growth", (608, 233), .28, 1.25)
        if policy() and not growth():
            tap(spot + "-growth-again", (608, 233), .30, ready=growth)
        if not growth():
            raise RuntimeError(spot + " growth sheet did not open")
        tap(spot + "-dispatch", (562, 312), .28, ready=dispatch)

    def close_outlet(spot):
        tap(spot + "-back", SHEET_EXIT, .28, ready=growth)
        tap(spot + "-resume", SHEET_EXIT, .28, ready=lambda: scene.colour(678, 34, MINT))

    def set_contract(spot):
        # Station takes a cheese loaf, park takes a croissant. These are
        # regular items, so the counter has first call on the stock.
        station = spot == "station"
        y = 137 if station else 212
        open_outlet(spot)
        tap(spot + "-terms", (200, y), .28, ready=lambda: scene.colour(640, 332, ivory))
        tap(spot + "-loaf", (426, 177), .28, 1.25, ready=lambda: scene.colour(640, 331, YELLOW))
        tap(spot + "-accept", (562, 331), .28, ready=dispatch)
        key = "railOrder" if station else "parkOrder"
        record(spot + "-signed", lambda b: b[key]["current"] == 1)
        # Keep the pointer over the switch until its selected state paints.
        # Moving it away before Unity polls release correctly cancels the tap.
        tap(spot + "-automatic", (623, y), .28, ready=lambda: scene.colour(585, y, MINT))
        record(spot + "-enabled", lambda b: b["automaticBranches"] == (1 if station else 3))
        close_outlet(spot)
        # The first delivery lands with a live sale. Capture its ticket
        # once, after paint. Two PNG writes can outlast the customer's exit.
        receipt = record(spot + "-supplied", lambda b: b[spot] > 0 and b["visitTime"] < -1500,
                         360, wait_for_paint=.28)
        tap(spot + "-receipt-dispatch", (643, 112), .22, .9, ready=dispatch)
        # Sample paper above the label in the primary goal (centred for
        # one outlet) and the village link. Both must be on this sheet.
        if not (scene.colour(460 if station else 610, 313, YELLOW) and
                scene.colour(587, 61, (255, 227, 179))):
            raise RuntimeError(spot + " ticket did not open the outlet sheet")
        record(spot + "-checked", lambda b: b["day"] == receipt["day"] and b["sales"] == receipt["sales"])
        close_outlet(spot + "-receipt")

    tap("start-auto", (738, 344), .29, .52, ready=lambda: scene.colour(678, 34, MINT))
    record("first-sale", lambda b: b["sales"] > 0 and b["automatic"], 48)

    for name, pin, cost in LADDER:
        if not pin:
            continue
        where, owns = PLANS[name]
        # Open the comparison even when supply pressure changes the suggestion.
        record(name + "-ready", lambda b: b["cash"] >= cost + 7 and
               (pin not in (4, 5, 6) or not b["expanded"]) and (pin > 3 or b["step"] == 0), 950)
        for attempt in range(8):
            stem = name if not attempt else name + "-" + str(attempt)
            tap(stem + "-advice", CALENDAR, settle=.65, ready=advice)
            tap(stem + "-choose", (426, 259), settle=.78, ready=choices)
            tap(stem + "-quote", where, settle=.82, ready=quote)
            before = record(stem + "-before", lambda b: b["investment"] == pin)
            if (before["cash"] >= cost + 7 and (pin > 3 or before["step"] == 0)
                    and (pin not in (4, 5, 6) or not before["expanded"])):
                break
            tap(stem + "-defer", (571, 81))
            tap(stem + "-leave", SHEET_EXIT)
            scene.book_after(home, lambda b: b["cash"] >= cost + 7 and
                             (pin > 3 or b["step"] == 0) and
                             (pin not in (4, 5, 6) or not b["expanded"]), stem + "-reserve", 180)
        else:
            raise RuntimeError("No safe opportunity to buy " + name)
        # The tap records down/up separately. Take the comparison still after
        # the 0.28 s till animation and the camera move on a newly expanded
        # floor. A 12 fps recording can miss the intermediate frame entirely.
        tap(name + "-pay", (514, 312), .28, .90, ready=lambda: not quote())
        bought = record(name + "-bought", owns)
        verify_purchase(before, bought, cost)
        time.sleep(2.0)
        scene.save(name + "-floor")
        if name in ("station", "park"):
            set_contract(name)
        elif name == "cookie":
            record("clerk", lambda b: b["clerkSales"] > 0, 135)
        elif name == "side":
            record("both-ovens", lambda b: b["step"] == 3 and b["dining"]["batch"]["count"] > 0, 210)

    for name, pin, cost in LADDER:
        if pin:
            continue
        style, x = (2, 563) if name == "tea" else (1, 289)
        record(name + "-ready", lambda b: b["cash"] >= cost + 28, 1500)
        tap(name + "-open", CALENDAR, ready=advice)
        tap(name + "-windows", (562, 324), .28,
            ready=lambda: scene.colour(248, 168, card) and scene.colour(632, 311, YELLOW))
        tap(name + "-preview", (x, 194), .28, 2,
            ready=lambda: scene.colour(180, 120, card) and scene.colour(642, 123, YELLOW))
        before = record(name + "-before")
        tap(name + "-pay", (562, 121), .28, .90, ready=lambda: not scene.colour(180, 120, card))
        after = record(name + "-bought", lambda b: b["dining"]["style"] == style)
        verify_purchase(before, after, cost)
        time.sleep(2.0)
        scene.save(name + "-floor")
        if cost:
            kind = "teas" if style == 2 else "bouquets"
            record(name + "-tip", lambda b: b["report"][kind] > 0, 390)
    record("finished")
    verify_ladder(samples)
