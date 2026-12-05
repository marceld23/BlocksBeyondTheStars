# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""#4259 (PAID, one call per tile): the grey masonry tiles `cut_stone` and `stone_bricks`, on the micro-cube raster.

The method is the brick tile's (make_bricks_tile.py, #4031), with the bond as a parameter: a flat layout guide is the
image-edit reference, the model (gpt-image-2.6-sunburst) paints it as stone, and the picture is reduced to 64 px and
SNAPPED to the raster — each stone keeps the median colour the model gave it, the joints take the mortar colour exactly
where the guide has them, and the painted detail is made to wrap and added back at a calm strength.

- `cut_stone`: large smooth ashlar — courses 32 px high, stones 64 px long, every second course shifted by 32 px. A
  block face shows two courses; a slab shows one whole course.
- `stone_bricks`: small masonry in a running bond — courses 16 px, bricks 32 px, every second course shifted by 16 px
  (the red bricks' bond).

Every joint lies on the 8 px raster (1 px on each side of a stone edge), so a shaped block shows whole stones or clean
cuts along a joint. A picture already in out/calm_tiles/redraws/ is not generated again.

    uv run --project tools/ai-assets --with numpy python tools/ai-assets/calm_tiles/make_masonry_tiles.py [--only KEY] [--bundle]

Without --bundle it prints the numbers (mean colour = the block's data colour in data/blocks.json, contrast, seam ratio,
how far the painted joints strayed from the raster) and writes the sheets out/calm_tiles/sheets/<key>.png; with it, also
client/Assets/Resources/textures/<key>.bytes (raw 64 x 64 RGBA32, rows bottom-up).
"""
from __future__ import annotations

import argparse
import base64
import io
import os
import sys
from dataclasses import dataclass

import numpy as np
from make_sheet import periodic, seam_ratio
from PIL import Image
from tilelib import REDRAWS, REPO, SHEETS, TEXTURES, TILE, luma, repeat, scale, sheet

DETAIL = 0.8           # how much of the painted detail inside a stone or joint is kept (calm, like the other tiles)
MODEL = "gpt-image-2.6-sunburst"
STYLE = ("Soft stylised hand-painted look like smooth matte modelling clay, gentle even lighting, very little detail, "
         "no pixel grid, no outlines, no shadows from outside, no moss, no cracks, no text.")


@dataclass(frozen=True)
class Bond:
    """One tile's layout: course height, stone length and the shift of every second course, all in tile pixels."""

    key: str
    course: int
    stone: int
    shift: int
    stone_rgb: tuple[int, int, int]
    joint_rgb: tuple[int, int, int]
    prompt: str
    title: str

    def region_of(self, x: int, y: int) -> int:
        """-1 for a joint pixel, else the stone's id (the id wraps with the tile)."""
        course = y // self.course
        shift = self.shift if course % 2 else 0
        lx = (x - shift) % self.stone
        if y % self.course in (0, self.course - 1) or lx in (0, self.stone - 1):
            return -1
        return course * (TILE // self.stone) + ((x - shift) % TILE) // self.stone

    def regions(self) -> np.ndarray:
        return np.array([[self.region_of(x, y) for x in range(TILE)] for y in range(TILE)])


BONDS = {
    "cut_stone": Bond(
        "cut_stone", 32, 64, 32, (158, 158, 160), (104, 104, 108),
        "Paint this flat stone wall layout as a calm game block texture of a wall of large, smoothly cut grey stone "
        "blocks (ashlar masonry), front view, filling the whole image edge to edge. Keep every stone block and every "
        "joint exactly where it is in the image: the same rows, the same block lengths, the same offsets, straight "
        "horizontal and vertical joints. Light neutral grey limestone, each block a slightly different shade of grey, "
        "a smooth dressed surface with only a very faint soft mottling; thin, slightly darker grey joints, a little "
        "recessed. " + STYLE,
        "Cut stone (#4259)"),
    "stone_bricks": Bond(
        "stone_bricks", 16, 32, 16, (134, 136, 140), (84, 86, 92),
        "Paint this flat wall layout as a calm game block texture of a wall of small grey stone bricks, front view, "
        "filling the whole image edge to edge. Keep every stone brick and every mortar joint exactly where it is in the "
        "image: the same rows, the same brick lengths, the same offsets, straight horizontal and vertical joints. "
        "Mid grey quarried stone, each brick a slightly different shade — some a touch cooler, some a touch warmer — "
        "with a faint soft surface texture; darker grey mortar, slightly recessed. " + STYLE,
        "Stone bricks (#4259)"),
}


def guide(bond: Bond, regions: np.ndarray) -> Image.Image:
    """The layout guide at 1024 px: flat stones, flat joints — the bond the model is told to keep."""
    rgb = np.where((regions < 0)[..., None], np.array(bond.joint_rgb), np.array(bond.stone_rgb)).astype(np.uint8)
    return Image.fromarray(rgb, "RGB").resize((1024, 1024), Image.NEAREST)


def generate(bond: Bond, regions: np.ndarray, path) -> None:
    from dotenv import load_dotenv
    load_dotenv(REPO / "tools" / "ai-assets" / ".env")
    key = os.environ.get("OPENAI_API_KEY")
    if not key:
        sys.exit("OPENAI_API_KEY is not set.")
    from openai import OpenAI
    buf = io.BytesIO()
    guide(bond, regions).save(buf, format="PNG")
    buf.seek(0)
    buf.name = f"{bond.key}_guide.png"
    resp = OpenAI(api_key=key).images.edit(model=MODEL, image=buf, prompt=bond.prompt, size="1024x1024", quality="low", n=1)
    path.write_bytes(base64.b64decode(resp.data[0].b64_json))
    print(f"{bond.key}: generated with {MODEL}")


def reduce(path) -> np.ndarray:
    """The generated picture as a 64 px top-down RGB array (each tile pixel the mean of its block of picture pixels)."""
    a = np.asarray(Image.open(path).convert("RGB").resize((1024, 1024), Image.LANCZOS), dtype=np.float64)
    n = a.shape[0] // TILE
    return a.reshape(TILE, n, TILE, n, 3).mean(axis=(1, 3))


def snap(small: np.ndarray, regions: np.ndarray) -> tuple[np.ndarray, float]:
    """The structure (each region's median colour) plus the wrapped, calmed detail. Also returns how far the painted
    joints strayed: the share of guide-stone pixels the model painted closer to the joint than to their stone."""
    structure = np.zeros_like(small)
    for r in np.unique(regions):
        m = regions == r
        structure[m] = np.median(small[m], axis=0)
    mortar = np.median(small[regions < 0], axis=0)
    stones = regions >= 0
    d_own = np.linalg.norm(small - structure, axis=-1)
    d_mortar = np.linalg.norm(small - mortar, axis=-1)
    strayed = float((stones & (d_mortar < d_own)).sum() / stones.sum())
    detail = small - structure
    # A joint pixel the model painted as stone (or the reverse) keeps no detail of the wrong material.
    detail[d_own > 40.0] = 0.0
    detail = np.stack([periodic(detail[..., c]) for c in range(3)], axis=-1)
    return np.clip(structure + DETAIL * detail, 0.0, 255.0), strayed


def make(bond: Bond, bundle: bool) -> None:
    regions = bond.regions()
    picture = REDRAWS / f"{bond.key}.png"
    if not picture.exists():
        generate(bond, regions, picture)
    small = reduce(picture)
    tile, strayed = snap(small, regions)
    lum = luma(tile)
    mean = tile.reshape(-1, 3).mean(axis=0)
    colour = (int(round(mean[0])) << 16) | (int(round(mean[1])) << 8) | int(round(mean[2]))
    print(f"{bond.key}: mean {np.round(mean, 1)} = data colour {colour} (0x{colour:06X}), relative contrast "
          f"{lum.std() / lum.mean():.3f}, seam ratio {seam_ratio(lum):.2f} (unsnapped {seam_ratio(luma(small)):.2f}), "
          f"painted joints off the raster {strayed:.1%} of the stone pixels")
    rgba = np.concatenate([np.rint(tile), np.full((TILE, TILE, 1), 255.0)], axis=-1).astype(np.uint8)
    if bundle:
        (TEXTURES / f"{bond.key}.bytes").write_bytes(np.ascontiguousarray(rgba[::-1]).tobytes())
        print(f"  -> {TEXTURES / (bond.key + '.bytes')}")
    raw = Image.fromarray(np.clip(np.rint(small), 0, 255).astype(np.uint8), "RGB")
    img = Image.fromarray(rgba, "RGBA").convert("RGB")
    sheet([(bond.key, [scale(raw, 4), scale(img, 4), repeat(img, 3)])], ["generated, 64 px", "snapped", "snapped, 3 x 3"],
          SHEETS / f"{bond.key}.png", title=bond.title)


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--only", choices=sorted(BONDS), help="make just this tile")
    ap.add_argument("--bundle", action="store_true", help="write the tiles into client/Assets/Resources/textures")
    args = ap.parse_args()

    REDRAWS.mkdir(parents=True, exist_ok=True)
    SHEETS.mkdir(parents=True, exist_ok=True)
    for key in ([args.only] if args.only else sorted(BONDS)):
        make(BONDS[key], args.bundle)


if __name__ == "__main__":
    main()
