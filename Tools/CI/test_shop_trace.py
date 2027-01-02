"""Replay the recorded Linux shop visits and exercise torn, replayed and duplicated saves."""
import base64
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from shop_trace import (SAVE, read_both, verify_break, verify_carry, verify_discount, verify_display, verify_invitation, verify_kitchen,
                        verify_ladder, verify_market, verify_mill, verify_payment, verify_payout, verify_purchase,
                        verify_receipt_choice, verify_receipt_frames, verify_recovery, verify_register, verify_returns,
                        verify_signs, verify_staffing, verify_supply, verify_ticket, verify_tray, verify_waiting)


class SnapshotTests(unittest.TestCase):
    def test_only_accept_one_profile_and_matching_complete_copies(self):
        with TemporaryDirectory() as work:
            root = Path(work)
            dest = root / "prefs"
            record = {"book": {"cash": 25}, "revision": 4}
            data = base64.b64encode(json.dumps(record).encode()).decode()
            prior = base64.b64encode(b'{"book":{"cash":40},"revision":3}').decode()
            primary = f'<pref name="{SAVE}">{data}</pref>'
            backup = f'<pref name="{SAVE}.backup">{data}</pref>'
            self.assertIsNone(read_both(root))
            for body in ("<pref", primary, primary + backup.replace(data, prior),
                         primary + primary + backup, (primary + backup).replace(data, "!!!!")):
                dest.write_text(f"<prefs>{body}</prefs>")
                self.assertIsNone(read_both(root))
            dest.write_text(f"<prefs>{primary}{backup}</prefs>")
            self.assertEqual(read_both(root), record)
            (root / "extra").mkdir()
            (root / "extra" / "prefs").write_text(dest.read_text())
            self.assertIsNone(read_both(root))


class ReturnTraceTests(unittest.TestCase):
    def setUp(self):
        self.directory = Path(__file__).resolve().parents[2] / "docs/renders/interface"
        self.evidence = json.loads((self.directory / "reopening.json").read_text(encoding="utf-8"))
        self.rows = self.evidence["events"]
        self.event = {row["label"]: row for row in self.rows}

    def test_actual_visits(self):
        verify_returns(self.rows)

    def test_closing_the_game_on_the_receipt_preserves_the_full_view(self):
        images = self.directory / "play"
        frames = [images / f"{n}.png" for n in ("three-start", "three-receipt", "four-start")]
        self.assertEqual(verify_receipt_frames(frames), self.evidence["receiptSHA256"])
        frames[-1] = images / "two-start.png"
        with self.assertRaisesRegex(RuntimeError, "Receipt changed on screen"):
            verify_receipt_frames(frames)

    def test_closing_the_receipt_does_not_settle_the_sale_again(self):
        closing = self.event["dismissed"]
        closing["cash"] += 10
        closing["sales"] += 10
        with self.assertRaisesRegex(RuntimeError, "cash changed"):
            verify_returns(self.rows)

    def test_missing_visit_or_stale_sale_cannot_complete_a_run(self):
        with self.assertRaisesRegex(RuntimeError, "Incomplete"):
            verify_returns(self.rows[:-1])
        sale = self.event["next-sale"]
        sale["revision"] = self.event["no-double-claim"]["revision"]
        with self.assertRaises(RuntimeError):
            verify_returns(self.rows)

    def test_offline_goods_cannot_be_paid_for_twice(self):
        seen = self.event["receipt-reopened"]
        seen["cash"] += 10
        seen["sales"] += 10  # balance still adds up
        with self.assertRaisesRegex(RuntimeError, "cash changed"):
            verify_returns(self.rows)

    def test_lost_stock_behind_an_unchanged_receipt(self):
        self.event["receipt-reopened"]["stock"][1] -= 1
        with self.assertRaisesRegex(RuntimeError, "stock changed"):
            verify_returns(self.rows)

    def test_price_of_prepaid_batch_cannot_be_deducted_a_second_time(self):
        seen = self.event["first-receipt"]
        seen["slip"]["costs"] += 15
        seen["materials"] += 15
        seen["cash"] -= 15
        with self.assertRaisesRegex(RuntimeError, "Unexpected settlement"):
            verify_returns(self.rows)

    def test_no_live_mission_credit_during_absence(self):
        self.event["first-receipt"]["missionProgress"] += 1
        with self.assertRaisesRegex(RuntimeError, "missionProgress"):
            verify_returns(self.rows)

    def test_repeat_payout_on_same_or_next_day(self):
        paid = self.event["reward"]
        for delta in (0, 1):
            again = dict(paid)
            if delta:
                again.update(day=paid["day"] + 1, opening=paid["cash"], materials=0, sales=0, missionGold=0)
            verify_payout(paid, again)
            again["cash"] += 8
            again["missionGold"] += 8
            with self.assertRaises(RuntimeError):
                verify_payout(paid, again)


