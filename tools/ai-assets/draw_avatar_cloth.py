"""Draws the two cloth tiles of the figures (#4777): seams and panels in the outfit's own colour.

    uv run --no-project python tools/ai-assets/draw_avatar_cloth.py [--check]

Each tile is laid once over every side of a box: ``avatar_cloth_body`` over chest, belly, hips, legs and boots,
``avatar_cloth_arm`` over the arms. So the lines run on from box to box like the seams of an overall, and there are no rows
of joints that would read as bricks. Both tiles are mirrored in both directions, because the sides of a box show a tile
turned and mirrored. Grey only: the figure's material multiplies them with the colour of the outfit.
"""

import argparse
import sys
from pathlib import Path

SIZE = 64
TEXTURES = Path(__file__).resolve().parents[2] / "client/Assets/Resources/textures"

BASE = 212  # a mean of 200 or more is not brightened by the game's loader
PANEL = 198  # the outer panels, a shade darker than the middle
SEAM = 168  # the fold of a seam
LIGHT = 224  # the edge beside it that catches the light
HEM = 186


def weave(x: int, y: int) -> int:
    """A cloth so fine that it is felt more than seen."""
    return 2 if (x // 2 + y // 2) % 2 else 0


def body(x: int, y: int) -> int:
    """Three panels side by side, a seam between them, a soft hem above and below."""
    return columns(x, y, seam=15)


def arm(x: int, y: int) -> int:
    """One seam down the middle of a sleeve."""
    middle = min(x, SIZE - 1 - x)
    if middle >= 31:
        return SEAM
    if middle == 30:
        return LIGHT
    return hemmed(y, BASE - weave(x, y))


def columns(x: int, y: int, seam: int) -> int:
    middle = min(x, SIZE - 1 - x)
    if middle == seam or middle == seam + 1:
        return SEAM
    if middle == seam + 2:
        return LIGHT
    return hemmed(y, (PANEL if middle < seam else BASE) - weave(x, y))


def hemmed(y: int, tone: int) -> int:
    edge = min(y, SIZE - 1 - y)
    return min(tone, HEM) if edge < 2 else tone


TILES = {"avatar_cloth_body": body, "avatar_cloth_arm": arm}


def draw(tile) -> bytes:
    out = bytearray()
    for y in range(SIZE):
        for x in range(SIZE):
            v = tile(x, y)
            out += bytes((v, v, v, 255))
    return bytes(out)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="compare the committed tiles instead of writing them")
    check = parser.parse_args().check
    for name, tile in TILES.items():
        path = TEXTURES / f"{name}.bytes"
        data = draw(tile)
        if check:
            if not path.exists() or path.read_bytes() != data:
                print(f"{name}: not what the script draws")
                return 1
        else:
            path.write_bytes(data)
        print(f"{name}: mean {sum(data[::4]) / (SIZE * SIZE):.0f}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
