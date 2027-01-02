"""Walk a clean Linux build using X11 pointer events, outside Unity.

Optional QA tool. It never opens a real desktop or microphone. All modes
create an isolated home, a private Xvfb screen and a null PulseAudio sink.
Use the 852x393 layout so a change to the shop's controls is visible here.
"""
import argparse
import csv
import json
import os
from pathlib import Path
from statistics import median
import subprocess
import sys
from tempfile import TemporaryDirectory
import time

import numpy as np
from PIL import Image
from Xlib import X, display
from Xlib.error import BadMatch, BadWindow
from shop_trace import (
    read_both, verify_break, verify_carry, verify_counter, verify_discount, verify_display, verify_invitation,
    verify_first_table, verify_kitchen, verify_margin, verify_market, verify_mill, verify_opening, verify_payment,
    verify_receipt_choice, verify_recovery, verify_register, verify_signs, verify_staffing, verify_stock_review,
    verify_supply, verify_ticket, verify_tray, verify_waiting, verify_substitute,
)
import village_audio

SIZE = (852, 393)
YELLOW = (255, 201, 60)
MINT = (111, 191, 154)
COCOA = (122, 92, 72)
CALENDAR = (256, 49)
# Centres on the full 852 × 393 player, with no simulated cutout.
POLICY = (695, 49)
DAY_BOOK = (764, 112)
RECIPE_KEY = (386, 343)
FIRST_COST = (248, 211)
KITCHEN_ACTION = (741, 345)
ARRANGE = (764, 281)
SHEET_EXIT = (667, 71)
HEADER_LINK = (587, 71)
REACTION = HEADER_LINK
EDIT_WITH_REACTION = (492, 69)
RECIPE_BOOK = (426, 233)
CHEESE = (244, 158)
CROISSANT = (426, 158)
GOAL = (244, 322)
PROMOTE = (426, 322)
PREVIEW_Y = 163
TRY_DEMAND = (463, 72)
RAISE_PRICE = (667, PREVIEW_Y)
CANCEL_VALUE = (290, 321)
APPLY_VALUE = (562, 321)
MISSION = (90, 115)
TODAY = (491, 87)
# The shop starts with six display slots. A price uses ten notches,
# with 100% at index 3. Both rails run between the same two knobs.
QUANTITIES = tuple(round(234 + index * 384 / 6) for index in range(7))
PRICES = tuple(round(234 + index * 384 / 9) for index in range(10))
NEUTRAL = (9, 9)


def wait_for(condition, label, timeout=5):
    end = time.monotonic() + timeout
    while not condition():
        if time.monotonic() >= end:
            raise RuntimeError("Timed out waiting for " + label)
        time.sleep(.04)


