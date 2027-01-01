import csv
import hashlib
import math
import os
import re
import struct
import tempfile
import unittest
import zipfile
import zlib
from pathlib import Path
from unittest import mock

import compare_interface
import ios_launch
import ui_review
import ui_sheets


class CoverageTests(unittest.TestCase):
    def test_no_shop_page_lost_from_both_review_runs(self):
        # Comparing two runs cannot detect a page left out of both.
        folder = Path(__file__).resolve().parent
        hud = (folder.parents[1] / "Assets/Scripts/Atelier/BakeryHud.cs").read_text(encoding="utf-8")
        pages = re.search(r"\benum\s+Page\s*\{([^}]+)\}", hud)
        self.assertIsNotNone(pages)
        expected = {name.strip() for name in pages[1].split(",") if name.strip()}
        states = (folder / "ui_states.tsv").read_text(encoding="utf-8").splitlines()
        self.assertEqual({s.split("\t")[1] for s in states}, expected | {"Rush"})
        self.assertEqual(len({s.split("\t")[0] for s in states}), len(states))


class ScreenSheetsTests(unittest.TestCase):
    def setUp(self):
        self.paper = [{"번호": "1", "파일": "ui.png", "화면": "음량 30%"}]
        self.rows = [dict(file="ui.png", page="Options", size=wh,
                          minTouchPt="56", minText="19.2", contrast="5.22") for wh in ui_sheets.SIZES]
        self.states = ["ui.png\tOptions"]

    def test_order_comes_from_the_screen_manifest_and_the_requested_resolutions(self):
        combined = [dict(self.rows[0], size="2360x1640"), self.rows[1], self.rows[0]]
        sheets = ui_sheets.paired(combined, self.paper, self.states)
        self.assertEqual(sheets, [(1, "음량 30%", self.rows)])
        self.assertEqual(ui_sheets.type_line(sheets[0][1], 2, 3, 20)[-1], "음량 30%%")

    def test_missing_duplicate_or_mislabeled_measurements_cannot_be_published(self):
        for records in (self.rows[1:], self.rows * 2, [self.rows[0], dict(self.rows[1], page="Floor")],
                        [dict(self.rows[0], minText="nan"), self.rows[1]]):
            with self.subTest(records=records), self.assertRaises(ValueError):
                ui_sheets.paired(records, self.paper, self.states)
        for header in ({"화면": "%[filename]"}, {"화면": "   "}, {"파일": "2.png"}, {"번호": "3"}):
            with self.subTest(header=header), self.assertRaises(ValueError):
                ui_sheets.paired(self.rows, [{**self.paper[0], **header}], self.states)

    def test_two_archives_with_the_same_filenames_cannot_exchange_pixels(self):
        with tempfile.TemporaryDirectory() as d:
            original = Path(d) / "pictures.zip"
            frame = Path(d) / "ui.png"
            with zipfile.ZipFile(original, "w") as z:
                z.writestr("ui.png", b"first frame")
            with zipfile.ZipFile(original) as z:
                ui_sheets.checked_frame(z, dict(self.rows[0], sha256=hashlib.sha256(b"first frame").hexdigest()),
                                        frame)
                self.assertEqual(frame.read_bytes(), b"first frame")
                with self.assertRaisesRegex(ValueError, "does not belong"):
                    ui_sheets.checked_frame(z, dict(self.rows[1], sha256=hashlib.sha256(b"other frame").hexdigest()),
                                            frame)


