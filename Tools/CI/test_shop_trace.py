"""Replay the recorded Linux shop visits and exercise torn, replayed and duplicated saves."""
import base64
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from shop_trace import SAVE, read_both, verify_payout, verify_receipt_frames, verify_recovery, verify_returns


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

    def test_resume_cannot_sell_one_bun_twice(self):
        self.rows[-1].update(sales=20, cash=38)
        with self.assertRaisesRegex(RuntimeError, "first sale"):
            verify_recovery(self.rows)