class Shop:
    def __init__(self, out):
        self.out = out
        self.connection = display.Display()
        self.screen = self.connection.screen()
        self.root = self.screen.root
        self.start = time.monotonic()
        self.wall = time.time()
        self.events = []
        if (self.screen.width_in_pixels, self.screen.height_in_pixels) != SIZE:
            raise RuntimeError("Unexpected virtual display size")

    def pixels(self, x=0, y=0, w=SIZE[0], h=SIZE[1]):
        # A 24-bit Xvfb ZPixmap stores 8-bit B, G, R and a pad byte.
        shot = self.root.get_image(x, y, w, h, X.ZPixmap, 0xffffffff)
        return np.frombuffer(shot.data, dtype=np.uint8).reshape(h, w, 4)[:, :, 2::-1]

    def colour(self, x, y, rgb, minimum=.5):
        sample = self.pixels(x - 8, y - 8, 16, 16).astype(np.int16)
        return np.mean((np.abs(sample - rgb) < 16).all(axis=2)) >= minimum

    def shop_visible(self):
        # Calendar colour depends on the unpaid tray and the guest. The settings
        # and recipe keys stay on the shop floor when the size or price changes.
        cream = (255, 241, 214)
        return self.colour(750, 40, cream, .6) and self.colour(367, 352, cream, .6)

    def opening_visible(self):
        return (self.shop_visible() and self.colour(205, 45, (255, 241, 214), .7)
                and self.colour(714, 332, YELLOW))

    def focus(self, binary):
        self.focus_when(binary, self.opening_visible, "new-shop")

    def focus_when(self, binary, state, label="start", *, timeout=45):
        self.move(NEUTRAL)
        # Xvfb has no window manager. Focus the mapped player before
        # waiting for the storefront, or Unity can suspend on the opening
        # illustration. Never click through the cover to acquire focus.
        # Unity can replace its startup window between X queries. Use one
        # snapshot, never pick arbitrarily between two mapped candidates, and
        # retry a disappearing XID instead of injecting a click into the shop.
        def focus_player():
            try:
                windows = [child for child in self.root.query_tree().children
                           if binary.name in (child.get_wm_class() or ())
                           and child.get_attributes().map_state == X.IsViewable]
                if len(windows) != 1:
                    return False
                candidate = windows[0]
                candidate.set_input_focus(X.RevertToParent, X.CurrentTime)
                return self.connection.get_input_focus().focus == candidate
            except (BadWindow, BadMatch):
                return False

        wait_for(focus_player, "exactly one focused player window", 45)
        wait_for(state, label, timeout)
        self.mark("ready")
        time.sleep(1.4)
        self.save(label)

    def mark(self, name):
        self.events.append((time.monotonic() - self.start, name))

    def save(self, name):
        self.mark(name)
        Image.fromarray(self.pixels()).save(self.out / (name + ".png"))

    def move(self, point):
        x, y = point
        self.connection.xtest_fake_input(X.MotionNotify, x=x, y=y)
        self.connection.flush()

    def press(self, down):
        self.connection.xtest_fake_input(X.ButtonPress if down else X.ButtonRelease, 1)
        self.connection.flush()

    def tap(self, name, point, hold=.22, settle=.92, *, ready=None):
        self.move(point)
        time.sleep(.16)
        self.mark(name + "-down")
        self.press(True)
        time.sleep(hold)
        self.mark(name + "-up")
        self.press(False)
        # Some software renderers read the release after the next mouse move.
        # Keep the pointer on the key until the new sheet has painted. Never
        # retry a tap that may already have spent money or picked a new goal.
        released = time.monotonic()
        if ready is not None:
            wait_for(ready, name + " to appear", timeout=12)
        else:
            time.sleep(min(settle, .2))
        self.move(NEUTRAL)
        time.sleep(max(0, settle - (time.monotonic() - released)))
        self.save(name)

    def drag(self, name, destination, colour):
        origin = (279, 283)
        self.move(origin)
        time.sleep(.2)
        self.mark(name + "-down")
        self.press(True)
        time.sleep(.22)
        for fraction in np.linspace(0, 1, 31):
            self.move(tuple(round(x + (y-x)*fraction) for x, y in zip(origin, destination)))
            time.sleep(.026)
        wait_for(lambda: self.colour(*destination, colour, .32), name + " drop marker")
        time.sleep(.48)
        self.save(name + "-preview")
        self.mark(name + "-up")
        self.press(False)
        time.sleep(.74)
        self.move(NEUTRAL)
        self.save(name)

    def progress(self):
        bar = self.pixels(65, 130, 51, 12).astype(np.int16)
        return int((np.abs(bar - YELLOW) < 19).all(axis=2).sum())

    def seats(self):
        return self.pixels(247, 268, 251, 35).astype(np.int16)

    def advice_visible(self):
        return self.colour(306, 262, (255, 241, 214)) and self.colour(441, 182, (255, 249, 239))

    def projects_visible(self):
        return self.colour(598, 76, (255, 249, 239)) and self.colour(201, 179, (255, 241, 214))

    def quote_visible(self):
        return self.colour(572, 167, (255, 249, 239)) and not self.colour(306, 262, (255, 241, 214))

    def book_visible(self):
        # Lower locked recipe and centre of the second row. Check both so
        # the policy sheet and the recipe editor cannot pass for the book.
        cream = (255, 241, 214)
        return self.colour(380, 351, cream, .85) and self.colour(475, 242, cream, .8)

    def recipe_visible(self):
        return self.colour(585, 310, YELLOW) and not self.book_visible()

    def open_recipe(self, policy, bread):
        # Never retry a choice if a frame takes longer to draw. In particular
        # the old shelf coordinates would open today's ledger on the policy page.
        self.tap(policy, POLICY, .22, ready=lambda: self.colour(175, 220, YELLOW))
        self.tap("book", RECIPE_BOOK, .22, ready=self.book_visible)
        self.tap(bread, CROISSANT, .22, ready=self.recipe_visible)

    def signs(self, home):
        # Let the first guest order cheese. Put croissants up, then compare
        # both ways to retire the recommendation without changing that order.
        samples = []

        def record(label, featured, active=0, previous=0):
            def matches(b):
                d = b["dining"]
                return (b["featured"], d["special"], d["previousFeature"]) == (featured, active, previous)
            b = self.book_after(home, matches, label)
            keys = ("day", "completed", "sales", "materials", "purchases", "cash", "automatic", "stock",
                    "sold", "targets", "tags", "price", "visitTime", "step", "bowl", "portions", "pinned",
                    "missionGold", "visitGold", "missed", "opening", "featured", "ticket")
            d = b["dining"]
            samples.append({"event": label, "menu": d["menu"], "special": d["special"],
                            "previous": d["previousFeature"], "tips": b["report"]["tips"],
                            **{k: b[k] for k in keys}})
            (self.out / "signs.json").write_text(json.dumps(samples, indent=2) + "\n")
            print(label, b["cash"], b["sales"], b["ticket"], b["pinned"], flush=True)
            self.save(label)

        time.sleep(2.2)
        self.open_recipe("policy", "croissant")
        self.tap("headliner", PROMOTE)
        record("original", 2)
        self.tap("back-roll", SHEET_EXIT, .24, ready=self.book_visible)
        self.tap("cheese", CHEESE, .24, ready=self.recipe_visible)
        self.tap("recommend", PROMOTE)
        record("signed", 1, 1, 2)
        self.tap("compare", PROMOTE, .2, 2.7)
        record("both-exits", 1, 1, 2)
        self.tap("dismiss", SHEET_EXIT)
        record("unchanged", 1, 1, 2)
        self.tap("compare-again", PROMOTE, .2, 1.9)
        self.tap("restore", (290, 315), .2, 2.7)
        record("restored-roll", 2)
        self.tap("back-again", SHEET_EXIT, .24, ready=self.book_visible)
        self.tap("cheese-again", CHEESE, .24, ready=self.recipe_visible)
        self.tap("put-up", PROMOTE)
        self.tap("alternatives", PROMOTE, .2, 2.3)
        record("second-look", 1, 1, 2)
        self.tap("clear", (562, 315), .2, 2.8)
        record("just-cheese", 1)
        self.tap("leave-cheese", SHEET_EXIT)
        self.tap("leave-book", SHEET_EXIT)
        self.tap("turn-on", (740, 344), .19, .6)
        self.book_after(home, lambda b: b["completed"] == 1 and b["sales"] == 10, "first sale", 28)
        record("first-ticket", 1)
        verify_signs(samples)
        time.sleep(2.5)

    def ticket(self, home):
        # No seeded profile, gift or forced guest. Our first three cheeses
        # cost 15. The first customer will pay 10 against a tag of 13.
        samples = []

        def record(label, predicate, timeout=14):
            b = self.book_after(home, predicate, label, timeout)
            keys = ("day", "completed", "sales", "materials", "purchases", "cash", "automatic", "stock",
                    "sold", "made", "targets", "tags", "price", "visitTime", "report", "step", "batch",
                    "missionGold", "visitGold", "missed", "substituted", "opening", "change", "investment")
            samples.append({"event": label, "menu": b["dining"]["menu"], "tables": b["dining"]["moreTables"],
                            **{k: b[k] for k in keys}})
            (self.out / "ticket.json").write_text(json.dumps(samples, indent=2) + "\n")
            print(label, b["cash"], b["sales"], b["materials"], b["purchases"], b["stock"][1:3], flush=True)
            self.save(label)
            return b

        self.high_tag()
        ready = lambda b: b["completed"] == 0 and b["stock"][1] == 3 and b["visitTime"] >= 3000
        record("bread-ready", ready, 35)
        self.tap("calendar", CALENDAR)
        self.tap("inspect", (510, 307), .19, 1.85)
        record("one-order", ready)
        self.tap("dismiss", (535, 73))
        record("same-budget", ready)
        self.tap("review", (510, 307), .19, 1.55)
        record("same-quote", ready)
        self.tap("sell", (343, 310), .2, .33)
        record("only-sale", lambda b: b["completed"] == 1 and b["sales"] == 10)
        time.sleep(1.8)
        record("next-order", lambda b: b["completed"] == 2 and b["sales"] == 28, 40)
        self.tap("return", CALENDAR)
        self.tap("recalculate", (511, 307), .19, 1.9)
        record("real-cost", lambda b: b["completed"] == 2 and not b["purchases"])
        self.tap("buy-tables", (498, 310), .21, .46)
        record("four-seats", lambda b: b["dining"]["moreTables"])
        verify_ticket(samples)
        time.sleep(2.4)

    def payment(self, home):
        # The next-project and investment buttons overlap on this phone.
        # Use a new profile, no CLI scenario flags, no save writes.
        rows = []
        point = (489, 308)

        def observe(event, check):
            book = self.book_after(home, check, event)
            fields = ("day", "opening", "cash", "sales", "materials", "purchases", "automatic",
                      "completed", "missionGold", "visitGold", "staff", "stock", "equipment", "branches")
            rows.append({"event": event, "moreTables": book["dining"]["moreTables"],
                         **{k: book[k] for k in fields}})
            self.save(event)
            (self.out / "payment.json").write_text(json.dumps(rows, indent=2) + "\n")

        def quoted():
            return self.colour(302, 93, (255, 249, 239)) and self.colour(531, 315, YELLOW)

        def protected():
            # A dropped input also leaves the price sheet up. Check both
            # margins and the lettering of the content-sized repeat hint.
            if not quoted():
                return False
            hint = self.pixels(357, 72, 136, 15).astype(np.int16)
            cocoa = (np.abs(hint - (110, 98, 89)) < 15).all(axis=2)
            return (cocoa[:, :7].mean() > .8 and cocoa[:, -7:].mean() > .8
                    and (hint[:, 12:-17, 0] > 200).mean() > .08)

        def paid():
            return self.colour(715, 340, YELLOW) and not quoted()

        observe("wallet", lambda b: b["cash"] == 40)
        self.tap("calendar", CALENDAR)
        for name, gap, duration in (("quick", .184, .2), ("held", .119, .55)):
            self.move(point)
            time.sleep(.24)
            for action, hold in (("quote", .118), ("repeat", duration)):
                self.press(True)
                self.mark(name + "-" + action + "-down")
                time.sleep(hold)
                self.press(False)
                self.mark(name + "-" + action + "-up")
                if action == "quote":
                    time.sleep(gap)
            time.sleep(.32)
            self.move(NEUTRAL)
            wait_for(protected, name + " confirmation still visible with repeat hint")
            time.sleep(.34)
            observe(name + "-protected", lambda b: True)
            times = {event: t for t, event in self.events}
            elapsed = times[name + "-repeat-down"] - times[name + "-quote-up"]
            print(name, "gap", round(1000 * elapsed, 2), "ms")
            if not 0 < elapsed < .32:
                raise RuntimeError("Repeat was not a double tap")
            if name == "quick":
                self.tap("reconsider", (347, 312))
        time.sleep(1.85)
        wait_for(lambda: quoted() and not protected(), "price readable after the repeat")
        observe("read-price", lambda b: True)
        self.tap("explicit", point, .19, .58)
        wait_for(paid, "confirmed table")
        observe("one-table", lambda b: b["dining"]["moreTables"])
        time.sleep(2.05)
        observe("still-one", lambda b: True)
        verify_payment(rows)
        time.sleep(.74)

    def opening(self, home):
        # Read the cost before committing to anything. A long press never
        # opens the overview, buys a table or starts automatic production.
        records = []

        def record(event, condition):
            b = self.book_after(home, condition, event)
            keys = ("day", "opening", "cash", "automatic", "sales", "purchases", "materials", "completed",
                    "missionGold", "visitGold", "stock", "made", "sold", "visitTime", "step", "ticket")
            records.append({"event": event, "tables": b["dining"]["moreTables"],
                            **{k: b[k] for k in keys}})
            (self.out / "opening.json").write_text(json.dumps(records, indent=2) + "\n")

        record("new-shop", lambda b: b["opening"] == b["cash"] == 40 and not b["automatic"])
        self.move(CALENDAR)
        time.sleep(.16)
        self.mark("project-down")
        self.press(True)
        try:
            wait_for(lambda: self.colour(205, 45, (255, 227, 179), .6), "pressed investment")
            time.sleep(.78)
            self.save("project-hold")
            record("project-hold", lambda b: b["cash"] == 40 and b["purchases"] == 0)
        finally:
            self.mark("project-up")
            self.press(False)
        time.sleep(.35)
        self.move(NEUTRAL)
        wait_for(self.opening_visible, "back on the shop floor")
        self.save("project-release")
        record("project-release", lambda b: b["cash"] == 40 and not b["automatic"])
        self.tap("pet", (405, 192), .98, .28)
        self.tap("auto", (742, 345), .21, .5)
        wait_for(lambda: self.colour(678, 34, MINT), "auto on")
        record("first-batch", lambda b: b["automatic"] and b["materials"] == 15)
        wait_for(lambda: self.progress() >= 28, "first sale", 28)
        self.save("first-sale")
        record("first-sale", lambda b: b["completed"] == 1)
        # One sale can light the button temporarily. Wait for the second sale
        # and give the worker enough time to pay for the next piece.
        wait_for(lambda: self.progress() >= 68 and self.colour(225, 45, MINT), "second sale", 28)
        self.save("two-sales")
        record("two-sales", lambda b: b["completed"] == 2)
        time.sleep(2.9)
        # The incoming guest can make "Serve" yellow while leaving the
        # same table action in cream. Identify the sheet, not its suggestion.
        self.tap("overview", CALENDAR, ready=self.advice_visible)
        time.sleep(1.25)

        def purchase_visible():
            return (self.quote_visible() and self.colour(455, 319, YELLOW)
                    and self.colour(570, 315, YELLOW))

        self.tap("quote", (527, 301), ready=purchase_visible)
        time.sleep(1.25)
        record("quote", lambda b: b["completed"] == 2 and not b["purchases"])
        self.tap("buy", (493, 301), .21, .28,
                 ready=lambda: self.colour(678, 34, MINT) and not self.colour(225, 45, MINT))
        time.sleep(.73)
        self.save("expanded")
        record("expanded", lambda b: b["purchases"] == 30 and b["dining"]["moreTables"]
               and b["dining"]["layout"] == 0)
        if records[-1]["completed"] == 2:
            self.tap("deliver", (564, 214), .15, .22)
        wait_for(lambda: self.progress() >= 102, "third sale")
        record("served", lambda b: b["completed"] == 3)
        verify_opening(records)
        self.save("served")
        time.sleep(1.4)
        self.tap("arrange", ARRANGE)
        wait_for(lambda: self.colour(748, 265, MINT), "layout mode")
        seats = self.seats()
        self.drag("invalid", (394, 209), COCOA)
        before = self.seats()
        if np.abs(before - seats).mean() > 7:
            raise RuntimeError("Kitchen drop changed the tables")
        self.book_after(home, lambda b: b["dining"]["layout"] == 0, "original layout after invalid drop")
        # Aim at the centre of the table, not its permanent check mark.
        self.drag("swap", (471, 295), MINT)
        # Bay 0 and 3 exchange places. Permutation [3,1,2,0] encodes as 19.
        self.book_after(home, lambda b: b["dining"]["layout"] == 19, "saved window-table exchange")
        after = self.seats()
        if np.abs(before - after).mean() < 3:
            raise RuntimeError("Window tables did not swap")
        time.sleep(.5)
        self.tap("done", ARRANGE)
        wait_for(lambda: not self.colour(748, 265, MINT), "leave layout")
        # The next guest has a smaller budget. Negotiate this sale only.
        time.sleep(.45)
        self.save("offer")
        self.tap("negotiate", (729, 349))
        wait_for(lambda: self.progress() >= 145, "fourth sale")
        time.sleep(1.6)
        self.save("continue")

    def book_after(self, home, predicate, label, timeout=12):
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            save = read_both(home)
            if save and predicate(save["book"]):
                return save["book"]
            time.sleep(.12)
        raise RuntimeError("Save did not show " + label)

    def check_sample(self, book, choice, expected):
        sample = book["change"]
        fields = ("guests", "orders", "bought", "cheaper", "receipts", "tooDear", "empty")
        observed = tuple(sample[k] for k in fields)
        if observed != expected:
            raise RuntimeError(f"Unexpected {choice} counter {observed}")
        print(choice, "sample", *observed, "sales", book["sales"], "cash", book["cash"])

    def check_reversal(self, home, previous, original):
        book = self.book_after(home, lambda b: b["change"]["after"] == original and
                               b["change"]["before"] == previous["change"]["after"] and
                               b["change"]["guests"] == 0, "policy restored")
        for key in ("cash", "sales", "stock", "sold", "materials", "targets", "day", "completed"):
            if book[key] != previous[key]:
                raise RuntimeError("Undo changed " + key)
        if original == 100 and (book["tags"][1] != 0 or book["price"][1] != 0):
            raise RuntimeError("Unexpected cheese price after undo")
        if original == 0 and book["dining"]["menu"] != 0:
            raise RuntimeError("Unexpected board after undo")

    def compare(self, home, previous, name):
        # The sheet pauses trade. Confirm we opened a different body, then
        # check the production save before touching either policy button.
        before = self.pixels(232, 124, 388, 118).astype(np.int16)
        self.tap(name, HEADER_LINK, .2, 3.1)
        if np.mean(np.abs(before - self.pixels(232, 124, 388, 118))) < 3:
            raise RuntimeError("Still reading the original report")
        live = self.book_after(home, lambda b: True, "same book while reading")
        for key in ("cash", "sales", "stock", "sold", "materials", "targets", "change",
                    "tags", "price", "day", "completed"):
            if live[key] != previous[key]:
                raise RuntimeError("Quote changed " + key)
        if live["dining"]["menu"] != previous["dining"]["menu"]:
            raise RuntimeError("Quote changed menu")

    def replenishment(self, home, fill):
        # Same opening, menu and prices. Both players cancel the first
        # preview. Only the second tries again and saves the new target.
        samples = []

        def record(label, predicate, timeout=12):
            b = self.book_after(home, predicate, label, timeout)
            keys = ("day", "opening", "cash", "sales", "materials", "purchases", "completed", "automatic",
                    "sold", "stock", "made", "targets", "price", "tags", "change", "report", "missionGold", "step")
            samples.append({"event": label, "menu": b["dining"]["menu"], **{k: b[k] for k in keys}})
            (self.out / "supply.json").write_text(json.dumps(samples, indent=2) + "\n")
            print(label, b["day"], b["completed"], b["cash"], b["sales"], b["stock"][1:3],
                  b["dining"]["menu"], b["report"]["empty"], flush=True)
            return b

        # Let the guest reach the counter first. Both runs see the same ticket.
        time.sleep(1.75)
        self.open_recipe("automatic", "croissant")
        self.tap("target", GOAL, .31)
        self.slide("preview-zero", QUANTITIES[2], QUANTITIES[0])
        self.tap("choose-target", APPLY_VALUE, .31, ready=self.recipe_visible)
        self.tap("set-eighty", (244, 259), .31)
        record("terms", lambda b: b["targets"][1:3] == [3, 0] and b["price"][2] == -1)
        self.tap("leave-roll", SHEET_EXIT, .31, ready=self.book_visible)
        self.tap("leave-book", SHEET_EXIT, .31, ready=self.shop_visible)
        self.tap("advice", CALENDAR, .31, ready=self.advice_visible)
        self.tap("menu", EDIT_WITH_REACTION, .31)
        self.tap("single", (360, 197), .31)
        self.tap("one-board", (587, 112), .31)
        record("board", lambda b: b["dining"]["menu"] == 2)
        self.tap("leave-menu", SHEET_EXIT, .31)
        self.tap("start-auto", (741, 343), .30, ready=lambda: self.colour(678, 34, MINT))
        record("first-batch", lambda b: b["automatic"] and b["materials"] > 0)
        for guests in range(1, 6):
            record(f"first-{guests}", lambda b: b["day"] == 1 and b["completed"] == guests, 55)
            self.save(f"first-{guests}")
        # Pause on the fixed policy key before the last guest walks out.
        # The live calendar is also a hold-to-read investment shortcut.
        # While automatic service is on, the highlighted choice is Menu
        # and stock. The left key only starts service in a manual shop.
        self.tap("end-day", POLICY, .22, ready=lambda: self.colour(485, 220, YELLOW))
        self.tap("overview", (587, 86), .22, ready=self.advice_visible)
        self.tap("report", REACTION)
        latest = record("closing", lambda b: b["day"] == 1 and b["completed"] == 5
                        and b["change"]["guests"] == 4)
        time.sleep(1.7)
        self.compare(home, latest, "two-menus")
        record("forecast", lambda b: b["completed"] == 5 and b["day"] == 1)
        time.sleep(1.3)
        self.tap("try-fill", (426, 249), .28, 1.55,
                 ready=lambda: self.colour(QUANTITIES[1], PREVIEW_Y, YELLOW))
        check_body = self.pixels(250, 130, 351, 52).astype(np.int16)
        self.tap("twice", RAISE_PRICE, .28, 2, ready=lambda: self.colour(QUANTITIES[2], PREVIEW_Y, YELLOW))
        if np.mean(np.abs(check_body - self.pixels(250, 130, 351, 52))) < 1:
            raise RuntimeError("The replenishment slider did not move")
        record("trial", lambda b: b["targets"][2] == 0)
        self.tap("cancel-trial", (290, 313), .28, 1.4)
        record("cancelled", lambda b: b["targets"][2] == 0)
        if fill:
            self.tap("try-again", (426, 249), .28, ready=lambda: self.colour(QUANTITIES[1], PREVIEW_Y, YELLOW))
            self.tap("set-two", RAISE_PRICE, .28, ready=lambda: self.colour(QUANTITIES[2], PREVIEW_Y, YELLOW))
            self.tap("goal-only", (562, 313), .28, 2.4)
            latest = record("applied", lambda b: b["targets"][2] == 2)
        self.tap("restore-menu", (562, 305))
        self.check_reversal(home, latest, 0)
        record("restored", lambda b: b["dining"]["menu"] == 0)
        self.tap("reopen", SHEET_EXIT)
        record("second", lambda b: b["day"] == 2)
        self.save("morning")
        for guests in range(1, 9):
            if guests in (3, 5, 7):
                # A quick checkout can fall between two autosaves. The order
                # itself lasts at least three seconds from arrival to sale.
                time.sleep(4.12)
                record(f"roll-{guests}", lambda b: b["day"] == 2 and b["completed"] == guests - 1, 1)
                self.save(f"roll-{guests}")
            record(f"next-{guests}", lambda b: b["day"] == 2 and b["completed"] == guests, 55)
            self.save(f"next-{guests}")
        # The first four responses are only a sample. Open the actual
        # ledger from the shop floor while day two still has eight guests.
        self.tap("day-ledger", DAY_BOOK, .22, 1.2)
        record("closing-two", lambda b: b["day"] == 2 and b["completed"] == 8)
        time.sleep(1.5)
        record("total", lambda b: b["day"] == 2 and b["completed"] == 8)
        time.sleep(2)
        verify_supply(samples, fill)
        return samples[-1]

    def review_stock(self, home, change):
        # A fresh run all the way to day three. Compare two otherwise
        # identical shops after cancelling a trial in the real target sheet.
        till = self.replenishment(home, False)
        samples = []

        def record(label, predicate, timeout=14):
            book = self.book_after(home, predicate, label, timeout)
            keys = ("day", "completed", "opening", "cash", "sales", "materials", "purchases", "automatic",
                    "sold", "made", "stock", "price", "tags", "targets", "report", "previous", "missionGold",
                    "yesterdaySales", "yesterdayMaterials", "yesterdayWages", "yesterdayPurchases",
                    "yesterdayAdjustment", "batch", "count", "change")
            row = {"event": label, "menu": book["dining"]["menu"], **{k: book[k] for k in keys}}
            samples.append(row)
            (self.out / "review.json").write_text(json.dumps(samples, indent=2) + "\n")
            self.save(label)
            print(label, book["day"], book["completed"], book["cash"], book["targets"][2],
                  book["yesterdaySales"], book["previous"]["empty"], flush=True)
            return row

        self.tap("from-ledger", SHEET_EXIT, .23, .64)
        record("day-three", lambda b: b["day"] == 3)
        self.tap("open-policy", POLICY)
        self.tap("open-review", (426, 165))
        record("both-causes", lambda b: b["day"] == 3 and not b["completed"])
        self.tap("second-profit", HEADER_LINK, settle=1.5)
        self.tap("back-to-orders", (426, 320))
        self.tap("direct-goal", (562, 320))
        self.slide("two-trial", QUANTITIES[0], QUANTITIES[2])
        self.tap("no-change", CANCEL_VALUE)
        record("no-cost", lambda b: b["day"] == 3 and b["targets"][2] == 0)
        self.tap("retry", (562, 320))
        self.slide("second-trial", QUANTITIES[0], QUANTITIES[2])
        if change:
            self.tap("change-target", APPLY_VALUE, .25, ready=self.recipe_visible)
            self.tap("back-to-review", SHEET_EXIT)
        else:
            self.tap("keep-zero", CANCEL_VALUE)
        record("chosen", lambda b: b["day"] == 3 and b["targets"][2] == (2 if change else 0))
        self.tap("to-policy", SHEET_EXIT)
        self.tap("back-to-bakery", (667, 97), ready=lambda: self.colour(678, 34, MINT))
        record("after-first", lambda b: b["day"] == 3 and b["completed"] >= 1, 55)
        record("day-four", lambda b: b["day"] == 4, 224)
        self.tap("show-result", POLICY)
        self.tap("third-receipt", (426, 165))
        record("recorded", lambda b: b["day"] == 4 and b["completed"] == 0)
        self.tap("third-profit", HEADER_LINK, settle=1.8)
        self.tap("close-detail", SHEET_EXIT)
        self.tap("third-profit-again", HEADER_LINK, settle=1.6)
        verify_stock_review(samples, change, till)

    def case_record(self, home, mode, samples, event, condition, timeout=14):
        book = self.book_after(home, condition, event, timeout)
        fields = ("day", "completed", "cash", "sales", "materials", "automatic", "stock",
                  "made", "sold", "step", "batch", "count", "targets", "portions", "bowl",
                  "missionGold", "equipment", "purchases", "report", "tags", "price", "substituted")
        samples.append({"event": event, "menu": book["dining"]["menu"], **{k: book[k] for k in fields}})
        path = self.out / (mode + ".json")
        path.write_text(json.dumps(samples, indent=2) + "\n")
        print(event, book["cash"], book["step"], book["sales"], book["targets"][1:3], flush=True)
        self.save(event)
        return book

    def open_portions(self, name, settle=.92):
        # A tap opens the book. Hold the same key past the quantity shortcut.
        self.tap(name, RECIPE_KEY, .78, settle)

    def mill(self, home):
        # Serve one loaf by hand. After paying for a larger shelf with
        # every last coin, explicitly ask for the sample on the HUD.
        samples = []

        def record(event, condition, timeout=14):
            return self.case_record(home, "mill", samples, event, condition, timeout)

        action = (743, 328)
        self.tap("recipes", (432, 318))
        self.tap("cheese", (295, 152))
        record("small", lambda b: b["bowl"]["milk"] == 1 and b["pinned"] == 1)
        self.open_portions("portions")
        self.tap("one", FIRST_COST)
        record("single", lambda b: b["portions"] == 1)
        self.tap("make", action)
        record("ready-dough", lambda b: b["step"] == 2 and b["materials"] == 5)
        self.tap("load", action)
        record("baked", lambda b: b["step"] == 4)
        self.tap("take", action)
        record("carrying", lambda b: b["step"] == 5)
        self.tap("shelf", action)
        record("first", lambda b: b["sales"] == 10 and b["cash"] == 45)
        self.tap("ledger", DAY_BOOK)
        self.tap("equipment", (515, 318))
        self.tap("warning", (295, 303), .2, 1.9)
        self.tap("buy-case", (493, 293))
        record("no-funds", lambda b: b["purchases"] == 45 and b["cash"] == 0)
        self.tap("exit", SHEET_EXIT, .18, 1.75)
        self.tap("request", action)
        record("gift", lambda b: b["step"] in (1, 2) and b["materials"] == 5, 24)
        record("supported", lambda b: b["step"] == 2)
        self.tap("automation", POLICY)
        self.tap("enable", (244, 233))
        record("on", lambda b: b["automatic"])
        self.tap("close", (667, 97), .31, ready=lambda: self.colour(678, 34, MINT))
        record("restock", lambda b: b["stock"][1] == 1, 24)
        self.tap("second-ticket", (616, 112), .18, 1.9)
        self.tap("offer", (642, 143), .19, .28)
        record("back-in-business", lambda b: b["completed"] == 2 and b["sales"] == 20, 8)
        time.sleep(2)
        self.save("more")
        verify_mill(samples)

    def shelf(self, home):
        # Compare on a clean shop, with no money for the expansion yet.
        samples = []

        def record(event, condition, timeout=14):
            return self.case_record(home, "shelf", samples, event, condition, timeout)

        self.open_recipe("policy", "roll")
        self.tap("target-roll", GOAL)
        self.slide("five", QUANTITIES[2], QUANTITIES[5])
        self.tap("five-rolls", APPLY_VALUE)
        record("rolls", lambda b: b["targets"][1:3] == [3, 5])
        self.tap("back-roll", SHEET_EXIT, .24, ready=self.book_visible)
        self.tap("cheese", CHEESE, .24, ready=self.recipe_visible)
        self.tap("target-cheese", GOAL)
        self.slide("four", QUANTITIES[3], QUANTITIES[4])
        self.tap("four-cheese", APPLY_VALUE)
        record("nine", lambda b: b["targets"][1:3] == [4, 5])
        self.tap("back-cheese", SHEET_EXIT)
        self.tap("back", SHEET_EXIT)
        self.tap("automation", POLICY)
        self.tap("enable", (244, 233))
        record("on", lambda b: b["automatic"])
        self.tap("close", (667, 97), .31, ready=lambda: self.colour(678, 34, MINT))
        self.tap("advice", CALENDAR, .30, ready=self.advice_visible)
        self.tap("investments", (426, 261), .30, ready=self.projects_visible)
        self.tap("estimate", (608, 165), .31, 1.6, ready=self.quote_visible)
        # The review protects two pending orders. Unlike the full 0..6
        # stock slider, its four stops are the quantities 2, 3, 4 and 5.
        def minimum():
            return self.colour(QUANTITIES[0], PREVIEW_Y, YELLOW)

        self.tap("review", (491, 81), .30, 1.75, ready=minimum)
        self.tap("more", RAISE_PRICE, .23, ready=lambda: self.colour(QUANTITIES[2], PREVIEW_Y, YELLOW))
        # The slider also has cream paper behind the quote probe. Wait
        # for its yellow apply key to disappear before tapping Review again.
        self.tap("cancel", CANCEL_VALUE, .32,
                 ready=lambda: self.quote_visible() and not self.colour(650, 322, YELLOW))
        record("kept", lambda b: b["targets"][1:3] == [4, 5])
        self.tap("again", (491, 81), .30, ready=minimum)
        self.tap("lower", APPLY_VALUE, .30, ready=self.advice_visible)
        record("six", lambda b: b["targets"][1:3] == [4, 2])
        self.tap("back-floor", SHEET_EXIT)
        record("sale", lambda b: b["sales"] >= 10, 34)
        record("second", lambda b: b["completed"] >= 2 and b["sales"] >= 20, 32)
        time.sleep(2)
        self.save("after-sales")
        verify_display(samples)

    def waiting(self, home):
        # A single real waiting guest. Stop both goals before turning auto
        # on, otherwise the cook may quite legitimately have a paid tray.
        samples = []

        def remember(label, cond, limit=14):
            b = self.book_after(home, cond, label, limit)
            fields = ("day", "completed", "cash", "sales", "materials", "automatic", "stock",
                      "made", "sold", "step", "batch", "count", "targets", "price", "tags",
                      "missionGold", "purchases", "report")
            samples.append({"event": label, "menu": b["dining"]["menu"], **{k: b[k] for k in fields}})
            (self.out / "waiting.json").write_text(json.dumps(samples, indent=2) + "\n")
            print(label, b["cash"], b["step"], b["sales"], b["targets"][1:3], flush=True)

        self.open_recipe("policy", "roll")
        self.tap("target-roll", GOAL)
        self.slide("down-roll", QUANTITIES[2], QUANTITIES[0])
        self.tap("zero-roll", APPLY_VALUE)
        self.tap("back-roll", SHEET_EXIT, .24, ready=self.book_visible)
        self.tap("cheese", CHEESE, .24, ready=self.recipe_visible)
        self.tap("target-cheese", GOAL)
        self.slide("down-cheese", QUANTITIES[3], QUANTITIES[0])
        self.tap("zero-cheese", APPLY_VALUE)
        remember("stopped", lambda b: b["targets"][1:3] == [0, 0])
        self.tap("back-cheese", SHEET_EXIT)
        self.tap("back", SHEET_EXIT)
        self.tap("automation", POLICY)
        self.tap("enable", (244, 233))
        remember("auto", lambda b: b["automatic"])
        self.tap("close", (667, 97))
        time.sleep(2.3)
        self.tap("request", (616, 112), .18, 1.9)
        self.tap("refill", (647, 79), .18, 1.7)
        self.tap("two", RAISE_PRICE, .18, 1.6)
        wait_for(lambda: self.colour(QUANTITIES[2], PREVIEW_Y, YELLOW), "preview two loaves")
        remember("preview", lambda b: b["automatic"])
        self.tap("cancel", CANCEL_VALUE, .2, 1.6)
        remember("cancelled", lambda b: True)
        self.tap("again", (647, 79), .2, 1.7)
        wait_for(lambda: self.colour(QUANTITIES[1], PREVIEW_Y, YELLOW), "cancel restored one loaf")
        self.tap("set-one", APPLY_VALUE, .2, .08)
        remember("one", lambda b: b["targets"][1] == 1)
        remember("charged", lambda b: b["materials"] == 5)
        self.save("making")
        remember("baking", lambda b: b["step"] == 3)
        self.save("oven")
        remember("sale", lambda b: b["completed"] == 1, 30)
        time.sleep(.46)
        self.save("paid")
        verify_waiting(samples)
        time.sleep(1.55)
        self.save("served")

    def counter(self, home):
        # Start a real, overpriced order. Let the kitchen keep moving. Read
        # the slip with a stationary finger, leave it with a drag, then make
        # one immediate sale. No save editing, time control or Unity events.
        rows = []

        def observe(label, ready, timeout=5):
            book = self.book_after(home, ready, label, timeout)
            fields = ("day", "completed", "automatic", "cash", "sales", "materials", "made", "stock",
                      "sold", "targets", "tags", "price", "purchases", "missionGold", "visitTime",
                      "report", "substituted", "change")
            rows.append(dict(event=label, menu=book["dining"]["menu"], **{k: book[k] for k in fields}))
            (self.out / "counter.json").write_text(json.dumps(rows, indent=2) + "\n")
            print(label, book["completed"], book["sales"], book["cash"], book["stock"][1], flush=True)
            if label == "next-payment":
                # StoreShop persists the ledger before the Unity frame is
                # presented. Capture after the wallet has finished counting.
                time.sleep(.72)
            self.save(label)

        self.high_tag()
        ready = lambda b: b["completed"] == 0 and b["stock"][1] == 3 and b["visitTime"] >= 3000
        observe("at-till", ready, 35)
        time.sleep(.82)
        point = (616, 112)
        for label, cancel in (("read", False), ("drag", True)):
            self.move(point)
            time.sleep(.19)
            self.mark(label + "-down")
            self.press(True)
            time.sleep(.85)
            observe(label + "-held", ready)
            if cancel:
                self.move(NEUTRAL)
                time.sleep(.38)
            self.mark(label + "-up")
            self.press(False)
            time.sleep(.6)
            self.move(NEUTRAL)
            observe(label + "-released", ready)

        self.tap("sell-at-limit", (740, 344), .16, .12)
        self.tap("second-contact", (740, 344), .11, .32)
        observe("price-kept", lambda b: b["completed"] == 1 and b["sales"] == 10)
        observe("next-payment", lambda b: b["completed"] == 2, 35)
        verify_counter(rows)
        time.sleep(.9)

    def discount(self, home, change_tag):
        # Same waiting guest and same 13-gold tag. Price previews must
        # not settle the order, alter the live queue, or change the loaf.
        samples = []
        mode = "reprice" if change_tag else "once"

        def record(event, condition, timeout=16):
            b = self.book_after(home, condition, event, timeout)
            fields = ("day", "completed", "cash", "sales", "materials", "automatic", "stock",
                      "made", "sold", "step", "batch", "count", "targets", "substituted",
                      "missionGold", "purchases", "report", "tags", "price", "change", "visitTime")
            samples.append({"event": event, "menu": b["dining"]["menu"], **{k: b[k] for k in fields}})
            (self.out / (mode + ".json")).write_text(json.dumps(samples, indent=2) + "\n")
            print(event, b["completed"], b["sales"], b["tags"][1], b["change"]["guests"], flush=True)
            self.save(event)
            return b

        self.high_tag()
        record("changed", lambda b: b["change"]["after"] == 130 and b["change"]["skipTicket"])
        ready = lambda b: b["completed"] == 0 and b["stock"][1] > 0 and b["visitTime"] >= 3000
        record("customer", ready, 35)
        time.sleep(1)
        self.tap("budget", (616, 112), .18, 1.9)
        self.tap("discount", (642, 145), .19, 2.4)
        record("quote", ready)
        self.tap("back", (602, 70))
        record("same-guest", ready)
        self.tap("compare-again", (642, 145), .19, 1.7)
        self.tap("decision", (554, 330) if change_tag else (316, 330), .20, .18)
        record("paid", lambda b: b["completed"] == 1 and b["sales"] == 10)
        record("roll", lambda b: b["completed"] == 2, 34)
        record("third", lambda b: b["completed"] == 3, 38)
        time.sleep(.8)
        self.tap("calendar", CALENDAR)
        self.tap("reaction", REACTION, .18, 2.2)
        record("actual", lambda b: b["completed"] == 3)
        time.sleep(1.2)
        self.save("end")
        verify_discount(samples, change_tag)

    def market(self, home):
        # No clock override. The real week determines the displayed loaf.
        # Keep the existing ticket, lower just that loaf's tag, try and cancel
        # the board, then take four payments before collecting the prize once.
        samples = []

        def record(event, condition, timeout=12):
            b = self.book_after(home, condition, event, timeout)
            fields = ("day", "completed", "cash", "sales", "materials", "automatic", "stock",
                      "made", "sold", "step", "batch", "count", "targets", "missionGold",
                      "purchases", "report", "tags", "price", "change", "visits", "visitGold")
            samples.append({"event": event, "menu": b["dining"]["menu"], **{k: b[k] for k in fields}})
            (self.out / "market.json").write_text(json.dumps(samples, indent=2) + "\n")
            print(event, b["day"], b["completed"], b["sales"], b["cash"], b["visits"]["festival"],
                  b["visitGold"], b["dining"]["menu"], b["price"][1:3], flush=True)
            self.save(event)
            return b

        self.tap("start-auto", (740, 344), .34, .7)
        wait_for(lambda: self.colour(678, 34, MINT), "auto on")
        self.book_after(home, lambda b: b["automatic"] and b["materials"] == 15, "ingredients")
        # The current board is marked even when both buttons are neutral.
        # Wait for that badge, not a permanent recommendation to switch.
        def comparing():
            return self.colour(409, 147, MINT, .16)

        def daily():
            return self.colour(632, 315, YELLOW) and not comparing()

        self.tap("goals", MISSION, .38)
        wait_for(lambda: self.colour(465, 292, YELLOW) and not self.colour(632, 315, YELLOW), "goals")
        self.tap("daily", TODAY, .28)
        wait_for(daily, "daily")
        self.tap("market-board", APPLY_VALUE)
        wait_for(comparing, "market board")
        entry = record("choices", lambda b: b["automatic"] and b["visits"]["date"] > 0)
        week = (entry["visits"]["date"] + 2) // 7 + 1
        bread = 2 if week % 2 else 1
        # Price cards keep a cream face. Check the mint selection badge
        # on the new card and its removal from the previous one.
        def picked(x):
            return self.colour(x, 249, MINT, .16)

        self.tap("market-recipe", HEADER_LINK, .31)
        wait_for(lambda: picked(497) and not picked(315), "regular price")
        self.tap("lower", (244, 259), .31)
        wait_for(lambda: picked(315) and not picked(497), "market price")
        self.tap("to-market", SHEET_EXIT)
        wait_for(comparing, "revised forecast")
        record("lowered", lambda b: b["price"][bread] == -1)
        self.tap("keep-menu", (290, 318))
        wait_for(daily, "cancelled board")
        record("unchanged", lambda b: b["dining"]["menu"] == 0)
        self.tap("compare-again", APPLY_VALUE)
        wait_for(comparing, "second comparison")
        self.tap("choose-week", (562, 318))
        selected = lambda b: b["dining"]["menu"] == 1 << bread
        record("accepted", selected)
        self.tap("second-tap", (562, 318))
        record("safe", selected)
        self.tap("keep-week", (290, 318))
        self.tap("sell", CANCEL_VALUE)
        for i in range(1, 5):
            record("market-" + str(i), lambda b: b["visits"]["festival"] == i, 90)
        self.tap("reward-goals", MISSION, .3, 1.4,
                 ready=lambda: self.colour(465, 292, YELLOW) and not self.colour(632, 315, YELLOW))
        self.tap("reward-day", TODAY, .3, 1.5, ready=daily)
        record("available", lambda b: b["visits"]["festival"] == 4 and not b["visits"]["festivalPaid"])
        self.tap("claim", APPLY_VALUE, .31, 1.6)
        record("festival-paid", lambda b: b["visits"]["festivalPaid"])
        self.tap("after-claim", APPLY_VALUE, .31, 1.6, ready=self.book_visible)
        record("no-repeat", lambda b: b["visits"]["festivalPaid"])
        verify_market(samples)

    def high_tag(self, apply="apply"):
        self.tap("turn-on", (740, 344), .24, .6, ready=lambda: self.colour(678, 34, MINT))
        self.tap("read-counter", CALENDAR)
        self.tap("choose-cheese", (608, 259))
        self.tap("forecast", HEADER_LINK)
        for i in range(3):
            self.tap(f"raise-{i+1}", RAISE_PRICE, .15, .38)
        self.tap(apply, (562, 321))
        self.tap("return-calendar", SHEET_EXIT)
        self.tap("continue", SHEET_EXIT)

    def margin(self, home, lower):
        # Identical, empty shops. Try yesterday's budget twice and change
        # just one posted price. Count refills after the final sale too.
        mode = "reduce" if lower else "steady"
        samples = []

        def record(event, condition, timeout=15):
            b = self.book_after(home, condition, event, timeout)
            fields = ("day", "regulars", "completed", "cash", "opening", "sales", "materials", "purchases", "automatic",
                      "stock", "sold", "made", "batch", "count", "targets", "missionGold", "visitGold",
                      "report", "previous", "tags", "price", "change", "yesterdaySales", "yesterdayMaterials",
                      "yesterdayPurchases", "yesterdayWages", "yesterdayAdjustment")
            row = {"event": event, "menu": b["dining"]["menu"], **{k: b[k] for k in fields}}
            samples.append(row)
            (self.out / (mode + ".json")).write_text(json.dumps(samples, indent=2) + "\n")
            print(event, b["day"], b["completed"], b["cash"], b["sales"], b["materials"], b["stock"][1:3],
                  b["previous"]["refusedLimit"], b["batch"], b["count"], flush=True)
            self.save(event)

        self.open_recipe("policy", "croissant")
        self.tap("compare-roll", HEADER_LINK)
        self.tap("one-step", RAISE_PRICE, .24)
        wait_for(lambda: self.colour(PRICES[4], PREVIEW_Y, YELLOW), "20-gold trial")
        self.tap("publish", APPLY_VALUE, .31)
        record("twenty", lambda b: b["tags"][2] == 110)
        self.tap("leave-roll", SHEET_EXIT, .31, ready=self.book_visible)
        self.tap("leave-book", SHEET_EXIT, .31, ready=self.shop_visible)
        self.tap("start-auto", (741, 343), .30)
        record("baking", lambda b: b["automatic"])
        record("first-day", lambda b: b["completed"] == 5 and b["day"] == 1, 150)
        record("opening", lambda b: b["day"] == 2)
        self.tap("read-policy", POLICY)
        self.tap("yesterday", (426, 165))
        record("offer", lambda b: b["previous"]["refusedLimit"] == 14)
        self.tap("read-volume", (426, 309), .3, 1.4)
        wait_for(lambda: self.colour(PRICES[4], PREVIEW_Y, YELLOW), "old roll price")
        self.tap("try-14", HEADER_LINK, .3, 1.6)
        wait_for(lambda: self.colour(PRICES[1], PREVIEW_Y, YELLOW), "third buyer")
        record("fewer-earnings", lambda b: b["tags"][2] == 110)
        self.tap("undo", HEADER_LINK, .3, 1.3)
        wait_for(lambda: self.colour(PRICES[4], PREVIEW_Y, YELLOW), "original margin")
        record("unchanged", lambda b: b["tags"][2] == 110)
        self.tap("again", HEADER_LINK, .3)
        wait_for(lambda: self.colour(PRICES[1], PREVIEW_Y, YELLOW), "second trial")
        if lower:
            self.tap("accept", APPLY_VALUE, .3, ready=self.recipe_visible)
            self.tap("orders", SHEET_EXIT)
        else:
            self.tap("cancel", CANCEL_VALUE, .3)
        record("chosen", lambda b: b["price"][2] == -1 if lower else b["tags"][2] == 110)
        self.tap("return", SHEET_EXIT)
        self.tap("trade", (667, 97))
        wait_for(lambda: self.colour(678, 34, MINT), "counter")
        for n in range(1, 9):
            record(f"guest-{n}", lambda b: b["completed"] == n and b["day"] == 2, 45)
        record("closed", lambda b: b["day"] == 3)
        self.tap("summary", POLICY)
        self.tap("final", (426, 165))
        self.tap("statement", HEADER_LINK, settle=1.8)
        record("readback", lambda b: b["day"] == 3)
        verify_margin(samples, lower)

    def yesterday(self, home, lower):
        # Start with no stock. Let a real trading day finish without
        # haggling. On day two try the last budget, then a lower price.
        samples = []
        mode = "affordable" if lower else "historical"

        def record(event, condition, timeout=14):
            b = self.book_after(home, condition, event, timeout)
            fields = ("day", "completed", "cash", "opening", "sales", "materials", "purchases", "automatic",
                      "stock", "sold", "made", "batch", "count", "targets", "missionGold", "visitGold", "step",
                      "report", "previous", "tags", "price", "change", "visitTime",
                      "yesterdaySales", "yesterdayMaterials", "yesterdayPurchases", "yesterdayWages",
                      "yesterdayAdjustment")
            samples.append({"event": event, "menu": b["dining"]["menu"], **{k: b[k] for k in fields}})
            (self.out / (mode + ".json")).write_text(json.dumps(samples, indent=2) + "\n")
            print(event, b["day"], b["cash"], b["sales"], b["completed"], b["stock"][1:3],
                  b["tags"][1], b["previous"]["refusedLimit"], flush=True)
            self.save(event)
            return b

        self.high_tag("price-up")
        record("expensive", lambda b: b["change"]["after"] == 130)
        record("first-refusal", lambda b: b["report"]["tooDear"] > 0, 50)
        record("last-order", lambda b: b["completed"] == 5 and b["day"] == 1, 110)
        record("new-day", lambda b: b["day"] == 2, 14)
        time.sleep(.66)
        self.tap("policy", POLICY)
        self.tap("receipt", (426, 165))
        record("last-budget", lambda b: b["day"] == 2 and b["previous"]["refusedLimit"] == 12)
        # Use the centre of the single, 56-point comparison action.
        # Test both cancellation and a fresh trial before changing a tag.
        self.tap("compare-first", (426, 309))
        wait_for(lambda: self.colour(PRICES[6], PREVIEW_Y, YELLOW), "13 gold")
        self.tap("preview-first", HEADER_LINK)
        wait_for(lambda: self.colour(PRICES[5], PREVIEW_Y, YELLOW), "first 12-gold preview")
        self.tap("cancel-first", CANCEL_VALUE)
        self.tap("compare", (426, 309))
        wait_for(lambda: self.colour(PRICES[6], PREVIEW_Y, YELLOW), "unchanged after cancelling")
        self.tap("try-12", HEADER_LINK, .19, 1.42)
        wait_for(lambda: self.colour(PRICES[5], PREVIEW_Y, YELLOW), "12-gold preview")
        record("no-payment", lambda b: b["tags"][1] == 130)
        self.tap("undo-12", HEADER_LINK)
        wait_for(lambda: self.colour(PRICES[6], PREVIEW_Y, YELLOW), "13 gold after undo")
        record("restored", lambda b: b["tags"][1] == 130)
        self.tap("repeat-12", HEADER_LINK)
        if lower:
            # Use the forecast action to the left of yesterday's budget.
            self.tap("test-demand", TRY_DEMAND)
            wait_for(lambda: self.colour(PRICES[3], PREVIEW_Y, YELLOW), "10 gold with buyers")
            self.tap("restore-13", TRY_DEMAND)
            wait_for(lambda: self.colour(PRICES[6], PREVIEW_Y, YELLOW), "13 gold from the trial")
            self.tap("ten", TRY_DEMAND, .19, 1.6)
        wait_for(lambda: self.colour(PRICES[3 if lower else 5], PREVIEW_Y, YELLOW), "chosen price")
        record("proposed", lambda b: b["tags"][1] == 130)
        self.tap("apply", APPLY_VALUE)
        chosen = 100 if lower else 120
        record("posted", lambda b: b["change"]["after"] == chosen)
        self.tap("return", SHEET_EXIT)
        self.tap("close-receipt", SHEET_EXIT)
        self.tap("resume", (667, 97))
        wait_for(lambda: self.colour(678, 34, MINT), "return to counter")
        record("first-outcome", lambda b: b["day"] == 2 and b["completed"] == 1, 42)
        record("sold-today", lambda b: b["day"] == 2 and b["completed"] == 7, 145)
        record("next-receipt", lambda b: b["day"] == 3, 14)
        self.tap("reopen", POLICY)
        record("result", lambda b: b["day"] == 3)
        time.sleep(1.4)
        self.save("end")
        self.tap("receipts", (426, 165))
        self.tap("profit", HEADER_LINK, settle=1.8)
        self.tap("back-to-receipts", (426, 320))
        verify_receipt_choice(samples, lower)

    def decisions(self, home):
        # Keep the initial customer. Raise the price, accept one new customer's
        # budget, let one leave, then put a single item on tomorrow's board.
        self.high_tag()
        self.book_after(home, lambda b: b["change"]["after"] == 130 and b["change"]["skipTicket"],
                        "the price applied after an existing guest")
        for index in range(5):
            if index in (0, 2, 3):
                self.book_after(home, lambda b: b["completed"] == index and
                                b["stock"][1 + (index % 2)] > 0 and b["visitTime"] >= 3000,
                                f"negotiation {index}", 35)
                time.sleep(.9)
                self.save(f"now-{index}")
                self.tap(f"deal-{index}", (726, 345))
            latest = self.book_after(home, lambda b: b["completed"] == index + 1,
                                     f"resolve first day guest {index}", 35)
            self.save(f"guest-{index+1}")
        time.sleep(.78)
        self.save("message")
        self.tap("first-set", CALENDAR)
        self.tap("report", REACTION)
        latest = self.book_after(home, lambda b: b["change"]["guests"] == 4, "price review")
        self.check_sample(latest, "price", (4, 2, 1, 1, 10, 1, 0))
        time.sleep(2.5)
        self.compare(home, latest, "price-ahead")
        self.tap("revert", (533, 313))
        self.check_reversal(home, latest, 100)
        self.tap("menu", EDIT_WITH_REACTION)
        time.sleep(.7)
        self.tap("single", (360, 197))
        self.tap("post-menu", (587, 112))
        self.book_after(home, lambda b: b["change"]["after"] == 2 and b["dining"]["menu"] == 2,
                        "single cheese menu")
        self.tap("next-day", SHEET_EXIT)
        for guests in range(1, 5):
            latest = self.book_after(home, lambda b: b["change"]["guests"] == guests,
                                     f"menu guest {guests}", 45)
            time.sleep(.36)
            self.save(f"board-{guests}")
        self.tap("see-board", CALENDAR)
        self.tap("reaction-board", REACTION)
        latest = self.book_after(home, lambda b: b["change"]["guests"] == 4, "menu review")
        self.check_sample(latest, "menu", (4, 4, 3, 0, 30, 1, 0))
        time.sleep(2.5)
        self.compare(home, latest, "menu-ahead")
        self.tap("undo-board", (546, 316))
        self.check_reversal(home, latest, 0)
        self.tap("back-floor", SHEET_EXIT)
        time.sleep(2.5)
        self.save("day-two")

    def slide(self, name, start, end):
        wait_for(lambda: self.colour(start, PREVIEW_Y, YELLOW), name + " initial handle")
        self.move((start, PREVIEW_Y))
        time.sleep(.17)
        self.mark(name + "-down")
        self.press(True)
        time.sleep(.23)
        for i in range(1, 21):
            self.move((round(start + (end - start) * i / 20), PREVIEW_Y))
            time.sleep(.032)
        wait_for(lambda: self.colour(end, PREVIEW_Y, (255, 179, 64), .28), name + " handle")
        self.save(name + "-held")
        self.mark(name + "-up")
        self.press(False)
        wait_for(lambda: self.colour(end, PREVIEW_Y, YELLOW), name + " released handle")
        self.move(NEUTRAL)
        time.sleep(.46)
        self.save(name)

    def recovery(self, home):
        # The first ticket may already be in a customer's paws when we edit.
        # Do not count that ticket among the next four guests.
        records = []

        def snapshot(event, condition, seconds=14):
            book = self.book_after(home, condition, event, seconds)
            fields = ("cash", "materials", "sales", "day", "completed", "visitTime",
                      "step", "stock", "targets", "tags", "price", "change", "automatic",
                      "opening", "yesterdaySales", "yesterdayMaterials")
            row = {k: book[k] for k in fields}
            records.append({"event": event, **row})
            (self.out / "recovery.json").write_text(json.dumps(records, indent=2) + "\n")
            return book

        def unchanged(event, targets):
            b = snapshot(event, lambda b: b["targets"][1:3] == targets)
            if b["automatic"] or b["cash"] != 40 or b["materials"] or b["sales"]:
                raise RuntimeError("Editing stock started a batch or moved money")
            return b

        self.open_recipe("automatic", "croissant")
        self.tap("target", GOAL, .31)
        self.slide("preview-full", QUANTITIES[2], QUANTITIES[6])
        self.tap("cancel", CANCEL_VALUE, .31)
        self.tap("back-target", GOAL, .31)
        wait_for(lambda: self.colour(QUANTITIES[2], PREVIEW_Y, YELLOW), "cancel left the old target")
        self.slide("preview-one", QUANTITIES[2], QUANTITIES[1])
        self.tap("set-one", APPLY_VALUE, .31)
        unchanged("target-one", [3, 1])
        self.tap("set-croissant", HEADER_LINK, .31)
        self.slide("high-croissant", PRICES[3], PRICES[6])
        self.tap("apply-croissant", APPLY_VALUE, .31)
        snapshot("price-croissant", lambda b: b["change"]["after"] == 130 and b["change"]["bread"] == 2)
        self.tap("return-to-book", SHEET_EXIT, .35, ready=self.book_visible)
        self.tap("cheese", CHEESE, .35, ready=self.recipe_visible)
        self.tap("set-cheese", HEADER_LINK, .31)
        self.slide("preview-cheese", PRICES[3], PRICES[8])
        self.tap("keep-price", CANCEL_VALUE, .32, ready=self.recipe_visible)
        self.tap("again", HEADER_LINK, .33)
        wait_for(lambda: self.colour(PRICES[3], PREVIEW_Y, YELLOW), "cancel left the old price")
        self.slide("high-cheese", PRICES[3], PRICES[6])
        self.tap("apply-cheese", APPLY_VALUE, .32)
        b = snapshot("price-cheese", lambda b: b["change"]["after"] == 130 and b["change"]["bread"] == 1)
        if b["tags"][1:3] != [130, 130] or b["change"]["before"] != 100:
            raise RuntimeError("Wrong tags after dragging")
        unchanged("before-baking", [3, 1])
        self.tap("leave-cheese", SHEET_EXIT, .31, ready=self.book_visible)
        self.tap("leave-book", SHEET_EXIT, .31, ready=self.shop_visible)
        self.tap("start-auto", (741, 343), .30)
        wait_for(lambda: self.colour(678, 34, MINT), "baking started")
        for guests in range(1, 5):
            b = snapshot(f"guest-{guests}", lambda b: b["change"]["guests"] == guests, 55)
            time.sleep(.43)
            self.save(f"guest-{guests}")
        self.tap("advice", CALENDAR)
        self.tap("report", REACTION)
        self.check_sample(b, "unaffordable", (4, 2, 0, 0, 0, 2, 0))
        if b["sales"] or b["cash"] != 18 or b["stock"][1:3] != [3, 1] or b["materials"] != 22:
            raise RuntimeError("The unsold trays must remain paid and on display")
        time.sleep(1.65)
        self.compare(home, b, "quote-again")
        self.tap("undo-cheese", (562, 315))
        self.check_reversal(home, b, 100)
        c = snapshot("reverted", lambda b: b["change"]["after"] == 100)
        if c["tags"][2] != 130 or c["targets"][1:3] != [3, 1]:
            raise RuntimeError("Undo changed another choice")
        self.tap("resume", SHEET_EXIT)
        d = snapshot("recovered", lambda b: b["sales"] > 0, 80)
        verify_recovery(records)
        if d["sold"][1] != 1:
            raise RuntimeError("Expected one cheese sale")
        time.sleep(.42)
        self.save("recovered-sale")
        time.sleep(1.9)
        self.save("next-batch")

    def substitute(self, home):
        # A clean shop can run short even without a test save. Both labels
        # at 70%, three separate manual trays, then the larger showcase.
        samples = []

        def record(event, condition, timeout=25):
            return self.case_record(home, "substitute", samples, event, condition, timeout)

        self.open_recipe("policy", "croissant")
        for index, bread in ((2, "roll"), (1, "cheese")):
            if index == 1:
                self.tap("cheese", CHEESE, .24, ready=self.recipe_visible)
            self.tap("edit-" + bread, HEADER_LINK, .27)
            self.slide("lower-" + bread, PRICES[3], PRICES[0])
            self.tap("apply-" + bread, APPLY_VALUE, .27, ready=self.recipe_visible)
            record("tag-" + bread, lambda b: b["tags"][index] == 70)
            self.tap("back-" + bread, SHEET_EXIT, .27, ready=self.book_visible)
        self.tap("back-shop", SHEET_EXIT, .28)

        action = KITCHEN_ACTION
        for guest, bread in enumerate((1, 2, 1), 1):
            label = f"order-{guest}-"
            if guest > 1:
                self.book_after(home, lambda b: b["completed"] == guest - 1 and b["visitTime"] >= 0,
                                label + "guest", timeout=14)
            self.open_portions(label + "sizes")
            self.tap(label + "one", FIRST_COST)
            record(label + "selected", lambda b: b["portions"] == 1 and b["pinned"] == bread)
            self.tap(label + "collect", action)
            record(label + "picked", lambda b: b["bowl"]["milk"] == 1 and b["bowl"]["flour"] == bread)
            self.tap(label + "make", action)
            record(label + "dough", lambda b: b["step"] == 2 and b["batch"] == bread)
            self.tap(label + "load", action)
            record(label + "ready", lambda b: b["step"] == 4)
            self.tap(label + "take", action)
            record(label + "carried", lambda b: b["step"] == 5)
            self.tap(label + "display", action)
            record(label + "sold", lambda b: b["completed"] == guest and sum(b["sold"]) == guest)

        self.tap("ledger", DAY_BOOK)
        self.tap("equipment", (515, 318))
        self.tap("reserve", (295, 303), .23, 1.9)
        self.tap("buy-case", (493, 293))
        record("shortfall", lambda b: b["purchases"] == 45 and b["cash"] == 5)
        self.tap("exit", SHEET_EXIT, .23, 1.6)
        record("roll-wanted", lambda b: b["completed"] == 3 and b["visitTime"] >= 0)
        self.tap("compare", action, .26, 1.65)
        self.tap("one-loaf", APPLY_VALUE, .25)
        record("only-one", lambda b: b["step"] in (1, 2, 3) and b["materials"] == 22)
        record("oven", lambda b: b["step"] == 3)
        self.open_portions("check-payment", 1.4)
        self.tap("keep-baking", (562, 263))
        record("displayed", lambda b: b["step"] == 0 and b["stock"][1] == 1)
        time.sleep(.82)
        self.save("ready-to-offer")
        self.tap("offer", action, .28)
        record("substitute-sale", lambda b: b["completed"] == 4 and b["substituted"] == 1)
        time.sleep(1.24)
        self.save("receipt")
        verify_substitute(samples)

    def tray(self, home):
        # Both decisions come from the regular shift HUD. Selecting a size
        # changes neither the player's automatic targets nor the till.
        samples = []

        def record(event, condition):
            return self.case_record(home, "tray", samples, event, condition, timeout=24)

        action = KITCHEN_ACTION
        for index, bread in enumerate(("cheese", "croissant"), 1):
            if index == 2:
                self.book_after(home, lambda b: b["completed"] == 1 and b["visitTime"] >= 0,
                                "second guest", timeout=14)
                time.sleep(.48)
                self.save("next-guest")
            self.open_portions(bread + "-sizes")
            self.tap(bread + "-one", FIRST_COST)
            record(bread + "-selected", lambda b: b["portions"] == 1 and b["pinned"] == index)
            self.tap(bread + "-collect", action)
            record(bread + "-picked", lambda b: b["bowl"]["milk"] == 1 and b["bowl"]["flour"] == index)
            self.tap(bread + "-make", action)
            record(bread + "-dough", lambda b: b["step"] == 2 and b["batch"] == index)
            self.tap(bread + "-load", action)
            record(bread + "-ready", lambda b: b["step"] == 4)
            self.tap(bread + "-take", action)
            record(bread + "-carried", lambda b: b["step"] == 5)
            self.tap(bread + "-display", action)
            record(bread + "-sold", lambda b: b["completed"] == index and b["sold"][index] == 1)
        time.sleep(.6)
        self.save("two-served")
        verify_tray(samples)

    def first_table(self, home):
        # Compare before gathering. Come back with a complete bowl. After
        # buying the tables, hold the blocked count before selecting two.
        samples = []

        def record(event, condition):
            return self.case_record(home, "firsttable", samples, event, condition, timeout=22)

        def estimate(name):
            self.tap(name + "-overview", CALENDAR, ready=self.advice_visible)
            self.tap(name + "-offer", (562, 323))

        estimate("initial")
        record("compare", lambda b: b["cash"] == 40 and not b["purchases"])
        self.tap("gather", (288, 317), ready=self.shop_visible)
        has_bowl = lambda b: b["bowl"] == dict(flour=1, milk=1, egg=0)
        record("picked", has_bowl)
        estimate("reserved")
        record("quoted-again", has_bowl)
        self.tap("buy-window", (562, 317), ready=self.shop_visible)
        record("bought", lambda b: b["dining"]["moreTables"] and b["cash"] == 10)
        self.tap("sizes", KITCHEN_ACTION)
        self.tap("locked-three", (607, 192), .31, .52)
        record("locked", lambda b: b["portions"] == 3)
        self.tap("accept-two", (426, 192), ready=self.shop_visible)
        record("smaller", lambda b: b["portions"] == 2)
        self.tap("knead", KITCHEN_ACTION)
        record("kneaded", lambda b: b["step"] == 2)
        self.tap("bake", KITCHEN_ACTION)
        self.book_after(home, lambda b: b["step"] == 4, "ready", timeout=24)
        self.tap("take", KITCHEN_ACTION)
        self.book_after(home, lambda b: b["step"] == 5, "carried")
        self.tap("put-on-shelf", KITCHEN_ACTION)
        record("paid", lambda b: b["completed"] == 1 and b["sold"][1] == 1)
        time.sleep(.6)
        self.save("one-left")
        verify_first_table(samples)

    def manual(self, home):
        # Pick a recipe, close a surplus proposal without changing the bowl,
        # then ask for the smaller recipe again. No automatic operation.
        samples = []

        def expect(name, condition, timeout=18):
            book = self.book_after(home, condition, name, timeout)
            if book["automatic"] or book["day"] != 1 or book["cash"] + book["materials"] != 40 + book["sales"]:
                raise RuntimeError("Unexpected first-day balance during " + name)
            row = {k: book[k] for k in ("cash", "materials", "sales", "automatic", "step", "pinned",
                                        "bowl", "portions", "batch", "count", "stock", "missionProgress")}
            samples.append({"event": name, **row})
            (self.out / "kitchen.json").write_text(json.dumps(samples, indent=2) + "\n")
            self.save(name)
            return book

        recipes, croissant, cheese = (417, 344), (426, 158), (244, 158)
        switch, close, action = (335, 242), (667, 112), (738, 344)
        large = {"flour": 2, "milk": 1, "egg": 0}
        small = {"flour": 1, "milk": 1, "egg": 0}

        def has_choices():
            # A selected left card (mint check on the two-column choice)
            # and an unselected cream card to the right.
            marks = self.pixels(397, 174, 25, 25).astype(np.int16)
            check = np.mean((np.abs(marks - MINT) < 19).all(axis=2))
            return check > .14 and self.colour(532, 282, (255, 241, 214))

        self.tap("recipes", recipes)
        self.tap("croissant", croissant, .18, .41)
        expect("flour-and-milk", lambda b: b["bowl"] == large and b["pinned"] == 2 and b["materials"] == 0)
        time.sleep(.56)
        self.tap("read-again", recipes)
        self.tap("ask", cheese)
        wait_for(has_choices, "choice of two recipes")
        time.sleep(.88)
        self.tap("keep", close)
        self.tap("close", (667, 59))
        expect("still-croissant", lambda b: b["bowl"] == large and b["pinned"] == 2 and b["materials"] == 0)
        self.tap("select", recipes)
        self.tap("choice", cheese)
        wait_for(has_choices, "second proposal")
        time.sleep(1)
        self.tap("switch", switch)
        expect("only-cheese", lambda b: b["bowl"] == small and b["pinned"] == 1 and b["materials"] == 0)
        time.sleep(.8)
        self.tap("make", action, .19, .24)
        expect("on-board", lambda b: b["step"] in (1, 2) and b["materials"] == 15 and
               b["batch"] == 1 and b["count"] == 3)
        expect("dough", lambda b: b["step"] == 2 and b["materials"] == 15)
        self.tap("load", action)
        expect("bake", lambda b: b["step"] == 3 and b["materials"] == 15)
        expect("ring", lambda b: b["step"] == 4 and b["materials"] == 15)
        self.tap("take", action)
        expect("carrying", lambda b: b["step"] == 5 and b["materials"] == 15)
        self.tap("shelf", action)
        sale = expect("manual-sale", lambda b: b["completed"] == 1 and b["sales"] == 10, 12)
        if sale["cash"] != 35 or sale["stock"][1] != 2 or sale["missionProgress"] != 1:
            raise RuntimeError("Expected two unsold loaves and one live sale")
        verify_kitchen(samples)
        time.sleep(1.6)
        self.save("next-in-line")

    def staffing(self, home, rotation=False, carry=False, register=False):
        # Follow one new book through the first two expansion gates. No save
        # or time injection, test flags, one-off discounts or bonus claims.
        records = []

        def latest(label, predicate, wait=14):
            b = self.book_after(home, predicate, label, wait)
            values = {k: b[k] for k in ("day", "cash", "opening", "sales", "materials", "purchases", "completed",
                                         "automatic", "floor", "staff", "expanded", "clerkSales", "missionId",
                                         "dining", "team", "stock", "missionGold", "savedUtc")}
            if register:
                values.update({k: b[k] for k in ("visitGold", "missed", "price", "tags", "targets")})
            if carry or register:
                values.update({k: b[k] for k in ("step", "batch", "count", "remaining", "delivery",
                                                  "deliveries", "helperReturn", "pinned", "bowl", "sold", "made",
                                                  "visitTime", "ticket")})
            records.append({"event": label, **values})
            dest = ("register.json" if register else "carry.json" if carry else
                    "rotation.json" if rotation else "staffing.json")
            (self.out / dest).write_text(json.dumps(records, indent=2) + "\n")
            print(label, b["day"], b["cash"], b["completed"], b["clerkSales"], b["team"][0]["duty"], flush=True)
            if b["cash"] != b["opening"] + b["sales"] + b["missionGold"] - b["purchases"] - b["materials"]:
                raise RuntimeError("Cash drift during " + label)
            self.save(label)
            return b

        def buy(name, cost, check):
            self.tap(name + "-overview", CALENDAR)
            self.tap(name + "-quote", (519, 300))
            before = latest(name + "-estimate", lambda b: b["cash"] >= cost)
            time.sleep(1.5)
            self.tap(name + "-pay", (486, 300), .21, .27)
            after = latest(name + "-built", check)
            if after["day"] != before["day"] or after["purchases"] != before["purchases"] + cost:
                raise RuntimeError("Charge did not match the proposal for " + name)
            time.sleep(1.5)
            self.save(name + "-floor")

        self.tap("start", (740, 344), .24, .52, ready=lambda: self.colour(678, 34, MINT))
        latest("two-sales", lambda b: b["cash"] >= 37 and b["sales"] >= 25 and b["automatic"], 65)
        buy("tables", 30, lambda b: b["dining"]["moreTables"])
        latest("waiting-for-floor", lambda b: b["cash"] >= 85, 240)
        latest("can-expand", lambda b: b["cash"] >= 137 and not b["expanded"], 180)
        buy("floor", 120, lambda b: b["floor"] == 1)
        latest("can-hire", lambda b: b["cash"] >= (107 if carry else 117) and not b["expanded"], 260)
        buy("hire", 100, lambda b: b["staff"] == 1)
        first = latest("clerk-sale", lambda b: b["clerkSales"] > 0, 90)
        if first["team"][0]["duty"] != 1:
            raise RuntimeError("Cookie did not automatically take the till")
        if carry:
            self.carry(latest, records)
            return
        time.sleep(2)
        self.tap("policy", POLICY)
        self.tap("wing", (608, 223))
        self.tap("team", (290, 301))
        if register:
            # Individual duty comparisons are paused. Compare a real employee
            # and the same customer both before and after a deliberate break.
            self.tap("open-worker", (602, 171))
            # Opening a read-only page does not save the final fraction of
            # live trading since the last transaction. Switch two actual jobs
            # on the paused card for a current, persisted baseline. The
            # comparison itself must not tick either clock or write a save.
            self.tap("pantry-duty", (244, 228), .18, .76)
            latest("paused-pantry", lambda b: b["team"][0]["duty"] == 4)
            self.tap("resume-till", (244, 165), .18, .85)
            latest("paused-till", lambda b: b["team"][0]["duty"] == 1)
            self.tap("first-quote", (426, 298), .18, 2.3)
            latest("current-role", lambda b: b["team"][0]["duty"] == 1)
            self.tap("decline", (290, 305), .17, 1.1)
            latest("no-change", lambda b: b["team"][0]["duty"] == 1)
            self.tap("check-again", (426, 298), .18, 1.7)
            self.tap("accept-rest", (562, 305), .18, 1.0)
            latest("worker-rest", lambda b: b["team"][0]["duty"] == 5)
            self.tap("work-quote", (426, 298), .18, 2.4)
            latest("work-preview", lambda b: b["team"][0]["duty"] == 5)
            self.tap("accept-work", (562, 305), .18, 1.1)
            at = latest("till-back", lambda b: b["team"][0]["duty"] == 1)
            self.tap("back-team", (608, 228))
            self.tap("to-live", (587, 70))
            self.save("work-difference")
            self.tap("to-floor", (608, 282))
            wait_for(lambda: self.colour(678, 34, MINT), "running the counter")
            latest("next-charge", lambda b: b["clerkSales"] > 0 and
                   (b["day"] > at["day"] or b["clerkSales"] > at["clerkSales"]), 75)
            time.sleep(2.3)
            self.save("work-end")
            verify_register(records)
            return
        self.tap("roster", (587, 70))
        origin, destination = (417, 163), (555, 214)
        self.move(origin)
        time.sleep(.32)
        self.mark("move-down")
        self.press(True)
        time.sleep(.35)
        for f in np.linspace(0, 1, 42):
            self.move(tuple(round(x + (y - x) * f) for x, y in zip(origin, destination)))
            time.sleep(.026)
        time.sleep(.5)
        self.save("drag")
        self.mark("move-up")
        self.press(False)
        time.sleep(.7)
        self.move(NEUTRAL)
        latest("baker", lambda b: b["team"][0]["duty"] == 3)
        time.sleep(1.8)
        self.tap("return", (305, 215))
        latest("register", lambda b: b["team"][0]["duty"] == 1)
        verify_staffing(records)
        self.tap("resume", (564, 280))
        wait_for(lambda: self.colour(678, 34, MINT), "automatic floor resumed")
        time.sleep(2.2)
        self.save("after-shift")
        if not rotation:
            return

        # Keep the counter open. Only the player can put Cookie on break or
        # assign an actual duty after recovery. No changes to the saved clock.
        latest("tired", lambda b: b["team"][0]["fatigue"] >= 320000 and
               b["team"][0]["practice"]["favourite"] == 0, 315)
        time.sleep(.34)
        self.tap("shift-notice", CALENDAR)
        self.tap("shift-card", (593, 156))
        latest("till-open", lambda b: b["team"][0]["duty"] == 1)
        self.tap("stop-duty", (421, 272))
        latest("rest", lambda b: b["team"][0]["duty"] == 5)
        self.tap("paused-calendar", (611, 69))
        time.sleep(1)
        self.tap("floor-rest", (611, 69))
        wait_for(lambda: self.colour(678, 34, MINT), "counter stayed open")
        latest("rest-done", lambda b: b["team"][0]["duty"] == 5 and
               b["team"][0]["fatigue"] == 0, 80)
        time.sleep(.6)
        self.tap("shift-done", CALENDAR)
        self.tap("shift-ready", (593, 156))
        self.tap("work-again", (305, 215))
        paid = latest("duty-back", lambda b: b["team"][0]["duty"] == 1)
        self.tap("back-floor", (564, 280))
        wait_for(lambda: self.colour(678, 34, MINT), "counter resumed")
        latest("new-charge", lambda b: b["clerkSales"] > 0 and (
            b["day"] > paid["day"] or b["clerkSales"] > paid["clerkSales"]), 65)
        time.sleep(1.5)
        self.save("shift-end")
        verify_break(records)

    def carry(self, latest, records):
        # The clerk has just sold a loaf. Stop refills while a paid batch
        # is in the main oven, then delegate the pickup from the calendar.
        day, close = CALENDAR, (614, 66)
        latest("last-auto", lambda b: b["step"] == 3 and b["batch"] == 2 and
               b["remaining"] >= 4800 and not b["stock"][2] and b["completed"] == 8, 75)
        time.sleep(2.27)
        self.tap("refill", POLICY, .17, .48)
        self.tap("off", (296, 157), .18, .47)
        latest("paid", lambda b: not b["automatic"] and b["step"] == 3)
        self.tap("close-menu", (590, 103), .17, .49)
        self.tap("offer", day, .18, .8)
        self.tap("compare-duty", (304, 300), .16, .48)
        self.tap("choose-shelf", (421, 212), .16, .36)
        latest("shelf-duty", lambda b: b["team"][0]["duty"] == 2)
        self.tap("work", (562, 274), .16, .33)
        latest("first-bell", lambda b: b["step"] == 4 and not b["deliveries"])
        latest("first-tray", lambda b: b["delivery"]["count"] > 0)
        delivered = latest("first-shelf", lambda b: b["deliveries"] == 1)
        time.sleep(1.4)
        self.tap("first-count", day)
        time.sleep(1.6)
        self.tap("return", close)
        # The paid tray can contain one or two croissants. Let customers
        # take what is on the shelf before opening the next unpaid ticket.
        # Follow the card instead of hard-coding tomorrow's recipe or time.
        ticket, answer = (616, 112), (667, 120)
        waiting = latest("next-ticket", lambda b: b["day"] == delivered["day"] and
                         not sum(b["stock"]) and b["visitTime"] >= 0 and
                         b["completed"] > delivered["completed"], 32)
        # Waiting for an out-of-stock item is not a new save. The saved
        # arrival time can still be zero while the visible line is moving.
        time.sleep(max(0, 3.45 - waiting["visitTime"]/1000))
        self.tap("request", ticket, .17, 1.45)
        self.tap("next-recipe", answer, .18, .45)
        chosen = latest("first-ingredients", lambda b: b["step"] == 0 and b["bowl"]["milk"] == 1 and
                        b["bowl"]["flour"] == b["pinned"] and b["pinned"] in (1, 2))
        bread = chosen["pinned"]
        if chosen["completed"] != waiting["completed"]:
            raise RuntimeError("The waiting ticket changed while choosing ingredients")
        time.sleep(.65)
        self.tap("bowl-card", ticket, .17, 1.38)
        self.tap("make", answer, .17, .4)
        latest("own-board", lambda b: b["step"] == 1)
        latest("own-dough", lambda b: b["step"] == 2)
        time.sleep(.43)
        self.tap("dough-card", ticket, .17, 1.38)
        self.tap("heat", answer, .17, .29)
        latest("own-oven", lambda b: b["step"] == 3 and b["batch"] == bread)
        latest("own-bell", lambda b: b["step"] == 4)
        before_sale = latest("own-tray", lambda b: b["delivery"]["count"] > 0)
        latest("own-shelf", lambda b: b["deliveries"] == 2)
        time.sleep(.65)
        latest("fresh-checkout", lambda b: b["sold"][bread] > before_sale["sold"][bread], 7)
        self.tap("both-shelves", day)
        time.sleep(2.6)
        self.save("result")
        self.tap("finish", close)
        time.sleep(.9)
        self.save("continuing")
        verify_carry(records)

    def invitation(self, home, other=False):
        # Start with 40 gold. Pin the 45-gold cabinet instead of taking the
        # first offer. A letter is never opened until the HUD shows it.
        samples = []

        def snapshot(label, condition, timeout=12):
            b = self.book_after(home, condition, label, timeout)
            row = {k: b[k] for k in ("day", "cash", "opening", "sales", "materials", "purchases", "completed",
                                   "automatic", "step", "equipment", "investment", "stock", "sold", "missionGold",
                                   "lastPrice", "lastSale", "report", "previous", "yesterdaySales")}
            row.update(event=label, post=b["dining"]["post"], tables=b["dining"]["moreTables"])
            samples.append(row)
            (self.out / "letter.json").write_text(json.dumps(samples, indent=2) + "\n")
            print(label, row["day"], row["cash"], row["sales"], row["step"], row["post"],
                  row["report"]["neighbour"], flush=True)
            self.save(label)
            return row

        day, close = CALENDAR, (616, 82)
        self.tap("advice", day)
        self.tap("compare", (426, 243))
        time.sleep(1.35)
        self.tap("showcase", (591, 158))
        snapshot("tracked", lambda b: b["investment"] == 1)
        self.tap("keep-project", (535, 73))
        self.tap("calendar", close)
        wait_for(lambda: self.colour(714, 332, YELLOW), "first batch")
        self.tap("start", (740, 344), .18, .52)
        snapshot("ingredients", lambda b: b["automatic"] and b["materials"] > 0)
        snapshot("sale", lambda b: b["sales"] > 0, 28)
        snapshot("second", lambda b: b["cash"] >= 37, 50)
        wait_for(lambda: self.colour(751, 97, YELLOW, .50), "letter indicator", 120)
        snapshot("new-post", lambda b: b["dining"]["post"]["elapsed"] == 90000)
        self.tap("ledger", DAY_BOOK)
        self.tap("compare-tips", (525, 67))
        snapshot("offers", lambda b: b["dining"]["post"]["issue"] == 0)
        time.sleep(2.5)
        self.tap("choose", (530, 299) if other else (327, 299), .2, .24)
        snapshot("accepted", lambda b: b["dining"]["post"]["issue"] == 1)
        snapshot("tipped", lambda b: b["report"]["neighbour"] > 0, 92)
        self.tap("inspect", day)
        self.tap("remaining", (302, 244))
        time.sleep(1.9)
        self.tap("continue", (430, 301))
        wait_for(lambda: self.colour(678, 34, MINT), "return to work")
        snapshot("saved-up", lambda b: b["dining"]["post"]["left"] == 0 and b["step"] == 0 and b["cash"] >= 56, 86)
        self.tap("back-to-investment", day)
        self.tap("estimate", (519, 300))
        snapshot("quote", lambda b: b["step"] == 0 and b["cash"] >= 45)
        time.sleep(1.4)
        self.tap("purchase", (486, 300), .21, .27)
        snapshot("bought", lambda b: b["equipment"] == 1)
        time.sleep(2)
        self.tap("review", day)
        self.tap("completed", (426, 243))
        time.sleep(1.5)
        self.tap("list-back", (650, 63))
        self.tap("end", close)
        wait_for(lambda: self.colour(678, 34, MINT), "new cupboard")
        self.save("resume")
        verify_invitation(samples, other)

    def report_journey(self):
        capture = json.loads((self.out / "starts.json").read_text())
        offset = self.wall - capture["video"]
        times = {name: at for at, name in self.events}
        if "map-again" in times:
            steps = ("options", "listen", "turn-up", "mute", "master-off", "map", "stroll",
                     "map-again", "back-to-shop", "reopen", "continue")
        elif "work-preview" in times:
            steps = ("hire-built", "clerk-sale", "paused-pantry", "paused-till", "current-role", "no-change", "worker-rest",
                     "work-preview", "till-back", "next-charge")
        elif "first-ticket" in times:
            steps = ("original", "signed", "both-exits", "unchanged", "restored-roll", "second-look",
                     "just-cheese", "first-ticket")
        elif "only-sale" in times:
            steps = ("bread-ready", "one-order", "same-budget", "same-quote", "only-sale", "next-order",
                     "real-cost", "four-seats")
        elif "fewer-earnings" in times:
            steps = ("twenty", "baking", "first-day", "opening", "offer", "read-volume", "fewer-earnings",
                     "unchanged", "chosen", "guest-1", "guest-8", "closed", "statement", "readback")
        elif "next-receipt" in times:
            steps = ("first-refusal", "new-day", "last-budget", "no-payment", "restored", "proposed",
                     "posted", "first-outcome", "sold-today", "next-receipt", "result")
        elif "still-one" in times:
            steps = ("wallet", "quick-protected", "held-protected", "read-price", "one-table", "still-one")
        elif "finished" in times:
            steps = ("first-sale", "tables-bought", "cookie-bought", "side-bought", "station-supplied",
                     "park-supplied", "finished")
        elif "choices" in times:
            steps = ("choices", "lowered", "unchanged", "accepted", "safe", "market-1", "market-4", "festival-paid")
        elif "price-kept" in times:
            steps = ("at-till", "read-held", "read-released", "drag-held", "drag-released", "price-kept", "next-payment")
        elif "same-guest" in times:
            steps = ("changed", "customer", "quote", "same-guest", "paid", "roll", "third", "actual")
        elif "back-in-business" in times:
            steps = ("single", "first", "warning", "no-funds", "gift", "on", "restock", "back-in-business")
        elif "six" in times:
            steps = ("nine", "on", "estimate", "review", "cancel", "kept", "six", "sale", "second")
        elif "zero-cheese" in times:
            steps = ("zero-cheese", "enable", "request", "two", "cancel", "set-one", "making", "oven", "paid")
        elif "third-receipt" in times:
            steps = ("day-ledger", "both-causes", "second-profit", "direct-goal", "no-cost", "chosen",
                     "after-first", "third-receipt", "third-profit")
        elif "two-menus" in times:
            steps = ("start-auto", "first-5", "two-menus", "restore-menu", "morning", "next-8", "day-ledger")
        elif "expanded" in times:
            steps = ("first-sale", "buy-up", "expanded")
        elif "own-shelf" in times:
            steps = ("clerk-sale", "paid", "shelf-duty", "first-shelf", "own-board", "own-oven", "own-shelf")
        elif "new-charge" in times:
            steps = ("hire-built", "clerk-sale", "register", "tired", "rest", "rest-done", "duty-back", "new-charge")
        elif "hire-built" in times:
            steps = ("tables-built", "floor-built", "hire-built", "clerk-sale", "baker", "register")
        elif "recovered-sale" in times:
            steps = ("set-one", "apply-cheese", "start-auto", "report", "quote-again", "undo-cheese", "recovered-sale")
        elif "tipped" in times:
            steps = ("tracked", "sale", "new-post", "accepted", "tipped", "bought")
        elif "substitute-sale" in times:
            steps = ("tag-cheese", "order-1-sold", "order-2-sold", "order-3-sold", "shortfall",
                     "compare", "one-loaf", "only-one", "oven", "check-payment", "displayed", "substitute-sale")
        elif "one-left" in times:
            steps = ("compare", "picked", "quoted-again", "bought", "locked", "smaller", "kneaded", "paid")
        elif "two-served" in times:
            steps = ("cheese-selected", "cheese-picked", "cheese-dough", "cheese-ready",
                     "cheese-sold", "next-guest", "croissant-dough", "croissant-sold")
        elif "manual-sale" in times:
            steps = ("only-cheese", "manual-sale")
        else:
            steps = ("report", "price-ahead", "reaction-board", "menu-ahead")
        for event in steps:
            print(event, round(times[event] - times["ready"], 3), "seconds from HUD")
        with (self.out / "journey.tsv").open("w") as f:
            rows = csv.writer(f, delimiter="\t", lineterminator="\n")
            rows.writerow(["event", "gameWallSeconds", "videoSeconds"])
            for at, name in self.events:
                rows.writerow([name, f'{at-times["ready"]:.3f}', f'{at+offset:.3f}'])
        if "expanded" in times and times["expanded"] - times["ready"] >= 60:
            raise RuntimeError("Opening took over a minute")

    def probe(self, page, point, count):
        x, y = point
        box = x-20, y-20, 40, 40
        original = self.pixels(*box).astype(np.int16)

        def changed():
            # The cream face darkens immediately on pointer-down. Ignore hover,
            # the label, small rendering differences and the moving shop.
            return int(((original[:, :, 2]-self.pixels(*box)[:, :, 2] >= 20)
                        & (original[:, :, 0] >= 225)).sum())

        result = []
        for i in range(count):
            activate = i == count-1
            self.move(point)
            time.sleep(.18 + (.038*i) % .31)
            if changed() > 50:
                raise RuntimeError(f"Unexpected button state on {page}, sample {i+1}")
            begin = time.monotonic()
            self.press(True)
            while True:
                pixels = changed()
                elapsed = (time.monotonic()-begin)*1e3
                if pixels >= 560:
                    break
                if elapsed >= 1800:
                    raise RuntimeError(f"No visible response on {page}, sample {i+1}")
                time.sleep(.002)
            result.append((page, i+1, round(elapsed, 2), pixels, int(activate)))
            if not i:
                self.save(page + "-down")
            if not activate:
                self.move(NEUTRAL)
                wait_for(lambda: changed() < 50, "drag cancellation")
            self.press(False)
            # Moving the pointer before Unity reads the release constitutes
            # a drag-out, even if X11 delivered the two events in that order.
            time.sleep(.38 + (.13*i) % .32)
            self.move(NEUTRAL)
            if not i:
                self.save(page + "-cancel")
        values = [r[2] for r in result]
        print(page, "samples", count, "median", median(values), "max", max(values),
              "within 100ms", sum(ms < 100 for ms in values))
        return result

    def latency(self):
        def options():
            return np.mean(self.pixels(316, 95, 220, 175)[:, :, 0] > 225) > .55

        live = self.probe("live", (764, 49), 27)
        wait_for(options, "open settings")
        time.sleep(.65)
        self.save("settings")
        paused = self.probe("menu", (667, 82), 18)
        wait_for(lambda: not options(), "close settings")
        self.save("back")
        with (self.out / "response.tsv").open("w") as f:
            rows = csv.writer(f, delimiter="\t", lineterminator="\n")
            rows.writerow(["page", "sample", "ms", "pixels", "activate"])
            rows.writerows(live + paused)


