"""DISTRU Reactor Plant: the DISTRU-Corporation's power plant on Toxica-Maxima (#4446).

A fenced yard of dark concrete. In front stands the reactor hall — grey metal walls, DISTRU yellow pilasters, a hazard band
round its foot and the company name in black letters on a yellow panel above the wide sliding gate. Inside: the DISTRU
counter right beside the gate (`vendor theme=distru`, its keeper in the closed yellow suit), the reactor vessel in the
middle with its glowing green band, and at the back a balcony with the glazed control room on it, reached by a staircase.
From the control room's back door the pipe bridge leads out over the yard to a platform between the two cooling towers; a
ladder shaft takes you back down to the yard. Pipes run under the bridge into both towers, whose round arches let you walk
inside. Beside the hall stand four tanks joined to it by a pipe on posts, and the tall striped chimney. Lamps on posts
light the yard through the storm; red lights burn on the rims of the towers and on the chimney.

Five workers (`npc look=distru_worker job=distru_worker`): on the hall floor, two in the control room, on the platform and
in the yard. Intact, protected, a fixed landmark of every Toxica-Maxima from terrain generation 56 on.

    uv run --no-project python tools/landmarks/distru_reactor_plant.py
    uv run --no-project python tools/landmarks/preview.py distru_reactor_plant --cut y=9
"""
from __future__ import annotations

import math

import solids
from _distru import (
    DARK,
    FLOOR,
    GLASS,
    GREY_LIGHT,
    PANEL,
    PIPE,
    RAIL,
    SLAB,
    STEEL_WALL,
    TRIM,
    WALL,
    counter_keeper,
    crew,
    distru_design,
    hazard,
    pipe,
    post_lamp,
    sign,
)
from _earth import fence_rail, ladder_shaft, ring_lights
from geom import Design, Mat

W, L = 132, 130                       # the yard (x, z)
HX0, HX1, HZ0, HZ1 = 6, 85, 24, 71    # the reactor hall's outer walls
HALL_TOP = 27                         # the walls' top row; the roof lies on row 28
DECK = 8                              # the floor row of the balcony, the control room, the bridge and the platform
GATE_X = 44                           # the gate: four wide from here, in the front wall
TOWERS = ((30, 106), (104, 106))      # the cooling towers' centres
TOWER_TOP = 90
CHIMNEY = (124, 52)
CHIMNEY_TOP = 110
TANKS = ((100, 10), (116, 10), (100, 26), (116, 26))
CONCRETE = Mat("concrete", tint=GREY_LIGHT)
GREEN_GLOW = Mat("concrete", tint=0x4FD06A, glow=0x4FD06A)


def tower_r(y: int) -> float:
    """A cooling tower's radius at row y: a hyperboloid, narrowest (13) on row 70, 20 at its foot."""
    return 13.0 * math.sqrt(1.0 + ((y - 70) / 59.0) ** 2)


def rect_edge(x0: int, z0: int, x1: int, z1: int, y: int) -> set[tuple[int, int, int]]:
    """The cells round the edge of the rectangle x0..x1 by z0..z1 on row y."""
    return {(x, y, z) for x in range(x0, x1 + 1) for z in (z0, z1)} | {(x, y, z) for x in (x0, x1) for z in range(z0, z1 + 1)}


# ---------------------------------------------------------------- the yard
def yard(d: Design) -> None:
    """The slab, the fence with a gate on every side, hazard stripes at the front gate and lamps on posts."""
    d.box(0, 0, 0, W - 1, 0, L - 1, SLAB)
    gaps = {(x, 0) for x in range(40, 52)} | {(x, L - 1) for x in range(60, 70)}
    gaps |= {(0, z) for z in range(60, 70)} | {(W - 1, z) for z in range(60, 70)}
    fence_rail(d, {c for c in rect_edge(0, 0, W - 1, L - 1, 1) if (c[0], c[2]) not in gaps}, RAIL)
    for x in (39, 52):                                                # the front gate's posts
        for y in range(1, 5):
            d.put(x, y, 0, TRIM)
        d.put(x, 5, 0, "light_white")
    d.fill({(x, 0, z) for x in range(40, 52) for z in range(4)}, hazard)
    for x, z in ((38, 6), (53, 6), (38, 16), (53, 16), (90, 60), (90, 76), (10, 80), (120, 80), (56, 110), (78, 110),
                 (126, 20), (126, 70)):
        post_lamp(d, x, z)


