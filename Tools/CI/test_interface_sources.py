"""Catch UI asset and source regressions even on CI runners without Unity.

The player checks the final sprites, shaders and text in the scene. These
checks also see prefabs or copy in paths that the playthrough may not visit.
"""
from pathlib import Path
import re
import unittest


ASSETS = Path(__file__).resolve().parents[2] / "Assets"
ART = ASSETS / "Art/Atelier"
SCRIPTS = ASSETS / "Scripts/Atelier"
THEME = (ART / "BakeryTheme.asset").read_text(encoding="utf-8")
# Same exclusions as WorkshopInterfaceCheck, plus common emoji typography.
SYMBOL = re.compile(r"[\u20e3\u2300-\u23ff\u25a0-\u27bf\u2b00-\u2bff\ufe0f\U0001f000-\U0001faff]")
ESCAPE = re.compile(r"\\(?:u([a-fA-F0-9]{4})|U([a-fA-F0-9]{8})|x([a-fA-F0-9]{1,4}))")
LITERAL = re.compile(r"""//[^\n]*|/\*.*?\*/|(@?"(?:""|\\.|[^"\\])*"|'(?:\\.|[^'\\])*')""", re.S)


def guid(path):
    meta = path.with_name(path.name + ".meta").read_text(encoding="utf-8")
    return re.search(r"^guid: ([a-f0-9]{32})$", meta, re.M)[1]


def unescape(match):
    return chr(int(next(x for x in match.groups() if x), 16))


def symbols(source):
    for match in LITERAL.finditer(source):
        value = match[1]
        if not value:
            continue
        text = value if value.startswith('@') else ESCAPE.sub(unescape, value)
        # C# may use two \u escapes for an emoji outside the BMP.
        if SYMBOL.search(text) or re.search(r"[\ud800-\udfff]", text):
            yield source.count("\n", 0, match.start()) + 1


class InterfaceSources(unittest.TestCase):
    def test_bindings_use_the_shared_font_paper_and_cutout(self):
        for field, asset in [
            ("typeface", ASSETS / "Fonts/BakeryPaper-Regular.ttf"),
            ("print", ART / "PaperPrint.shader"),
            ("fibre", ASSETS / "Art/Interface/interface/stationery.png"),
            ("capsule", ASSETS / "Art/Interface/interface/off.png"),
        ]:
            self.assertTrue(asset.is_file(), asset)
            self.assertRegex(THEME, rf"(?m)^  {field}: \{{fileID: \d+, guid: {guid(asset)}, type: 3\}}$")
        font = (ASSETS / "Fonts/BakeryPaper-Regular.ttf.meta").read_text(encoding="utf-8")
        self.assertIn("includeFontData: 1", font)
        self.assertIn("fallbackFontReferences: []", font)

    def test_every_template_indexes_the_expected_sliced_art_and_inks(self):
        # Roles index an array. Reordering an otherwise valid prefab can swap
        # the primary and secondary actions without changing their dimensions.
        entries = re.findall(r"^  - \{fileID: 100000, guid: ([a-f0-9]{32}), type: 3\}$", THEME, re.M)
        source = (SCRIPTS / "BakeryTheme.cs").read_text(encoding="utf-8")
        roles = re.search(r"enum PaperRole\s*\{([^}]+)\}", source)[1].replace(",", " ").split()
        allowed = {"Primary": (3, 5), "Secondary": (1, 8), "Icon": (1, 8), "Card": (1, 8),
                   "Tab": (2, 8), "Panel": (0, 8), "Toast": (6, 6), "Chip": (1, 8),
                   "Gauge": (2, 8), "Dialogue": (0, 8)}
        self.assertEqual(set(roles), set(allowed))
        self.assertEqual(len(entries), len(allowed))
        sprite = guid(ART / "BakeryKeys.png")
        for i, name in enumerate(roles):
            path = ART / "Paper" / (name + ".prefab")
            self.assertEqual(entries[i], guid(path), name)
            skin = path.read_text(encoding="utf-8")
            self.assertIn("m_Sprite: {fileID: 21300000, guid: " + sprite + ", type: 3}", skin, name)
            self.assertRegex(skin, r"(?m)^  m_Type: 1$", name)
            roles_and_ink = [int(re.search(rf"^  {field}: (\d+)$", skin, re.M)[1])
                             for field in ("role", "fill", "edge")]
            self.assertEqual(roles_and_ink, [i, *allowed[name]], name)

    def test_literal_hud_measurements_share_the_four_unit_grid(self):
        # U() scales reference lengths, never font sizes or physical touch floors.
        # Check standalone measurements and both lengths of conditional layouts.
        measure = re.compile(r"\bU\(\s*(\d+(?:\.\d+)?)[fF]?\s*\)")
        choice = re.compile(r"\bU\([^()\n]*?\?\s*(\d+)\s*:\s*(\d+)\s*\)")
        for path in SCRIPTS.glob("*.cs"):
            src = LITERAL.sub(" ", path.read_text(encoding="utf-8"))
            if "class ShopHud" not in src:
                continue
            for value in measure.findall(src) + [n for pair in choice.findall(src) for n in pair]:
                self.assertEqual(float(value) % 4, 0, f"{path.name} · {value}")

    def test_gameplay_strings_have_no_pictograms(self):
        for folder in ("Core", "Atelier", "Town"):
            for path in (ASSETS / "Scripts" / folder).rglob("*.cs"):
                if path.stem.endswith("Check"):
                    continue  # diagnostics contain the ranges they reject
                self.assertEqual(list(symbols(path.read_text(encoding="utf-8"))), [], path.name)

    def test_detect_both_literal_and_escaped_symbols(self):
        self.assertEqual(list(symbols(r'"한 판 · 2개 × 3" // "\u2605"')), [])
        self.assertEqual(list(symbols(r'"\u2605" "\U0001f35e" "\ud83c\udf5e"')), [1, 1, 1])
        self.assertEqual(list(symbols('"하나"\n"' + chr(0x1f35e) + '"')), [2])

    def test_hud_uses_no_drawn_placeholders_or_ad_hoc_inks(self):
        banned = re.compile(r"\b(?:GUI|GUILayout|GL)\s*\.|\b(?:GetBuiltinResource|CreatePrimitive|"
                            r"CreateDynamicFontFromOSFont|SetPixels?(?:32)?|OnGUI)\s*\("
                            r"|\bTexture2D\s*\.\s*whiteTexture|\bnew\s+Color(?:32)?\s*\("
                            r"|\bColor(?:32)?\s*\.|\bColorUtility\s*\.\s*TryParseHtmlString")
        for path in SCRIPTS.glob("*.cs"):
            src = path.read_text(encoding="utf-8")
            if "class ShopHud" in src or path.stem.startswith(("Paper", "BakeryText", "BakeryTheme")):
                self.assertNotRegex(LITERAL.sub(" ", src), banned, path.name)
