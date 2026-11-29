# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""#4100 (PAID, one call): the Blast Cube's tile — the front of a small sci-fi blast block in the calm style.

The block is a plain cube (it is never shaped), so the tile is one whole picture on every side face (the bottom wears
metal_panel): a grey metal casing with a band of yellow-and-black hazard stripes and a small detonator lamp on top. Our
own look on purpose — never a red box with a white band.

1. The model (gpt-image-2.6-sunburst at quality low, like the calm set) paints the picture from text into
   out/calm_tiles/redraws/blast_cube.png; it is not generated again while that file exists.
2. Reduced to 64 px (each tile pixel the mean of its block of picture pixels) — no other change.

    uv run --project tools/ai-assets --with numpy python tools/ai-assets/calm_tiles/make_blast_cube_tile.py [--bundle]

Without --bundle it prints the mean colour (the block's data colour in data/blocks.json) and writes the sheet
out/calm_tiles/sheets/blast_cube.png; with it, also client/Assets/Resources/textures/blast_cube.bytes (raw 64 x 64
RGBA32, rows bottom-up).
"""
from __future__ import annotations

import argparse
import base64
import os
import sys

import numpy as np
from PIL import Image
from tilelib import REDRAWS, REPO, SHEETS, TEXTURES, TILE, scale, sheet

KEY = "blast_cube"
MODEL = "gpt-image-2.6-sunburst"
PROMPT = ("A calm game block texture: the front of a small sturdy sci-fi blast cube, filling the whole image edge to "
          "edge with no background. A grey brushed metal casing with a slightly darker frame along all four edges and a "
          "small round bolt in each corner; across its middle a wide band of diagonal yellow and black hazard stripes; "
          "above the band, in the top centre, a small round detonator lamp of dark red glass in a metal ring. Front view, "
          "flat. Soft stylised hand-painted look like smooth matte modelling clay: large simple shapes with soft rounded "
          "edges, gentle even shading, very little detail, no pixel grid, no dithering, no noise, no outlines, no text, "
          "no letters, no numbers, no symbols.")


def generate(path) -> None:
    from dotenv import load_dotenv
    load_dotenv(REPO / "tools" / "ai-assets" / ".env")
    key = os.environ.get("OPENAI_API_KEY")
    if not key:
        sys.exit("OPENAI_API_KEY is not set.")
    from openai import OpenAI
    resp = OpenAI(api_key=key).images.generate(model=MODEL, prompt=PROMPT, size="1024x1024", quality="low", n=1,
                                               background="opaque")
    path.write_bytes(base64.b64decode(resp.data[0].b64_json))
    print(f"{KEY}: generated with {MODEL}")


def reduce(path) -> np.ndarray:
    """The generated picture as a 64 px top-down RGB array (each tile pixel the mean of its block of picture pixels)."""
    a = np.asarray(Image.open(path).convert("RGB").resize((1024, 1024), Image.LANCZOS), dtype=np.float64)
    n = a.shape[0] // TILE
    return a.reshape(TILE, n, TILE, n, 3).mean(axis=(1, 3))


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--bundle", action="store_true", help="write the tile into client/Assets/Resources/textures")
    args = ap.parse_args()

    REDRAWS.mkdir(parents=True, exist_ok=True)
    SHEETS.mkdir(parents=True, exist_ok=True)
    picture = REDRAWS / f"{KEY}.png"
    if not picture.exists():
        generate(picture)
    tile = reduce(picture)
    mean = tile.reshape(-1, 3).mean(axis=0)
    colour = (int(round(mean[0])) << 16) | (int(round(mean[1])) << 8) | int(round(mean[2]))
    print(f"{KEY}: mean {np.round(mean, 1)} = data colour {colour} (0x{colour:06X})")
    rgba = np.concatenate([np.rint(tile), np.full((TILE, TILE, 1), 255.0)], axis=-1).astype(np.uint8)
    if args.bundle:
        (TEXTURES / f"{KEY}.bytes").write_bytes(np.ascontiguousarray(rgba[::-1]).tobytes())
        print(f"  -> {TEXTURES / (KEY + '.bytes')}")
    img = Image.fromarray(rgba, "RGBA").convert("RGB")
    sheet([(KEY, [scale(img, 4)])], ["64 px"], SHEETS / f"{KEY}.png", title="Blast Cube (#4100)")


if __name__ == "__main__":
    main()
