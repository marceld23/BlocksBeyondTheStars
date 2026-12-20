# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Recolour the player's Guardian gear icons from red to blue (#4502).

Justus (F1 report 2026-12-20): "All Guardian items should be blue instead of red, everywhere they are red!" The set a
player forges is the escort wing's old field armour (canon C20), whose lights were blue before the Guardian core took the
network — the blue of the blue lamp (#3d8cff, EscortGuardLook.LightRgb). The item data turned blue in the same change;
this script turns the nine icons with it: the four tools, the four armour pieces and the Guardian plate. The giant core
and the scanner module keep their red on purpose (they are the core's machines).

Deterministic, no model and no randomness. Only the red light changes: a pixel's weight is how saturated it is (the dark
grey robot metal has almost no colour and stays as it is) times how close its hue lies to red — full weight from magenta
red up to FULL degrees, fading to zero at ZERO degrees, so the spear's gold collar and the plate's golden corner (around
35–50°) keep their colour. Within that weight the hue turns to TARGET_HUE; saturation and value stay. Alpha is untouched.

The source icons are read from the git revision before the change (SOURCE_REV), never from the working tree, so the
script gives the same icons however often it runs:

    uv run --no-project --with "pillow>=11" python tools/ai-assets/recolour_guardian_icons.py [--only KEY ...] [--preview sheet.png]

Writes client/Assets/Resources/icons/item_<key>.png for every key in ICONS (their .png.meta files stay as they are).
"""
from __future__ import annotations

import argparse
import colorsys
import io
import subprocess
from pathlib import Path
from typing import NamedTuple

from PIL import Image

REPO = Path(__file__).resolve().parents[2]
ICONS_DIR = REPO / "client" / "Assets" / "Resources" / "icons"
SOURCE_REV = "c9e34a23b"  # main before #4502: the red icons

TARGET_HUE = 215.0  # the blue lamp's hue (#3d8cff)
SAT_FROM, SAT_TO = 0.10, 0.30  # saturation ramp: below SAT_FROM a pixel is grey/white and stays, above SAT_TO full weight
MAGENTA_EDGE = 320.0  # hues from here up to 360 count as red (the spear's blade leans toward magenta)

# A bright, saturated pixel (a glow's orange halo) counts as light further round the circle than a dull one.
GLOW_SAT, GLOW_VAL = 0.6, 0.75
GLOW_FADE = 12.0  # degrees over which the glow band fades out before GLOW_TO
VAL_FADE = 0.25  # value range over which the value gate opens


class Icon(NamedTuple):
    full: float  # full weight up to this many degrees above red
    zero: float  # no weight from here on (the fade runs from FULL to ZERO)
    glow_to: float = 0.0  # a glow pixel (GLOW_SAT/GLOW_VAL) still counts up to here; 0 = no glow band
    val_from: float = 0.0  # below this value a pixel stays as it is (the sword's brown hilt); 0 = no gate


ICONS: dict[str, Icon] = {
    "guardian_sword": Icon(24.0, 36.0, glow_to=50.0, val_from=0.5),  # the blade's orange glow turns, the brown hilt stays
    "guardian_spear": Icon(12.0, 22.0),  # its collar is orange-gold: only the blade's red turns
    "guardian_drill": Icon(22.0, 34.0, glow_to=50.0),
    "guardian_laser": Icon(22.0, 34.0, glow_to=60.0),  # the stripes' orange halo turns too, the warm grey body stays
    "guardian_helmet": Icon(26.0, 38.0, glow_to=55.0),  # the visor slit glows orange-red
    "guardian_chest": Icon(22.0, 34.0, glow_to=50.0),
    "guardian_legs": Icon(22.0, 34.0, glow_to=50.0),
    "guardian_boots": Icon(26.0, 38.0, glow_to=50.0),
    "guardian_plate": Icon(16.0, 26.0),  # its corner trim is gold
}


def ramp(x: float, lo: float, hi: float) -> float:
    """0 below LO, 1 above HI, linear between."""
    return min(1.0, max(0.0, (x - lo) / (hi - lo)))


def red_weight(h: float, s: float, v: float, icon: Icon) -> float:
    """0 for the colourless metal and for gold, 1 for a saturated red light."""
    deg = h * 360.0
    if deg >= MAGENTA_EDGE:
        near = 1.0
    else:
        near = 1.0 - ramp(deg, icon.full, icon.zero)
        if icon.glow_to > 0.0 and s >= GLOW_SAT and v >= GLOW_VAL:
            near = max(near, 1.0 - ramp(deg, icon.glow_to - GLOW_FADE, icon.glow_to))
    gate = ramp(v, icon.val_from, icon.val_from + VAL_FADE) if icon.val_from > 0.0 else 1.0
    return ramp(s, SAT_FROM, SAT_TO) * near * gate


def recolour(img: Image.Image, icon: Icon) -> Image.Image:
    out = img.copy()
    src, dst = img.load(), out.load()
    w, h = img.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = src[x, y]
            if a == 0:
                continue
            hh, ss, vv = colorsys.rgb_to_hsv(r / 255.0, g / 255.0, b / 255.0)
            k = red_weight(hh, ss, vv, icon)
            if k <= 0.0:
                continue
            nr, ng, nb = colorsys.hsv_to_rgb(TARGET_HUE / 360.0, ss, vv)
            dst[x, y] = (
                round(r + k * (nr * 255.0 - r)),
                round(g + k * (ng * 255.0 - g)),
                round(b + k * (nb * 255.0 - b)),
                a,
            )
    return out


def source(key: str) -> Image.Image:
    rel = f"client/Assets/Resources/icons/item_{key}.png"
    raw = subprocess.run(["git", "show", f"{SOURCE_REV}:{rel}"], cwd=REPO, check=True, capture_output=True).stdout
    return Image.open(io.BytesIO(raw)).convert("RGBA")


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--only", nargs="+", metavar="KEY", help="recolour only these keys (default: all of ICONS)")
    ap.add_argument("--preview", help="also write the icons before (top) and after (bottom) on a grey ground to this PNG")
    args = ap.parse_args()

    keys = args.only or list(ICONS)
    unknown = [k for k in keys if k not in ICONS]
    if unknown:
        ap.error(f"unknown key(s): {', '.join(unknown)}")

    pairs = []
    for key in keys:
        before = source(key)
        after = recolour(before, ICONS[key])
        after.save(ICONS_DIR / f"item_{key}.png", optimize=True)
        pairs.append((before, after))
        print(f"item_{key}.png")

    if args.preview:
        cell = 128 * 2
        sheet = Image.new("RGBA", (len(pairs) * (cell + 8), 2 * cell + 8), (60, 64, 72, 255))
        for i, (before, after) in enumerate(pairs):
            for row, img in enumerate((before, after)):
                sheet.alpha_composite(img.resize((cell, cell), Image.NEAREST), (i * (cell + 8), row * (cell + 8)))
        sheet.save(args.preview)
        print(f"preview -> {args.preview}")


if __name__ == "__main__":
    main()