class ReceiptChoiceTests(unittest.TestCase):
    def setUp(self):
        root = Path(__file__).resolve().parents[2] / "docs" / "renders" / "interface"
        self.high = json.loads((root / "historical.json").read_text(encoding="utf-8"))
        self.low = json.loads((root / "affordable.json").read_text(encoding="utf-8"))

    def test_same_shop_two_prices(self):
        verify_receipt_choice(self.high, False)
        verify_receipt_choice(self.low, True)
        for key in ("previous", "opening", "targets", "stock", "made", "cash", "sales", "menu", "price", "tags"):
            self.assertEqual(self.high[3][key], self.low[3][key], key)
        self.assertEqual(self.low[-1]["opening"] - self.high[-1]["opening"], 18)

    def test_one_click_must_not_change_the_ledger(self):
        for name in ("no-payment", "restored", "proposed"):
            with self.subTest(event=name), self.assertRaises(RuntimeError):
                rows = [dict(row, cash=row["cash"] + 12, sales=12) if row["event"] == name else row
                        for row in self.high]
                verify_receipt_choice(rows, False)

    def test_previous_order_and_current_quote_must_be_separate(self):
        with self.assertRaises(RuntimeError):
            verify_receipt_choice(self.low, False)
        with self.assertRaises(RuntimeError):
            verify_receipt_choice(self.high[:6] + self.high[7:], False)
        self.low[-3]["sold"][1] = 2
        with self.assertRaisesRegex(RuntimeError, "number of sales"):
            verify_receipt_choice(self.low, True)
        self.low[-3]["sold"][1] = 3
        self.low[4]["previous"]["refusedLimit"] = 10
        with self.assertRaises(RuntimeError):
            verify_receipt_choice(self.low, True)

    def test_what_the_next_guest_really_paid(self):
        for name, patch in [("posted", {"guests": 1}), ("first-outcome", {"skipTicket": True})]:
            with self.subTest(event=name), self.assertRaises(RuntimeError):
                rows = [dict(row, change={**row["change"], **patch}) if row["event"] == name else row
                        for row in self.low]
                verify_receipt_choice(rows, True)

    def test_extra_takings_do_not_skip_the_cost_of_replenishment(self):
        for patch in ({"yesterdayMaterials": 10}, {"yesterdaySales": 96}, {"yesterdayAdjustment": 8},
                      {"stock": self.low[0]["stock"]}, {"cash": 78, "opening": 78}):
            with self.subTest(fields=list(patch)), self.assertRaises(RuntimeError):
                verify_receipt_choice(self.low[:-1] + [{**self.low[-1], **patch}], True)


class SignTests(unittest.TestCase):
    def setUp(self):
        root = Path(__file__).resolve().parents[2] / "docs" / "renders" / "interface"
        self.rows = json.loads((root / "signs.json").read_text(encoding="utf-8"))

    def test_two_exits_have_distinct_headliners(self):
        verify_signs(self.rows)

    def test_closed_comparison_keeps_the_sign_and_history(self):
        for field in ("special", "previous"):
            with self.subTest(field=field), self.assertRaisesRegex(RuntimeError, "history"):
                verify_signs([{**r, field: 0} if i == 3 else r for i, r in enumerate(self.rows)])

    def test_restore_does_not_move_a_guest_or_pick_a_recipe(self):
        for key, value in (("ticket", 2), ("pinned", 1), ("visitTime", 0), ("automatic", True)):
            with self.subTest(key=key), self.assertRaisesRegex(RuntimeError, "recipe"):
                verify_signs([{**r, key: value} if i == 4 else r for i, r in enumerate(self.rows)])

    def test_no_payment_for_editing_the_sign(self):
        self.rows[2]["tips"] = 1
        with self.assertRaisesRegex(RuntimeError, "balance"):
            verify_signs(self.rows)

    def test_no_tip_or_second_sale_after_both_exits(self):
        for patch in ({"tips": 1}, {"sales": 11}, {"completed": 2}):
            with self.subTest(patch=patch), self.assertRaises(RuntimeError):
                verify_signs(self.rows[:-1] + [{**self.rows[-1], **patch}])


class RegisterTests(unittest.TestCase):
    def setUp(self):
        root = Path(__file__).resolve().parents[2] / "docs" / "renders" / "interface"
        self.rows = json.loads((root / "register.json").read_text(encoding="utf-8"))

    def test_only_compare_paused_saves(self):
        verify_register(self.rows)
        # An in-flight bake may have advanced since the last sale on the live HUD.
        self.rows[10]["remaining"] += 230
        verify_register(self.rows)

    def test_missing_baseline_or_preview_is_rejected(self):
        for index in (11, 12, 13, 14, 16):
            with self.subTest(step=index), self.assertRaisesRegex(RuntimeError, "comparison"):
                verify_register(self.rows[:index] + self.rows[index+1:])

    def test_no_ticking_clocks_baking_or_checkout_during_comparison(self):
        for field in ("visitTime", "remaining", "sales", "cash", "clerkSales", "count", "purchases", "ticket"):
            for index in (12, 13, 14, 15, 16, 17):
                with self.subTest(field=field, step=index), self.assertRaisesRegex(RuntimeError, field):
                    modified = list(self.rows)
                    row = self.rows[index]
                    modified[index] = {**row, field: row[field]+1}
                    verify_register(modified)

    def test_preview_or_decline_must_not_touch_the_save(self):
        for index in (13, 14, 16):
            with self.subTest(step=index), self.assertRaisesRegex(RuntimeError, "savedUtc"):
                row = self.rows[index]
                modified = list(self.rows)
                modified[index] = {**row, "savedUtc": row["savedUtc"]+1}
                verify_register(modified)

    def test_reject_silent_changes_to_employee(self):
        for field in ("duty", "worked", "fatigue", "breaks", "tasks"):
            with self.subTest(field=field), self.assertRaises(RuntimeError):
                worker = self.rows[15]["team"][0]
                worker[field] += 1
                try:
                    verify_register(self.rows)
                finally:
                    worker[field] -= 1

    def test_end_requires_a_new_paid_order(self):
        with self.assertRaisesRegex(RuntimeError, "sale"):
            verify_register(self.rows[:-1] + [{**self.rows[-2], "event": "next-charge"}])
        with self.assertRaisesRegex(RuntimeError, "balance"):
            verify_register(self.rows[:-1] + [{**self.rows[-1], "cash": self.rows[-1]["cash"] + 1}])


