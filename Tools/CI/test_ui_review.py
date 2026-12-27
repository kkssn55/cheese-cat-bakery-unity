import csv
import math
import struct
import tempfile
import unittest
import zlib
from pathlib import Path
from unittest import mock

import ios_launch
import ui_review


class TicketTests(unittest.TestCase):
    def test_ticket_scale_and_outward_rounding(self):
        for screen, size in [((640, 360), (213, 66)), ((852, 393), (212, 66)), ((1920, 1080), (347, 102))]:
            ui_review.check_bubble_crop(size, screen)

    def test_missing_edges_and_unrelated_crops_are_rejected(self):
        for size in [(211, 66), (214, 66), (212, 64), (212, 67), (182, 64), (640, 360)]:
            with self.subTest(size=size), self.assertRaisesRegex(ValueError, "crop"):
                ui_review.check_bubble_crop(size, (640, 360))


class ScreenTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.source = self.root / "player"
        self.source.mkdir()
        self.out = self.root / "gallery"
        self.row = dict(file="options.png", width=1920, height=1080, page="Options", minTouchPt=56,
                        minText=18, gap=16, density=1, scale=1, contrast=4.5, controls=3, primaries=1, labels=3)
        self.expected = ["options.png\tOptions"]

        def chunk(key, value):
            return struct.pack(">I", len(value)) + key + value + struct.pack(">I", zlib.crc32(key + value))

        header = struct.pack(">2I5B", 1920, 1080, 8, 2, 0, 0, 0)
        self.png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(
            bytes((1920 * 3 + 1) * 1080))) + chunk(b"IEND", b"")
        (self.source / "options.png").write_bytes(self.png)
        self.write(self.row)

    def write(self, *rows):
        (self.source / "complete.txt").write_text(str(len(rows)))
        with (self.source / "screens.tsv").open("w", newline="") as table:
            writer = csv.DictWriter(table, self.row.keys(), delimiter="\t")
            writer.writeheader()
            writer.writerows(rows)

    def test_only_whole_frames_are_exported(self):
        (self.source / "V5Posted.json").write_text("{}")
        (self.source / "crop.png").write_bytes(self.png)
        ui_review.collect(self.source, self.out, self.expected)
        self.assertEqual({p.name for p in self.out.iterdir()}, {"options.png", "screens.tsv", "complete.txt"})

    def test_reject_repeat_missing_and_out_of_order_screens(self):
        self.write(self.row, self.row)
        with self.assertRaisesRegex(ValueError, "repeated"):
            ui_review.validate(self.source, self.expected)
        self.write(self.row)
        with self.assertRaisesRegex(ValueError, "coverage"):
            ui_review.validate(self.source, list(reversed(self.expected + ["other.png\tBook"])))
        (self.source / "complete.txt").write_text("2")
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            ui_review.validate(self.source, self.expected)

    def test_limits_are_inclusive_and_fail_closed(self):
        for key, value in dict(minTouchPt=55.99, minText=17.99, contrast=4.499, primaries=2, labels=0,
                               controls=0, density=math.nan, gap=15.99, scale=.99, width=1919,
                               file="../options.png").items():
            with self.subTest(key=key), self.assertRaises(ValueError):
                ui_review.check_screen(dict(self.row, **{key: value}), self.source)

    def test_single_button_has_no_neighbour(self):
        self.write(dict(self.row, controls=1, gap="-"))
        ui_review.validate(self.source, self.expected)

    def test_reject_truncated_screen(self):
        (self.source / "options.png").write_bytes(self.png[:-1])
        with self.assertRaisesRegex(ValueError, "complete PNG"):
            ui_review.validate(self.source, self.expected)


class InterfaceLaunchTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.directory = self.root / "Documents" / "BakeryInterfaceReview"
        self.directory.parent.mkdir()
        self.book = ios_launch.Checkpoint(14, 1234, 56)

    def test_existing_marker_is_never_reused(self):
        self.directory.mkdir()
        with mock.patch.object(ios_launch, "simctl", return_value=str(self.root)):
            with self.assertRaisesRegex(ValueError, "fresh simulator"):
                ios_launch.expect_interface("sim", self.root, "iphone")
        self.assertTrue(self.directory.exists())

    def run_review(self, *, fault=False, changed=False):
        def start():
            self.assertTrue((self.directory / "V1Posted.json").is_file())
            self.assertTrue((self.directory / "V5Posted.json").is_file())
            (self.directory / ("error.txt" if fault else "complete.txt")).write_text("failed" if fault else "154")
            return 55

        with mock.patch.object(ios_launch, "simctl", return_value=str(self.root)) as simctl, \
                mock.patch.object(ios_launch.App, "start", side_effect=start), \
                mock.patch.object(ios_launch.App, "alive", return_value=True), \
                mock.patch.object(ios_launch.App, "shot"), \
                mock.patch.object(ios_launch.App, "checkpoint", side_effect=[
                    self.book, ios_launch.Checkpoint(15, 1235, 56) if changed else self.book]), \
                mock.patch.object(ui_review, "collect") as collect:
            ios_launch.expect_interface("sim", self.root, "iphone")
            collect.assert_called_once_with(self.directory, self.root / "interface")
            simctl.assert_called_once_with("get_app_container", "sim", ios_launch.APP_ID, "data")

    def test_only_fixtures_are_installed(self):
        self.run_review()
        self.assertFalse(self.directory.exists())

    def test_failed_player_check_is_reported(self):
        with self.assertRaisesRegex(ValueError, "failed"):
            self.run_review(fault=True)
        self.assertFalse(self.directory.exists())

    def test_live_save_must_not_change(self):
        with self.assertRaisesRegex(ValueError, "changed the saved game"):
            self.run_review(changed=True)
        self.assertFalse(self.directory.exists())


if __name__ == "__main__":
    unittest.main()
