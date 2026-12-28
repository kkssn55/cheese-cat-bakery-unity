#!/usr/bin/env python3
"""Build the in-game Jua derivative. Run with fonttools==4.61.1, outside Unity.

The migration snapshot and its SIL OFL 1.1 notice stay untouched. Reuse only
its outlines. The five marks used to be borrowed at OS-dependent advances.
"""
import argparse
import hashlib
import io
import re
from pathlib import Path

from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont

FONTS = Path(__file__).resolve().parents[2] / "Assets/Fonts"
SOURCE = FONTS / "Jua-Regular.ttf"
OUTPUT = FONTS / "BakeryPaper-Regular.ttf"
EXPECTED = "769677aef240bfc3b9965f2b50748075bff885e6c6992fc591a3fb268279f898"


def build(check_only):
    if hashlib.sha256(SOURCE.read_bytes()).hexdigest() != EXPECTED:
        raise ValueError("Check the source's glyph names and metrics before rebuilding")
    font = TTFont(SOURCE, recalcTimestamp=False)
    original = dict(font.getBestCmap())
    outlines = font["glyf"]
    # Reuse drawn punctuation, a lowercase x and the two drawn strokes of
    # a price change. Position on the same optical centre as + and -.
    marks = {
        "·": ("periodcentered", 310, [("period", 1.08, 1.08, 47, 366)]),
        "×": ("multiply", 626, [("x", 1, 1, 55, 147)]),
        "‘": ("quoteleft", 274, [("quotedblleft", 1, 1, -46, 0)]),
        "’": ("quoteright", 274, [("quotedblright", 1, 1, 1, 0)]),
        "→": ("arrowright", 858, [
            ("hyphen", 1.54, .77, 10, 71),
            ("greater", .71, .71, 467, 124),
        ]),
    }
    for char, (name, advance, parts) in marks.items():
        assert ord(char) not in original and name not in outlines
        pen = TTGlyphPen(outlines)
        for part, sx, sy, dx, dy in parts:
            pen.addComponent(part, (sx, 0, 0, sy, dx, dy))
        glyph = pen.glyph()
        glyph.recalcBounds(outlines)
        outlines[name] = glyph
        font["hmtx"][name] = (advance, glyph.xMin)
        for table in font["cmap"].tables:
            if table.isUnicode():
                table.cmap[ord(char)] = name

    # Give the derivative its own family, unique ID and version. Preserve
    # copyright, licence, metrics, hinting and all original character maps.
    names = {1: "Bakery Paper", 3: "1.002;BakeryPaper-Regular",
             4: "Bakery Paper Regular", 5: "Version 1.002", 6: "BakeryPaper-Regular",
             13: (FONTS / "OFL.txt").read_text(encoding="utf-8")}
    for record in font["name"].names:
        if record.nameID in names:
            record.string = names[record.nameID].encode(record.getEncoding())
    font["head"].fontRevision = 1.002
    font["OS/2"].recalcUnicodeRanges(font)
    font["post"].formatType = 3
    if "DSIG" in font:
        del font["DSIG"]
    result = io.BytesIO()
    font.save(result)
    result.seek(0)
    with TTFont(result, checkChecksums=2) as check:
        cmap = check.getBestCmap()
        assert set(cmap) == set(original) | set(map(ord, marks))
        for cp, name in original.items():
            assert check.getGlyphID(cmap[cp]) == font.getGlyphID(name)
            assert check["hmtx"][cmap[cp]] == font["hmtx"][name]
            assert (check["glyf"][cmap[cp]].getCoordinates(check["glyf"]) ==
                    outlines[name].getCoordinates(outlines))
        for char, (_, advance, _) in marks.items():
            g = check["glyf"][cmap[ord(char)]]
            assert g.isComposite() and 0 < g.xMin < g.xMax < advance
        # Catch missing glyphs even when the host OS could provide a fallback.
        # Run over ordinary literals as well as the in-game captures in Unity.
        supported = set(map(chr, cmap))
        for path in sorted((FONTS.parent / "Scripts").rglob("*.cs")):
            for n, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
                for words in re.findall(r'"([^"]*)"', line.split("//")[0]):
                    missing = sorted(set(words) - supported)
                    if missing:
                        raise ValueError(f"{path}:{n} check glyphs {missing}")
        assert check["name"].getDebugName(13) == names[13]
    data = result.getvalue()
    if check_only:
        if OUTPUT.read_bytes() != data:
            raise ValueError("Rebuild the typeface and check the glyphs in Unity")
    else:
        OUTPUT.write_bytes(data)
    print(OUTPUT.name, len(cmap), hashlib.sha256(data).hexdigest())


if __name__ == "__main__":
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--check", action="store_true", help="Check without writing a font")
    build(args.parse_args().check)