class TicketTests(unittest.TestCase):
    def setUp(self):
        root = Path(__file__).resolve().parents[2] / "docs" / "renders" / "interface"
        self.rows = json.loads((root / "ticket.json").read_text(encoding="utf-8"))

    def test_discount_and_new_tables_use_separate_actions(self):
        verify_ticket(self.rows)

    def test_reading_a_quote_never_sells_stock(self):
        self.rows[2]["stock"][1] -= 1
        with self.assertRaisesRegex(RuntimeError, "Cheese budget"):
            verify_ticket(self.rows)

    def test_just_one_discount_keeps_the_next_tag_and_the_wallet(self):
        self.rows[4]["tags"][1] = 100
        with self.assertRaisesRegex(RuntimeError, "reset the price"):
            verify_ticket(self.rows)

    def test_first_sale_cannot_also_buy_the_tables(self):
        self.rows[4].update(tables=True, purchases=30, cash=5)
        with self.assertRaisesRegex(RuntimeError, "different actions"):
            verify_ticket(self.rows)

    def test_new_order_must_recalculate_ingredient_costs(self):
        self.rows[6]["materials"] = 15
        self.rows[6]["cash"] = 53
        with self.assertRaisesRegex(RuntimeError, "Roll missing"):
            verify_ticket(self.rows)

    def test_sale_cannot_apply_twice(self):
        self.rows[4]["cash"] += 10
        with self.assertRaisesRegex(RuntimeError, "Cash or stock"):
            verify_ticket(self.rows)


class PaymentTests(unittest.TestCase):
    def setUp(self):
        root = Path(__file__).resolve().parents[2] / "docs" / "renders" / "interface"
        self.rows = json.loads((root / "payment.json").read_text(encoding="utf-8"))

    def test_one_explicit_confirmation(self):
        verify_payment(self.rows)

    def test_a_double_tap_charged_on_the_quote_or_hold(self):
        for index in (1, 2):
            with self.subTest(index=index), self.assertRaises(RuntimeError):
                rows = list(self.rows)
                rows[index] = {**rows[index], "cash": 10, "purchases": 30, "moreTables": True}
                verify_payment(rows)

    def test_rejected_payment_does_not_change_the_table_or_the_wallet(self):
        for field, value in (("cash", 10), ("moreTables", True), ("purchases", 30)):
            with self.subTest(field=field), self.assertRaises(RuntimeError):
                rows = list(self.rows)
                rows[3] = {**rows[3], field: value}
                verify_payment(rows)

    def test_no_phantom_table_free_upgrade_or_double_debit(self):
        for patch in ({"moreTables": False}, {"cash": 40}, {"purchases": 60},
                      {"cash": -20, "purchases": 60}, {"sales": 30, "cash": 40}):
            with self.subTest(patch=patch), self.assertRaises(RuntimeError):
                verify_payment(self.rows[:-1] + [{**self.rows[-1], **patch}])

    def test_skipped_hold_or_out_of_order_confirmation_is_not_a_pass(self):
        with self.assertRaises(RuntimeError):
            verify_payment(self.rows[:2] + self.rows[3:])
        self.rows[3], self.rows[4] = self.rows[4], self.rows[3]
        with self.assertRaises(RuntimeError):
            verify_payment(self.rows)


