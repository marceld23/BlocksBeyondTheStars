"""Writes the hull of the Guard Fighter (star_dart), the small jet with an open cockpit (#4783).

    uv run --no-project python tools/ships/star_dart.py            # writes data/ship_layouts/ship_star_dart.json
    uv run --no-project python tools/ships/star_dart.py --check    # changes nothing, fails when the file is out of date
    uv run --no-project python tools/ships/star_dart.py --map      # prints the layers

The jet is made of blocks and forms every player can place: iron wall in slopes, stairs and slabs, two lamps, two engines, a
cushion chair and one pane of clear glass. It is 13 wide, 5 high and 15 long. It needs no trim file: its forms stand in the
layout itself.

Layout coordinates (see ShipLayout / ShipCellBlocks): x across, y up (0 = the ground the legs stand on), z along (0 = the
stern with the engines, 14 = the tip of the nose). `width` x `length` is the middle strip of the ship, x 0 to 2. Wings, pods,
steps and the outer halves of the fins hang outside it.

Colours: a cell without a dye wears the owner's ship colour. That is the front hull and the fins. The nose, the wings, the
yellow stripe, the dark middle and the teal rim of the cockpit keep their own colour on every jet.

What has to stay true when a cell is changed (StarDartHullTests checks it on the hull the server builds):

- left and right are the same
- the seat (1,2,8) has free sky above it, the cell in front of it (1,2,9) is empty and is where the pilot stands
- the pane stands right above the panel (1,2,10): without it the server would hang a lamp in the air over the panel
- no cell in row 0 or row 4 of the middle strip may stand over an empty cell of row 0, or the server puts a floor there
- nothing stands behind an engine
- one walks in over the steps on either side; no step is higher than half a block

A changed layout is a changed ship for everybody who owns one, so change it only for a good reason.
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

OUT = Path(__file__).resolve().parents[2] / "data" / "ship_layouts" / "ship_star_dart.json"

WIDTH, HEIGHT, LENGTH = 3, 4, 15

OWNER = 0  # no dye: the colour the owner gives the ship
WHITE = 0xE8ECEF
DARK = 0x3B3D44
TEAL = 0x2F8F95
YELLOW = 0xE0B12E
SEAT = 0x2B2F36  # a dye recolours a cushion, it does not darken it: this one makes it a plain pale grey
PANE = 0x6FD6D8

HULL = "iron_wall"

# Forms (BlockShape): number, quarter turn, side the top points to.
SLAB, RAMP, STAIRS, LOW_RAMP, CHAIR, VENT, CORNER_RAMP = 1, 5, 6, 12, 15, 244, 246

CUBE = (0, 0, 0)
LOWER_HALF = (SLAB, 0, 0)
UPPER_HALF = (SLAB, 0, 1)
DOWN_TO_BOW = (RAMP, 2, 0)  # full height at the stern side, nothing at the bow side
DOWN_TO_STERN = (RAMP, 0, 0)
LOW_DOWN_TO_BOW = (LOW_RAMP, 2, 0)
THIN_FRONT = (LOW_RAMP, 0, 1)  # flat on top, the leading edge of a wing
THIN_BACK = (LOW_RAMP, 2, 1)
STEPS_AFT = (STAIRS, 2, 0)

# The forms that are not their own mirror image: (left, right).
SHOULDER = ((RAMP, 3, 0), (RAMP, 1, 0))  # full height toward the middle
RIM = ((LOW_RAMP, 3, 0), (LOW_RAMP, 1, 0))  # half as high
CHEEK = ((LOW_RAMP, 1, 3), (LOW_RAMP, 3, 2))  # upright, widest at the bottom
TIP = ((RAMP, 2, 3), (RAMP, 2, 2))  # upright, the cut corner of the nose
BOW_CORNER = ((CORNER_RAMP, 3, 0), (CORNER_RAMP, 2, 0))
FIN_INSIDE = ((RAMP, 1, 0), (RAMP, 3, 0))
FIN_OUTSIDE = ((RAMP, 3, 1), (RAMP, 1, 1))
STEPS_IN = ((STAIRS, 3, 0), (STAIRS, 1, 0))  # the treads rise toward the hull

Cells = dict[tuple[int, int, int], dict]


def shape(form: tuple[int, int, int]) -> int:
    """The number a layout stores for a form (ShapeCode.Pack), as a signed 32-bit integer."""
    number, yaw, up = form
    if number == 0:
        return 0
    packed = ((number >> 6) & 3) << 30 | up << 8 | (number & 63) << 2 | yaw
    return packed - (1 << 32) if packed >= 1 << 31 else packed


def put(cells: Cells, x: int, y: int, z: int, form: tuple[int, int, int] = CUBE, dye: int = OWNER, block: str = HULL, kind: str = "block") -> None:
    if (x, y, z) in cells:
        raise ValueError(f"two blocks at {(x, y, z)}")
    cell = {"x": x, "y": y, "z": z, "kind": kind, "id": block}
    if dye:
        cell["tint"] = dye
    if form != CUBE:
        cell["shape"] = shape(form)
    cells[(x, y, z)] = cell


def pair(cells: Cells, x: int, y: int, z: int, form: tuple = CUBE, dye: int = OWNER, block: str = HULL) -> None:
    """A cell of the left side and its mirror image on the right. A form that needs turning comes as (left, right)."""
    left, right = form if isinstance(form[0], tuple) else (form, form)
    put(cells, x, y, z, left, dye, block)
    put(cells, WIDTH - 1 - x, y, z, right, dye, block)


def row(cells: Cells, y: int, z: int, dye: int) -> None:
    """Three full blocks across the middle strip."""
    put(cells, 1, y, z, dye=dye)
    pair(cells, 0, y, z, dye=dye)


def nose(cells: Cells) -> None:
    """z 12 to 14: white, a block and a half high, bevelled on both sides, with a cut tip."""
    for z in (12, 13):
        row(cells, 1, z, WHITE)
        put(cells, 1, 2, z, LOWER_HALF, WHITE)
        pair(cells, 0, 2, z, RIM, WHITE)
    put(cells, 1, 1, 14, dye=WHITE)
    pair(cells, 0, 1, 14, TIP, WHITE)
    put(cells, 1, 2, 14, LOW_DOWN_TO_BOW, WHITE)


def front_hull(cells: Cells) -> None:
    """z 8 to 11: the owner's colour, slanted sides and one slope down to the nose."""
    for z in (8, 9, 10, 11):
        row(cells, 1, z, OWNER)
    put(cells, 1, 2, 11, DOWN_TO_BOW)
    pair(cells, 0, 2, 11, BOW_CORNER)
    pair(cells, 0, 2, 10, SHOULDER)
    for z in (10, 11):
        pair(cells, -1, 1, z, CHEEK)


