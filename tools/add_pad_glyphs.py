#!/usr/bin/env python3
"""Draw the Xbox pad's Menu and View symbols into the bundled symbol font (#4566).

The two small buttons in the middle of an Xbox pad carry no letters: three lines (Menu) and two overlapping windows
(View). The game named them "Menu" and "View", so a hint read "Menu menu" and a child looked for a button with a word on
it. The glyphs are drawn here, not taken from another font:

  U+2630 (and U+2261)  three lines
  U+29C9               two overlapping windows

Run it after `pyftsubset` rebuilt `NotoSansSymbols2-Subset.ttf` (recipe in NOTICES.md), then refresh the advances:

  uv run --no-project --with fonttools python tools/add_pad_glyphs.py
  uv run --no-project --with fonttools python tools/gen_font_advances.py

Running it twice changes nothing.
"""
from __future__ import annotations

import sys
from pathlib import Path

from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont

REPO = Path(__file__).resolve().parent.parent
FONT = REPO / "client" / "Assets" / "Resources" / "fonts" / "NotoSansSymbols2-Subset.ttf"
STROKE = 72


def polygon(pen: TTGlyphPen, points: list[tuple[int, int]]) -> None:
    pen.moveTo(points[0])
    for point in points[1:]:
        pen.lineTo(point)
    pen.closePath()


def rect(pen: TTGlyphPen, x0: int, y0: int, x1: int, y1: int, hole: bool = False) -> None:
    points = [(x0, y0), (x0, y1), (x1, y1), (x1, y0)]  # clockwise = filled
    polygon(pen, points[::-1] if hole else points)


def menu_glyph() -> TTGlyphPen:
    pen = TTGlyphPen(None)
    for y in (56, 294, 532):
        rect(pen, 60, y, 700, y + 84)
    return pen


def view_glyph() -> TTGlyphPen:
    pen = TTGlyphPen(None)
    # The front window (bottom right) is whole.
    rect(pen, 250, 20, 790, 420)
    rect(pen, 250 + STROKE, 20 + STROKE, 790 - STROKE, 420 - STROKE, hole=True)
    # The back one (top left) shows only where the front one does not cover it, with a small gap between them.
    gap = 46
    polygon(pen, [
        (60, 240), (60, 640), (600, 640), (600, 420 + gap), (600 - STROKE, 420 + gap), (600 - STROKE, 640 - STROKE),
        (60 + STROKE, 640 - STROKE), (60 + STROKE, 240 + STROKE), (250 - gap, 240 + STROKE), (250 - gap, 240),
    ])
    return pen


def add(font: TTFont, name: str, pen: TTGlyphPen, advance: int, code_points: tuple[int, ...]) -> None:
    glyph = pen.glyph()
    font["glyf"][name] = glyph
    glyph.recalcBounds(font["glyf"])
    font["hmtx"][name] = (advance, glyph.xMin)
    if "vmtx" in font:
        font["vmtx"][name] = (1000, 200)
    order = font.getGlyphOrder()
    if name not in order:
        font.setGlyphOrder([*order, name])
    for table in font["cmap"].tables:
        if table.isUnicode():
            table.cmap.update({code: name for code in code_points})


def main() -> int:
    font = TTFont(FONT)
    add(font, "padMenu", menu_glyph(), 760, (0x2630, 0x2261))
    add(font, "padView", view_glyph(), 850, (0x29C9,))
    font["maxp"].numGlyphs = len(font.getGlyphOrder())
    font.save(FONT)
    print(f"{FONT.name}: {len(font.getGlyphOrder())} glyphs, {FONT.stat().st_size} bytes")
    return 0


if __name__ == "__main__":
    sys.exit(main())