class LadderTests(unittest.TestCase):
    def setUp(self):
        root = Path(__file__).resolve().parents[2] / "docs" / "renders" / "interface"
        self.rows = json.loads((root / "ladder.json").read_text(encoding="utf-8"))
        self.at = {item["event"]: item for item in self.rows}

    def test_actual_no_gift_session(self):
        verify_ladder(self.rows)

    def test_reordered_or_missing_quote_and_stale_backup(self):
        with self.assertRaises(RuntimeError):
            verify_ladder(self.rows[:-1])
        with self.assertRaises(RuntimeError):
            verify_ladder([self.rows[0], *self.rows])
        self.at["oven-before"]["savedUtc"] = 1
        with self.assertRaisesRegex(RuntimeError, "Clock"):
            verify_ladder(self.rows)

    def test_both_ovens_cannot_charge_for_the_same_bread(self):
        self.at["both-ovens"]["dining"]["batch"]["bread"] = self.at["both-ovens"]["batch"]
        with self.assertRaisesRegex(RuntimeError, "Ovens"):
            verify_ladder(self.rows)

    def test_wrong_automatic_branch(self):
        self.at["park-enabled"]["automaticBranches"] = 1
        with self.assertRaisesRegex(RuntimeError, "switch"):
            verify_ladder(self.rows)

    def test_no_phantom_sale(self):
        self.at["station-supplied"]["takings"][1] = 0
        with self.assertRaisesRegex(RuntimeError, "receipt"):
            verify_ladder(self.rows)

    def test_no_extra_stock(self):
        self.at["finished"]["stock"][1] += 1
        with self.assertRaisesRegex(RuntimeError, "stock"):
            verify_ladder(self.rows)

    def test_tapping_a_ticket_does_not_add_another_payment(self):
        row = self.at["park-checked"]
        row["cash"] += row["lastPrice"]
        row["sales"] += row["lastPrice"]
        row["takings"][2] += row["lastPrice"]
        with self.assertRaisesRegex(RuntimeError, "cash"):
            verify_ladder(self.rows)

    def test_no_oversubscribed_showcase(self):
        row = self.at["finished"]
        row["stock"][1] += 10
        row["made"][1] += 10
        with self.assertRaisesRegex(RuntimeError, "Overfilled"):
            verify_ladder(self.rows)

    def test_window_tip_must_match_the_style(self):
        self.at["tea-tip"]["report"]["teas"] = 0
        with self.assertRaisesRegex(RuntimeError, "tip"):
            verify_ladder(self.rows)

    def test_reinstalling_an_owned_style_is_free(self):
        row = self.at["return-bought"]
        row["purchases"] += 650
        row["cash"] -= 650
        with self.assertRaisesRegex(RuntimeError, "investment|shift"):
            verify_ladder(self.rows)

    def test_no_hidden_award(self):
        self.at["clerk"]["visitGold"] = 5
        with self.assertRaisesRegex(RuntimeError, "award"):
            verify_ladder(self.rows)

    def test_one_charge_during_a_day_rollover(self):
        before = {"day": 17, "purchases": 30}
        after = {"day": 18, "yesterdayPurchases": 230, "purchases": 0}
        verify_purchase(before, after, 200)
        after["purchases"] = 200
        with self.assertRaisesRegex(RuntimeError, "wrong shift"):
            verify_purchase(before, after, 200)


class MarketTests(unittest.TestCase):
    def setUp(self):
        root = Path(__file__).resolve().parents[2] / "docs/renders/interface"
        self.rows = json.loads((root / "market.json").read_text(encoding="utf-8"))

    def test_only_new_orders_use_the_weekly_menu(self):
        verify_market(self.rows)

    def test_second_tap_cannot_reverse_the_choice(self):
        self.rows[4]["menu"] = 0
        with self.assertRaises(RuntimeError):
            verify_market(self.rows)

    def test_calendar_does_not_count_unpaid_stock(self):
        self.rows[7]["visits"]["festival"] += 1
        with self.assertRaises(RuntimeError):
            verify_market(self.rows)

    def test_no_double_award_even_with_a_balanced_till(self):
        self.rows[-1]["cash"] += 5
        self.rows[-1]["visitGold"] += 5
        with self.assertRaises(RuntimeError):
            verify_market(self.rows)

    def test_price_can_change_without_charging_for_another_batch(self):
        self.rows[2]["cash"] -= 5
        self.rows[2]["materials"] += 5
        with self.assertRaises(RuntimeError):
            verify_market(self.rows)


class DiscountTests(unittest.TestCase):
    def setUp(self):
        root = Path(__file__).resolve().parents[2] / "docs/renders/interface"
        self.once = json.loads((root / "once.json").read_text(encoding="utf-8"))
        self.reprice = json.loads((root / "reprice.json").read_text(encoding="utf-8"))

    def test_one_sale_and_a_new_price_tag_begin_with_the_same_payment(self):
        verify_discount(self.once, False)
        verify_discount(self.reprice, True)
        for field in ("sales", "materials", "stock", "sold", "cash", "completed"):
            self.assertEqual(self.once[4][field], self.reprice[4][field])
        self.assertEqual(self.reprice[-1]["sales"] - self.once[-1]["sales"], 10)

    def test_disallow_other_guest_in_the_quote(self):
        self.once[3]["visitTime"] += 500
        with self.assertRaisesRegex(RuntimeError, "visitTime"):
            verify_discount(self.once, False)

    def test_cannot_turn_one_discount_into_a_new_tag(self):
        self.once[4]["tags"][1] = 0
        with self.assertRaisesRegex(RuntimeError, "wrong price"):
            verify_discount(self.once, False)

    def test_cannot_receive_twice(self):
        self.reprice[4]["sales"] += 10
        with self.assertRaisesRegex(RuntimeError, "payment"):
            verify_discount(self.reprice, True)

    def test_no_sample_before_next_ticket(self):
        self.reprice[4]["change"]["guests"] = 1
        with self.assertRaisesRegex(RuntimeError, "old ticket"):
            verify_discount(self.reprice, True)

    def test_next_guest_cannot_leave_with_a_free_loaf(self):
        self.once[-1]["stock"][1] -= 1
        with self.assertRaisesRegex(RuntimeError, "stock"):
            verify_discount(self.once, False)