# ---------------------------------------------------------------- the hall
def hall_shell(d: Design) -> None:
    """The hall's walls, roof and parapet: metal panels with yellow pilasters, a hazard band round the foot, a yellow band
    under the roof, window bands in the long walls, lamps in the walls outside."""
    d.shell(HX0, 1, HZ0, HX1, HALL_TOP, HZ1, PANEL)
    d.box(HX0, HALL_TOP + 1, HZ0, HX1, HALL_TOP + 1, HZ1, WALL)
    d.fill(rect_edge(HX0, HZ0, HX1, HZ1, HALL_TOP + 2), TRIM)
    walls = d.block_cells("metal_panel")
    d.fill({c for c in walls if c[1] <= 2}, hazard, where="blocks")
    d.fill({c for c in walls if c[1] >= HALL_TOP - 1}, TRIM, where="blocks")
    d.fill({c for c in walls if 3 <= c[1] < HALL_TOP - 1 and c[2] in (HZ0, HZ1) and c[0] % 12 == 6}, TRIM, where="blocks")
    d.fill({c for c in walls if 3 <= c[1] < HALL_TOP - 1 and c[0] in (HX0, HX1) and c[2] % 12 == 0}, TRIM, where="blocks")
    d.fill({(x, y, z) for x in (HX0, HX1) for y in range(14, 20) for z in range(HZ0 + 4, HZ1 - 3) if (z - HZ0) % 6 < 4},
           GLASS, where="blocks")
    d.box(HX0 + 1, 0, HZ0 + 1, HX1 - 1, 0, HZ1 - 1, FLOOR)
    for z in range(HZ0 + 8, HZ1, 16):                                 # lamps in the long walls, outside
        d.put(HX0, 6, z, "light_white")
        d.put(HX1, 6, z, "light_white")
    for x in range(GATE_X - 4, GATE_X + 9, 11):
        d.put(x, 6, HZ0, "light_white")
    for x in range(HX0 + 8, HX1, 16):                                 # lanterns under the roof
        for z in (HZ0 + 8, HZ0 + 24, HZ0 + 40):
            d.put(x, HALL_TOP, z, "lantern")