class TicketTests(unittest.TestCase):
    def test_ticket_scale_and_outward_rounding(self):
        for screen, size in [((640, 360), (213, 66)), ((852, 393), (212, 66)), ((1920, 1080), (347, 102))]:
            ui_review.check_bubble_crop(size, screen)

    def test_tablet_ticket_includes_space_for_the_whole_bread(self):
        ui_review.check_bubble_crop((250, 76), (1024, 768))
        with self.assertRaisesRegex(ValueError, "crop"):
            ui_review.check_bubble_crop((217, 66), (1024, 768))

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
                        minText=18, gap=16, density=1, scale=1, contrast=4.5, controls=3, primaries=1, labels=3,
                        panels=1, dialogues=0, cards=1, selected=1, surfaces=6, art=4, close=1,
                        safeLeft=0, safeTop=0, safeBottom=0, safeRight=0, weakest="주문 at 900,550")
        self.contacts = ("Mute music:on:9:150.000:75.000:168.000:56.000|"
                         "Switch sound:on:9:334.000:75.000:200.000:56.000|"
                         "Preview music:off:9:550.000:75.000:86.000:56.000")
        self.skins = ("Mute music:Card:1:Mint500:Cheese600|Switch sound:Card:0:Cream50:Cocoa300|"
                      "Preview music:Primary:0:Cheese400:Cheese600")
        self.expected = ["options.png\tOptions"]
        self.taps = self.source / "response.tsv"
        self.baseline = ("button\tcallbackMs\treadbackMs\tchanged\tpixels\n"
                         + "Options\t1.0200\t18.0100\t53\t81\n" * 12
                         + "Close page\t0.2300\t120.0050\t16\t81\n" * 12)
        self.taps.write_text(self.baseline)
        self.order_taps = ("button\tcallbackMs\treadbackMs\tchanged\tpixels\tendOfFrameMs\n" +
                           "".join(f"{key}\t1.0200\t120.0050\t53\t81\t15.0000\n" * 12 for key in
                                   ("Options", "Close page", "Recipes", "Batch", "Recipe Croissant", "Quantity 1")))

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
        self.row["contacts"] = self.contacts
        self.write(self.row)
        with self.assertRaisesRegex(ValueError, "Missing control print map"):
            ui_review.collect(self.source, self.out, self.expected)
        self.row["skins"] = self.skins
        self.write(self.row)
        with self.assertRaisesRegex(ValueError, "Incomplete tap"):
            ui_review.collect(self.source, self.out, self.expected)
        self.taps.write_text(self.order_taps)
        ui_review.collect(self.source, self.out, self.expected)
        self.assertEqual((self.out / "response.tsv").read_text(), self.order_taps)
        self.assertEqual({p.name for p in self.out.iterdir()}, {"options.png", "screens.tsv", "complete.txt", "response.tsv"})

    def test_hit_locations_are_measured_independently_of_the_minimum(self):
        base = dict(self.row, contacts=self.contacts)
        expected = {"Mute music": ("on", 150, 75, 168, 56), "Switch sound": ("on", 334, 75, 200, 56),
                    "Preview music": ("off", 550, 75, 86, 56)}
        self.assertEqual(ui_review.contact_map(base), expected)
        for old, new in (("on:9", "on:8"), ("off:9", "off:0"), ("off:9", "pass:0"), ("on:9", "on:99"),
                         ("56.000", "55.000"), ("75.000", "47.000"), ("75.000", "nan"),
                         ("550.000", "1830.000"), ("334.000", "333.000"),
                         ("Preview music", "Mute music"), ("Mute music", "Mute music<")):
            with self.subTest(damage=new), self.assertRaises(ValueError):
                ui_review.contact_map(dict(base, contacts=self.contacts.replace(old, new, 1)))
        for change in (dict(controls=4), dict(minTouchPt=58), dict(gap=18), dict(contacts=""),
                       dict(safeLeft=104), dict(density=2), dict(contacts=None)):
            with self.subTest(change=change), self.assertRaises(ValueError):
                ui_review.contact_map(dict(base, **change))

    def test_touchless_date_is_confined_to_the_legacy_kitchen(self):
        legacy = dict(self.row, file="bakery/01-kitchen.png", page="Floor",
                      contacts=self.contacts.replace("Mute music:on:9", "Calendar:pass:0"))
        self.assertEqual(ui_review.contact_map(legacy)["Calendar"][0], "pass")
        for change in (dict(file="interface/ui-start.png"), dict(page="Options"),
                       dict(contacts=legacy["contacts"].replace("pass:0", "on:9"))):
            with self.subTest(change=change), self.assertRaises(ValueError):
                ui_review.contact_map(dict(legacy, **change))

    def test_a_new_run_cannot_skip_touch_tests_but_historical_captures_still_open(self):
        self.assertEqual(len(ui_review.validate(self.source, self.expected)), 1)
        with self.assertRaisesRegex(ValueError, "Missing touch map"):
            ui_review.collect(self.source, self.out, self.expected)

    def test_prints_match_by_name_even_if_the_selected_card_moves(self):
        sample, = compare_interface.measurements(self.source, (1920, 1080), self.expected)
        left = dict(sample, contacts=self.contacts, skins=self.skins, cards="2")
        right = dict(left, size="2622x1206", skins="|".join(reversed(self.skins.split("|"))))
        pair = compare_interface.compare([left], [right])
        self.assertEqual(pair[0]["skins"], pair[1]["skins"])
        compare_interface.save(pair, self.root / "pair.tsv")
        with (self.root / "pair.tsv").open() as f:
            self.assertEqual(list(csv.DictReader(f, delimiter="\t")), pair)
        for change in (
                self.skins.replace("Card:0:", "Card:1:").replace("Card:1:Mint500", "Card:0:Mint500"),
                self.skins.replace("Card:0:", "Tab:0:"), self.skins.replace("Cocoa300", "Cheese600"),
                self.skins.replace("Cream50", "Cream100")):
            with self.subTest(change=change), self.assertRaisesRegex(ValueError, "Different control prints"):
                compare_interface.compare([left], [dict(right, skins=change)])
        del right["skins"]
        with self.assertRaisesRegex(ValueError, "Different control prints"):
            compare_interface.compare([left], [right])
        del left["skins"]
        with self.assertRaisesRegex(ValueError, "Missing control prints"):
            compare_interface.compare([left], [right], pair)

    def test_floor_uses_one_tray_and_three_scoops_with_a_separate_action(self):
        def tray(items):
            controls = "|".join(f"{k}:on:9:{100+72*i}.000:70.000:56.000:56.000" for i, k in enumerate(items))
            tags = [k + ":Secondary:0:Cream100:Cocoa300" for k in items[:-1]]
            tags.extend(["Shop door:Primary:0:Cheese400:Cheese600",
                         "Balance:Chip:0:Cream100:Cream100", "Task:Card:0:Cream100:Cream100"])
            return dict(self.row, controls=len(items), contacts=controls, page="Floor",
                        selected=0, skins="|".join(tags))

        names = ["Recipes", "Bin Flour", "Bin Milk", "Bin Egg", "Shop door"]
        good = tray(names)
        ui_review.check_tray(good)
        for items in (["Batch"] + names, ["More"] + names, names[1:], names[:2] + names[3:],
                      ["Recipes", "Bin Milk", "Bin Flour", "Bin Egg", "Shop door"]):
            with self.subTest(items=items), self.assertRaises(ValueError):
                ui_review.check_tray(tray(items))
        for change in (dict(contacts=good["contacts"].replace("Recipes:on:", "Recipes:off:")),
                       dict(skins=good["skins"].replace("Recipes:Secondary", "Recipes:Card")),
                       dict(contacts=good["contacts"].replace("70.000", "71.000", 1))):
            with self.subTest(change=change), self.assertRaises(ValueError):
                ui_review.check_tray(dict(good, **change))

    def test_recipe_sheet_keeps_a_visible_quantity_route_without_holding(self):
        sheet = dict(self.row, page="Prepare", selected=0, primaries=0,
                     contacts=("Recipe mode:on:9:200.000:120.000:56.000:56.000|"
                               "Batch:on:9:272.000:120.000:56.000:56.000|"
                               "Close page:on:9:344.000:120.000:56.000:56.000"),
                     skins=("Recipe mode:Secondary:0:Cream100:Cocoa300|Batch:Secondary:0:Cream100:Cocoa300|"
                            "Close page:Icon:0:Cream100:Cocoa300"))
        ui_review.check_tray(sheet)
        for key in ("Recipe mode", "Batch", "Close page"):
            with self.subTest(key=key), self.assertRaises(ValueError):
                ui_review.check_tray(dict(sheet, contacts=sheet["contacts"].replace(key, "More"),
                                          skins=sheet["skins"].replace(key, "More")))
        with self.assertRaises(ValueError):
            ui_review.check_tray(dict(sheet, contacts=sheet["contacts"].replace("Batch:on:", "Batch:off:")))

    def test_floor_wallet_and_station_readouts_are_not_interchangeable(self):
        for card in ("Task", "Baking"):
            tags = self.skins + f"|Balance:Chip:0:Cream100:Cream100|{card}:Card:0:Cream100:Cream100"
            floor = dict(self.row, contacts=self.contacts, skins=tags, page="Floor", cards=3)
            self.assertEqual(ui_review.skin_map(floor)["Balance"][0], "Chip")
            for damage in (tags.replace("Chip", "Card"), tags.replace(card + ":Card", card + ":Chip"),
                           tags.replace("Mint500", "Gray"), tags.replace(":1:", ":0:"),
                           tags.replace("Switch sound", "Mute music"), tags.replace("Switch sound", "Other"),
                           tags.split("|Balance")[0], tags + "|Baking:Card:0:Cream50:Cream50", ""):
                with self.subTest(bad=damage), self.assertRaises(ValueError):
                    ui_review.skin_map(dict(floor, skins=damage))

    def test_only_the_current_offer_is_marked_and_not_pressable(self):
        marker = "Current offer:Card:1:Cream100:Cream100"
        for page in ("Compare", "Till", "Fair"):
            item = dict(self.row, page=page, contacts=self.contacts, cards=3, selected=2,
                        skins=self.skins + "|" + marker)
            self.assertEqual(ui_review.skin_map(item)["Current offer"][:2], ("Card", "1"))
            for damage in (dict(page="Deal"), dict(page="Sign"), dict(skins=self.skins, selected=1),
                           dict(skins=item["skins"].replace(marker, marker.replace(":1:", ":0:")), selected=1),
                           dict(skins=item["skins"].replace(marker, marker.replace("Cream100", "Cheese400"))),
                           dict(contacts=self.contacts + "|Current offer:on:9:20:20:90:60")):
                with self.subTest(page=page, change=damage), self.assertRaises(ValueError):
                    ui_review.skin_map(dict(item, **damage))

    def test_only_the_other_loaf_switches_a_two_recipe_offer(self):
        marker = "Current offer:Card:1:Cream100:Cream100"
        choose = "Compare loaf:Card:0:Cream100:Cocoa300"
        item = dict(self.row, page="Alternative", contacts="Compare loaf:on:9:20:20:90:60",
                    controls=1, primaries=0, cards=2, selected=1, skins=choose+"|"+marker)
        self.assertEqual(ui_review.skin_map(item)["Compare loaf"][:2], ("Card", "0"))
        for damage in (dict(skins=choose, selected=0), dict(skins=item["skins"].replace(":Card:", ":Secondary:", 1)),
                       dict(skins=item["skins"].replace(":0:", ":1:"), selected=2),
                       dict(contacts=item["contacts"].replace(":on:", ":off:")),
                       dict(contacts=item["contacts"] + "|Current offer:on:9:130:20:90:60")):
            with self.subTest(change=damage), self.assertRaises(ValueError):
                ui_review.skin_map(dict(item, **damage))

    def test_button_identity_and_state_must_match_even_with_equal_counts(self):
        left, = compare_interface.measurements(self.source, (1920, 1080), self.expected)
        left["contacts"] = self.contacts
        right = dict(left, size="2622x1206", contacts="|".join(reversed(self.contacts.split("|"))))
        self.assertEqual(len(compare_interface.compare([left], [right])), 2)
        for old, new in (("Mute music", "Another name"), ("off:9", "on:9")):
            with self.subTest(damage=new), self.assertRaisesRegex(ValueError, "Different touch"):
                compare_interface.compare([left], [dict(right, contacts=self.contacts.replace(old, new))])
        del right["contacts"]
        with self.assertRaisesRegex(ValueError, "Different touch"):
            compare_interface.compare([left], [right])

    def test_baseline_finds_a_moved_button_even_when_the_same_size_and_distance_remain(self):
        left, = compare_interface.measurements(self.source, (1920, 1080), self.expected)
        right = dict(left, size="2622x1206")
        legacy = compare_interface.compare([left], [right])
        left["contacts"] = right["contacts"] = self.contacts
        current = compare_interface.compare([left], [right], legacy)
        self.assertFalse(any(r["changes"] for r in current))
        output = self.root / "baseline.tsv"
        compare_interface.save(current, output)
        with output.open(newline="") as stream:
            prior = list(csv.DictReader(stream, delimiter="\t"))
        reordered = "|".join(reversed(self.contacts.split("|")))
        self.assertEqual(compare_interface.compare([dict(left, contacts=reordered)], [right], prior), current)
        moved = self.contacts.replace("75.000", "85.000")
        rows = compare_interface.compare([dict(left, contacts=moved)], [right], prior)
        self.assertEqual([r["changes"] for r in rows], ["contacts", ""])
        self.assertEqual(rows[0]["sha256"], prior[0]["sha256"])
        disabled = self.contacts.replace("on:9", "off:9", 1)
        rows = compare_interface.compare([dict(left, contacts=disabled)], [dict(right, contacts=disabled)], prior)
        self.assertEqual([r["changes"] for r in rows], ["contacts", "contacts"])
        with self.assertRaisesRegex(ValueError, "Missing touch"):
            compare_interface.compare([legacy[0]], [legacy[1]], prior)

    def test_all_tap_samples_must_reach_rendered_pixels(self):
        self.assertEqual(len(ui_review.tap_probes(self.taps)), 24)
        for field, value in (("53", "0"), ("16", "8"), ("16", "88"), ("1.0200", "nan"),
                             ("1.0200", "18.0101"), ("18.0100", "0.0000"), ("Options", "Close page"),
                             ("Close page", "Other"), ("18.0100", "+20.0000"), ("\t81", "\t81\textra")):
            with self.subTest(field=field, value=value):
                self.taps.write_text(self.baseline.replace(field, value, 1))
                with self.assertRaisesRegex(ValueError, "Invalid tap"):
                    ui_review.tap_probes(self.taps)

    def test_order_probes_require_all_four_actions_in_their_actual_order(self):
        self.taps.write_text(self.order_taps)
        for current in (False, True):
            rows = ui_review.tap_probes(self.taps, current=current)
            self.assertEqual(len(rows), 72)
            self.assertEqual([row[0] for row in rows[::12]], list(ui_review.ORDER_PROBES))
        for old, new in (("Batch", "Recipes"), ("Quantity 1", "Quantity 3"), ("Recipe Croissant", "Recipe Cheese"),
                         ("15.0000", "121.0000"), ("endOfFrameMs", "timing")):
            self.taps.write_text(self.order_taps.replace(old, new, 1))
            with self.subTest(old=old), self.assertRaises(ValueError):
                ui_review.tap_probes(self.taps, current=True)
        self.taps.write_text(self.order_taps.rsplit("\n", 2)[0])
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            ui_review.tap_probes(self.taps)

    def test_frame_time_is_bounded_by_callback_and_readback(self):
        split = self.baseline.replace("pixels\n", "pixels\tendOfFrameMs\n").replace("\t81\n", "\t81\t15.0000\n")
        self.taps.write_text(split)
        self.assertTrue(all(row[5] == "15.0000" for row in ui_review.tap_probes(self.taps)))
        for invalid in ("nan", "0.0001", "18.0101", "14", "12.0000\t4.0000", ""):
            with self.subTest(value=invalid):
                self.taps.write_text(split.replace("15.0000", invalid, 1))
                with self.assertRaisesRegex(ValueError, "Invalid tap"):
                    ui_review.tap_probes(self.taps)
        self.taps.write_text(split.replace("endOfFrameMs", "timing"))
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            ui_review.tap_probes(self.taps)

    def test_tap_samples_are_required_and_cannot_be_symlinks(self):
        self.taps.write_text(self.baseline[:self.baseline.rfind("\n", 0, -1)])
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            ui_review.tap_probes(self.taps)
        self.taps.unlink()
        with self.assertRaisesRegex(ValueError, "Missing"):
            ui_review.tap_probes(self.taps)
        self.taps.symlink_to(self.source / "screens.tsv")
        with self.assertRaisesRegex(ValueError, "invalid"):
            ui_review.tap_probes(self.taps)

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

    def test_count_slices_checks_and_exits(self):
        for key, value in dict(art=1, cards=0, selected=2, panels=3, surfaces=1, close=2,
                               primaries=.5, dialogues=-1).items():
            with self.subTest(key=key), self.assertRaises(ValueError):
                ui_review.check_screen(dict(self.row, **{key: value}), self.source)
        for key in ui_review.STYLE:
            with self.subTest(missing=key), self.assertRaises(ValueError):
                ui_review.check_screen({k: v for k, v in self.row.items() if k != key}, self.source)

    def test_safe_area_and_density_cannot_change_between_frames(self):
        (self.source / "next.png").write_bytes(self.png)
        for key, value in (("safeBottom", 23), ("density", 3)):
            self.write(self.row, dict(self.row, file="next.png", **{key: value}))
            with self.subTest(key=key), self.assertRaisesRegex(ValueError, "Device changed"):
                ui_review.validate(self.source, self.expected + ["next.png\tOptions"])

    def test_weakest_glyph_is_locatable_inside_the_safe_area(self):
        # Insets are deliberately asymmetric. PNG rows start at the top,
        # whereas WorkshopPointerCheck reports Unity's bottom-left coordinates.
        base = dict(self.row, safeLeft=63, safeRight=44, safeBottom=28, safeTop=7)
        for good in ("0 at 63,28", "가게 장부 at 1875,1072"):
            ui_review.check_screen(dict(base, weakest=good), self.source)
        for bad in ("", "주문", "  at 90,30", "주문 at 63,28.5", "0 at -1,28",
                    "0 at 62,28", "0 at 1876,28", "0 at 63,27", "0 at 63,1073"):
            with self.subTest(marker=bad), self.assertRaisesRegex(ValueError, "location"):
                ui_review.check_screen(dict(base, weakest=bad), self.source)

    def test_single_button_has_no_neighbour(self):
        with self.assertRaisesRegex(ValueError, "gap"):
            ui_review.check_screen(dict(self.row, controls=1), self.source)
        self.write(dict(self.row, controls=1, gap="-"))
        ui_review.validate(self.source, self.expected)

    def test_pairing_uses_the_same_frames_from_actions_zips_and_directories(self):
        # The PNG checksum is for the uncompressed archive member.
        path = self.root / "reference-interface.zip"
        expected = compare_interface.measurements(self.source, (1920, 1080), self.expected)
        self.assertEqual(expected[0]["sha256"], hashlib.sha256(self.png).hexdigest())
        for method in (zipfile.ZIP_STORED, zipfile.ZIP_DEFLATED):
            with zipfile.ZipFile(path, "w", compression=method) as z:
                for entry in self.source.iterdir():
                    z.write(entry, entry.name)
            with self.subTest(method=method):
                self.assertEqual(compare_interface.measurements(path, (1920, 1080), self.expected), expected)
        self.assertFalse((self.root / "options.png").exists())

    def test_original_artifacts_require_exact_coverage_valid_samples_and_whole_images(self):
        path = self.root / "ios-interface.zip"
        for changed, data, message in (
            ("../spare.png", self.png, "member"),
            ("options.png", None, "member"),
            ("response.tsv", b"", "tap"),
            ("complete.txt", b"4"*33, "Oversized"),
            ("options.png", self.png[:-2], "PNG"),
        ):
            members = {p.name: p.read_bytes() for p in self.source.iterdir()}
            members[changed] = data
            with zipfile.ZipFile(path, "w") as z:
                for key, payload in members.items():
                    if payload is not None:
                        z.writestr(key, payload)
            with self.subTest(changed=changed), self.assertRaisesRegex(ValueError, message):
                compare_interface.measurements(path, (1920, 1080), self.expected)

    def test_comparison_cannot_overwrite_inputs(self):
        baseline = self.root / "prior.tsv"
        baseline.write_text("prior")
        linked = self.root / "copy.tsv"
        os.link(baseline, linked)
        for output in (self.source / "screens.tsv", self.taps, baseline, linked):
            with self.subTest(output=output), mock.patch("sys.argv", [
                "compare_interface.py", str(self.source), str(self.root / "iphone.zip"),
                str(output), "--baseline", str(baseline),
            ]), mock.patch("sys.stderr"), self.assertRaises(SystemExit):
                compare_interface.main()
        self.assertEqual(baseline.read_text(), "prior")
        self.assertEqual(self.taps.read_text(), self.baseline)

    def test_select_two_devices_without_skipping_missing_states_or_wrong_resolutions(self):
        sizes = ("1920x1080", "2622x1206", "2360x1640")
        sheet = [dict(file=name, size=size) for name in ("start", "order") for size in sizes]
        for index in (1, 2):
            pair = sizes[0], sizes[index]
            self.assertEqual(compare_interface.baseline_for_devices(sheet, pair),
                             [sheet[0], sheet[index], sheet[3], sheet[3+index]])
        with self.assertRaisesRegex(ValueError, "both requested"):
            compare_interface.baseline_for_devices(sheet, ("1920x1080", "852x393"))
        for invalid in ([], [{}], [*sheet, {"size": ""}]):
            with self.assertRaisesRegex(ValueError, "Incomplete comparison"):
                compare_interface.baseline_for_devices(invalid, sizes[:2])

    def test_pairing_and_regression_report(self):
        left, = compare_interface.measurements(self.source, (1920, 1080), self.expected)
        self.assertEqual(len(left["sha256"]), 64)
        right = dict(left, size="2622x1206", labels="2")
        first = compare_interface.compare([left], [right])
        self.assertEqual([s["changes"] for s in first], ["responsive-labels"] * 2)
        compact = compare_interface.compare([left], [dict(right, art="3", surfaces="5")])
        self.assertEqual([s["changes"] for s in compact], ["responsive-labels,responsive-art,responsive-surfaces"] * 2)
        compare_interface.save(first, self.root / "first.tsv")
        with (self.root / "first.tsv").open(newline="", encoding="utf-8") as table:
            earlier = list(csv.DictReader(table, delimiter="\t"))
        new = compare_interface.compare([dict(left, minTouchPt="72", sha256="changed")], [right], earlier)
        self.assertEqual(new[0]["changes"], "minTouchPt,sha256,responsive-labels")
        self.assertEqual(new[1]["changes"], "responsive-labels")
        legacy = [{k: v for k, v in row.items() if k not in ui_review.STYLE} for row in earlier]
        self.assertEqual(compare_interface.compare([left], [right], legacy), first)
        for key in ("controls", "file", "page", "primaries", "panels", "dialogues", "cards", "selected", "close"):
            with self.subTest(key=key), self.assertRaisesRegex(ValueError, "Different"):
                compare_interface.compare([left], [dict(right, **{key: "changed"})])
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            compare_interface.compare([left], [right], earlier * 2)
        with self.assertRaisesRegex(ValueError, "missing"):
            compare_interface.compare([left], [right], earlier + [dict(left, file="old.png")])
        with self.assertRaisesRegex(ValueError, "different resolutions"):
            compare_interface.compare([left], [left])
        with self.assertRaisesRegex(ValueError, "2622x1206"):
            compare_interface.measurements(self.source, (2622, 1206), self.expected)

    def test_bad_safe_area_is_not_a_comparison_baseline(self):
        for inset in (-1, math.nan, 1920):
            self.write(dict(self.row, safeLeft=inset))
            with self.subTest(inset=inset), self.assertRaisesRegex(ValueError, "safe area"):
                compare_interface.measurements(self.source, (1920, 1080), self.expected)

    def test_intact_start_and_end_do_not_hide_corrupt_content(self):
        pixels = self.png.index(b"IDAT") + 4
        changed = bytearray(self.png)
        changed[pixels] ^= 1
        data = zlib.compress(bytes(12))
        chunk = struct.pack(">I", len(data)) + b"IDAT" + data + struct.pack(">I", zlib.crc32(b"IDAT" + data))
        for invalid in (changed, self.png[:33] + self.png[-12:],
                        self.png[:33] + chunk + self.png[-12:], self.png + b"trailing", b""):
            (self.source / "options.png").write_bytes(invalid)
            with self.subTest(size=len(invalid)), self.assertRaisesRegex(ValueError, "complete PNG"):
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

    def run_review(self, *, fault=False, changed=False, density="2.000"):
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
                mock.patch.object(ui_review, "collect", return_value=[
                    {"density": density, "minTouchPt": "56.014"}]) as collect:
            ios_launch.expect_interface("sim", self.root, "ipad-a16")
            collect.assert_called_once_with(self.directory, self.root / "interface")
            simctl.assert_called_once_with("get_app_container", "sim", ios_launch.APP_ID, "data")

    def test_only_fixtures_are_installed(self):
        self.run_review()
        self.assertFalse(self.directory.exists())

    def test_tablet_check_rejects_the_panel_dpi_conversion(self):
        with self.assertRaisesRegex(ValueError, "UIKit points"):
            self.run_review(density="1.650")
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