class DisplayCaseTests(unittest.TestCase):
    def setUp(self):
        root = Path(__file__).resolve().parents[2] / "docs/renders/interface"
        self.shelf = json.loads((root / "shelf.json").read_text(encoding="utf-8"))
        self.mill = json.loads((root / "mill.json").read_text(encoding="utf-8"))

    def test_cancel_then_change_just_one_goal_while_baking(self):
        verify_display(self.shelf)

    def test_cannot_buy_an_upgrade_from_the_target_page(self):
        self.shelf[4].update(purchases=45, equipment=1)
        with self.assertRaisesRegex(RuntimeError, "Unintended upgrade"):
            verify_display(self.shelf)

    def test_cannot_apply_a_cancelled_goal(self):
        self.shelf[3]["targets"][2] = 3
        with self.assertRaisesRegex(RuntimeError, "Wrong target"):
            verify_display(self.shelf)

    def test_cannot_drop_a_paid_tray_when_changing_goals(self):
        self.shelf[4]["count"] = 0
        with self.assertRaisesRegex(RuntimeError, "Paid dough"):
            verify_display(self.shelf)

    def test_one_paid_tray_then_one_free_loaf_after_installation(self):
        verify_mill(self.mill)

    def test_cannot_charge_for_the_sample(self):
        self.mill[-1].update(materials=10, cash=5)
        with self.assertRaisesRegex(RuntimeError, "Unexpected mill payment"):
            verify_mill(self.mill)

    def test_cannot_claim_extra_loaves(self):
        self.mill[8]["count"] = 3
        with self.assertRaisesRegex(RuntimeError, "Wrong tray"):
            verify_mill(self.mill)

    def test_cannot_count_a_different_customer(self):
        self.mill[-1].update(completed=3)
        with self.assertRaisesRegex(RuntimeError, "Wrong loaf or guest"):
            verify_mill(self.mill)

    def test_cannot_overwrite_the_requested_bread(self):
        self.mill[-1]["substituted"] = 0
        with self.assertRaisesRegex(RuntimeError, "Missing substitute"):
            verify_mill(self.mill)


class WaitingTests(unittest.TestCase):
    def setUp(self):
        path = Path(__file__).resolve().parents[2] / "docs/renders/interface/waiting.json"
        self.rows = json.loads(path.read_text(encoding="utf-8"))
        self.at = {r["event"]: r for r in self.rows}

    def test_one_automation_target_one_paid_tray_one_waiting_guest(self):
        verify_waiting(self.rows)

    def test_cannot_charge_for_a_slider_change(self):
        self.at["preview"].update(cash=30, materials=10)
        with self.assertRaisesRegex(RuntimeError, "timing or amount"):
            verify_waiting(self.rows)

    def test_cannot_reopen_all_goals(self):
        self.at["one"]["targets"][2] = 2
        with self.assertRaisesRegex(RuntimeError, "Wrong order goal"):
            verify_waiting(self.rows)

    def test_cannot_replace_the_guest_to_make_the_sale(self):
        self.at["sale"].update(completed=2)
        with self.assertRaisesRegex(RuntimeError, "timing or amount"):
            verify_waiting(self.rows)

    def test_cannot_sneak_in_a_second_batch(self):
        self.at["baking"].update(count=2)
        with self.assertRaisesRegex(RuntimeError, "Wrong tray"):
            verify_waiting(self.rows)

    def test_cannot_add_an_extra_cheese_without_paying(self):
        self.at["sale"]["made"][1] += 1
        with self.assertRaisesRegex(RuntimeError, "duplicate batch"):
            verify_waiting(self.rows)

    def test_no_manual_checkout_mixed_into_the_sale(self):
        self.at["sale"]["report"]["assists"] = 1
        with self.assertRaisesRegex(RuntimeError, "sold by hand"):
            verify_waiting(self.rows)