def gate(d: Design) -> None:
    """The front gate (four wide, a sliding door) with a hazard lintel, the company sign above it."""
    d.doorway(GATE_X, 1, HZ0, width=4, height=3, along="x", door="slide")
    d.fill({(x, 4, HZ0) for x in range(GATE_X - 1, GATE_X + 5)}, hazard)
    sign(d, "DISTRU", (HX0 + HX1) // 2, 8, HZ0, max_width=HX1 - HX0 - 4)


def counter(d: Design) -> None:
    """The DISTRU counter just left of the gate: a yellow counter with end pieces, a back wall and a canopy, a lantern
    under the canopy, the keeper behind it."""
    x0, x1, z = 28, 36, 30
    d.box(x0, 1, z, x1, 1, z, TRIM)
    d.box(x0, 1, z + 1, x0, 1, z + 3, TRIM)
    d.box(x1, 1, z + 1, x1, 1, z + 3, TRIM)
    d.box(x0, 1, z + 4, x1, 4, z + 4, PANEL)
    d.fill({(x, 3, z + 4) for x in range(x0, x1 + 1)}, hazard)
    d.box(x0 - 1, 5, z - 1, x1 + 1, 5, z + 4, TRIM)
    d.put((x0 + x1) // 2, 4, z + 1, "lantern")
    counter_keeper(d, (x0 + x1) // 2, 1, z + 2)


def reactor(d: Design) -> None:
    """The reactor vessel in the middle of the hall: a steel drum under a dome, yellow bands and a glowing green one."""
    cx, cz = 62, 42
    d.cylinder(cx, cz, 1, 18, 8, STEEL_WALL, wall=2)
    d.dome(cx, cz, 19, 8, STEEL_WALL, wall=2)
    d.ring(cx, cz, 5, 6, 9, 1, TRIM)
    d.ring(cx, cz, 15, 16, 9, 1, TRIM)
    d.ring(cx, cz, 11, 11, 9, 1, GREEN_GLOW)
    d.ring(cx, cz, 1, 1, 9.5, 1, hazard)


def balcony(d: Design) -> None:
    """The balcony and the glazed control room at the back of the hall, the staircase up and the columns under it."""
    zb, zc = 58, 63                                                   # the balcony's front edge, the control room's glass
    d.box(HX0 + 1, DECK, zb, HX1 - 1, DECK, HZ1 - 1, FLOOR)
    for x in (12, 32, 52, 72, 80):
        d.box(x, 1, zb, x, DECK - 1, zb, TRIM)
    d.stairs(20, 1, zb - DECK, 0, 1, DECK, FLOOR, width=2)
    fence_rail(d, {(x, DECK + 1, zb) for x in range(HX0 + 1, HX1) if x not in (20, 21)}, RAIL)
    d.box(HX0 + 1, DECK + 1, zc, HX1 - 1, DECK + 5, zc, GLASS)
    d.box(HX0 + 1, DECK + 6, zc, HX1 - 1, DECK + 6, HZ1 - 1, PANEL)
    d.doorway(44, DECK + 1, zc, 2, 3, "x", "hinge")
    for x in [*range(10, 59), *range(70, 83)]:                       # consoles along the back wall
        d.put(x, DECK + 1, HZ1 - 1, Mat("lab_panel"))
    for x in range(14, HX1, 16):
        d.put(x, DECK + 5, 67, "lantern")                             # under the control room's ceiling
        d.put(x, DECK - 1, 64, "lantern")                             # under the balcony
    d.doorway(64, DECK + 1, HZ1, 2, 3, "x", "hinge")                  # the back door onto the pipe bridge


# ---------------------------------------------------------------- the pipe bridge and the cooling towers
def bridge(d: Design) -> None:
    """The pipe bridge from the control room's back door to the platform between the towers, the pipes under it into both
    towers, and the ladder shaft down to the yard."""
    z0, z1 = HZ1 + 1, 83                                              # the bridge deck
    px0, px1, pz0, pz1 = 58, 72, 84, 92                               # the platform
    d.box(64, DECK, z0, 65, DECK, z1, FLOOR)
    fence_rail(d, {(x, DECK + 1, z) for x in (63, 66) for z in range(z0, z1 + 1)}, RAIL)
    d.box(64, 1, 77, 65, DECK - 1, 77, TRIM)
    d.box(px0, DECK, pz0, px1, DECK, pz1, FLOOR)
    for x, z in ((px0, pz0), (px1, pz0), (px0, pz1), (px1, pz1)):
        d.box(x, 1, z, x, DECK - 1, z, TRIM)
    rim = rect_edge(px0, pz0, px1, pz1, DECK + 1)
    fence_rail(d, {c for c in rim if not (c[0] in (64, 65) and c[2] in (pz0, pz1))}, RAIL)
    for x, z in ((px0 + 1, pz0 + 1), (px1 - 1, pz0 + 1), (px0 + 1, pz1 - 1), (px1 - 1, pz1 - 1)):
        d.put(x, DECK + 1, z, "lantern")
    ladder_shaft(d, 64, pz1 + 1, floors=[1, DECK + 1], opening="-z", walls=Mat("steel_wall"))
    west = TOWERS[0][0] + math.floor(tower_r(6)) + 1
    east = TOWERS[1][0] - math.floor(tower_r(6)) - 1
    pipe(d, [(62, 6, z0), (62, 6, 88), (54, 6, 88), (54, 6, TOWERS[0][1]), (west, 6, TOWERS[0][1])])
    pipe(d, [(67, 6, z0), (67, 6, 88), (76, 6, 88), (76, 6, TOWERS[1][1]), (east, 6, TOWERS[1][1])])


def cooling_tower(d: Design, cx: int, cz: int) -> None:
    """A cooling tower: a concrete hyperboloid two cells thick, four round arches in its foot to walk in by, a yellow
    band near the top and red lights on the rim."""
    cells: set = set()
    for y in range(1, TOWER_TOP + 1):
        cells |= d.ring(cx, cz, y, y, tower_r(y), 2, CONCRETE)
    d.fill({c for c in cells if TOWER_TOP - 10 <= c[1] <= TOWER_TOP - 6}, TRIM)
    d.fill({c for c in cells if c[1] <= 2}, hazard)
    foot = {c for c in cells if c[1] <= 9}
    r = tower_r(4) - 1
    d.ring_arcade(foot, solids.Ellipse(cx, cz, r, r), 1, 4, 5, 7, phase=3.0)
    ring_lights(d, cx, cz, TOWER_TOP + 1, tower_r(TOWER_TOP) - 1, 4, block="light_red")


# ---------------------------------------------------------------- the tanks and the chimney
def tanks(d: Design) -> None:
    """Four tanks beside the hall, a yellow band round each, joined to the hall's side wall by a pipe on posts."""
    for cx, cz in TANKS:
        d.cylinder(cx, cz, 1, 12, 6, STEEL_WALL, wall=1)
        d.dome(cx, cz, 13, 6, STEEL_WALL, ry=3, wall=1)
        d.ring(cx, cz, 8, 9, 6.8, 1, TRIM)
        d.ring(cx, cz, 1, 1, 6.8, 1, hazard)
    pipe(d, [(108, 7, 10), (108, 7, 36), (HX1 + 1, 7, 36)])
    for x, z in ((108, 18), (108, 30), (100, 36), (92, 36)):
        d.box(x, 1, z, x, 5, z, PIPE)


def chimney(d: Design) -> None:
    """The chimney: tall and slim, a hazard foot, yellow and black bands near the top, red lights on the rim. A dark
    disc inside one row under the rim, so whoever lands up there stands in a dip, not a shaft."""
    cx, cz = CHIMNEY
    cells = d.cylinder(cx, cz, 1, CHIMNEY_TOP, 4, CONCRETE, wall=1)
    d.fill({c for c in cells if c[1] <= 3}, hazard)
    d.fill({c for c in cells if c[1] >= CHIMNEY_TOP - 27}, lambda x, y, z: TRIM if (y // 5) % 2 == 0 else DARK)
    d.disc(cx, cz, CHIMNEY_TOP - 1, 3, DARK)
    ring_lights(d, cx, cz, CHIMNEY_TOP + 1, 3.5, 4, block="light_red")


def workers(d: Design) -> None:
    crew(d, 70, 1, 54)                                                # on the hall floor, beside the reactor
    crew(d, 30, DECK + 1, 67)                                         # in the control room
    crew(d, 54, DECK + 1, 67)
    crew(d, 68, DECK + 1, 88)                                         # on the platform between the towers
    crew(d, 92, 1, 44)                                                # in the yard


def build() -> Design:
    d = distru_design("distru_reactor_plant", "DISTRU Reactor Plant")
    yard(d)
    hall_shell(d)
    gate(d)
    counter(d)
    reactor(d)
    balcony(d)
    bridge(d)
    for cx, cz in TOWERS:
        cooling_tower(d, cx, cz)
    tanks(d)
    chimney(d)
    workers(d)
    return d


if __name__ == "__main__":
    build().write()