def cockpit(cells: Cells) -> None:
    """The open seat behind the panel and a low windscreen. No headrest: from behind one should see who flies."""
    put(cells, 1, 2, 10, block="cockpit", kind="station")
    put(cells, 1, 3, 10, LOW_DOWN_TO_BOW, PANE, "glass_clear")
    put(cells, 1, 2, 8, (CHAIR, 2, 0), SEAT, "cushion")
    for z in (8, 9):
        pair(cells, 0, 2, z, RIM, TEAL)
    put(cells, 1, 2, 7, DOWN_TO_BOW, TEAL)
    pair(cells, 0, 2, 7, DOWN_TO_BOW, TEAL)


def middle(cells: Cells) -> None:
    """z 0 to 7: the dark body, a vent on its back and an engine on each side of the stern."""
    for z in range(1, 8):
        row(cells, 1, z, DARK)
    for z in range(1, 7):
        row(cells, 2, z, DARK)
    put(cells, 1, 1, 0, dye=DARK)
    pair(cells, 0, 1, 0, block="engine")
    put(cells, 1, 2, 0, DOWN_TO_STERN, DARK)
    pair(cells, 0, 2, 0, DOWN_TO_STERN, DARK)
    put(cells, 1, 3, 5, (VENT, 0, 0), DARK)


def fins(cells: Cells) -> None:
    """Two fins in the owner's colour, one block thick and leaning out by 45 degrees: every step is a pair of ramps."""
    for z in (1, 2, 3):
        for x, y in ((0, 3), (-1, 4)):
            pair(cells, x, y, z, FIN_INSIDE)
            pair(cells, x - 1, y, z, FIN_OUTSIDE)


def wings(cells: Cells) -> None:
    """Half a block thick, with a yellow stripe, thin at both edges. A dark pod with a lamp ends each of them."""
    for x in (-1, -2, -3, -4):
        pair(cells, x, 1, 6, THIN_FRONT, WHITE)
        pair(cells, x, 1, 5, UPPER_HALF, YELLOW)
        pair(cells, x, 1, 4, UPPER_HALF, WHITE)
        pair(cells, x, 1, 3, UPPER_HALF, WHITE)
        pair(cells, x, 1, 2, THIN_BACK, WHITE)
    for z in range(2, 7):
        pair(cells, -5, 1, z, dye=DARK)
    pair(cells, -5, 1, 7, block="light_white")


def legs_and_steps(cells: Cells) -> None:
    """Four short legs and, on both sides, the way in: up to the wing root, over the low rim, onto the cockpit floor."""
    for z in (4, 5, 9, 10):
        pair(cells, 0, 0, z, dye=DARK)
    pair(cells, -1, 0, 9, STEPS_IN, DARK)
    pair(cells, -1, 1, 8, STEPS_AFT, DARK)
    pair(cells, -1, 1, 7, dye=DARK)


def build() -> Cells:
    cells: Cells = {}
    for part in (nose, front_hull, cockpit, middle, fins, wings, legs_and_steps):
        part(cells)
    return cells


def text(cells: Cells) -> str:
    # roomAccents off: there is no room, and the belly must not get the coloured floor of one (ShipLayout.RoomAccents).
    doc = {"width": WIDTH, "height": HEIGHT, "length": LENGTH, "roomAccents": False, "cells": [cells[k] for k in sorted(cells)]}
    return json.dumps(doc, indent=1) + "\n"


def show(cells: Cells) -> None:
    """One letter per kind of block and colour, the bow at the top of every layer."""
    letters = {OWNER: "o", WHITE: "w", DARK: "d", TEAL: "t", YELLOW: "y", SEAT: "S", PANE: "G"}
    other = {"cockpit": "P", "engine": "E", "light_white": "L"}
    for y in range(5):
        print(f"y {y}")
        for z in range(LENGTH - 1, -1, -1):
            line = "".join(
                "." if (c := cells.get((x, y, z))) is None else other.get(c["id"], letters[c.get("tint", OWNER)]) for x in range(-5, 8)
            )
            if line.strip("."):
                print(f"  z{z:3} {line}")


def main() -> int:
    cells = build()
    if "--map" in sys.argv:
        show(cells)
        return 0
    if "--check" in sys.argv:
        same = OUT.exists() and OUT.read_text(encoding="utf-8") == text(cells)
        print(f"{OUT.name}: {'up to date' if same else 'OUT OF DATE'}")
        return 0 if same else 1
    OUT.write_text(text(cells), encoding="utf-8", newline="\n")
    print(f"{OUT.name}: {len(cells)} cells")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