class SupplyTests(unittest.TestCase):
    def setUp(self):
        root = Path(__file__).resolve().parents[2] / "docs/renders/interface"
        self.sparse, self.stocked = (json.loads((root / f"{name}.json").read_text(encoding="utf8"))
                                     for name in ("sparse", "stocked"))
        self.at = {r["event"]: r for r in self.stocked}

    def test_two_complete_days_with_only_one_goal_changed(self):
        verify_supply(self.sparse, False)
        verify_supply(self.stocked, True)
        a = next(r for r in self.sparse if r["event"] == "cancelled")
        self.assertEqual(a, self.at["cancelled"])
        self.assertEqual(self.stocked[-1]["sales"] - self.sparse[-1]["sales"], 42)

    def test_cancel_does_not_save_or_start_a_tray(self):
        self.at["cancelled"]["targets"][2] = 2
        with self.assertRaisesRegex(RuntimeError, "prices or targets"):
            verify_supply(self.stocked, True)

    def test_must_apply_separately_and_leave_the_menu_alone(self):
        self.at["applied"]["menu"] = 0
        with self.assertRaisesRegex(RuntimeError, "Wrong day or menu"):
            verify_supply(self.stocked, True)

    def test_adjusting_one_target_cannot_change_another(self):
        self.at["applied"]["targets"][3] = 1
        with self.assertRaisesRegex(RuntimeError, "unrelated"):
            verify_supply(self.stocked, True)

    def test_preview_cannot_move_the_oven_or_invent_a_guest(self):
        self.at["trial"]["step"] += 1
        with self.assertRaisesRegex(RuntimeError, "step changed"):
            verify_supply(self.stocked, True)

    def test_skipping_a_lost_guest_invalidates_the_pair(self):
        with self.assertRaisesRegex(RuntimeError, "every guest"):
            verify_supply([r for r in self.sparse if r["event"] != "roll-5"], False)

    def test_first_four_do_not_include_later_checkouts(self):
        self.at["total"]["change"]["receipts"] += 14
        with self.assertRaisesRegex(RuntimeError, "change changed"):
            verify_supply(self.stocked, True)

    def test_lower_price_is_not_a_refill(self):
        self.at["next-3"]["tags"] = [0, 0, 70] + [0] * 7
        with self.assertRaisesRegex(RuntimeError, "prices or targets"):
            verify_supply(self.stocked, True)

    def test_cannot_credit_an_extra_drink(self):
        self.at["next-5"]["report"].update(cups=1, drinks=4)
        with self.assertRaisesRegex(RuntimeError, "Missing checkout"):
            verify_supply(self.stocked, True)

    def test_swapping_day_two_customers_invalidates_the_pair(self):
        i = self.stocked.index(self.at["next-4"])
        self.stocked[i], self.stocked[i+1] = self.stocked[i+1], self.stocked[i]
        with self.assertRaisesRegex(RuntimeError, "every guest"):
            verify_supply(self.stocked, True)

    def test_a_report_cannot_hide_two_sales_for_one_guest(self):
        self.at["next-5"].update(sales=self.at["next-5"]["sales"] + 14, cash=self.at["next-5"]["cash"] + 14)
        with self.assertRaisesRegex(RuntimeError, "Wrong price"):
            verify_supply(self.stocked, True)