def exercise(exe, out, mode):
    out.mkdir(parents=True, exist_ok=False)
    with TemporaryDirectory() as work, village_audio.sound_device(Path(work)) as env:
        home = Path(work) / "home"
        home.mkdir()
        env.update(HOME=str(home), XDG_CONFIG_HOME=str(home/"save"),
                   XDG_DATA_HOME=str(home/"data"), XDG_CACHE_HOME=str(home/"cache"),
                   LIBGL_ALWAYS_SOFTWARE="1")
        command = [str(exe), "-force-glcore", "-screen-fullscreen", "0", "-screen-width", str(SIZE[0]),
                   "-screen-height", str(SIZE[1]), "-logFile", str(out/"play.log")]
        with subprocess.Popen(command, env=env, stdout=subprocess.DEVNULL) as player:
            shop = None
            try:
                if mode in ("settings", "ladder", "historical", "affordable", "steady", "reduce", "signs", "ticket", "payment", "counter", "opening", "firsttable", "reprice", "once", "market", "decisions", "manual", "tray", "substitute", "staffing", "rotation", "carry", "register", "invitation", "alternative", "waiting", "mill", "shelf", "sparse", "stocked", "holdzero", "restock", "recovery"):
                    with village_audio.capture(env, Path(work), out, long_session=mode == "ladder"):
                        shop = Shop(out)
                        shop.focus(exe)
                        if mode == "settings":
                            from journey_settings import play, measure
                            play(shop, home)
                        elif mode == "ladder":
                            from journey_ladder import play
                            try:
                                play(shop, home)
                            finally:
                                # Preserve input times even if the recording fails at shutdown.
                                (out / "ladder-clock.json").write_text(json.dumps(
                                    {"wall": shop.wall, "events": shop.events}, indent=2) + "\n")
                        elif mode in ("historical", "affordable"):
                            shop.yesterday(home, mode == "affordable")
                        elif mode in ("steady", "reduce"):
                            shop.margin(home, mode == "reduce")
                        elif mode == "signs":
                            shop.signs(home)
                        elif mode == "ticket":
                            shop.ticket(home)
                        elif mode == "counter":
                            shop.counter(home)
                        elif mode == "payment":
                            shop.payment(home)
                        elif mode == "firsttable":
                            shop.first_table(home)
                        elif mode == "opening":
                            shop.opening(home)
                        elif mode in ("invitation", "alternative"):
                            shop.invitation(home, mode == "alternative")
                        elif mode in ("reprice", "once"):
                            shop.discount(home, mode == "reprice")
                        elif mode == "market":
                            shop.market(home)
                        elif mode == "mill":
                            shop.mill(home)
                        elif mode == "shelf":
                            shop.shelf(home)
                        elif mode == "waiting":
                            shop.waiting(home)
                        elif mode in ("sparse", "stocked"):
                            shop.replenishment(home, mode == "stocked")
                        elif mode in ("holdzero", "restock"):
                            shop.review_stock(home, mode == "restock")
                        elif mode == "recovery":
                            shop.recovery(home)
                        elif mode == "substitute":
                            shop.substitute(home)
                        elif mode == "tray":
                            shop.tray(home)
                        elif mode == "manual":
                            shop.manual(home)
                        elif mode in ("staffing", "rotation", "carry", "register"):
                            shop.staffing(home, rotation=mode == "rotation", carry=mode == "carry",
                                          register=mode == "register")
                        else:
                            shop.decisions(home)
                    (out / "village.mp4").rename(out / (mode + ".mp4"))
                    shop.report_journey()
                    if mode == "settings":
                        measure(out, shop.wall, shop.events)
                else:
                    shop = Shop(out)
                    shop.focus(exe)
                    shop.latency()
                if player.poll() is not None:
                    raise RuntimeError("The player stopped during input")
            except Exception:
                if shop:
                    (out / (mode + "-failure-clock.json")).write_text(json.dumps(
                        {"wall": shop.wall, "events": shop.events}, indent=2) + "\n")
                    shop.save("last")
                raise
            finally:
                if shop:
                    shop.connection.close()
                player.terminate()
                try:
                    player.wait(timeout=10)
                except subprocess.TimeoutExpired:
                    player.kill()
                    player.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("player", type=Path, help="Linux player executable")
    parser.add_argument("out", type=Path, help="A new output directory")
    parser.add_argument("mode", choices=["settings", "ladder", "historical", "affordable", "steady", "reduce", "signs", "ticket", "payment", "counter", "opening", "firsttable", "latency", "reprice", "once", "market", "decisions", "manual", "tray", "substitute", "staffing", "rotation", "carry", "register", "invitation", "alternative", "waiting", "mill", "shelf", "sparse", "stocked", "holdzero", "restock", "recovery"])
    args = parser.parse_args()
    exe = args.player.resolve(strict=True)
    if exe.name != "CheeseCatBakery.x86_64" or not os.access(exe, os.X_OK):
        parser.error("Expected an executable Linux review build")
    # Never send events to the desktop from which the command was started.
    child = "from shop_input import exercise; from pathlib import Path; import sys; " \
            "exercise(Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3])"
    subprocess.run(["xvfb-run", "-a", "-s", "-screen 0 852x393x24", sys.executable,
                    "-c", child, str(exe), str(args.out.resolve()), args.mode],
                   cwd=Path(__file__).resolve().parent, check=True)


if __name__ == "__main__":
    main()