class PriceRecoveryTests(unittest.TestCase):
    def setUp(self):
        path = Path(__file__).resolve().parents[2] / "docs/renders/interface/recovery.json"
        self.rows = json.loads(path.read_text(encoding="utf8"))

    def test_dragging_targets_and_changing_both_tags_does_not_charge(self):
        verify_recovery(self.rows)

    def test_target_preview_spent_money(self):
        self.rows[0].update(cash=33, materials=7)
        with self.assertRaisesRegex(RuntimeError, "before baking"):
            verify_recovery(self.rows)

    def test_undo_cannot_change_the_other_bread_or_sell_any_stock(self):
        for field, value in (("tags", [0, 0, 0]), ("targets", [0, 3, 2]),
                             ("stock", [0, 2, 1]), ("sales", 10)):
            with self.subTest(field=field):
                row = self.rows[-2]
                before = row[field]
                row[field] = value
                with self.assertRaises(RuntimeError):
                    verify_recovery(self.rows)
                row[field] = before

    def test_four_guests_are_not_four_cheese_orders(self):
        self.rows[-3]["change"].update(orders=4, tooDear=4)
        with self.assertRaisesRegex(RuntimeError, "unmet"):
            verify_recovery(self.rows)

    def test_skipped_ticket_moves_the_recovery_to_the_next_day(self):
        self.rows[3]["change"]["skipTicket"] = True
        for i, row in enumerate(self.rows[4:8], 2):
            row["completed"] = i
            row["change"].update(orders=(i-1)//2, tooDear=(i-1)//2)
        self.rows[-2]["completed"] = 5
        sale = self.rows[-1]
        sale.update(day=2, completed=1, opening=18, cash=28, materials=0,
                    yesterdayMaterials=22, yesterdaySales=0)
        verify_recovery(self.rows)
        sale.update(cash=23, materials=5)
        verify_recovery(self.rows)
        for field, value in (("day", 3), ("completed", 2), ("yesterdaySales", 10),
                             ("opening", 40), ("yesterdayMaterials", 0), ("materials", 27),
                             ("cash", 28)):
            with self.subTest(field=field):
                previous = sale[field]
                sale[field] = value
                with self.assertRaises(RuntimeError):
                    verify_recovery(self.rows)
                sale[field] = previous

    def test_resume_cannot_sell_one_bun_twice(self):
        self.rows[-1].update(sales=20, cash=38)
        with self.assertRaisesRegex(RuntimeError, "first sale"):
            verify_recovery(self.rows)


class PickupTests(unittest.TestCase):
    def setUp(self):
        path = Path(__file__).resolve().parents[2] / "docs/renders/interface/carry.json"
        self.rows = json.loads(path.read_text(encoding="utf-8"))
        self.at = {r["event"]: r for r in self.rows}

    def test_spend_once_on_the_board_and_once_at_checkout(self):
        verify_carry(self.rows)

    def test_no_refill_after_the_second_bell(self):
        self.at["own-bell"]["automatic"] = True
        with self.assertRaisesRegex(RuntimeError, "Unexpected refill"):
            verify_carry(self.rows)

    def test_cannot_collect_practice_before_a_tray_arrives(self):
        self.at["first-tray"]["team"][0]["practice"]["shelf"] += 1
        with self.assertRaisesRegex(RuntimeError, "Extra worker credit"):
            verify_carry(self.rows)

    def test_picking_up_ingredients_cannot_charge_a_second_batch(self):
        b = self.at["first-ingredients"]
        b["materials"] += 5
        b["cash"] -= 5
        with self.assertRaisesRegex(RuntimeError, "materials changed"):
            verify_carry(self.rows)

    def test_unrelated_bread_does_not_cover_the_order(self):
        self.at["first-ingredients"]["bowl"]["flour"] += 1
        with self.assertRaisesRegex(RuntimeError, "Wrong ingredients"):
            verify_carry(self.rows)

    def test_no_duplicate_oven_pickup(self):
        self.at["own-tray"]["delivery"]["count"] += 1
        with self.assertRaisesRegex(RuntimeError, "Wrong tray in transit"):
            verify_carry(self.rows)

    def test_paid_tray_cannot_disappear_on_duty_switch(self):
        self.at["shelf-duty"]["batch"] = 0
        with self.assertRaisesRegex(RuntimeError, "batch changed"):
            verify_carry(self.rows)

    def test_no_stock_before_shelf(self):
        self.at["own-tray"]["stock"][1] += 1
        with self.assertRaisesRegex(RuntimeError, "Lost or duplicated stock"):
            verify_carry(self.rows)

    def test_shelf_without_sale_is_not_a_checkout(self):
        paid, shelf = self.at["fresh-checkout"], self.at["own-shelf"]
        for k in ("sales", "cash", "materials", "completed", "stock", "sold"):
            paid[k] = shelf[k]
        with self.assertRaisesRegex(RuntimeError, "No new sale"):
            verify_carry(self.rows)


class RotationTests(unittest.TestCase):
    def setUp(self):
        path = Path(__file__).resolve().parents[2] / "docs/renders/interface/rotation.json"
        self.rows = json.loads(path.read_text(encoding="utf-8"))

    def test_hiring_break_and_return_on_the_same_book(self):
        verify_break(self.rows)

    def test_opening_calendar_does_not_assign_a_job(self):
        self.rows[-5]["team"][0]["duty"] = 5
        with self.assertRaisesRegex(RuntimeError, "Wrong employee duty"):
            verify_break(self.rows)

    def test_a_rest_cannot_earn_register_stamps(self):
        self.rows[-3]["team"][0]["practice"]["register"] += 1
        with self.assertRaisesRegex(RuntimeError, "Extra practice"):
            verify_break(self.rows)

    def test_a_rest_cannot_add_billable_time(self):
        self.rows[-3]["team"][0]["worked"] += 1000
        with self.assertRaisesRegex(RuntimeError, "worked|Worked"):
            verify_break(self.rows)

    def test_zero_fatigue_is_required_before_the_ready_card(self):
        self.rows[-3]["team"][0]["fatigue"] = 1
        with self.assertRaisesRegex(RuntimeError, "did not clear"):
            verify_break(self.rows)

    def test_assigning_the_register_is_not_a_sale(self):
        self.rows[-1]["clerkSales"] = 0
        with self.assertRaisesRegex(RuntimeError, "No new checkout"):
            verify_break(self.rows)


class InvitationTests(unittest.TestCase):
    def setUp(self):
        directory = Path(__file__).resolve().parents[2] / "docs/renders/interface"
        self.cheese = json.loads((directory / "letter.json").read_text(encoding="utf-8"))
        self.other = json.loads((directory / "croissant.json").read_text(encoding="utf-8"))

    def test_same_menu_two_possible_replies_and_a_paid_installation(self):
        verify_invitation(self.cheese, False)
        verify_invitation(self.other, True)
        for i in (5, 10):
            for key in ("stock", "sold", "materials", "purchases", "completed"):
                self.assertEqual(self.cheese[i][key], self.other[i][key], key)
        self.assertEqual((54, 56), (self.cheese[-1]["cash"], self.other[-1]["cash"]))

    def test_only_a_sale_can_add_a_tip_after_replying(self):
        # PlayerPrefs can be sampled on either side of the first checkout.
        # Exercise both timings even if a new recording hits the same side twice.
        for settled in (False, True):
            with self.subTest(settled=settled):
                rows = self.other.copy()
                accept = dict(rows[7] if settled else rows[5], event="accepted")
                if not settled:
                    accept["post"] = dict(elapsed=0, issue=1, left=4, tip=3, bread=2)
                rows[6] = accept
                self.assertEqual(3 if settled else 4, accept["post"]["left"])
                self.assertEqual(3 if settled else 0, accept["report"]["neighbour"])
                verify_invitation(rows, True)
        self.cheese[6]["cash"] += 2
        self.cheese[6]["sales"] += 2
        self.cheese[6]["report"]["neighbour"] = 2
        with self.assertRaisesRegex(RuntimeError, "matching sale"):
            verify_invitation(self.cheese, False)

    def test_no_bonuses_for_the_other_loaf(self):
        self.cheese[7]["report"]["neighbour"] += 2
        self.cheese[7]["cash"] += 2
        self.cheese[7]["sales"] += 2
        with self.assertRaisesRegex(RuntimeError, "matching sale"):
            verify_invitation(self.cheese, False)

    def test_each_sale_consumes_a_turn_and_the_fourth_clears_the_offer(self):
        self.cheese[7]["post"]["left"] += 1
        with self.assertRaisesRegex(RuntimeError, "checkouts"):
            verify_invitation(self.cheese, False)
        self.other[8]["post"].update(tip=3, bread=2)
        with self.assertRaisesRegex(RuntimeError, "expired"):
            verify_invitation(self.other, True)

    def test_reopening_the_ledger_cannot_send_a_second_letter(self):
        self.other[7]["post"]["issue"] += 1
        with self.assertRaisesRegex(RuntimeError, "Extra letter"):
            verify_invitation(self.other, True)

    def test_target_is_cleared_only_when_the_cabinet_is_installed(self):
        self.cheese[9]["investment"] = 0
        self.other[-1]["investment"] = 1
        for rows, other in ((self.cheese, False), (self.other, True)):
            with self.assertRaisesRegex(RuntimeError, "cost or target"):
                verify_invitation(rows, other)

    def test_purchase_has_a_single_debit_even_though_the_till_animates(self):
        self.cheese[-1]["purchases"] += 45
        self.cheese[-1]["cash"] -= 45
        with self.assertRaisesRegex(RuntimeError, "cabinet cost"):
            verify_invitation(self.cheese, False)


class PlayerJourneyTests(unittest.TestCase):
    def setUp(self):
        directory = Path(__file__).resolve().parents[2] / "docs/renders/interface"
        self.tray = json.loads((directory / "kitchen.json").read_text(encoding="utf-8"))
        self.staff = json.loads((directory / "staffing.json").read_text(encoding="utf-8"))
        self.hand = json.loads((directory / "handheld/trays/tray.json").read_text(encoding="utf-8"))

    def test_hand_pickup_spends_nothing_until_the_board(self):
        verify_tray(self.hand)

    def test_manual_choice_cannot_change_automatic_refill(self):
        self.hand[0]["targets"][1] = 1
        with self.assertRaisesRegex(RuntimeError, "policy"):
            verify_tray(self.hand)

    def test_next_guest_cannot_reuse_the_first_ratio(self):
        self.hand[7]["bowl"]["flour"] = 1
        with self.assertRaisesRegex(RuntimeError, "ingredients"):
            verify_tray(self.hand)

    def test_do_not_charge_for_the_walk_or_a_second_time_at_the_oven(self):
        for at in (1, 9):
            with self.subTest(at=at):
                original = self.hand[at]
                self.hand[at] = dict(original, materials=original["materials"] + 5, cash=original["cash"] - 5)
                with self.assertRaisesRegex(RuntimeError, "charge"):
                    verify_tray(self.hand)
                self.hand[at] = original

    def test_sale_must_consume_exactly_the_selected_loaf(self):
        self.hand[-1]["stock"][2] += 1
        with self.assertRaisesRegex(RuntimeError, "stock"):
            verify_tray(self.hand)

    def test_cancel_change_and_bake_once(self):
        verify_kitchen(self.tray)

    def test_dismissing_the_proposal_cannot_return_flour(self):
        self.tray[1]["bowl"]["flour"] -= 1
        with self.assertRaisesRegex(RuntimeError, "bowl"):
            verify_kitchen(self.tray)

    def test_no_second_debit_when_collecting_the_tray(self):
        self.tray[-2].update(cash=10, materials=30)
        with self.assertRaisesRegex(RuntimeError, "charge"):
            verify_kitchen(self.tray)

    def test_only_two_buns_remain_after_the_sale(self):
        self.tray[-1]["stock"][1] += 1
        with self.assertRaisesRegex(RuntimeError, "stock"):
            verify_kitchen(self.tray)

    def test_live_ingredients_before_the_quote_are_not_a_hiring_fee(self):
        self.assertGreater(self.staff[8]["materials"], self.staff[7]["materials"])
        verify_staffing(self.staff)

    def test_correct_balance_cannot_hide_a_second_purchase(self):
        purchase = self.staff[2]
        purchase["purchases"] += 5
        purchase["cash"] -= 5
        with self.assertRaisesRegex(RuntimeError, "charge for tables"):
            verify_staffing(self.staff)

    def test_drag_must_change_the_existing_cats_job(self):
        self.staff[-2]["team"][0]["duty"] = 1
        with self.assertRaisesRegex(RuntimeError, "duty"):
            verify_staffing(self.staff)

    def test_drag_cannot_create_paid_work(self):
        self.staff[-2]["team"][0]["practice"]["register"] += 2
        with self.assertRaisesRegex(RuntimeError, "matching checkout"):
            verify_staffing(self.staff)
